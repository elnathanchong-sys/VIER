using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using VIER.Models;

namespace VIER.ViewComponents;

// ===================== Booking & Reservation: guest notices =====================
// the boxes "X was cancelled" / "X is back" on My Stay, My bookings and booking details
// use: @await Component.InvokeAsync("GuestNotices", new { group = "services" })   (My Stay)
//      @await Component.InvokeAsync("GuestNotices", new { group = "rooms" })      (My bookings)
public class GuestNoticesViewComponent(DB db) : ViewComponent
{
    public IViewComponentResult Invoke(string group)
    {
        var user = HttpContext.User;
        if (!user.IsInRole("Guest"))
        {
            return Content("");
        }

        string email = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        bool services = group == "services";
        var list = db.GuestNotices
            .Where(n => n.GuestEmail == email && !n.Seen && (n.About == "Service") == services)
            .OrderByDescending(n => n.Id)
            .ToList();

        return View(list);
    }
}
