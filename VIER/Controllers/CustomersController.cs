using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VIER.Models;
using VIER.Services;

namespace VIER.Controllers;

public sealed class CustomersController(HotelService hotel) : HotelController
{
    public async Task<IActionResult> Index(string search = "", string category = "all", int page = 1)
    {
        var all = await hotel.Customers();
        var reservations = await hotel.Reservations();
        var returning = reservations
            .Where(r => r.Status is not (ReservationStatus.Cancelled or ReservationStatus.NoShow))
            .GroupBy(r => r.CustomerEmail, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var filtered = all.Where(x =>
            (category != "vip" || x.IsVip) &&
            (category != "returning" || returning.Contains(x.Email)) &&
            (category != "inactive" || !x.IsActive) &&
            (string.IsNullOrWhiteSpace(search) || new[] { x.Name, x.Email, x.Phone, x.Country }
                .Any(v => v?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true))).ToList();
        page = Math.Clamp(page, 1, Math.Max(1, (filtered.Count + 7) / 8));
        var items = filtered.Skip((page - 1) * 8).Take(8).ToList();
        var emails = items.Select(c => c.Email).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var netPayments = reservations
            .Where(r => r.Invoice != null && emails.Contains(r.Invoice.CustomerEmail))
            .GroupBy(r => r.Invoice.CustomerEmail, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(r => BillingRules.Calculate(r.Invoice).NetPaidCents),
                StringComparer.OrdinalIgnoreCase);
        return View(new CustomerListPage(items, filtered.Count, page, search, category,
            all.Count(x => x.IsVip), returning.Count, netPayments));
    }

    public async Task<IActionResult> Details(string email)
    {
        var customer = (await hotel.Customers()).SingleOrDefault(x => x.Email == email);
        if (customer is null) return NotFound();

        var stays = await hotel.ReservationQuery().Where(r => r.CustomerEmail == email)
            .OrderByDescending(r => r.CheckIn).ToListAsync();
        return View(new CustomerDetailPage(customer, stays));
    }

    [HttpGet] public IActionResult Create() => View("Form", new CustomerForm());

    [HttpGet] public async Task<IActionResult> Edit(string email)
    {
        var c = (await hotel.Customers()).SingleOrDefault(x => x.Email == email);
        return c is null ? NotFound() : View("Form", new CustomerForm
        {
            OriginalEmail = c.Email, Version = c.Version, Name = c.Name, Email = c.Email,
            Phone = c.Phone, Country = c.Country, Notes = c.Notes, IsVip = c.IsVip, IsActive = c.IsActive
        });
    }

    [HttpPost] public async Task<IActionResult> Save(CustomerForm form)
    {
        if (!ModelState.IsValid) return View("Form", form);
        try { var customer = await hotel.SaveCustomer(form, Actor); TempData["Info"] = "Customer profile saved."; return RedirectToAction(nameof(Details), new { email = customer.Email }); }
        catch (Exception error) when (error is BusinessRuleException or DbUpdateConcurrencyException) { AddError(error); return View("Form", form); }
    }
}
