using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VierHotel.Web.Models;
using VierHotel.Web.Services;
using VierHotel.Web.ViewModels;

namespace VierHotel.Web.Controllers;

public sealed class ReservationsController(HotelService hotel, HotelClock clock) : HotelController
{
    private async Task<List<Reservation>> Filtered(string search, string status, string type) => (await hotel.Reservations()).Where(x => (status == "all" || x.Status.ToString() == status) && (type == "all" || x.Room.Type.ToString() == type) && (string.IsNullOrWhiteSpace(search) || new[] { x.Code, x.Customer.Name, x.Customer.Email, x.Room.Number }.Any(value => value.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)))).ToList();
    public async Task<IActionResult> Index(string search = "", string status = "all", string type = "all", string view = "list", int page = 1)
    {
        var records = await Filtered(search, status, type); page = Math.Clamp(page, 1, Math.Max(1, (records.Count + 7) / 8));
        return View(new ReservationListPage(view == "calendar" ? records : records.Skip((page - 1) * 8).Take(8).ToList(), records.Count, page, search, status, type, view == "calendar" ? "calendar" : "list", clock.Today));
    }
    public async Task<IActionResult> Details(int id) => await hotel.Reservation(id) is { } booking ? View(booking) : NotFound();
    private async Task Fill(ReservationForm form) { form.Customers = (await hotel.Customers()).Where(x => x.IsActive || x.Id == form.CustomerId).ToList(); form.Rooms = await hotel.AvailableRooms(form.CheckIn, form.CheckOut, form.Id); }
    [HttpGet] public async Task<IActionResult> Create(int customerId = 0, int roomId = 0)
    {
        var form = new ReservationForm { CustomerId = customerId, RoomId = roomId, CheckIn = clock.Today, CheckOut = clock.Today.AddDays(1) }; await Fill(form); return View("Form", form);
    }
    [HttpGet] public async Task<IActionResult> Edit(int id)
    {
        var b = await hotel.Reservation(id); if (b is null) return NotFound();
        if (b.Status != ReservationStatus.Confirmed) { TempData["Error"] = "Only upcoming reservations can be edited."; return RedirectToAction(nameof(Details), new { id }); }
        var form = new ReservationForm { Id = b.Id, Version = b.Version, CustomerId = b.CustomerId, RoomId = b.RoomId, CheckIn = b.CheckIn, CheckOut = b.CheckOut, Guests = b.Guests, Notes = b.Notes }; await Fill(form); return View("Form", form);
    }
    [HttpPost] public async Task<IActionResult> Save(ReservationForm form, string command = "save")
    {
        if (command == "availability") { ModelState.Clear(); await Fill(form); return View("Form", form); }
        if (ModelState.IsValid)
        {
            try { var b = await hotel.SaveReservation(form, Actor); TempData["Success"] = "Reservation and invoice saved."; return RedirectToAction(nameof(Details), new { id = b.Id }); }
            catch (Exception error) when (error is BusinessRuleException or DbUpdateConcurrencyException) { AddError(error); }
        }
        await Fill(form); return View("Form", form);
    }
    [HttpPost] public Task<IActionResult> CheckIn(int id) => Act(async () => { await hotel.CheckIn(id, Actor); }, "Guest checked in. Welcome to Vier!", "Details", "Reservations", id);
    [HttpPost] public Task<IActionResult> CheckOut(int id) => Act(async () => { await hotel.CheckOut(id, Actor); }, "Check-out complete. The room is now with housekeeping.", "Details", "Reservations", id);
    [HttpPost] public Task<IActionResult> Cancel(int id) => Act(async () => { await hotel.Cancel(id, Actor); }, "Reservation cancelled and invoice credited. Payment history retained; record any refund separately.", "Details", "Reservations", id);
    public async Task<IActionResult> Export(string search = "", string status = "all", string type = "all")
    {
        var rows = new List<string[]> { new[] { "Reservation", "Guest", "Room", "Arrival", "Departure", "Guests", "Total MYR", "Billing status", "Reservation status" } };
        rows.AddRange((await Filtered(search, status, type)).Select(b => { var total = BillingRules.Calculate(b.Invoice); return new[] { b.Code, b.Customer.Name, b.Room.Number, b.CheckIn.ToString("yyyy-MM-dd"), b.CheckOut.ToString("yyyy-MM-dd"), b.Guests.ToString(), (total.TotalCents / 100m).ToString("F2", System.Globalization.CultureInfo.InvariantCulture), total.Status, BillingRules.StatusLabel(b.Status) }; }));
        return File(Csv.Write(rows), "text/csv; charset=utf-8", $"vier-reservations-{clock.Today:yyyy-MM-dd}.csv");
    }
}
