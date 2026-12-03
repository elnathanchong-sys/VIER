using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using VIER.Models;

namespace VIER.Controllers;

// guest: report a problem in the room during the stay (creates a maintenance request)
[Authorize(Roles = "Guest")]
public class ProblemController(DB db, IBookingLookup bookings) : Controller
{
    // GET: /Problem/Report
    public IActionResult Report()
    {
        var current = CurrentStays();
        ViewBag.Stays = current;

        var model = new ProblemVM();
        if (current.Count > 0)
        {
            model.StayId = current[0].ReservationId;
        }

        return View(model);
    }

    // POST: /Problem/Report
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Report(ProblemVM model)
    {
        string email = CurrentEmail();
        var current = CurrentStays();

        // only during the stay, and only for this guest's own booking
        StayInfo? stay = current.FirstOrDefault(s => s.ReservationId == model.StayId);
        if (stay == null)
        {
            ModelState.AddModelError("StayId", "You can only report a problem during your stay.");
        }

        if (model.Category != null && !TaskDispatcher.MaintenanceCategories.Contains(model.Category))
        {
            ModelState.AddModelError("Category", "Please choose what kind of problem it is.");
        }

        // the same problem in the same room is already being handled
        if (stay != null && model.Category != null &&
            TaskDispatcher.RoomHasOpenRequest(db, stay.RoomNumber, model.Category))
        {
            var open = db.MaintenanceRequest.First(r => r.RoomNumber == stay.RoomNumber && r.Category == model.Category &&
                                                        (r.Status == "Queued" || r.Status == "Assigned" || r.Status == "In Progress"));
            ModelState.AddModelError("Category", $"We already know about this {model.Category.ToLower()} problem ({open.TicketNo}) and are working on it.");
        }

        if (!ModelState.IsValid || stay == null)
        {
            ViewBag.Stays = current;
            return View(model);
        }

        // guests can't choose the priority, it starts Normal (late requests are raised to High)
        var request = TaskDispatcher.CreateMaintenanceRequest(db, stay.RoomNumber, model.Category!, "Normal",
                                                               model.Description, email, stay.BookingRef);

        if (request == null)
        {
            TempData["Error"] = "This problem has already been reported.";
            return RedirectToAction("MyStay", "Order", new { view = "problems" });
        }

        TempData["Info"] = $"Thank you. Your report {request.TicketNo} was sent to our technicians. You can follow it below.";
        return RedirectToAction("MyStay", "Order", new { view = "problems" });
    }

    // ===================== helpers =====================

    private string CurrentEmail()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    }

    // stays where the guest is in the hotel right now
    private List<StayInfo> CurrentStays()
    {
        return bookings.StaysFor(CurrentEmail()).Where(s => s.IsCurrent).ToList();
    }
}
