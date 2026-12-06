using Microsoft.AspNetCore.Mvc;
using VIER.Models;
using VIER.Services;

namespace VIER.Controllers;

public sealed class FrontDeskController(HotelService hotel, HotelClock clock) : HotelController
{
    public async Task<IActionResult> Index(string period = "week", string tab = "arrivals") => View("~/Views/Dashboard/BookingandReservationsIndex.cshtml", new DashboardPage(clock.Today, await hotel.Reservations(), await hotel.Rooms(), await hotel.RecentActivity(), period == "month" ? "month" : "week", new[] { "arrivals", "departures", "inhouse" }.Contains(tab) ? tab : "arrivals"));
    public async Task<IActionResult> Activity() => View("~/Views/Dashboard/Activity.cshtml", await hotel.RecentActivity());
    public IActionResult Error() => View("~/Views/Dashboard/Error.cshtml");
}
