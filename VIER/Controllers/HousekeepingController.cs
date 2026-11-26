using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using VIER.Models;

namespace VIER.Controllers;

public class HousekeepingController(DB db) : Controller
{
    // ===================== Supervisor: Cleaning Board =====================

    // GET /Housekeeping/Index
    [Authorize(Roles = "Admin,Supervisor")]
    public IActionResult Index(string? search, string? status)
    {
        // Figure 2.16: raise late tasks to High, then give out the queue
        ViewBag.Raised = TaskDispatcher.EscalateHousekeeping(db);

        var vm = BuildBoard(search, status);
        return View(vm);
    }

    // POST /Housekeeping/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Supervisor")]
    public IActionResult Create([Bind(Prefix = "NewTask")] HousekeepingCreateVM model)
    {
        // only allow the values from our lists (Service Delivery tasks come from service orders only)
        if (model.TaskType != null && !TaskDispatcher.CleaningTypes.Contains(model.TaskType))
        {
            ModelState.AddModelError("NewTask.TaskType", "Please choose a valid task type.");
        }

        if (model.Priority != null && !TaskDispatcher.Priorities.Contains(model.Priority))
        {
            ModelState.AddModelError("NewTask.Priority", "Please choose a valid priority.");
        }

        // one open cleaning task per room
        if (ModelState.GetValidationState("NewTask.RoomNumber") == ModelValidationState.Valid &&
            TaskDispatcher.RoomHasOpenTask(db, model.RoomNumber.Trim().ToUpper()))
        {
            ModelState.AddModelError("NewTask.RoomNumber", $"Room {model.RoomNumber.ToUpper()} already has an open cleaning task.");
        }

        if (!ModelState.IsValid)
        {
            // show the board again with the pop-up open and the errors inside
            var vm = BuildBoard(null, null);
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
    public IActionResult Cancel(int id, string? reason, string? rowVersion)
    {
        var task = db.HousekeepingTask.Find(id);

        if (task == null)
        {
            TempData["Error"] = "Task not found.";
            return RedirectToAction("Index");
        }

        // a delivery belongs to a paid order, so it is cancelled together with the order (refund)
        if (task.TaskType == TaskDispatcher.ServiceDelivery)
        {
            TempData["Error"] = "Service deliveries are cancelled from the Service Board, so the guest gets the refund.";
            return RedirectToAction("Index");
        }

        // only tasks that have not started can be cancelled
        if (task.Status != "Queued" && task.Status != "Assigned")
        {
            TempData["Error"] = $"Room {task.RoomNumber} is already {task.Status.ToLower()} and cannot be cancelled.";
            return RedirectToAction("Index");
        }

        reason = reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length < 5 || reason.Length > 200)
        {
            TempData["Error"] = "Please give a reason of 5 to 200 characters.";
            return RedirectToAction("Index");
        }

        // the record is kept, only the status changes
        task.Status = "Cancelled";
        task.CancelReason = reason;
        task.CancelledAt = DateTime.Now;

        if (!SaveWithCheck(task, rowVersion))
        {
            TempData["Error"] = "This task was changed by someone else. Please check it again.";
            return RedirectToAction("Index");
        }

        // a staff slot may be free now
        TaskDispatcher.AssignHousekeeping(db);

        TempData["Info"] = $"Task for room {task.RoomNumber} was cancelled.";
        return RedirectToAction("Index");
    }

    // ===================== Housekeeper: My Tasks =====================

    // GET: /Housekeeping/MyTasks
    [Authorize(Roles = "Housekeeper")]
    public IActionResult MyTasks()
    {
        string email = CurrentEmail();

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

        // tasks finished today
        var today = DateTime.Today;
        ViewBag.Done = db.HousekeepingTask
            .Where(t => t.AssignedToEmail == email && t.Status == "Completed" && t.CompletedAt >= today)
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
        task.StartedAt = DateTime.Now;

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
            task.ServiceOrder.OnTheWayAt = DateTime.Now;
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
        task.CompletedAt = DateTime.Now;

        // a delivery also completes the guest's order
        TaskDispatcher.SyncServiceOrder(db, task);

        if (!SaveWithCheck(task, rowVersion))
        {
            TempData["Error"] = "This task was changed by the supervisor. Please check it again.";
            return RedirectToAction("MyTasks");
        }

        // you are free again, so the queue may give you the next room
        TaskDispatcher.AssignHousekeeping(db);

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

    // ===================== helpers =====================

    // email of the logged in user (saved in the login cookie)
    private string CurrentEmail()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    }

    // data for the Cleaning Board page
    private HousekeepingBoardVM BuildBoard(string? search, string? status)
    {
        var vm = new HousekeepingBoardVM();
        vm.Search = search?.Trim();
        vm.Status = status;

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

        // number of tasks in each status (for the tabs)
        vm.Counts = db.HousekeepingTask
            .GroupBy(t => t.Status)
            .Select(g => new { g.Key, Total = g.Count() })
            .ToDictionary(x => x.Key, x => x.Total);

        // task table with search + status filter
        // (the service order + service are needed to work out if a delivery is late)
        var query = db.HousekeepingTask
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

        vm.Tasks = query.OrderByDescending(t => t.CreatedAt).ToList();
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
