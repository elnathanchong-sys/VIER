using Microsoft.EntityFrameworkCore;
using VIER.Models;

namespace VIER;

// Additional Service rules: what a guest may order, when, and what the tracker shows
public static class ServiceRules
{
    // ===================== lists =====================

    public static readonly string[] ChargeUnits = ["Per item", "Per item per night", "Per person", "Per person per day", "Per trip", "Per order"];
    public static readonly string[] LimitTypes = ["None", "Per day", "Per hour", "Stock"];
    public static readonly string[] Handlers = ["Housekeeper", "Supervisor"];
    public static readonly string[] Categories = ["Dining", "In-room", "Transport", "Experiences"];

    // icon for each category (also used when a service has no photo)
    public static string CategoryIcon(string? category)
    {
        if (category == "Dining") return "bx-dish";
        if (category == "In-room") return "bx-bed";
        if (category == "Transport") return "bx-car";
        if (category == "Experiences") return "bx-water";
        return "bx-star";
    }

    // short example under "Charged" in the service form
    public static readonly Dictionary<string, string> ChargeHints = new()
    {
        ["Per item"] = "Each item is paid once, e.g. a welcome cake.",
        ["Per item per night"] = "Each item for every night, e.g. an extra bed for 3 nights.",
        ["Per person"] = "Each person pays once, e.g. an island tour.",
        ["Per person per day"] = "Each person for every day, e.g. breakfast for 2 people x 3 days.",
        ["Per trip"] = "Each trip is paid once, e.g. an airport transfer.",
        ["Per order"] = "One price for the whole order, e.g. one bag of laundry."
    };

    // services can be booked every half hour from 7:00 am to 10:00 pm
    public const int FirstHour = 7;
    public const int LastHour = 22;

    // "07:00", "07:30" ... "22:00"
    public static List<string> TimeSlots()
    {
        List<string> slots = [];
        for (int h = FirstHour; h <= LastHour; h++)
        {
            slots.Add($"{h:00}:00");
            if (h < LastHour)
            {
                slots.Add($"{h:00}:30");
            }
        }
        return slots;
    }

    // the slots of one service, inside its opening hours (e.g. breakfast 07:00 to 10:00)
    public static List<string> TimeSlots(Service service)
    {
        TimeSpan opens = service.OpensAt ?? new TimeSpan(FirstHour, 0, 0);
        TimeSpan closes = service.ClosesAt ?? new TimeSpan(LastHour, 0, 0);

        return TimeSlots()
            .Where(s => TimeSpan.Parse(s) >= opens && TimeSpan.Parse(s) <= closes)
            .ToList();
    }

    // "7:00 AM – 10:00 AM" (empty when the service uses the normal 7 am to 10 pm)
    public static string HoursText(Service service)
    {
        if (service.OpensAt == null && service.ClosesAt == null)
        {
            return "";
        }

        TimeSpan opens = service.OpensAt ?? new TimeSpan(FirstHour, 0, 0);
        TimeSpan closes = service.ClosesAt ?? new TimeSpan(LastHour, 0, 0);
        return Clock.Today.Add(opens).ToString("h:mm tt") + " – " + Clock.Today.Add(closes).ToString("h:mm tt");
    }

    // true if the time is one of the half-hour slots
    public static bool IsSlot(DateTime time)
    {
        return TimeSlots().Contains(time.ToString("HH:mm")) && time.Second == 0;
    }

    // per night / per day services are the only ones that use Days
    public static bool UsesDays(string chargeUnit)
    {
        return chargeUnit == "Per item per night" || chargeUnit == "Per person per day";
    }

    // the quantity is a number of people
    public static bool PerPerson(string chargeUnit)
    {
        return chargeUnit == "Per person" || chargeUnit == "Per person per day";
    }

    // words shown next to the price, e.g. "RM 35.00 per person per day"
    public static string UnitWords(string chargeUnit)
    {
        return chargeUnit.ToLower();
    }

    // words for the quantity box, e.g. "People" or "Items"
    public static string QuantityWord(string chargeUnit)
    {
        if (PerPerson(chargeUnit)) return "People";
        if (chargeUnit == "Per trip") return "Trips";
        if (chargeUnit == "Per order") return "Orders";
        return "Items";
    }

    public static string DaysWord(string chargeUnit)
    {
        return chargeUnit == "Per item per night" ? "Nights" : "Days";
    }

    // ===================== input check (Figure 2.5 "Input valid?") =====================

    // returns the problems with quantity / days (empty list = fine)
    public static List<string> CheckInput(Service service, StayInfo stay, int quantity, int days)
    {
        List<string> errors = [];

        if (quantity < 1 || quantity > service.MaxPerOrder)
        {
            errors.Add($"Quantity must be 1 to {service.MaxPerOrder}.");
        }

        if (PerPerson(service.ChargeUnit) && quantity > stay.Guests)
        {
            errors.Add($"Your booking has {stay.Guests} guest(s), so you can order for at most {stay.Guests} people.");
        }

        if (UsesDays(service.ChargeUnit))
        {
            int stayDays = Math.Max(1, (stay.CheckOut.Date - stay.CheckIn.Date).Days);
            if (days < 1 || days > stayDays)
            {
                errors.Add($"{DaysWord(service.ChargeUnit)} must be 1 to {stayDays}.");
            }
        }
        else if (days != 1)
        {
            errors.Add("This service is for one time only.");
        }

        return errors;
    }

    // ===================== availability check =====================

    // first and last day an order uses (per day / per night services use more than one day)
    public static DateTime FirstDay(DateTime serviceTime)
    {
        return serviceTime.Date;
    }

    public static DateTime LastDay(DateTime serviceTime, int days)
    {
        return serviceTime.Date.AddDays(days - 1);
    }

    // true if the order uses this date
    private static bool UsesDate(ServiceOrder order, DateTime date)
    {
        return FirstDay(order.ServiceTime) <= date && date <= LastDay(order.ServiceTime, order.Days);
    }

    // start of the hour, e.g. 14:30 -> 14:00
    private static DateTime HourOf(DateTime time)
    {
        return new DateTime(time.Year, time.Month, time.Day, time.Hour, 0, 0);
    }

    // others = the other orders of the same service that are not cancelled
    // returns null when the time is available, otherwise the reason
    public static string? CheckAvailability(Service service, StayInfo stay, DateTime time, int quantity, int days,
                                            List<ServiceOrder> others, DateTime now)
    {
        if (!service.IsActive)
        {
            return "This service is not available any more.";
        }

        if (!IsSlot(time) || !TimeSlots(service).Contains(time.ToString("HH:mm")))
        {
            string hours = HoursText(service);
            return hours == ""
                ? "Please choose a time between 7:00 am and 10:00 pm."
                : $"{service.Name} can only be booked from {hours}.";
        }

        // cut-off
        if (time < now.AddHours(service.CutOffHours))
        {
            return $"{service.Name} must be booked at least {service.CutOffHours} hour(s) ahead.";
        }

        // within the stay
        if (time < stay.CheckIn)
        {
            return "The time is before your check-in.";
        }

        if (service.ChargeUnit == "Per item per night")
        {
            // the item stays for "days" nights, the last night must end by check-out day
            if (time.Date.AddDays(days) > stay.CheckOut.Date)
            {
                return "The nights go past your check-out date.";
            }
        }
        else if (time.AddDays(days - 1) >= stay.CheckOut)
        {
            return "The time is after your check-out.";
        }

        // limit
        if (service.LimitType == "Per hour")
        {
            DateTime hour = HourOf(time);
            int used = others.Where(o => HourOf(o.ServiceTime) == hour).Sum(o => o.Quantity);

            if (used + quantity > service.LimitValue)
            {
                return $"Fully booked for that hour ({service.LimitValue} per hour).";
            }
        }
        else if (service.LimitType == "Per day" || service.LimitType == "Stock")
        {
            // check every day the new order would use
            for (DateTime d = FirstDay(time); d <= LastDay(time, days); d = d.AddDays(1))
            {
                DateTime date = d;
                int used = others.Where(o => UsesDate(o, date)).Sum(o => o.Quantity);

                if (used + quantity > service.LimitValue)
                {
                    if (service.LimitType == "Stock")
                    {
                        return $"Not enough left on {date:d MMM} (only {service.LimitValue} in the hotel).";
                    }
                    return $"Fully booked on {date:d MMM} ({service.LimitValue} per day).";
                }
            }
        }

        return null;
    }

    // first time slot that passes the check, from now until the end of the stay (null = none)
    public static DateTime? NextAvailable(Service service, StayInfo stay, int quantity, int days,
                                          List<ServiceOrder> others, DateTime now)
    {
        DateTime earliest = now.AddHours(service.CutOffHours);
        if (earliest < stay.CheckIn)
        {
            earliest = stay.CheckIn;
        }

        for (DateTime day = earliest.Date; day <= stay.CheckOut.Date; day = day.AddDays(1))
        {
            foreach (string slot in TimeSlots(service))
            {
                DateTime time = day.Add(TimeSpan.Parse(slot));

                if (time >= earliest && CheckAvailability(service, stay, time, quantity, days, others, now) == null)
                {
                    return time;
                }
            }
        }

        return null;
    }

    // every half-hour slot of one day, with the reason it can't be chosen (null = free)
    // (used by the order form and the change-time pop-up to grey out full times before paying)
    public static List<SlotInfo> DaySlots(Service service, StayInfo stay, DateTime date, int quantity, int days,
                                          List<ServiceOrder> others, DateTime now)
    {
        var list = new List<SlotInfo>();

        foreach (string slot in TimeSlots(service))
        {
            DateTime time = date.Date.Add(TimeSpan.Parse(slot));
            list.Add(new SlotInfo
            {
                Slot = slot,
                Label = time.ToString("h:mm tt"),
                Reason = CheckAvailability(service, stay, time, quantity, days, others, now)
            });
        }

        return list;
    }

    // ===================== cancel notices =====================

    // orders the hotel (not the guest) cancelled, that the guest hasn't seen yet
    public static IQueryable<ServiceOrder> UnseenOrders(DB db, string email)
    {
        return db.ServiceOrder.Where(o => o.GuestEmail == email && o.Status == "Cancelled" &&
                                          o.CancelledByEmail != email && !o.CancelSeen);
    }

    // problem reports from this guest that the hotel cancelled, not seen yet
    public static IQueryable<MaintenanceRequest> UnseenProblems(DB db, string email)
    {
        return db.MaintenanceRequest.Where(r => r.ReportedByEmail == email && r.Status == "Cancelled" && !r.CancelSeen);
    }

    // number for the red dot in the header (My Stay + My bookings)
    public static int NoticeCount(DB db, string email)
    {
        return StayNoticeCount(db, email) + BookingNoticeCount(db, email);
    }

    // My Stay badge: services and problems (cancelled by the hotel, a service turned off / back on)
    public static int StayNoticeCount(DB db, string email)
    {
        if (email == "")
        {
            return 0;
        }

        return UnseenOrders(db, email).Count() + UnseenProblems(db, email).Count() +
               db.GuestNotices.Count(n => n.GuestEmail == email && !n.Seen && n.About == "Service");
    }

    // Booking & Reservation, My bookings badge: rooms ("your room is ready", a booking cancelled by the hotel, a room type back)
    public static int BookingNoticeCount(DB db, string email)
    {
        if (email == "")
        {
            return 0;
        }

        return BookingLinks.ReadyNotices(db, email, Clock.Now).Count() +
               db.GuestNotices.Count(n => n.GuestEmail == email && !n.Seen && n.About != "Service");
    }

    // other orders of this service that still use up the limit
    public static List<ServiceOrder> OtherOrders(DB db, int serviceId, int? exceptOrderId)
    {
        return db.ServiceOrder
            .Where(o => o.ServiceId == serviceId && o.Status != "Cancelled" && o.Id != exceptOrderId)
            .ToList();
    }

    // ===================== guest change / cancel =====================

    // the guest can change or cancel only a Confirmed order before the cut-off
    public static bool GuestCanChange(ServiceOrder order, Service service, DateTime now)
    {
        return order.Status == "Confirmed" && now < order.ServiceTime.AddHours(-service.CutOffHours);
    }

    // ===================== Live Service Tracker (unique feature) =====================

    // when an order is normally finished
    public static DateTime EndTime(ServiceOrder order, Service service)
    {
        return order.ServiceTime.AddDays(order.Days - 1).AddMinutes(service.StandardMinutes);
    }

    // untracked services (breakfast, island tour) have no live stages,
    // they complete by themselves once their time has passed
    public static void AutoCompleteUntracked(DB db)
    {
        DateTime now = Clock.Now;

        var confirmed = db.ServiceOrder
            .Include(o => o.Service)
            .Where(o => o.Status == "Confirmed" && !o.Service.IsTracked)
            .ToList();

        bool changed = false;
        foreach (var order in confirmed)
        {
            DateTime end = EndTime(order, order.Service);
            if (now >= end)
            {
                order.Status = "Completed";
                order.StartedAt = order.ServiceTime;
                order.CompletedAt = end;
                changed = true;
            }
        }

        if (changed)
        {
            db.SaveChanges();
        }
    }

    // one row of the tracker: stage bar + estimated time
    public class Stage
    {
        public List<string> Steps { get; set; } = [];
        public int Current { get; set; }            // index in Steps
        public string Label { get; set; } = "";
        public string EtaText { get; set; } = "";
        public string? EtaKey { get; set; }        // translation key of EtaText's words (guest pages)
        public string EtaTime { get; set; } = "";   // the time part of EtaText
        public bool Closed { get; set; }            // completed or cancelled
        public bool Cancelled { get; set; }
    }

    // Figure 2.9: Confirmed -> service time, In Progress -> Preparing / On the way (start + standard time)
    public static Stage OrderStage(ServiceOrder order, Service service, DateTime now)
    {
        var stage = new Stage();

        if (service.IsTracked)
        {
            stage.Steps = ["Confirmed", "Preparing", "On the way", "Completed"];
        }
        else
        {
            stage.Steps = ["Confirmed", "Completed"];
        }

        if (order.Status == "Cancelled")
        {
            stage.Label = "Cancelled";
            stage.Cancelled = true;
            stage.Closed = true;
            stage.Current = -1;
            stage.EtaText = $"Cancelled {order.CancelledAt:d MMM, h:mm tt}";
            stage.EtaKey = "EtaCancelled";
            stage.EtaTime = $"{order.CancelledAt:d MMM, h:mm tt}";
        }
        else if (order.Status == "Completed")
        {
            stage.Label = "Completed";
            stage.Closed = true;
            stage.Current = stage.Steps.Count - 1;
            stage.EtaText = $"Done {order.CompletedAt:d MMM, h:mm tt}";
            stage.EtaKey = "EtaDone";
            stage.EtaTime = $"{order.CompletedAt:d MMM, h:mm tt}";
        }
        else if (order.Status == "In Progress" && order.StartedAt != null)
        {
            DateTime eta = order.StartedAt.Value.AddMinutes(service.StandardMinutes);
            double minutesSoFar = (now - order.StartedAt.Value).TotalMinutes;

            // housekeeper deliveries: "On the way" once the housekeeper taps "On my way"
            // supervisor services: the first half of the standard time is "Preparing", the rest "On the way"
            bool onTheWay;
            if (service.HandledBy == "Housekeeper")
            {
                onTheWay = order.OnTheWayAt != null;
            }
            else
            {
                onTheWay = minutesSoFar >= service.StandardMinutes / 2.0;
            }

            if (!onTheWay)
            {
                stage.Label = "Preparing";
                stage.Current = 1;
            }
            else
            {
                stage.Label = "On the way";
                stage.Current = 2;
            }

            stage.EtaText = now <= eta ? $"Expected around {eta:h:mm tt}" : $"Expected soon (planned {eta:h:mm tt})";
            stage.EtaKey = now <= eta ? "EtaAround" : "EtaSoon";
            stage.EtaTime = $"{eta:h:mm tt}";
        }
        else
        {
            stage.Label = "Confirmed";
            stage.Current = 0;
            stage.EtaText = service.IsTracked
                ? $"Scheduled for {order.ServiceTime:ddd d MMM, h:mm tt}"
                : $"{order.ServiceTime:ddd d MMM, h:mm tt} · show your receipt";
            stage.EtaKey = service.IsTracked ? "EtaScheduled" : "EtaReceipt";
            stage.EtaTime = $"{order.ServiceTime:ddd d MMM, h:mm tt}";
        }

        return stage;
    }

    // guest problem report in the tracker
    public static Stage ProblemStage(MaintenanceRequest request)
    {
        var stage = new Stage
        {
            Steps = ["Received", "Assigned", "Being fixed", "Fixed"]
        };

        if (request.Status == "Cancelled")
        {
            stage.Label = "Cancelled";
            stage.Cancelled = true;
            stage.Closed = true;
            stage.Current = -1;
            stage.EtaText = request.CancelReason ?? "";
        }
        else if (request.Status == "Completed")
        {
            stage.Label = "Fixed";
            stage.Closed = true;
            stage.Current = 3;
            stage.EtaText = $"Fixed {request.CompletedAt:d MMM, h:mm tt}";
            stage.EtaKey = "EtaFixed";
            stage.EtaTime = $"{request.CompletedAt:d MMM, h:mm tt}";
        }
        else
        {
            if (request.Status == "In Progress")
            {
                stage.Label = "Being fixed";
                stage.Current = 2;
            }
            else if (request.Status == "Assigned")
            {
                stage.Label = "Assigned";
                stage.Current = 1;
            }
            else
            {
                stage.Label = "Received";
                stage.Current = 0;
            }
            stage.EtaText = $"Expected by {request.ReadyBy:h:mm tt}";
            stage.EtaKey = "EtaBy";
            stage.EtaTime = $"{request.ReadyBy:h:mm tt}";
        }

        return stage;
    }

    // ===================== simulated card payment =====================

    // checks the card and gives back the card type + last 4 digits (null = card is fine)
    public static string? CheckCard(string? number, string? expiry, string? cvv, out string cardType, out string last4)
    {
        cardType = "";
        last4 = "";

        // keep only the digits ("4111 1111 1111 1111" -> "4111111111111111")
        string digits = new string((number ?? "").Where(char.IsDigit).ToArray());

        if (digits.Length != 16)
        {
            return "Card number must have 16 digits.";
        }

        // Visa starts with 4, MasterCard with 51-55 or 2221-2720
        int first2 = int.Parse(digits.Substring(0, 2));
        int first4 = int.Parse(digits.Substring(0, 4));

        if (digits[0] == '4')
        {
            cardType = "Visa";
        }
        else if ((first2 >= 51 && first2 <= 55) || (first4 >= 2221 && first4 <= 2720))
        {
            cardType = "MasterCard";
        }
        else
        {
            return "Only Visa or MasterCard are accepted.";
        }

        if (!PassesLuhn(digits))
        {
            return "Card number is not valid.";
        }

        // expiry MM/YY, the card works until the end of that month
        string exp = (expiry ?? "").Trim();
        if (exp.Length != 5 || exp[2] != '/' ||
            !int.TryParse(exp.Substring(0, 2), out int month) ||
            !int.TryParse(exp.Substring(3, 2), out int year) ||
            month < 1 || month > 12)
        {
            return "Expiry date must be MM/YY.";
        }

        DateTime endOfMonth = new DateTime(2000 + year, month, 1).AddMonths(1);
        if (endOfMonth <= Clock.Today)
        {
            return "This card has expired.";
        }

        string code = (cvv ?? "").Trim();
        if (code.Length != 3 || !code.All(char.IsDigit))
        {
            return "CVV must be 3 digits.";
        }

        last4 = digits.Substring(12, 4);
        return null;
    }

    // Luhn check: double every second digit from the right, the total must end in 0
    private static bool PassesLuhn(string digits)
    {
        int sum = 0;
        bool doubleIt = false;

        for (int i = digits.Length - 1; i >= 0; i--)
        {
            int n = digits[i] - '0';
            if (doubleIt)
            {
                n *= 2;
                if (n > 9) n -= 9;
            }
            sum += n;
            doubleIt = !doubleIt;
        }

        return sum % 10 == 0;
    }
}

// one time in the time dropdown
public class SlotInfo
{
    public string Slot { get; set; } = "";      // 07:30
    public string Label { get; set; } = "";     // 7:30 AM
    public string? Reason { get; set; }         // why it is full / too late (null = free)
}
