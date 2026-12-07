using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using VIER.Models;

namespace VIER.Controllers;

public class MaintenanceController(DB db, IBookingLookup bookings) : Controller
{
    // ===================== Supervisor: Maintenance Board =====================

    // GET: /Maintenance/Index
    [Authorize(Roles = "Admin,Supervisor")]
    public IActionResult Index(string? search, string? status, string? priority)
    {
        // make today's daily cleans for occupied rooms if nobody has yet today
        TaskDispatcher.CreateDailyCleans(db, bookings);

        // Figure 2.16: raise late requests to High, then give out the queue
        ViewBag.Raised = TaskDispatcher.EscalateMaintenance(db);

        var vm = BuildBoard(search, status, priority);
        return View(vm);
    }

    // POST: /Maintenance/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Supervisor")]
    public IActionResult Create([Bind(Prefix = "NewRequest")] MaintenanceCreateVM model, string? search, string? status, string? priority)
    {
        // only allow the values from our lists
        if (model.Category != null && !TaskDispatcher.MaintenanceCategories.Contains(model.Category))
        {
            ModelState.AddModelError("NewRequest.Category", "Please choose a valid category.");
        }

        if (model.Priority != null && !TaskDispatcher.Priorities.Contains(model.Priority))
        {
            ModelState.AddModelError("NewRequest.Priority", "Please choose a valid priority.");
        }

        // the room must exist in Room & Inventory
        if (ModelState.GetValidationState("NewRequest.RoomNumber") == ModelValidationState.Valid &&
            !TaskDispatcher.RoomExists(db, model.RoomNumber))
        {
            ModelState.AddModelError("NewRequest.RoomNumber", $"Room {model.RoomNumber.ToUpper()} does not exist.");
        }

        // one open request per room + category
        if (ModelState.GetValidationState("NewRequest.RoomNumber") == ModelValidationState.Valid &&
            ModelState.GetValidationState("NewRequest.Category") == ModelValidationState.Valid &&
            TaskDispatcher.RoomHasOpenRequest(db, model.RoomNumber.Trim().ToUpper(), model.Category!))
        {
            ModelState.AddModelError("NewRequest.RoomNumber", $"Room {model.RoomNumber.ToUpper()} already has an open {model.Category} request.");
        }

        if (!ModelState.IsValid)
        {
            // show the board again with the pop-up open and the errors inside
            // (same search and filters as before)
            var vm = BuildBoard(search, status, priority);
            vm.NewRequest = model;
            ViewBag.ShowCreate = true;
            return View("Index", vm);
        }

        // save (ReadyBy is set automatically from the priority) + auto assign
        var request = TaskDispatcher.CreateMaintenanceRequest(db, model.RoomNumber, model.Category!, model.Priority!, model.Description, CurrentEmail(), null);

        if (request == null)
        {
            TempData["Error"] = "This room already has an open request for this problem.";
        }
        else if (request.Status == "Assigned")
        {
            var name = db.User.Find(request.AssignedToEmail)?.Name;
            TempData["Info"] = $"{request.TicketNo} for room {request.RoomNumber} was given to {name}. Fix by {request.ReadyBy:h:mm tt}.";
        }
        else
        {
            TempData["Warning"] = $"{request.TicketNo} for room {request.RoomNumber} is in the queue. Every technician is busy or full right now.";
        }

        return RedirectToAction("Index");
    }

    // POST: /Maintenance/Cancel
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Supervisor")]
    public IActionResult Cancel(int id, string? reason, string? rowVersion, string? search, string? status, string? priority)
    {
        var request = db.MaintenanceRequest.Find(id);

        if (request == null)
        {
            TempData["Error"] = "Request not found.";
            return RedirectToAction("Index", new { search, status, priority });
        }

        // only requests that have not started can be cancelled
        if (request.Status != "Queued" && request.Status != "Assigned")
        {
            TempData["Error"] = $"{request.TicketNo} is already {request.Status.ToLower()} and cannot be cancelled.";
            return RedirectToAction("Index", new { search, status, priority });
        }

        reason = reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length < 5 || reason.Length > 200)
        {
            TempData["Error"] = "Please give a reason of 5 to 200 characters.";
            return RedirectToAction("Index", new { search, status, priority });
        }

        // the record is kept, only the status changes
        request.Status = "Cancelled";
        request.CancelReason = reason;
        request.CancelledAt = Clock.Now;

        if (!SaveWithCheck(request, rowVersion))
        {
            TempData["Error"] = "This request was changed by someone else. Please check it again.";
            return RedirectToAction("Index", new { search, status, priority });
        }

        // a technician slot may be free now
        TaskDispatcher.AssignMaintenance(db);

        // Room & Inventory: no repair any more, the room can be used again
        TaskDispatcher.RefreshRoomStatus(db, request.RoomNumber);

        TempData["Info"] = $"{request.TicketNo} for room {request.RoomNumber} was cancelled.";
        return RedirectToAction("Index", new { search, status, priority });
    }

    // ===================== Technician: My Jobs =====================

    // GET: /Maintenance/MyJobs
    [Authorize(Roles = "Technician")]
    public IActionResult MyJobs()
    {
        // make today's daily cleans for occupied rooms if nobody has yet today
        TaskDispatcher.CreateDailyCleans(db, bookings);

        string email = CurrentEmail();

        // jobs still to do (the one in progress first, then urgent ones)
        var jobs = db.MaintenanceRequest
            .Where(r => r.AssignedToEmail == email && (r.Status == "Assigned" || r.Status == "In Progress"))
            .OrderByDescending(r => r.Status == "In Progress")
            .ThenByDescending(r => r.Priority == "High")
            .ThenByDescending(r => r.Priority == "Normal")
            .ThenBy(r => r.AssignedAt)
            .ToList();

        // jobs fixed today
        var today = Clock.Today;
        ViewBag.Done = db.MaintenanceRequest
            .Where(r => r.AssignedToEmail == email && r.Status == "Completed" && r.CompletedAt >= today)
            .OrderByDescending(r => r.CompletedAt)
            .ToList();

        ViewBag.Busy = jobs.Any(r => r.Status == "In Progress");
        return View(jobs);
    }

    // POST: /Maintenance/Start
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Technician")]
    public IActionResult Start(int id, string? rowVersion)
    {
        string email = CurrentEmail();
        var request = db.MaintenanceRequest.Find(id);

        // only your own job, and only one at a time
        if (request == null || request.AssignedToEmail != email || request.Status != "Assigned")
        {
            TempData["Error"] = "You cannot start this job.";
            return RedirectToAction("MyJobs");
        }

        if (db.MaintenanceRequest.Any(r => r.AssignedToEmail == email && r.Status == "In Progress"))
        {
            TempData["Error"] = "Please finish the job you are working on first.";
            return RedirectToAction("MyJobs");
        }

        request.Status = "In Progress";
        request.StartedAt = Clock.Now;

        if (!SaveWithCheck(request, rowVersion))
        {
            TempData["Error"] = "This job was changed by the supervisor. Please check it again.";
            return RedirectToAction("MyJobs");
        }

        TempData["Info"] = $"Started {request.TicketNo} in room {request.RoomNumber}.";
        return RedirectToAction("MyJobs");
    }

    // POST: /Maintenance/Complete
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Technician")]
    public IActionResult Complete(int id, string? fixNote, string? rowVersion)
    {
        string email = CurrentEmail();
        var request = db.MaintenanceRequest.Find(id);

        if (request == null || request.AssignedToEmail != email || request.Status != "In Progress")
        {
            TempData["Error"] = "You cannot complete this job.";
            return RedirectToAction("MyJobs");
        }

        // the technician must write what was fixed
        fixNote = fixNote?.Trim();
        if (string.IsNullOrEmpty(fixNote) || fixNote.Length < 10 || fixNote.Length > 500)
        {
            TempData["Error"] = "Please write what you fixed (10 to 500 characters).";
            return RedirectToAction("MyJobs");
        }

        request.Status = "Completed";
        request.FixNote = fixNote;
        request.CompletedAt = Clock.Now;

        if (!SaveWithCheck(request, rowVersion))
        {
            TempData["Error"] = "This job was changed by the supervisor. Please check it again.";
            return RedirectToAction("MyJobs");
        }

        // you are free again, so the queue may give you the next job
        TaskDispatcher.AssignMaintenance(db);

        // Room & Inventory: repair done, the room is Ready again (unless another repair or a clean is still open)
        TaskDispatcher.RefreshRoomStatus(db, request.RoomNumber);

        TempData["Info"] = $"{request.TicketNo} in room {request.RoomNumber} is fixed. Well done!";
        return RedirectToAction("MyJobs");
    }

    // ===================== helpers =====================

    // email of the logged in user (saved in the login cookie)
    private string CurrentEmail()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    }

    // data for the Maintenance Board page
    private MaintenanceBoardVM BuildBoard(string? search, string? status, string? priority)
    {
        var vm = new MaintenanceBoardVM();
        vm.Search = search?.Trim();
        vm.Rooms = TaskDispatcher.ActiveRooms(db);
        vm.Status = status;
        vm.Priority = priority != null && TaskDispatcher.Priorities.Contains(priority) ? priority : null;

        // technician cards
        vm.Staff = db.Technician
            .OrderBy(t => t.Name)
            .Select(t => new StaffWorkload
            {
                Email = t.Email,
                Name = t.Name,
                OpenTasks = t.Jobs.Count(r => r.Status == "Assigned" || r.Status == "In Progress"),
                CurrentRoom = t.Jobs.Where(r => r.Status == "In Progress").Select(r => r.RoomNumber).FirstOrDefault()
            })
            .ToList();

        // priority filter (the status tab numbers follow it)
        var all = db.MaintenanceRequest.AsQueryable();
        if (vm.Priority != null)
        {
            all = all.Where(r => r.Priority == vm.Priority);
        }

        // number of requests in each status (for the tabs)
        vm.Counts = all
            .GroupBy(r => r.Status)
            .Select(g => new { g.Key, Total = g.Count() })
            .ToDictionary(x => x.Key, x => x.Total);

        // request table with search + status filter
        var query = all
            .Include(r => r.AssignedTo)
            .Include(r => r.ReportedBy)
            .AsQueryable();

        if (!string.IsNullOrEmpty(vm.Search))
        {
            // room number or ticket number (MR-251202-003)
            string text = vm.Search.ToUpper();
            query = query.Where(r => r.RoomNumber.Contains(text) || r.TicketNo.Contains(text));
        }

        if (!string.IsNullOrEmpty(vm.Status))
        {
            query = query.Where(r => r.Status == vm.Status);
        }

        vm.Requests = query.OrderByDescending(r => r.CreatedAt).ToList();
        return vm;
    }

    // save, but stop if someone else changed the request after this page was opened
    private bool SaveWithCheck(MaintenanceRequest request, string? rowVersion)
    {
        if (string.IsNullOrEmpty(rowVersion))
        {
            return false;
        }

        try
        {
            // tell EF which version the user was looking at
            db.Entry(request).Property(r => r.RowVersion).OriginalValue = Convert.FromBase64String(rowVersion);
            db.SaveChanges();
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
