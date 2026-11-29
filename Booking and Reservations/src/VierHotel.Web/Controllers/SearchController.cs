using Microsoft.AspNetCore.Mvc;
using VierHotel.Web.Services;
using VierHotel.Web.ViewModels;
namespace VierHotel.Web.Controllers;
public sealed class SearchController(HotelService hotel) : HotelController
{
    public async Task<IActionResult> Index(string q = "")
    {
        q = q.Trim(); if (q.Length == 0) return View(new SearchPage(q, [], [], []));
        bool Match(params string[] values) => values.Any(x => x.Contains(q, StringComparison.OrdinalIgnoreCase));
        return View(new SearchPage(q, (await hotel.Customers()).Where(x => Match(x.Name, x.Email, x.Phone)).Take(10).ToList(), (await hotel.Reservations()).Where(x => Match(x.Code, x.Customer.Name, x.Room.Number)).Take(10).ToList(), (await hotel.Invoices()).Where(x => Match(x.Code, x.Customer.Name, x.Reservation.Code)).Take(10).ToList()));
    }
}
