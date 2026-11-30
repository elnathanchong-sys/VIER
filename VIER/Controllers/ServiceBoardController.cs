using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using VIER.Models;

namespace VIER.Controllers;

// supervisor: all service orders, start / complete supervisor services, cancel with refund
[Authorize(Roles = "Admin,Supervisor")]
public class ServiceBoardController(DB db, IBookingLookup bookings) : Controller
{
    // GET: /ServiceBoard/Index (Figure 2.6, supervisor side)
    public IActionResult Index(string? status, string? search, DateTime? date, int? serviceId)
    {
        // breakfast / tours finish by themselves once their time has passed
        ServiceRules.AutoCompleteUntracked(db);

        // make today's daily cleans for occupied rooms if nobody has yet today
        TaskDispatcher.CreateDailyCleans(db, bookings);

        var vm = new ServiceBoardVM
        {
            Status = status,
            Search = search?.Trim(),
            Date = date,
            ServiceId = serviceId,
            Services = db.Service.OrderBy(s => s.Name).ToList()
        };

        // numbers for the tabs
        vm.Counts = db.ServiceOrder
            .GroupBy(o => o.Status)
            .Select(g => new { g.Key, Total = g.Count() })
            .ToDictionary(x => x.Key, x => x.Total);

        // numbers at the top
        DateTime today = DateTime.Today;
        DateTime tomorrow = today.AddDays(1);
        vm.TodayOrders = db.ServiceOrder.Count(o => o.ServiceTime >= today && o.ServiceTime < tomorrow && o.Status != "Cancelled");
        vm.WaitingToStart = db.ServiceOrder.Count(o => o.Status == "Confirmed" && o.ServiceTime < tomorrow);
        vm.InProgress = db.ServiceOrder.Count(o => o.Status == "In Progress");

        // filters
        var query = db.ServiceOrder
            .Include(o => o.Service)
            .Include(o => o.Guest)
            .AsQueryable();

        if (!string.IsNullOrEmpty(vm.Status))
        {
            query = query.Where(o => o.Status == vm.Status);
        }

        if (vm.Date != null)
        {
            DateTime day = vm.Date.Value.Date;
            DateTime nextDay = day.AddDays(1);
            query = query.Where(o => o.ServiceTime >= day && o.ServiceTime < nextDay);
        }

        if (vm.ServiceId != null)
        {
            query = query.Where(o => o.ServiceId == vm.ServiceId);
        }

        // search by order number (SO-0007), room or booking reference
        if (!string.IsNullOrEmpty(vm.Search))
        {
            string text = vm.Search.ToUpper();
            if (text.StartsWith("SO-") && int.TryParse(text.Substring(3), out int orderId))
            {
                query = query.Where(o => o.Id == orderId);
            }
            else
            {
                query = query.Where(o => o.RoomNumber.Contains(text) || o.BookingRef.Contains(text));
            }
        }

        vm.Orders = query.OrderBy(o => o.ServiceTime).ToList();

        // the delivery task of every housekeeper order on this page
        var ids = vm.Orders.Select(o => o.Id).ToList();
        vm.Tasks = db.HousekeepingTask
            .Include(t => t.AssignedTo)
            .Where(t => t.ServiceOrderId != null && ids.Contains(t.ServiceOrderId.Value))
            .ToList()
            .ToDictionary(t => t.ServiceOrderId!.Value, t => t);

        return View(vm);
    }

    // ===================== update (Figure 2.7, supervisor side) =====================

    // POST: /ServiceBoard/Start
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Start(int id, string? rowVersion)
    {
        var order = db.ServiceOrder.Include(o => o.Service).FirstOrDefault(o => o.Id == id);

        string? error = CheckSupervisorOrder(order);
        if (error != null)
        {
            TempData["Error"] = error;
            return RedirectToAction("Index");
        }

        if (order!.Status != "Confirmed")
        {
            TempData["Error"] = $"{order.OrderNo} is already {order.Status.ToLower()}.";
            return RedirectToAction("Index");
        }

        order.Status = "In Progress";
        order.StartedAt = DateTime.Now;

        if (!SaveWithCheck(order, rowVersion))
        {
            TempData["Error"] = "This order was changed by someone else. Please check it again.";
            return RedirectToAction("Index");
        }

        TempData["Info"] = $"{order.OrderNo} started. The guest now sees it as Preparing.";
        return RedirectToAction("Index");
    }

    // POST: /ServiceBoard/Complete
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Complete(int id, string? rowVersion)
    {
        var order = db.ServiceOrder.Include(o => o.Service).FirstOrDefault(o => o.Id == id);

        string? error = CheckSupervisorOrder(order);
        if (error != null)
        {
            TempData["Error"] = error;
            return RedirectToAction("Index");
        }

        if (order!.Status != "In Progress")
        {
            TempData["Error"] = $"Start {order.OrderNo} before completing it.";
            return RedirectToAction("Index");
        }

        order.Status = "Completed";
        order.CompletedAt = DateTime.Now;

        if (!SaveWithCheck(order, rowVersion))
        {
            TempData["Error"] = "This order was changed by someone else. Please check it again.";
            return RedirectToAction("Index");
        }

        TempData["Info"] = $"{order.OrderNo} is completed.";
        return RedirectToAction("Index");
    }

    // ===================== delete (Figure 2.8, supervisor side) =====================

    // POST: /ServiceBoard/Cancel
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Cancel(int id, string? reason, string? rowVersion)
    {
        var order = db.ServiceOrder.Include(o => o.Service).FirstOrDefault(o => o.Id == id);

        if (order == null)
        {
            TempData["Error"] = "Order not found.";
            return RedirectToAction("Index");
        }

        // "Order already Completed?"
        if (order.Status == "Completed" || order.Status == "Cancelled")
        {
            TempData["Error"] = $"{order.OrderNo} is already {order.Status.ToLower()} and cannot be cancelled.";
            return RedirectToAction("Index");
        }

        // a housekeeper who is already delivering can't be stopped (Figure 2.14: only Queued / Assigned tasks)
        var task = db.HousekeepingTask.FirstOrDefault(t => t.ServiceOrderId == order.Id);
        if (task != null && task.Status == "In Progress")
        {
            TempData["Error"] = $"The housekeeper is already delivering {order.OrderNo}, so it can't be cancelled now.";
            return RedirectToAction("Index");
        }

        reason = reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length < 5 || reason.Length > 200)
        {
            TempData["Error"] = "Please give a reason of 5 to 200 characters.";
            return RedirectToAction("Index");
        }

        // the hotel cancels -> always a full refund
        DateTime now = DateTime.Now;
        order.Status = "Cancelled";
        order.CancelledAt = now;
        order.CancelReason = reason;
        order.CancelledByEmail = CurrentEmail();
        order.RefundAmount = order.TotalPaid;
        order.RefundedAt = now;

        // the linked task is cancelled too
        if (task != null && TaskDispatcher.IsWaiting(task.Status))
        {
            task.Status = "Cancelled";
            task.CancelReason = $"Order {order.OrderNo} cancelled: {reason}";
            if (task.CancelReason.Length > 200)
            {
                task.CancelReason = task.CancelReason.Substring(0, 200);
            }
            task.CancelledAt = now;
        }

        if (!SaveWithCheck(order, rowVersion))
        {
            TempData["Error"] = "This order was changed by someone else. Please check it again.";
            return RedirectToAction("Index");
        }

        TaskDispatcher.AssignHousekeeping(db);

        TempData["Info"] = $"{order.OrderNo} was cancelled and {Helper.RM(order.TotalPaid)} refunded to the guest.";
        return RedirectToAction("Index");
    }

    // ===================== helpers =====================

    private string CurrentEmail()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    }

    // the supervisor only starts / completes their own tracked services (null = fine)
    private static string? CheckSupervisorOrder(ServiceOrder? order)
    {
        if (order == null)
        {
            return "Order not found.";
        }

        if (order.Service.HandledBy != "Supervisor")
        {
            return $"{order.OrderNo} follows its housekeeping task, so it is started and completed by the housekeeper.";
        }

        if (!order.Service.IsTracked)
        {
            return $"{order.Service.Name} has no live stages. It completes by itself after its time.";
        }

        return null;
    }

    // save, but stop if someone else changed the order after this page was opened
    private bool SaveWithCheck(ServiceOrder order, string? rowVersion)
    {
        if (string.IsNullOrEmpty(rowVersion))
        {
            return false;
        }

        try
        {
            db.Entry(order).Property(o => o.RowVersion).OriginalValue = Convert.FromBase64String(rowVersion);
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
