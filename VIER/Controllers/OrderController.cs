using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using VIER.Models;

namespace VIER.Controllers;

// guest: order extra services, view them, change the time, cancel, and follow them live
[Authorize(Roles = "Guest")]
public class OrderController(DB db, IBookingLookup bookings) : Controller
{
    // ===================== browse =====================

    // GET: /Order/Index (the public Services page, everyone can see it)
    [AllowAnonymous]
    public IActionResult Index(int? stayId)
    {
        // only active services are shown
        var services = db.Service
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .ToList();

        // what the button on each card says depends on who is looking
        bool isGuest = User.IsInRole("Guest");
        ViewBag.IsGuest = isGuest;
        ViewBag.IsStaff = User.Identity != null && User.Identity.IsAuthenticated && !isGuest;
        ViewBag.HasStay = isGuest && bookings.StaysFor(CurrentEmail()).Count > 0;

        // Booking & Reservation: came from a booking ("Add services"): the order form starts with that booking
        ViewBag.StayId = stayId;

        return View(services);
    }

    // ===================== create (Figure 2.5) =====================

    // GET: /Order/Create/5?stayId=12 (stayId = the booking the guest came from, it is chosen first)
    public IActionResult Create(int id, int? stayId)
    {
        var service = db.Service.Find(id);
        if (service == null || !service.IsActive)
        {
            TempData["Error"] = "This service is not available.";
            return RedirectToAction("Index");
        }

        var stays = bookings.StaysFor(CurrentEmail());
        if (stays.Count == 0)
        {
            TempData["Warning"] = "You need a booking before you can order services.";
            return RedirectToAction("Index");
        }

        // start with the booking the guest came from, else the current stay (or the next one)
        var stay = stays.FirstOrDefault(s => s.ReservationId == stayId) ?? stays.FirstOrDefault(s => s.IsCurrent) ?? stays[0];
        DateTime earliest = Clock.Now.AddHours(service.CutOffHours);
        if (earliest < stay.CheckIn)
        {
            earliest = stay.CheckIn;
        }

        // start on the first free time of the stay (e.g. breakfast the morning after a 3 pm check-in)
        DateTime? first = ServiceRules.NextAvailable(service, stay, 1, 1, ServiceRules.OtherOrders(db, service.Id, null), Clock.Now);

        var model = new OrderVM
        {
            ServiceId = service.Id,
            StayId = stay.ReservationId,
            ServiceDate = (first ?? earliest).Date,
            ServiceSlot = first?.ToString("HH:mm"),
            Quantity = 1,
            Days = 1
        };

        FillCreateView(service, stays);
        return View(model);
    }

    // POST: /Order/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(OrderVM model)
    {
        string email = CurrentEmail();

        var service = db.Service.Find(model.ServiceId);
        if (service == null || !service.IsActive)
        {
            TempData["Error"] = "This service is not available.";
            return RedirectToAction("Index");
        }

        var stays = bookings.StaysFor(email);

        // the booking must be one of this guest's stays that has not ended
        StayInfo? stay = stays.FirstOrDefault(s => s.ReservationId == model.StayId);
        if (stay == null)
        {
            ModelState.AddModelError("StayId", "Please choose one of your bookings.");
        }

        // only per night / per day services use Days
        if (!ServiceRules.UsesDays(service.ChargeUnit))
        {
            model.Days = 1;
        }

        // the time must be one of the half-hour slots
        if (model.ServiceSlot != null && !ServiceRules.TimeSlots(service).Contains(model.ServiceSlot))
        {
            ModelState.AddModelError("ServiceSlot", "Please choose a time from the list.");
        }

        // quantity, guests in the booking, days
        if (stay != null)
        {
            foreach (string error in ServiceRules.CheckInput(service, stay, model.Quantity, model.Days))
            {
                ModelState.AddModelError("Quantity", error);
            }
        }

        // simulated card payment (only checked, never saved)
        string cardType = "";
        string last4 = "";
        if (ModelState.GetValidationState("CardNumber") == ModelValidationState.Valid &&
            ModelState.GetValidationState("CardExpiry") == ModelValidationState.Valid &&
            ModelState.GetValidationState("CardCvv") == ModelValidationState.Valid)
        {
            string? cardError = ServiceRules.CheckCard(model.CardNumber, model.CardExpiry, model.CardCvv, out cardType, out last4);
            if (cardError != null)
            {
                ModelState.AddModelError("CardNumber", cardError);
            }
        }

        // "Input valid?" -> No: show the errors
        if (!ModelState.IsValid || stay == null)
        {
            ClearCard(model);
            FillCreateView(service, stays);
            return View(model);
        }

        // availability check: cut-off, inside the stay, limit
        DateTime time = model.ServiceDate!.Value.Date.Add(TimeSpan.Parse(model.ServiceSlot!));
        var others = ServiceRules.OtherOrders(db, service.Id, null);
        string? reason = ServiceRules.CheckAvailability(service, stay, time, model.Quantity, model.Days, others, Clock.Now);

        if (reason != null)
        {
            // "All checks pass?" -> No: show the next available time
            ViewBag.Unavailable = reason;
            ViewBag.NextTime = ServiceRules.NextAvailable(service, stay, model.Quantity, model.Days, others, Clock.Now);
            ClearCard(model);
            FillCreateView(service, stays);
            return View(model);
        }

        // save the paid order
        var order = new ServiceOrder
        {
            GuestEmail = email,
            ServiceId = service.Id,
            ReservationId = stay.ReservationId,
            BookingRef = stay.BookingRef,
            RoomNumber = stay.RoomNumber,
            ServiceTime = time,
            Quantity = model.Quantity,
            Days = model.Days,
            UnitPrice = service.Price,
            TotalPaid = service.Price * model.Quantity * model.Days,
            CardType = cardType,
            CardLast4 = last4,
            Note = string.IsNullOrWhiteSpace(model.Note) ? null : model.Note.Trim(),
            Status = "Confirmed",
            PaidAt = Clock.Now
        };

        // save with the next order number (SO-YYMMDD-###)
        db.ServiceOrder.Add(order);
        CodeMaker.TrySave(db, () => order.OrderNo = CodeMaker.Next(db, "SO"));

        // handled by a housekeeper -> create a Service Delivery task and auto-assign it
        if (service.HandledBy == "Housekeeper")
        {
            TaskDispatcher.CreateServiceTask(db, order, service);
        }

        TempData["Info"] = $"Payment successful. Your order {order.OrderNo} is confirmed.";
        // done = 1: the receipt shows the step bar at step 5 (Confirmation)
        return RedirectToAction("Receipt", new { id = order.Id, done = 1 });
    }

    // GET: /Order/FirstTime (the order form asks for the first free time when another booking is chosen)
    // returns { date: "2026-12-15", slot: "07:00" } or { date: null } when nothing is free
    public IActionResult FirstTime(int serviceId, int stayId, int quantity, int days)
    {
        var service = db.Service.Find(serviceId);
        var stay = bookings.StaysFor(CurrentEmail()).FirstOrDefault(s => s.ReservationId == stayId);
        if (service == null || stay == null)
        {
            return Json(new { date = (string?)null });
        }

        DateTime? first = ServiceRules.NextAvailable(service, stay, Math.Max(quantity, 1), Math.Max(days, 1),
                                                     ServiceRules.OtherOrders(db, service.Id, null), Clock.Now);
        return Json(new { date = first?.ToString("yyyy-MM-dd"), slot = first?.ToString("HH:mm") });
    }

    // GET: /Order/Slots (the time dropdown asks which times are still free)
    // new order: serviceId + stayId + quantity + days, change time: orderId
    public IActionResult Slots(int? serviceId, int? stayId, DateTime? date, int quantity, int days, int? orderId)
    {
        if (date == null)
        {
            return Json(new List<SlotInfo>());
        }

        Service? service;
        StayInfo? stay;

        if (orderId != null)
        {
            // change time: same service, quantity and days as the order, not counting the order itself
            var order = db.ServiceOrder
                .Include(o => o.Service)
                .FirstOrDefault(o => o.Id == orderId && o.GuestEmail == CurrentEmail());

            if (order == null)
            {
                return Json(new List<SlotInfo>());
            }

            service = order.Service;
            stay = order.ReservationId == null ? null : bookings.Find(order.ReservationId.Value);
            quantity = order.Quantity;
            days = order.Days;
        }
        else
        {
            service = db.Service.Find(serviceId);
            stay = bookings.StaysFor(CurrentEmail()).FirstOrDefault(s => s.ReservationId == stayId);
        }

        if (service == null || stay == null)
        {
            return Json(new List<SlotInfo>());
        }

        // a wrong number in the form is checked on payment, here just count at least 1
        if (quantity < 1) quantity = 1;
        if (days < 1 || !ServiceRules.UsesDays(service.ChargeUnit)) days = 1;

        var others = ServiceRules.OtherOrders(db, service.Id, orderId);
        return Json(ServiceRules.DaySlots(service, stay, date.Value, quantity, days, others, Clock.Now));
    }

    // GET: /Order/Receipt/5 (?done=1 straight after paying)
    public IActionResult Receipt(int id, int? done)
    {
        ViewBag.Done = done == 1;

        var order = db.ServiceOrder
            .Include(o => o.Service)
            .Include(o => o.Guest)
            .Include(o => o.Reservation).ThenInclude(r => r!.Room).ThenInclude(m => m.RoomType)
            .FirstOrDefault(o => o.Id == id && o.GuestEmail == CurrentEmail());

        if (order == null)
        {
            TempData["Error"] = "Order not found.";
            return RedirectToAction("MyStay");
        }

        return View(order);
    }

    // ===================== view + Live Service Tracker (Figures 2.6 and 2.9) =====================

    // GET: /Order/MyStay?view=problems (which list opens: Service orders or Problems)
    public IActionResult MyStay(string? view)
    {
        ViewBag.Slots = ServiceRules.TimeSlots();
        ViewBag.View = view == "problems" ? "problems" : "orders";

        // the cancel notices are only shown on the page itself, not in the 15-second refresh
        var vm = BuildMyStay();
        string email = CurrentEmail();
        vm.CancelledOrders = ServiceRules.UnseenOrders(db, email).Include(o => o.Service).ToList();
        vm.CancelledProblems = ServiceRules.UnseenProblems(db, email).ToList();
        return View(vm);
    }

    // POST: /Order/DismissNotices ("Got it" on the cancel notice banner)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult DismissNotices()
    {
        string email = CurrentEmail();

        foreach (var o in ServiceRules.UnseenOrders(db, email).ToList())
        {
            o.CancelSeen = true;
        }

        foreach (var r in ServiceRules.UnseenProblems(db, email).ToList())
        {
            r.CancelSeen = true;
        }

        db.SaveChanges();
        return RedirectToAction("MyStay");
    }

    // GET: /Order/Tracker (the page reloads this part every 15 seconds)
    public IActionResult Tracker()
    {
        return PartialView("_Tracker", BuildMyStay());
    }

    // ===================== update (Figure 2.7) =====================

    // POST: /Order/ChangeTime
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ChangeTime(int id, DateTime? newDate, string? newSlot, string? rowVersion)
    {
        var order = db.ServiceOrder
            .Include(o => o.Service)
            .FirstOrDefault(o => o.Id == id && o.GuestEmail == CurrentEmail());

        if (order == null)
        {
            TempData["Error"] = "Order not found.";
            return RedirectToAction("MyStay");
        }

        // "Order still Confirmed?"
        if (order.Status != "Confirmed")
        {
            TempData["Error"] = $"{order.OrderNo} cannot be changed because it is {order.Status.ToLower()}.";
            return RedirectToAction("MyStay");
        }

        // "Before the cut-off?"
        if (!ServiceRules.GuestCanChange(order, order.Service, Clock.Now))
        {
            TempData["Error"] = $"Too late to change {order.OrderNo}. Changes must be made {order.Service.CutOffHours} hour(s) before.";
            return RedirectToAction("MyStay");
        }

        if (newDate == null || newSlot == null || !ServiceRules.TimeSlots().Contains(newSlot))
        {
            TempData["Error"] = "Please choose a new date and time.";
            return RedirectToAction("MyStay");
        }

        var stay = order.ReservationId == null ? null : bookings.Find(order.ReservationId.Value);
        if (stay == null)
        {
            TempData["Error"] = "Your booking could not be found.";
            return RedirectToAction("MyStay");
        }

        // run the availability check again (not counting this order itself)
        DateTime newTime = newDate.Value.Date.Add(TimeSpan.Parse(newSlot));
        var others = ServiceRules.OtherOrders(db, order.ServiceId, order.Id);
        string? reason = ServiceRules.CheckAvailability(order.Service, stay, newTime, order.Quantity, order.Days, others, Clock.Now);

        if (reason != null)
        {
            var next = ServiceRules.NextAvailable(order.Service, stay, order.Quantity, order.Days, others, Clock.Now);
            TempData["Error"] = next == null
                ? $"{reason} There is no other free time during your stay."
                : $"{reason} Next available: {next:ddd d MMM, h:mm tt}.";
            return RedirectToAction("MyStay");
        }

        order.ServiceTime = newTime;

        // the linked housekeeping task moves with it
        var task = db.HousekeepingTask.FirstOrDefault(t => t.ServiceOrderId == order.Id);
        if (task != null && TaskDispatcher.IsWaiting(task.Status))
        {
            task.ReadyBy = newTime;
        }

        if (!SaveWithCheck(order, rowVersion))
        {
            TempData["Error"] = "This order was just changed by the hotel. Please check it again.";
            return RedirectToAction("MyStay");
        }

        TaskDispatcher.AssignHousekeeping(db);

        TempData["Info"] = $"{order.OrderNo} moved to {newTime:ddd d MMM, h:mm tt}.";
        return RedirectToAction("MyStay");
    }

    // ===================== delete (Figure 2.8) =====================

    // POST: /Order/Cancel
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Cancel(int id, string? rowVersion)
    {
        string email = CurrentEmail();

        var order = db.ServiceOrder
            .Include(o => o.Service)
            .FirstOrDefault(o => o.Id == id && o.GuestEmail == email);

        if (order == null)
        {
            TempData["Error"] = "Order not found.";
            return RedirectToAction("MyStay");
        }

        // only a Confirmed order, before the cut-off
        if (!ServiceRules.GuestCanChange(order, order.Service, Clock.Now))
        {
            TempData["Error"] = $"{order.OrderNo} cannot be cancelled now. Please contact the front desk.";
            return RedirectToAction("MyStay");
        }

        // full refund only if the service is refundable
        DateTime now = Clock.Now;
        order.Status = "Cancelled";
        order.CancelledAt = now;
        order.CancelledByEmail = email;

        if (order.Service.IsRefundable)
        {
            order.RefundAmount = order.TotalPaid;
            order.RefundedAt = now;
        }
        else
        {
            order.RefundAmount = 0;
        }

        // cancel the linked task too
        CancelLinkedTask(order, $"Guest cancelled {order.OrderNo}");

        if (!SaveWithCheck(order, rowVersion))
        {
            TempData["Error"] = "This order was just changed by the hotel. Please check it again.";
            return RedirectToAction("MyStay");
        }

        TaskDispatcher.AssignHousekeeping(db);

        if (order.RefundAmount > 0)
        {
            TempData["Info"] = $"{order.OrderNo} was cancelled. {Helper.RM(order.RefundAmount.Value)} will be refunded to your {order.CardType} card.";
        }
        else
        {
            TempData["Warning"] = $"{order.OrderNo} was cancelled. This service is not refundable.";
        }
        return RedirectToAction("MyStay");
    }

    // ===================== helpers =====================

    private string CurrentEmail()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    }

    // everything the My Stay page and the tracker need
    private MyStayVM BuildMyStay()
    {
        string email = CurrentEmail();

        // breakfast / tours finish by themselves once their time has passed
        ServiceRules.AutoCompleteUntracked(db);

        var vm = new MyStayVM
        {
            Now = Clock.Now,
            Stays = bookings.StaysFor(email)
        };

        // open orders first (earliest time first), then finished ones
        vm.Orders = db.ServiceOrder
            .Include(o => o.Service)
            .Where(o => o.GuestEmail == email)
            .ToList()
            .OrderBy(o => o.Status == "Completed" || o.Status == "Cancelled")
            .ThenBy(o => o.ServiceTime)
            .ToList();

        // problems this guest reported
        vm.Problems = db.MaintenanceRequest
            .Where(r => r.ReportedByEmail == email)
            .OrderByDescending(r => r.CreatedAt)
            .ToList();

        return vm;
    }

    // data for the order form
    private void FillCreateView(Service service, List<StayInfo> stays)
    {
        ViewBag.Service = service;
        ViewBag.Stays = stays;
        ViewBag.Slots = ServiceRules.TimeSlots(service);
    }

    // never send the card number or CVV back to the page
    // (the boxes are emptied, but their error messages stay so the guest sees what was wrong)
    private void ClearCard(OrderVM model)
    {
        model.CardNumber = "";
        model.CardCvv = "";
        ModelState.SetModelValue("CardNumber", "", "");
        ModelState.SetModelValue("CardCvv", "", "");
    }

    // cancel the order's Service Delivery task if it has not started
    private void CancelLinkedTask(ServiceOrder order, string reason)
    {
        var task = db.HousekeepingTask.FirstOrDefault(t => t.ServiceOrderId == order.Id);
        if (task != null && TaskDispatcher.IsWaiting(task.Status))
        {
            task.Status = "Cancelled";
            task.CancelReason = reason;
            task.CancelledAt = Clock.Now;
        }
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
