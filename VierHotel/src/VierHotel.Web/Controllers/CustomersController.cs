using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VierHotel.Web.Services;
using VierHotel.Web.ViewModels;

namespace VierHotel.Web.Controllers;

public sealed class CustomersController(HotelService hotel) : HotelController
{
    public async Task<IActionResult> Index(string search = "", string category = "all", int page = 1)
    {
        var all = await hotel.Customers(); var reservations = await hotel.Reservations(); var invoices = await hotel.Invoices();
        int Stays(int id) => reservations.Count(r => r.CustomerId == id && r.Status != Models.ReservationStatus.Cancelled);
        var filtered = all.Where(x => (category != "vip" || x.IsVip) && (category != "returning" || Stays(x.Id) > 1) && (category != "inactive" || !x.IsActive) && (string.IsNullOrWhiteSpace(search) || new[] { x.Name, x.Email, x.Phone, x.Country }.Any(v => v.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)))).ToList();
        page = Math.Clamp(page, 1, Math.Max(1, (filtered.Count + 7) / 8));
        return View(new CustomerListPage(filtered.Skip((page - 1) * 8).Take(8).ToList(), invoices, filtered.Count, page, search, category, all.Count(x => x.IsVip), all.Count(x => Stays(x.Id) > 1)));
    }
    public async Task<IActionResult> Details(int id)
    {
        var customer = (await hotel.Customers()).SingleOrDefault(x => x.Id == id); if (customer is null) return NotFound();
        return View(new CustomerDetailPage(customer, (await hotel.Reservations()).Where(x => x.CustomerId == id).ToList(), (await hotel.Invoices()).Where(x => x.CustomerId == id).ToList()));
    }
    [HttpGet] public IActionResult Create() => View("Form", new CustomerForm());
    [HttpGet] public async Task<IActionResult> Edit(int id)
    {
        var c = (await hotel.Customers()).SingleOrDefault(x => x.Id == id); return c is null ? NotFound() : View("Form", new CustomerForm { Id = c.Id, Version = c.Version, Name = c.Name, Email = c.Email, Phone = c.Phone, Country = c.Country, Notes = c.Notes, IsVip = c.IsVip, IsActive = c.IsActive });
    }
    [HttpPost] public async Task<IActionResult> Save(CustomerForm form)
    {
        if (!ModelState.IsValid) return View("Form", form);
        try { var customer = await hotel.SaveCustomer(form, Actor); TempData["Success"] = "Customer profile saved."; return RedirectToAction(nameof(Details), new { id = customer.Id }); }
        catch (Exception error) when (error is BusinessRuleException or DbUpdateConcurrencyException) { AddError(error); return View("Form", form); }
    }
}
