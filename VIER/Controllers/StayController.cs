using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace VIER.Controllers;

// guest: Stay info page (Wi-Fi, opening hours, front desk)
[Authorize(Roles = "Guest")]
public class StayController(IBookingLookup bookings) : Controller
{
    // GET: /Stay/Info
    public IActionResult Info()
    {
        string email = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

        // the stay the guest is in right now (null = not staying today)
        ViewBag.Stay = bookings.StaysFor(email).FirstOrDefault(s => s.IsCurrent);
        return View();
    }
}
