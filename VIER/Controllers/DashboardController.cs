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

    // ===================== Sales Report: rooms (Booking & Reservation) + Additional Services =====================

    // GET: /Dashboard/Sales?range=month  or  ?from=2026-12-01&to=2026-12-31
    public IActionResult Sales(DateTime? from, DateTime? to, string? range)
    {
        string? error = PickPeriod(ref from, ref to, ref range);
        if (error != null)
        {
            TempData["Warning"] = error;
        }

        return View(BuildReport(from!.Value, to!.Value, range!));
    }

    // GET: /Dashboard/SalesCsv?from=...&to=... (the same report as a CSV file for Excel)
    public IActionResult SalesCsv(DateTime? from, DateTime? to, string? range)
    {
        PickPeriod(ref from, ref to, ref range);
        var vm = BuildReport(from!.Value, to!.Value, range!);
        var inv = System.Globalization.CultureInfo.InvariantCulture;

        // quotes around text, so a comma in a name doesn't break the columns
        string Q(string text) => "\"" + text.Replace("\"", "\"\"") + "\"";
        string M(decimal amount) => amount.ToString("0.00", inv);

        var csv = new System.Text.StringBuilder();
        csv.AppendLine($"VIER Hotel Kota Kinabalu - Sales Report,{vm.From:yyyy-MM-dd} to {vm.To:yyyy-MM-dd}");
        csv.AppendLine("All amounts in MYR. Money is counted on the day it was paid or refunded.");
        csv.AppendLine();

        // one row per day (always days in the file, even when the chart groups by week / month)
        csv.AppendLine("Date,Room sales,Service sales,Refunds,Net");
        foreach (var day in DailyBars(vm.From, vm.To))
        {
            csv.AppendLine($"{day.Start:yyyy-MM-dd},{M(day.Rooms)},{M(day.Services)},{M(day.Refunds)},{M(day.Total - day.Refunds)}");
        }
        csv.AppendLine($"Total,{M(vm.RoomSales)},{M(vm.ServiceSales)},{M(vm.Refunds)},{M(vm.Net)}");
        csv.AppendLine();

        void Section(string title, string countName, List<SalesLine> lines)
        {
            csv.AppendLine($"{title},{countName},Amount");
            foreach (var l in lines)
            {
                csv.AppendLine($"{Q(l.Name)},{l.Count},{M(l.Amount)}");
            }
            csv.AppendLine();
        }

        Section("Room type", "Payments", vm.ByRoomType);
        Section("Booked through", "Rooms", vm.ByChannel);
        Section("Service category", "Orders", vm.ByCategory);
        Section("Top service", "Orders", vm.TopServices);

        csv.AppendLine("Cancellations and no-shows (rooms arriving in the period),Rooms,Kept,Refunded");
        csv.AppendLine($"Cancelled,{vm.CancelledRooms},{M(vm.CancelKept)},{M(vm.CancelRefunded)}");
        csv.AppendLine($"No-show,{vm.NoShowRooms},{M(vm.NoShowKept)},0.00");

        // UTF-8 with the "BOM" mark so Excel shows the dash and dots correctly
        byte[] bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return File(bytes, "text/csv", $"vier-sales-{vm.From:yyyyMMdd}-{vm.To:yyyyMMdd}.csv");
    }

    // the period from the quick buttons or the two date boxes (default: this month so far)
    // returns a message when the dates had to be fixed
    private static string? PickPeriod(ref DateTime? from, ref DateTime? to, ref string? range)
    {
        DateTime today = DateTime.Today;
        DateTime monthStart = new DateTime(today.Year, today.Month, 1);
        string? error = null;

        switch (range)
        {
            case "today":
                from = today; to = today;
                break;
            case "week":
                from = today.AddDays(-6); to = today;
                break;
            case "lastmonth":
                from = monthStart.AddMonths(-1); to = monthStart.AddDays(-1);
                break;
            case "custom":
                if (from == null || to == null)
                {
                    error = "Please choose both dates.";
                    from = monthStart; to = today; range = "month";
                }
                else if (from > to)
                {
                    error = "The From date must be before the To date.";
                    from = monthStart; to = today; range = "month";
                }
                else if ((to.Value - from.Value).TotalDays > 366)
                {
                    error = "A report can cover up to 1 year.";
                    from = monthStart; to = today; range = "month";
                }
                break;
            default:
                range = "month";
                from = monthStart; to = today;
                break;
        }

        from = from!.Value.Date;
        to = to!.Value.Date;
        return error;
    }

    // everything on the report for one period
    private SalesReportVM BuildReport(DateTime from, DateTime to, string range)
    {
        var vm = new SalesReportVM { From = from, To = to, Range = range };
        var fromD = DateOnly.FromDateTime(from);
        var toD = DateOnly.FromDateTime(to);
        DateTime end = to.AddDays(1);

        // room money: card / desk payments and refunds on the invoices
        var entries = db.Transactions
            .Include(t => t.Invoice).ThenInclude(i => i.Reservation).ThenInclude(r => r.Room).ThenInclude(m => m.RoomType)
            .Where(t => t.RecordedOn != null && t.RecordedOn >= fromD && t.RecordedOn <= toD)
            .ToList();
        var roomPays = entries.Where(t => t.Kind == TransactionKind.Payment).ToList();
        var roomRefunds = entries.Where(t => t.Kind == TransactionKind.Refund).ToList();

        // service money: orders paid and refunds made in the period
        var orders = db.ServiceOrder.Include(o => o.Service)
            .Where(o => o.PaidAt >= from && o.PaidAt < end)
            .ToList();
        var serviceRefunds = db.ServiceOrder
            .Where(o => o.RefundedAt >= from && o.RefundedAt < end && o.RefundAmount > 0)
            .ToList();

        vm.RoomSales = roomPays.Sum(t => t.AmountCents) / 100m;
        vm.RoomRefunds = roomRefunds.Sum(t => t.AmountCents) / 100m;
        vm.RoomPayments = roomPays.Count;
        vm.ServiceSales = orders.Sum(o => o.TotalPaid);
        vm.ServiceRefunds = serviceRefunds.Sum(o => o.RefundAmount ?? 0);
        vm.ServiceOrders = orders.Count;

        // ---------- chart ----------
        int days = (int)(to - from).TotalDays + 1;
        vm.BarUnit = days <= 31 ? "day" : days <= 120 ? "week" : "month";

        DateTime BarStart(DateTime d) => vm.BarUnit == "day" ? d.Date
                                       : vm.BarUnit == "week" ? d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7))   // Monday
                                       : new DateTime(d.Year, d.Month, 1);

        for (DateTime d = BarStart(from); d <= to; d = vm.BarUnit == "day" ? d.AddDays(1) : vm.BarUnit == "week" ? d.AddDays(7) : d.AddMonths(1))
        {
            vm.Bars.Add(new SalesBar
            {
                Start = d,
                Label = vm.BarUnit == "day" ? d.ToString("d MMM") : vm.BarUnit == "week" ? "Week of " + d.ToString("d MMM") : d.ToString("MMM yyyy")
            });
        }

        SalesBar BarOf(DateTime d) => vm.Bars.Last(b => b.Start <= BarStart(d));

        foreach (var t in roomPays) BarOf(t.RecordedOn!.Value.ToDateTime(TimeOnly.MinValue)).Rooms += t.AmountCents / 100m;
        foreach (var t in roomRefunds) BarOf(t.RecordedOn!.Value.ToDateTime(TimeOnly.MinValue)).Refunds += t.AmountCents / 100m;
        foreach (var o in orders) BarOf(o.PaidAt).Services += o.TotalPaid;
        foreach (var o in serviceRefunds) BarOf(o.RefundedAt!.Value).Refunds += o.RefundAmount ?? 0;

        // ---------- breakdowns ----------
        var types = db.RoomTypes.OrderBy(t => t.NightlyRateCents).Select(t => t.Name).ToList();
        vm.ByRoomType = types
            .Select(name => new SalesLine
            {
                Name = name,
                Count = roomPays.Count(t => t.Invoice.Reservation.Room.RoomType.Name == name),
                Amount = roomPays.Where(t => t.Invoice.Reservation.Room.RoomType.Name == name).Sum(t => t.AmountCents) / 100m
            })
            .ToList();

        vm.ByChannel =
        [
            new SalesLine
            {
                Name = "Online (website)",
                Count = roomPays.Where(t => t.Invoice.Reservation.Channel == "Online").Select(t => t.Invoice.ReservationId).Distinct().Count(),
                Amount = roomPays.Where(t => t.Invoice.Reservation.Channel == "Online").Sum(t => t.AmountCents) / 100m
            },
            new SalesLine
            {
                Name = "Front desk (walk-in, phone)",
                Count = roomPays.Where(t => t.Invoice.Reservation.Channel != "Online").Select(t => t.Invoice.ReservationId).Distinct().Count(),
                Amount = roomPays.Where(t => t.Invoice.Reservation.Channel != "Online").Sum(t => t.AmountCents) / 100m
            }
        ];

        vm.ByCategory = ServiceRules.Categories
            .Select(c => new SalesLine
            {
                Name = c,
                Count = orders.Count(o => o.Service.Category == c),
                Amount = orders.Where(o => o.Service.Category == c).Sum(o => o.TotalPaid)
            })
            .ToList();

        vm.TopServices = orders
            .GroupBy(o => o.Service.Name)
            .Select(g => new SalesLine { Name = g.Key, Count = g.Count(), Amount = g.Sum(o => o.TotalPaid) })
            .OrderByDescending(x => x.Amount)
            .Take(5)
            .ToList();

        // ---------- cancellations & no-shows: rooms that were due to arrive in the period ----------
        var arriving = db.Reservations
            .Include(r => r.Invoice).ThenInclude(i => i.Transactions)
            .Where(r => r.CheckIn >= fromD && r.CheckIn <= toD)
            .ToList();

        decimal Kept(Reservation r) => r.Invoice == null ? 0 : (BookingDetailsVM.PaidCents(r.Invoice) - BookingDetailsVM.RefundedCents(r.Invoice)) / 100m;

        var cancelled = arriving.Where(r => r.Status == ReservationStatus.Cancelled).ToList();
        var noShows = arriving.Where(r => r.Status == ReservationStatus.NoShow).ToList();

        vm.ArrivingRooms = arriving.Count;
        vm.CancelledRooms = cancelled.Count;
        vm.CancelKept = cancelled.Sum(Kept);
        vm.CancelRefunded = cancelled.Where(r => r.Invoice != null).Sum(r => BookingDetailsVM.RefundedCents(r.Invoice) / 100m);
        vm.NoShowRooms = noShows.Count;
        vm.NoShowKept = noShows.Sum(Kept);

        return vm;
    }

    // the CSV always lists single days
    private List<SalesBar> DailyBars(DateTime from, DateTime to)
    {
        List<SalesBar> bars = [];
        var fromD = DateOnly.FromDateTime(from);
        var toD = DateOnly.FromDateTime(to);
        DateTime end = to.AddDays(1);

        var entries = db.Transactions.Where(t => t.RecordedOn != null && t.RecordedOn >= fromD && t.RecordedOn <= toD).ToList();
        var orders = db.ServiceOrder.Where(o => o.PaidAt >= from && o.PaidAt < end).ToList();
        var refunds = db.ServiceOrder.Where(o => o.RefundedAt >= from && o.RefundedAt < end && o.RefundAmount > 0).ToList();

        for (DateTime d = from; d <= to; d = d.AddDays(1))
        {
            var dd = DateOnly.FromDateTime(d);
            bars.Add(new SalesBar
            {
                Start = d,
                Rooms = entries.Where(t => t.Kind == TransactionKind.Payment && t.RecordedOn == dd).Sum(t => t.AmountCents) / 100m,
                Services = orders.Where(o => o.PaidAt.Date == d).Sum(o => o.TotalPaid),
                Refunds = entries.Where(t => t.Kind == TransactionKind.Refund && t.RecordedOn == dd).Sum(t => t.AmountCents) / 100m
                          + refunds.Where(o => o.RefundedAt!.Value.Date == d).Sum(o => o.RefundAmount ?? 0)
            });
        }

        return bars;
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
