using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VIER.Models;
using VIER.Services;

namespace VIER.Controllers;

public sealed class ReservationsController(HotelService hotel, HotelClock clock) : HotelController
{
    private async Task<List<Reservation>> Filtered(string search, string status, string type)
    {
        var records = await hotel.Reservations();
        return records.Where(x =>
            (status == "all" || x.Status.ToString() == status) &&
            (type == "all" || x.Room.RoomType.Name == type) &&
            (string.IsNullOrWhiteSpace(search) ||
             new[] { x.Code, x.BookingRef ?? "", x.Customer.Name, x.Customer.Email, x.Room.Number }
                 .Any(value => value.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)))).ToList();
    }

    public async Task<IActionResult> Index(string search = "", string status = "all", string type = "all", string view = "list", int page = 1)
    {
        var records = await Filtered(search, status, type); page = Math.Clamp(page, 1, Math.Max(1, (records.Count + 7) / 8));
        var types = (await hotel.Rooms()).Select(r => r.RoomType).DistinctBy(t => t.Id).OrderBy(t => t.Name).ToList();
        return View(new ReservationListPage(view == "calendar" ? records : records.Skip((page - 1) * 8).Take(8).ToList(), records.Count, page, search, status, type, view == "calendar" ? "calendar" : "list", clock.Today, types));
    }
    public async Task<IActionResult> Details(int id) => await hotel.Reservation(id) is { } booking ? View(booking) : NotFound();
    private async Task Fill(ReservationForm form) { form.Customers = (await hotel.Customers()).Where(x => x.IsActive || x.Email == form.CustomerEmail).ToList(); form.Rooms = await hotel.AvailableRooms(form.CheckIn, form.CheckOut, form.Id); }
    [HttpGet] public async Task<IActionResult> Create(string customerEmail = "", int roomId = 0)
    {
        var form = new ReservationForm { CustomerEmail = customerEmail, RoomId = roomId, CheckIn = clock.Today, CheckOut = clock.Today.AddDays(1) }; await Fill(form); return View("Form", form);
    }
    [HttpGet] public async Task<IActionResult> Edit(int id)
    {
        var b = await hotel.Reservation(id); if (b is null) return NotFound();
        if (b.Invoice is null) { TempData["Error"] = "Missing invoice. Review the billing record before editing."; return RedirectToAction(nameof(Details), new { id }); }
        if (b.Status != ReservationStatus.Confirmed) { TempData["Error"] = "Only upcoming reservations can be edited."; return RedirectToAction(nameof(Details), new { id }); }
        var form = new ReservationForm { Id = b.Id, Version = b.Version, CustomerEmail = b.CustomerEmail, Children = b.Children, RoomId = b.RoomId, CheckIn = b.CheckIn, CheckOut = b.CheckOut, Guests = b.Guests, Notes = b.Notes }; await Fill(form); return View("Form", form);
    }
    [HttpPost] public async Task<IActionResult> Save(ReservationForm form, string command = "save")
    {
        if (command == "availability") { ModelState.Clear(); await Fill(form); return View("Form", form); }
        if (ModelState.IsValid)
        {
            try { var b = await hotel.SaveReservation(form, Actor); TempData["Info"] = "Reservation and invoice saved."; return RedirectToAction(nameof(Details), new { id = b.Id }); }
            catch (Exception error) when (error is BusinessRuleException or DbUpdateConcurrencyException) { AddError(error); }
        }
        await Fill(form); return View("Form", form);
    }
    [HttpPost] public Task<IActionResult> CheckIn(int id) => Act(async () => { await hotel.CheckIn(id, Actor); }, "Guest checked in. Welcome to Vier!", "Details", "Reservations", id);
    [HttpPost] public Task<IActionResult> CheckOut(int id) => Act(async () => { await hotel.CheckOut(id, Actor, StaffEmail); }, "Check-out complete. The room is now with housekeeping.", "Details", "Reservations", id);
    [HttpPost] public Task<IActionResult> Cancel(int id) => Act(async () => { await hotel.Cancel(id, Actor, StaffEmail); }, "Reservation cancelled and invoice credited. Payment history retained; record any refund separately.", "Details", "Reservations", id);
    public async Task<IActionResult> Export(string search = "", string status = "all", string type = "all")
    {
        var rows = new List<string[]> { new[] { "Reservation", "Guest", "Room", "Arrival", "Departure", "Guests", "Total MYR", "Billing status", "Reservation status" } };
        foreach (var b in await Filtered(search, status, type))
        {
            var total = b.Invoice is null ? null : BillingRules.Calculate(b.Invoice);
            rows.Add([b.Code, b.Customer.Name, b.Room.Number, b.CheckIn.ToString("yyyy-MM-dd"),
                b.CheckOut.ToString("yyyy-MM-dd"), b.Guests.ToString(),
                total is null ? "" : (total.TotalCents / 100m).ToString("F2", System.Globalization.CultureInfo.InvariantCulture),
                total?.Status ?? "Missing invoice", BillingRules.StatusLabel(b.Status)]);
        }
        return File(Csv.Write(rows), "text/csv; charset=utf-8", $"vier-reservations-{clock.Today:yyyy-MM-dd}.csv");
    }
}
