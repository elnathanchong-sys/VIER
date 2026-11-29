using Microsoft.AspNetCore.Mvc;
using VierHotel.Web.Services;
using VierHotel.Web.ViewModels;

namespace VierHotel.Web.Controllers;

public sealed class DashboardController(HotelService hotel, HotelClock clock) : HotelController
{
    public async Task<IActionResult> Index(string period = "week", string tab = "arrivals") => View(new DashboardPage(clock.Today, await hotel.Reservations(), await hotel.Rooms(), await hotel.RecentActivity(), period == "month" ? "month" : "week", new[] { "arrivals", "departures", "inhouse" }.Contains(tab) ? tab : "arrivals"));
    public async Task<IActionResult> Activity() => View(await hotel.RecentActivity());
    public IActionResult Guide() => View();
    [Route("/Error")]
    public IActionResult Error() => View();
}
