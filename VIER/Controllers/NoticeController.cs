using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using VIER.Models;

namespace VIER.Controllers;

// ===================== Booking & Reservation: guest notices =====================
// "Got it" on a notice box (the box and the red dot go away)
[Authorize(Roles = "Guest")]
public class NoticeController(DB db) : Controller
{
    // POST: /Notice/Seen
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Seen(int id)
    {
        string email = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

        // only the guest's own notice
        var n = db.GuestNotices.FirstOrDefault(x => x.Id == id && x.GuestEmail == email);
        if (n != null)
        {
            n.Seen = true;
            db.SaveChanges();
        }

        // back to the page the guest was on
        if (Uri.TryCreate(Request.Headers.Referer.ToString(), UriKind.Absolute, out var from) &&
            from.Authority == Request.Host.Value)
        {
            return LocalRedirect(from.PathAndQuery);
        }
        return RedirectToAction("MyStay", "Order");
    }
}
