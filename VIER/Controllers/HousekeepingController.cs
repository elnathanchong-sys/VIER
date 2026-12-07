using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using VIER.Models;

namespace VIER.Controllers;

public class HousekeepingController(DB db, IBookingLookup bookings) : Controller
{
    // ===================== Supervisor: Cleaning Board =====================

    // GET /Housekeeping/Index
    [Authorize(Roles = "Admin,Supervisor")]
    public IActionResult Index(string? search, string? status, string? view, string? priority)
    {
        // close daily cleans that were not started 3 hours after 3:00 pm
        ViewBag.DailyCancelled = TaskDispatcher.CancelLateDailyCleans(db);

        // make today's daily cleans for occupied rooms (only once per room, 7:00 am to 3:00 pm)
        ViewBag.DailyMade = TaskDispatcher.CreateDailyCleans(db, bookings);

        // Figure 2.16: raise late tasks to High, then give out the queue
        ViewBag.Raised = TaskDispatcher.EscalateHousekeeping(db);

        var vm = BuildBoard(search, status, view, priority);
        return View(vm);
    }

    // POST /Housekeeping/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Supervisor")]
    public IActionResult Create([Bind(Prefix = "NewTask")] HousekeepingCreateVM model, string? search, string? status, string? view, string? priority)
    {
        // only allow the values from our lists
        // (Service Delivery comes from service orders, Daily Service is made by the system)
        if (model.TaskType != null && !TaskDispatcher.ManualCleaningTypes.Contains(model.TaskType))
        {
            ModelState.AddModelError("NewTask.TaskType", "Please choose a valid task type.");
        }

        if (model.Priority != null && !TaskDispatcher.Priorities.Contains(model.Priority))
        {
            ModelState.AddModelError("NewTask.Priority", "Please choose a valid priority.");
        }

        // the room must exist in Room & Inventory
        if (ModelState.GetValidationState("NewTask.RoomNumber") == ModelValidationState.Valid &&
            !TaskDispatcher.RoomExists(db, model.RoomNumber))
        {
            ModelState.AddModelError("NewTask.RoomNumber", $"Room {model.RoomNumber.ToUpper()} does not exist.");
        }

        // one open cleaning task per room
        if (ModelState.GetValidationState("NewTask.RoomNumber") == ModelValidationState.Valid &&
            TaskDispatcher.RoomHasOpenTask(db, model.RoomNumber.Trim().ToUpper()))
        {
            ModelState.AddModelError("NewTask.RoomNumber", $"Room {model.RoomNumber.ToUpper()} already has an open cleaning task.");
        }

        if (!ModelState.IsValid)
        {
            // show the board again with the pop-up open and the errors inside (same search and filters as before)
            var vm = BuildBoard(search, status, view, priority);
            vm.NewTask = model;
            ViewBag.ShowCreate = true;
            return View("Index", vm);
        }

        // save (ReadyBy is set automatically) + auto assign
        var task = TaskDispatcher.CreateCleaningTask(db, model.RoomNumber, model.TaskType!, model.Priority!, model.Notes);

        if (task == null)
        {
            TempData["Error"] = "This room already has an open cleaning task.";
        }
        else if (task.Status == "Assigned")
        {
            var name = db.User.Find(task.AssignedToEmail)?.Name;
            TempData["Info"] = $"Room {task.RoomNumber} was given to {name}. Ready by {task.ReadyBy:h:mm tt}.";
        }
        else
        {
            TempData["Warning"] = $"Room {task.RoomNumber} is in the queue. Every housekeeper is busy or full right now.";
        }

        return RedirectToAction("Index");
    }

    // POST: /Housekeeping/Cancel
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Supervisor")]
    public IActionResult Cancel(int id, string? reason, string? rowVersion, string? view, string? search, string? status, string? priority)
    {
        var task = db.HousekeepingTask.Find(id);

        if (task == null)
        {
            TempData["Error"] = "Task not found.";
            return RedirectToAction("Index", new { view, search, status, priority });
        }

        // a delivery belongs to a paid order, so it is cancelled together with the order (refund)
        if (task.TaskType == TaskDispatcher.ServiceDelivery)
        {
            TempData["Error"] = "Service deliveries are cancelled from the Service Board, so the guest gets the refund.";
            return RedirectToAction("Index", new { view, search, status, priority });
        }

        // only tasks that have not started can be cancelled
        if (task.Status != "Queued" && task.Status != "Assigned")
        {
            TempData["Error"] = $"Room {task.RoomNumber} is already {task.Status.ToLower()} and cannot be cancelled.";
            return RedirectToAction("Index", new { view, search, status, priority });
        }

        reason = reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length < 5 || reason.Length > 200)
        {
            TempData["Error"] = "Please give a reason of 5 to 200 characters.";
            return RedirectToAction("Index", new { view, search, status, priority });
        }

        // the record is kept, only the status changes
        task.Status = "Cancelled";
        task.CancelReason = reason;
        task.CancelledAt = Clock.Now;

        if (!SaveWithCheck(task, rowVersion))
        {
            TempData["Error"] = "This task was changed by someone else. Please check it again.";
            return RedirectToAction("Index", new { view, search, status, priority });
        }

        // a staff slot may be free now
        TaskDispatcher.AssignHousekeeping(db);

        // Room & Inventory: a cancelled checkout / deep clean no longer holds the room
        TaskDispatcher.RefreshRoomStatus(db, task.RoomNumber);

        TempData["Info"] = $"Task for room {task.RoomNumber} was cancelled.";
        return RedirectToAction("Index", new { view, search, status, priority });
    }

    // ===================== Housekeeper: My Tasks =====================

    // GET: /Housekeeping/MyTasks
    [Authorize(Roles = "Housekeeper")]
    public IActionResult MyTasks()
    {
        string email = CurrentEmail();

        // make today's daily cleans if nobody has opened a staff page yet today
        TaskDispatcher.CreateDailyCleans(db, bookings);

        // tasks still to do (the one in progress first, then urgent ones, then the earliest ready-by)
        var tasks = db.HousekeepingTask
            .Include(t => t.ServiceOrder)
            .ThenInclude(o => o!.Service)
            .Where(t => t.AssignedToEmail == email && (t.Status == "Assigned" || t.Status == "In Progress"))
            .OrderByDescending(t => t.Status == "In Progress")
            .ThenByDescending(t => t.Priority == "High")
            .ThenByDescending(t => t.Priority == "Normal")
            .ThenBy(t => t.ReadyBy)
            .ToList();

        // tasks finished (or skipped for Do Not Disturb) today
        var today = Clock.Today;
        ViewBag.Done = db.HousekeepingTask
            .Where(t => t.AssignedToEmail == email &&
                        (t.Status == "Completed" || t.Status == TaskDispatcher.SkippedDnd) &&
                        t.CompletedAt >= today)
            .OrderByDescending(t => t.CompletedAt)
            .ToList();

        ViewBag.Busy = tasks.Any(t => t.Status == "In Progress");
        return View(tasks);
    }

    // POST: /Housekeeping/Start
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Housekeeper")]
    public IActionResult Start(int id, string? rowVersion)
    {
        string email = CurrentEmail();
        var task = db.HousekeepingTask.Find(id);

        // only your own task, and only one at a time
        if (task == null || task.AssignedToEmail != email || task.Status != "Assigned")
        {
            TempData["Error"] = "You cannot start this task.";
            return RedirectToAction("MyTasks");
        }

        if (db.HousekeepingTask.Any(t => t.AssignedToEmail == email && t.Status == "In Progress"))
        {
            TempData["Error"] = "Please finish the room you are working on first.";
            return RedirectToAction("MyTasks");
        }

        task.Status = "In Progress";
        task.StartedAt = Clock.Now;

        // a delivery also moves the guest's order to In Progress
        TaskDispatcher.SyncServiceOrder(db, task);

        if (!SaveWithCheck(task, rowVersion))
        {
            TempData["Error"] = "This task was changed by the supervisor. Please check it again.";
            return RedirectToAction("MyTasks");
        }

        if (task.TaskType == TaskDispatcher.ServiceDelivery)
        {
            TempData["Info"] = $"Started the delivery to room {task.RoomNumber}.";
        }
        else
        {
            TempData["Info"] = $"Started cleaning room {task.RoomNumber}.";
        }
        return RedirectToAction("MyTasks");
    }

    // POST: /Housekeeping/OnTheWay (deliveries only: the guest now sees "On the way")
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Housekeeper")]
    public IActionResult OnTheWay(int id)
    {
        string email = CurrentEmail();
        var task = db.HousekeepingTask
            .Include(t => t.ServiceOrder)
            .FirstOrDefault(t => t.Id == id);

        // only your own delivery that you already started
        if (task == null || task.AssignedToEmail != email || task.Status != "In Progress" ||
            task.TaskType != TaskDispatcher.ServiceDelivery || task.ServiceOrder == null)
        {
            TempData["Error"] = "You cannot update this delivery.";
            return RedirectToAction("MyTasks");
        }

        if (task.ServiceOrder.OnTheWayAt == null)
        {
            task.ServiceOrder.OnTheWayAt = Clock.Now;
            db.SaveChanges();
        }

        TempData["Info"] = $"The guest in room {task.RoomNumber} can see you are on your way.";
        return RedirectToAction("MyTasks");
    }

    // POST: /Housekeeping/Complete
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Housekeeper")]
    public IActionResult Complete(int id, string? rowVersion)
    {
        string email = CurrentEmail();
        var task = db.HousekeepingTask.Find(id);

        if (task == null || task.AssignedToEmail != email || task.Status != "In Progress")
        {
            TempData["Error"] = "You cannot complete this task.";
            return RedirectToAction("MyTasks");
        }

        task.Status = "Completed";
        task.CompletedAt = Clock.Now;

        // a delivery also completes the guest's order
        TaskDispatcher.SyncServiceOrder(db, task);

        if (!SaveWithCheck(task, rowVersion))
        {
            TempData["Error"] = "This task was changed by the supervisor. Please check it again.";
            return RedirectToAction("MyTasks");
        }

        // you are free again, so the queue may give you the next room
        TaskDispatcher.AssignHousekeeping(db);

        // Room & Inventory: a finished checkout / deep clean makes the room Ready again
        TaskDispatcher.RefreshRoomStatus(db, task.RoomNumber);

        if (task.TaskType == TaskDispatcher.ServiceDelivery)
        {
            TempData["Info"] = $"Delivered to room {task.RoomNumber}. Well done!";
        }
        else
        {
            TempData["Info"] = $"Room {task.RoomNumber} is clean. Well done!";
        }
        return RedirectToAction("MyTasks");
    }

    // POST: /Housekeeping/SkipDnd
    // daily clean only: the Do Not Disturb sign is on the door, so the room is skipped for today
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Housekeeper")]
    public IActionResult SkipDnd(int id, string? rowVersion)
    {
        string email = CurrentEmail();
        var task = db.HousekeepingTask.Find(id);

        // only your own daily clean that you have not started yet
        if (task == null || task.AssignedToEmail != email || task.Status != "Assigned" ||
            task.TaskType != TaskDispatcher.DailyService)
        {
            TempData["Error"] = "You cannot skip this task.";
            return RedirectToAction("MyTasks");
        }

        // the task is closed and kept in the records (CompletedAt = the time it was skipped)
        task.Status = TaskDispatcher.SkippedDnd;
        task.CompletedAt = Clock.Now;

        if (!SaveWithCheck(task, rowVersion))
        {
            TempData["Error"] = "This task was changed by the supervisor. Please check it again.";
            return RedirectToAction("MyTasks");
        }

        // a slot is free now, so the queue may give you the next room
        TaskDispatcher.AssignHousekeeping(db);

        TempData["Info"] = $"Room {task.RoomNumber} was skipped (Do Not Disturb). It is saved in the records.";
        return RedirectToAction("MyTasks");
    }

    // ===================== helpers =====================

    // email of the logged in user (saved in the login cookie)
    private string CurrentEmail()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    }

    // data for the Cleaning Board page
    // view = "tasks" (checkout, deep, deliveries) or "daily" (daily cleans)
    private HousekeepingBoardVM BuildBoard(string? search, string? status, string? view, string? priority)
    {
        var vm = new HousekeepingBoardVM();
        vm.Search = search?.Trim();
        vm.Rooms = TaskDispatcher.ActiveRooms(db);
        vm.Status = status;
        vm.View = view == "daily" ? "daily" : "tasks";
        vm.Priority = priority != null && TaskDispatcher.Priorities.Contains(priority) ? priority : null;

        // housekeeper cards
        vm.Staff = db.Housekeeper
            .OrderBy(h => h.Name)
            .Select(h => new StaffWorkload
            {
                Email = h.Email,
                Name = h.Name,
                OpenTasks = h.Tasks.Count(t => t.Status == "Assigned" || t.Status == "In Progress"),
                CurrentRoom = h.Tasks.Where(t => t.Status == "In Progress").Select(t => t.RoomNumber).FirstOrDefault()
            })
            .ToList();

        // the board only shows open tasks + tasks closed today (older ones are in Cleaning History)
        DateTime today = Clock.Today;
        var onBoard = db.HousekeepingTask
            .Where(t => t.Status == "Queued" || t.Status == "Assigned" || t.Status == "In Progress" ||
                        t.CompletedAt >= today || t.CancelledAt >= today);

        // numbers on the two top tabs
        vm.DailyTotal = onBoard.Count(t => t.TaskType == TaskDispatcher.DailyService);
        vm.TaskTotal = onBoard.Count(t => t.TaskType != TaskDispatcher.DailyService);

        // only the tab that is open
        if (vm.View == "daily")
        {
            onBoard = onBoard.Where(t => t.TaskType == TaskDispatcher.DailyService);
        }
        else
        {
            onBoard = onBoard.Where(t => t.TaskType != TaskDispatcher.DailyService);
        }

        // priority filter (the status tab numbers follow it)
        if (vm.Priority != null)
        {
            onBoard = onBoard.Where(t => t.Priority == vm.Priority);
        }

        // number of tasks in each status (for the status tabs)
        vm.Counts = onBoard
            .GroupBy(t => t.Status)
            .Select(g => new { g.Key, Total = g.Count() })
            .ToDictionary(x => x.Key, x => x.Total);

        // task list with search + status filter
        // (the service order + service are needed to work out if a delivery is late)
        var query = onBoard
            .Include(t => t.AssignedTo)
            .Include(t => t.ServiceOrder)
            .ThenInclude(o => o!.Service)
            .AsQueryable();

        if (!string.IsNullOrEmpty(vm.Search))
        {
            query = query.Where(t => t.RoomNumber.Contains(vm.Search));
        }

        if (!string.IsNullOrEmpty(vm.Status))
        {
            query = query.Where(t => t.Status == vm.Status);
        }

        // daily cleans in room order (for the floor grid), other tasks newest first
        if (vm.View == "daily")
        {
            vm.Tasks = query.OrderBy(t => t.RoomNumber).ToList();
        }
        else
        {
            vm.Tasks = query.OrderByDescending(t => t.CreatedAt).ToList();
        }
        return vm;
    }

    // save, but stop if someone else changed the task after this page was opened
    private bool SaveWithCheck(HousekeepingTask task, string? rowVersion)
    {
        if (string.IsNullOrEmpty(rowVersion))
        {
            return false;
        }

        try
        {
            // tell EF which version the user was looking at
            db.Entry(task).Property(t => t.RowVersion).OriginalValue = Convert.FromBase64String(rowVersion);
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
