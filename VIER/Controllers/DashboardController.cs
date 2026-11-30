using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VIER.Models;

namespace VIER.Controllers;

// manager / admin: Operation Summary, split into 5 pages
// (only reads, it never escalates or assigns anything)
[Authorize(Roles = "Admin,Manager")]
public class DashboardController(DB db) : Controller
{
    // GET: /Dashboard/Index (Overview)
    public IActionResult Index()
    {
        DateTime now = DateTime.Now;
        var tasks = TodayTasks();
        var requests = TodayRequests();

        var vm = new OverviewVM
        {
            OpenTasks = tasks.Count(t => TaskDispatcher.IsOpen(t.Status)),
            OpenRequests = requests.Count(r => TaskDispatcher.IsOpen(r.Status)),
            LateTasks = tasks.Count(t => TaskDispatcher.IsLate(t, now)),
            LateRequests = requests.Count(r => TaskDispatcher.IsLate(r, now)),
            DoneToday = tasks.Count(t => t.Status == "Completed") + requests.Count(r => r.Status == "Completed")
        };

        // service sales today
        var paidToday = PaidToday();
        vm.OrdersToday = paidToday.Count;
        vm.SalesToday = paidToday.Sum(o => o.TotalPaid);
        vm.ServicesDueToday = DueToday();

        // staff working on something right now
        var staff = BuildStaff(tasks, requests);
        vm.StaffTotal = staff.Housekeepers.Count + staff.Technicians.Count;
        vm.StaffBusy = staff.Housekeepers.Count(w => w.Busy) + staff.Technicians.Count(w => w.Busy);

        // everything running late, the most late first
        foreach (var t in tasks.Where(t => TaskDispatcher.IsLate(t, now)))
        {
            vm.Late.Add(ToItem(t, now));
        }

        foreach (var r in requests.Where(r => TaskDispatcher.IsLate(r, now)))
        {
            vm.Late.Add(ToItem(r, now));
        }

        vm.Late = vm.Late.OrderBy(x => x.ReadyBy).ToList();
        return View(vm);
    }

    // GET: /Dashboard/Operations (Cleaning & Maintenance)
    public IActionResult Operations()
    {
        DateTime now = DateTime.Now;
        var tasks = TodayTasks();
        var requests = TodayRequests();

        var vm = new OperationsVM
        {
            TaskCounts = tasks.GroupBy(t => t.Status).ToDictionary(g => g.Key, g => g.Count()),
            RequestCounts = requests.GroupBy(r => r.Status).ToDictionary(g => g.Key, g => g.Count()),
            LateTasks = tasks.Count(t => TaskDispatcher.IsLate(t, now)),
            LateRequests = requests.Count(r => TaskDispatcher.IsLate(r, now))
        };

        // open work split up (every type is shown, even with 0)
        var openTasks = tasks.Where(t => TaskDispatcher.IsOpen(t.Status)).ToList();
        var openRequests = requests.Where(r => TaskDispatcher.IsOpen(r.Status)).ToList();

        foreach (string type in TaskDispatcher.CleaningTypes)
        {
            vm.OpenByType[type] = openTasks.Count(t => t.TaskType == type);
        }
        vm.OpenByType[TaskDispatcher.ServiceDelivery] = openTasks.Count(t => t.TaskType == TaskDispatcher.ServiceDelivery);

        foreach (string c in TaskDispatcher.MaintenanceCategories)
        {
            vm.OpenByCategory[c] = openRequests.Count(r => r.Category == c);
        }

        foreach (string p in TaskDispatcher.Priorities)
        {
            vm.OpenByPriority[p] = openTasks.Count(t => t.Priority == p) + openRequests.Count(r => r.Priority == p);
        }

        // the list behind the numbers: High first, then the earliest ready-by
        foreach (var t in openTasks)
        {
            vm.OpenWork.Add(ToItem(t, now));
        }

        foreach (var r in openRequests)
        {
            vm.OpenWork.Add(ToItem(r, now));
        }

        vm.OpenWork = vm.OpenWork
            .OrderBy(x => Array.IndexOf(TaskDispatcher.Priorities, x.Priority))
            .ThenBy(x => x.ReadyBy)
            .ToList();

        return View(vm);
    }

    // GET: /Dashboard/Staff (Staff workload)
    public IActionResult Staff()
    {
        return View(BuildStaff(TodayTasks(), TodayRequests()));
    }

    // GET: /Dashboard/Sales (Service sales)
    public IActionResult Sales()
    {
        DateTime today = DateTime.Today;
        DateTime tomorrow = today.AddDays(1);
        DateTime monthStart = new DateTime(today.Year, today.Month, 1);
        DateTime weekStart = today.AddDays(-6);

        var vm = new SalesVM();

        // today
        var paidToday = PaidToday();
        vm.OrdersToday = paidToday.Count;
        vm.SalesToday = paidToday.Sum(o => o.TotalPaid);
        vm.RefundsToday = db.ServiceOrder
            .Where(o => o.RefundedAt >= today && o.RefundedAt < tomorrow)
            .ToList()
            .Sum(o => o.RefundAmount ?? 0);
        vm.ServicesDueToday = DueToday();

        // last 7 days (by the day it was paid, cancelled ones not counted)
        var week = db.ServiceOrder
            .Where(o => o.PaidAt >= weekStart && o.PaidAt < tomorrow && o.Status != "Cancelled")
            .ToList();

        for (int i = 0; i < 7; i++)
        {
            DateTime day = weekStart.AddDays(i);
            var orders = week.Where(o => o.PaidAt.Date == day).ToList();
            vm.LastSevenDays.Add(new DayTotal { Day = day, Sales = orders.Sum(o => o.TotalPaid), Orders = orders.Count });
        }

        // this month
        var month = db.ServiceOrder
            .Include(o => o.Service)
            .Where(o => o.PaidAt >= monthStart && o.Status != "Cancelled")
            .ToList();

        vm.MonthSales = month.Sum(o => o.TotalPaid);

        vm.TopServices = month
            .GroupBy(o => o.Service.Name)
            .Select(g => new TopService { Name = g.Key, Orders = g.Count(), Revenue = g.Sum(o => o.TotalPaid) })
            .OrderByDescending(x => x.Orders)
            .ThenByDescending(x => x.Revenue)
            .Take(3)
            .ToList();

        foreach (string c in ServiceRules.Categories)
        {
            vm.ByCategory[c] = month.Where(o => o.Service.Category == c).Sum(o => o.TotalPaid);
        }

        return View(vm);
    }

    // GET: /Dashboard/History (Cleaning History)
    // every room cleaned or skipped (Do Not Disturb) on one day, with filters
    public IActionResult History(DateTime? date, string? room, string? staff)
    {
        DateTime day = (date ?? DateTime.Today).Date;
        DateTime nextDay = day.AddDays(1);

        var vm = new HistoryVM
        {
            Date = day,
            Room = room?.Trim().ToUpper() ?? "",
            Staff = staff ?? "",
            Housekeepers = db.Housekeeper.OrderBy(h => h.Name).ToList()
        };

        // cleaning tasks only (not service deliveries) that finished or were skipped on this day
        var query = db.HousekeepingTask
            .Include(t => t.AssignedTo)
            .Where(t => t.TaskType != TaskDispatcher.ServiceDelivery &&
                        (t.Status == "Completed" || t.Status == TaskDispatcher.SkippedDnd) &&
                        t.CompletedAt >= day && t.CompletedAt < nextDay);

        if (vm.Room != "")
        {
            query = query.Where(t => t.RoomNumber.Contains(vm.Room));
        }

        if (vm.Staff != "")
        {
            query = query.Where(t => t.AssignedToEmail == vm.Staff);
        }

        foreach (var t in query.OrderByDescending(t => t.CompletedAt).ToList())
        {
            bool skipped = t.Status == TaskDispatcher.SkippedDnd;

            vm.Rows.Add(new HistoryRow
            {
                Room = t.RoomNumber,
                TaskType = t.TaskType,
                Housekeeper = t.AssignedTo?.Name ?? "",
                StartedAt = t.StartedAt,
                FinishedAt = t.CompletedAt!.Value,
                // minutes from start to finish (a skipped room was never started)
                Minutes = !skipped && t.StartedAt != null ? (int)(t.CompletedAt.Value - t.StartedAt.Value).TotalMinutes : null,
                Skipped = skipped
            });
        }

        // numbers at the top
        vm.Cleaned = vm.Rows.Count(r => !r.Skipped);
        vm.Skipped = vm.Rows.Count(r => r.Skipped);

        var times = vm.Rows.Where(r => r.Minutes != null).Select(r => r.Minutes!.Value).ToList();
        vm.AverageMinutes = times.Count == 0 ? 0 : (int)Math.Round(times.Average());

        return View(vm);
    }

    // ===================== helpers =====================

    // one cleaning task as a row of the lists
    private static LateItem ToItem(HousekeepingTask t, DateTime now)
    {
        return new LateItem
        {
            IsCleaning = true,
            Room = t.RoomNumber,
            What = t.TaskType,
            Priority = t.Priority,
            Status = t.Status,
            ReadyBy = t.ReadyBy,
            AssignedTo = t.AssignedTo?.Name ?? "",
            RaisedAt = t.RaisedAt,
            IsLate = TaskDispatcher.IsLate(t, now)
        };
    }

    // one maintenance request as a row of the lists
    private static LateItem ToItem(MaintenanceRequest r, DateTime now)
    {
        return new LateItem
        {
            IsCleaning = false,
            Room = r.RoomNumber,
            What = r.Category,
            Priority = r.Priority,
            Status = r.Status,
            ReadyBy = r.ReadyBy,
            AssignedTo = r.AssignedTo?.Name ?? "",
            RaisedAt = r.RaisedAt,
            IsLate = TaskDispatcher.IsLate(r, now)
        };
    }

    // open tasks + tasks finished or cancelled today (the lists are small, the rest is done in memory)
    private List<HousekeepingTask> TodayTasks()
    {
        DateTime today = DateTime.Today;
        DateTime tomorrow = today.AddDays(1);

        return db.HousekeepingTask
            .Include(t => t.AssignedTo)
            .Include(t => t.ServiceOrder)
            .ThenInclude(o => o!.Service)
            .Where(t => t.Status == "Queued" || t.Status == "Assigned" || t.Status == "In Progress" ||
                        (t.CompletedAt >= today && t.CompletedAt < tomorrow) ||
                        (t.CancelledAt >= today && t.CancelledAt < tomorrow))
            .ToList();
    }

    // same for maintenance requests
    private List<MaintenanceRequest> TodayRequests()
    {
        DateTime today = DateTime.Today;
        DateTime tomorrow = today.AddDays(1);

        return db.MaintenanceRequest
            .Include(r => r.AssignedTo)
            .Where(r => r.Status == "Queued" || r.Status == "Assigned" || r.Status == "In Progress" ||
                        (r.CompletedAt >= today && r.CompletedAt < tomorrow) ||
                        (r.CancelledAt >= today && r.CancelledAt < tomorrow))
            .ToList();
    }

    // orders paid today
    private List<ServiceOrder> PaidToday()
    {
        DateTime today = DateTime.Today;
        DateTime tomorrow = today.AddDays(1);
        return db.ServiceOrder.Where(o => o.PaidAt >= today && o.PaidAt < tomorrow).ToList();
    }

    // services that happen today (not cancelled)
    private int DueToday()
    {
        DateTime today = DateTime.Today;
        DateTime tomorrow = today.AddDays(1);
        return db.ServiceOrder.Count(o => o.ServiceTime >= today && o.ServiceTime < tomorrow && o.Status != "Cancelled");
    }

    // workload of every housekeeper and technician
    private StaffVM BuildStaff(List<HousekeepingTask> tasks, List<MaintenanceRequest> requests)
    {
        var vm = new StaffVM();

        foreach (var h in db.Housekeeper.OrderBy(h => h.Name).ToList())
        {
            var mine = tasks.Where(t => t.AssignedToEmail == h.Email).ToList();
            var current = mine.FirstOrDefault(t => t.Status == "In Progress");
            var waiting = mine.Where(t => t.Status == "Assigned").OrderBy(t => t.ReadyBy).ToList();

            vm.Housekeepers.Add(new WorkloadRow
            {
                Name = h.Name,
                Open = mine.Count(t => TaskDispatcher.IsOpen(t.Status)),
                Max = TaskDispatcher.MaxRooms,
                Busy = current != null,
                WorkingOn = current == null ? "" : current.RoomNumber + " · " + current.TaskType,
                Waiting = waiting.Count,
                Next = waiting.Count == 0 ? "" : waiting[0].RoomNumber + " · " + waiting[0].TaskType + " (" + waiting[0].Priority + ")",
                DoneToday = mine.Count(t => t.Status == "Completed")
            });
        }

        foreach (var t in db.Technician.OrderBy(t => t.Name).ToList())
        {
            var mine = requests.Where(r => r.AssignedToEmail == t.Email).ToList();
            var current = mine.FirstOrDefault(r => r.Status == "In Progress");
            var waiting = mine.Where(r => r.Status == "Assigned").OrderBy(r => r.ReadyBy).ToList();

            vm.Technicians.Add(new WorkloadRow
            {
                Name = t.Name,
                Open = mine.Count(r => TaskDispatcher.IsOpen(r.Status)),
                Max = TaskDispatcher.MaxJobs,
                Busy = current != null,
                WorkingOn = current == null ? "" : current.RoomNumber + " · " + current.Category,
                Waiting = waiting.Count,
                Next = waiting.Count == 0 ? "" : waiting[0].RoomNumber + " · " + waiting[0].Category + " (" + waiting[0].Priority + ")",
                DoneToday = mine.Count(r => r.Status == "Completed")
            });
        }

        return vm;
    }
}
