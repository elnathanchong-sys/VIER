using Microsoft.AspNetCore.Mvc;
using VIER.Models;

namespace VIER.Controllers;

// ===================== TEMPORARY: Demo clock (presentation only, not for the real system) =====================
// anyone on the website can move the hotel time forward, so guest check-in / check-out can be shown live
public class DemoClockController(DB db, IWebHostEnvironment env) : Controller
{
    // GET: /DemoClock/Asset/democlock.css (the panel's CSS and JS live in Demo/assets, so the whole feature is one folder)
    public IActionResult Asset(string id)
    {
        string[] allowed = ["democlock.css", "democlock.js"];
        if (!allowed.Contains(id))
        {
            return NotFound();
        }

        string path = Path.Combine(env.ContentRootPath, "Demo", "assets", id);
        return PhysicalFile(path, id.EndsWith(".css") ? "text/css" : "text/javascript");
    }

    // POST: /DemoClock/Set (move the hotel time forward to this moment)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Set(DateTime? target, string? returnUrl)
    {
        if (target == null)
        {
            TempData["Error"] = "Please choose a date and time.";
        }
        else
        {
            string? error = DemoClock.MoveTo(target.Value);
            if (error != null)
            {
                TempData["Error"] = error;
            }
            else
            {
                // run the automatic jobs straight away (11:00 am check-out, no-shows, room moves)
                BookingLinks.RunAuto(db, Clock.Now);
                TempData["Info"] = $"Hotel time is now {Clock.Now:ddd d MMM, h:mm tt} (demo).";
            }
        }

        return Back(returnUrl);
    }

    // POST: /DemoClock/Reset (back to the real time)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Reset(string? returnUrl)
    {
        DemoClock.Reset();
        TempData["Info"] = "Back to the real time.";
        return Back(returnUrl);
    }

    // GET: /DemoClock/Month?year=2026&month=12 (arrivals and departures per day, for the dots on the calendar)
    public IActionResult Month(int year, int month)
    {
        if (!DemoClock.Enabled || month < 1 || month > 12)
        {
            return Json(new { });
        }

        var first = new DateOnly(year, month, 1);
        var last = first.AddMonths(1).AddDays(-1);

        var stays = db.Reservations
            .Where(r => r.Status != ReservationStatus.Cancelled &&
                        ((r.CheckIn >= first && r.CheckIn <= last) || (r.CheckOut >= first && r.CheckOut <= last)))
            .Select(r => new { r.CheckIn, r.CheckOut })
            .ToList();

        var days = new Dictionary<string, object>();
        for (var d = first; d <= last; d = d.AddDays(1))
        {
            int arrive = stays.Count(s => s.CheckIn == d);
            int leave = stays.Count(s => s.CheckOut == d);
            if (arrive + leave > 0)
            {
                days[d.ToString("yyyy-MM-dd")] = new { arrive, leave };
            }
        }

        return Json(days);
    }

    // GET: /DemoClock/Day?date=2026-12-03 (what happens that day, counts only - no guest names)
    public IActionResult Day(DateTime date)
    {
        if (!DemoClock.Enabled)
        {
            return Json(Array.Empty<string>());
        }

        var day = DateOnly.FromDateTime(date);
        DateTime start = date.Date, end = date.Date.AddDays(1);

        var arrivals = db.Reservations
            .Where(r => r.CheckIn == day && r.Status != ReservationStatus.Cancelled)
            .Select(r => r.Room.RoomType.Name)
            .ToList();
        int departures = db.Reservations.Count(r => r.CheckOut == day && r.Status != ReservationStatus.Cancelled);
        var services = db.ServiceOrder
            .Where(o => o.ServiceTime >= start && o.ServiceTime < end && o.Status != "Cancelled")
            .Select(o => new { o.ServiceTime, o.Service.Name })
            .OrderBy(o => o.ServiceTime)
            .ToList();

        List<string> lines = [];
        if (departures > 0)
        {
            lines.Add($"11:00 AM · {departures} check-out(s)");
        }
        if (arrivals.Count > 0)
        {
            string types = string.Join(", ", arrivals.GroupBy(n => n).Select(g => $"{g.Count()} {g.Key}"));
            lines.Add($"3:00 PM · {arrivals.Count} arrival(s): {types}");
        }
        foreach (var s in services.Take(8))
        {
            lines.Add($"{s.ServiceTime:h:mm tt} · {s.Name}");
        }
        if (services.Count > 8)
        {
            lines.Add($"+ {services.Count - 8} more service(s)");
        }

        return Json(lines);
    }

    // back to the page the clock was used on
    private IActionResult Back(string? returnUrl)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }
        return RedirectToAction("Index", "Home");
    }
}
