using Microsoft.EntityFrameworkCore;
using System.Data;
using VIER.Models;

namespace VIER;

// a rule was broken while saving a booking (the message is shown to the guest)
public class BookingException(string message) : Exception(message);

// Booking & Reservation (guest side) + Room & Inventory rules
// (same rules as the module's own project: half-open dates, the price is copied onto the booking,
//  one reservation per room, one writer at a time while checking availability)
public static class BookingRules
{
    // hotel times (bookings only store the dates)
    public const int CheckInHour = DbBookingLookup.CheckInHour;    // 3:00 pm
    public const int CheckOutHour = DbBookingLookup.CheckOutHour;  // 11:00 am
    public const int MaxNights = 30;
    public const int MaxRoomsPerBooking = 5;
    public const int FreeCancelHours = 48;

    // the room number is only shown to the guest once they checked in (before that: the room type)
    public static bool ShowNumber(Reservation r)
    {
        return r.Status == ReservationStatus.CheckedIn || r.Status == ReservationStatus.CheckedOut;
    }

    // "Room 305" after check-in, "Deluxe Sea View" before
    public static string RoomText(Reservation r)
    {
        return ShowNumber(r) ? $"Room {r.Room.Number}" : r.Room.RoomType.Name;
    }

    // a reservation that still holds its room (not cancelled, not finished)
    public static bool HoldsRoom(ReservationStatus status)
    {
        return status == ReservationStatus.Confirmed || status == ReservationStatus.CheckedIn;
    }

    // RM shown on screen from cents, e.g. 38000 -> "RM 380.00"
    public static string Money(long cents)
    {
        return Helper.RM(cents / 100m);
    }

    public static DateTime CheckInTime(DateOnly date) => date.ToDateTime(new TimeOnly(CheckInHour, 0));
    public static DateTime CheckOutTime(DateOnly date) => date.ToDateTime(new TimeOnly(CheckOutHour, 0));

    // free cancellation ends 48 hours before 3:00 pm on the arrival day
    public static DateTime FreeCancelUntil(DateOnly checkIn) => CheckInTime(checkIn).AddHours(-FreeCancelHours);

    // ===================== search =====================

    // dates rules for a new booking (null = fine)
    public static string? CheckDates(DateOnly checkIn, DateOnly checkOut, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        int nights = checkOut.DayNumber - checkIn.DayNumber;

        if (checkOut <= checkIn)
        {
            return "Check-out must be after check-in.";
        }

        if (nights > MaxNights)
        {
            return "A stay can be 1 to 30 nights.";
        }

        if (checkIn < today)
        {
            return "Check-in can't be in the past.";
        }

        if (checkIn > today.AddYears(1))
        {
            return "Check-in can be up to 1 year ahead.";
        }

        if (checkIn == today && now.Hour >= CheckInHour)
        {
            return "Same-day booking closes at 3:00 pm.";
        }

        return null;
    }

    // rooms of this type that are free for every night of the stay
    // (dates are half-open: a guest leaving on the 12th and one arriving on the 12th don't clash)
    public static List<Room> FreeRooms(DB db, int typeId, DateOnly checkIn, DateOnly checkOut)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);

        return db.Rooms
            .Where(r => r.RoomTypeId == typeId && r.IsActive &&
                        // a room being repaired can't be given to a guest arriving today
                        !(checkIn == today && r.OperationalStatus == OperationalStatus.Maintenance) &&
                        !r.Reservations.Any(v => (v.Status == ReservationStatus.Confirmed || v.Status == ReservationStatus.CheckedIn) &&
                                                 v.CheckIn < checkOut && v.CheckOut > checkIn))
            .OrderBy(r => r.OperationalStatus)      // Ready rooms first
            .ThenBy(r => r.Number)
            .ToList();
    }

    // days in this range when no room of any type is free for that night (crossed out on the calendar)
    public static List<DateOnly> SoldOutDays(DB db, DateOnly from, DateOnly to)
    {
        int totalRooms = db.Rooms.Count(r => r.IsActive && r.RoomType.IsActive);

        // nights already taken, counted per day
        var taken = db.Reservations
            .Where(v => (v.Status == ReservationStatus.Confirmed || v.Status == ReservationStatus.CheckedIn) &&
                        v.CheckIn < to && v.CheckOut > from && v.Room.IsActive && v.Room.RoomType.IsActive)
            .Select(v => new { v.CheckIn, v.CheckOut })
            .ToList();

        List<DateOnly> soldOut = [];
        for (var day = from; day < to; day = day.AddDays(1))
        {
            int used = taken.Count(v => v.CheckIn <= day && v.CheckOut > day);
            if (used >= totalRooms)
            {
                soldOut.Add(day);
            }
        }

        return soldOut;
    }

    // ===================== cart =====================

    public static long RoomTotalCents(BookingCart cart, Dictionary<int, RoomType> types)
    {
        return cart.Rooms.Sum(r => types.TryGetValue(r.TypeId, out var t) ? t.NightlyRateCents * cart.Nights : 0);
    }

    public static decimal ExtraPrice(CartExtra e, Service s)
    {
        return s.Price * e.Quantity * e.Days;
    }

    // the stay of one cart room, so the service rules (time inside the stay, limits) can check an extra
    public static StayInfo CartStay(BookingCart cart, int roomIndex, RoomType type)
    {
        var room = cart.Rooms[roomIndex];

        return new StayInfo
        {
            ReservationId = 0,
            BookingRef = "",
            RoomNumber = "",
            RoomType = type.Name,
            Status = ReservationStatus.Confirmed,
            CheckIn = CheckInTime(cart.CheckIn!.Value),
            CheckOut = CheckOutTime(cart.CheckOut!.Value),
            Guests = room.Guests
        };
    }

    // checks one extra against the service rules (null = fine)
    // otherExtras = extras of the same service already in the cart, so the limits count them too
    public static string? CheckExtra(DB db, BookingCart cart, CartExtra extra, Service service, RoomType type,
                                     List<CartExtra> otherExtras, DateTime now)
    {
        var stay = CartStay(cart, extra.RoomIndex, type);

        var errors = ServiceRules.CheckInput(service, stay, extra.Quantity, extra.Days);
        if (errors.Count > 0)
        {
            return errors[0];
        }

        // orders already paid + the extras in this cart (as unsaved orders, so they use up the limit too)
        var others = ServiceRules.OtherOrders(db, service.Id, null);
        foreach (var e in otherExtras)
        {
            others.Add(new ServiceOrder { ServiceId = service.Id, ServiceTime = e.Time, Quantity = e.Quantity, Days = e.Days, Status = "Confirmed" });
        }

        return ServiceRules.CheckAvailability(service, stay, extra.Time, extra.Quantity, extra.Days, others, now);
    }

    // ===================== save a paid booking =====================

    // saves the whole booking in one go (rooms + invoices + card payments + extras)
    // returns the booking reference, or throws BookingException with a message for the guest
    public static string Create(DB db, Guest guest, BookingCart cart, string cardType, string last4,
                                string? specialRequest, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var checkIn = cart.CheckIn!.Value;
        var checkOut = cart.CheckOut!.Value;

        string? dateError = CheckDates(checkIn, checkOut, now);
        if (dateError != null)
        {
            throw new BookingException(dateError);
        }

        if (cart.Rooms.Count == 0)
        {
            throw new BookingException("Please choose at least one room.");
        }

        var types = db.RoomTypes.Where(t => t.IsActive).ToDictionary(t => t.Id);
        var services = db.Service.Where(s => s.IsActive).ToDictionary(s => s.Id);
        string cardText = $"{cardType} •••• {last4}";

        // Serializable + the hotel write lock: two guests can't take the last room at the same time
        using var transaction = db.Database.BeginTransaction(IsolationLevel.Serializable);
        db.LockHotelWrites().GetAwaiter().GetResult();

        string bookingRef = CodeMaker.Next(db, "BK");
        List<Reservation> saved = [];
        List<int> takenRoomIds = [];

        // 1) give every cart room a real free room of its type
        foreach (var line in cart.Rooms)
        {
            if (!types.TryGetValue(line.TypeId, out var type))
            {
                throw new BookingException("One of the room types is no longer available. Please choose again.");
            }

            if (line.Adults < 1 || line.Guests > type.Capacity)
            {
                throw new BookingException($"{type.Name} rooms take up to {type.Capacity} guests.");
            }

            var room = FreeRooms(db, type.Id, checkIn, checkOut).FirstOrDefault(r => !takenRoomIds.Contains(r.Id));
            if (room == null)
            {
                int left = FreeRooms(db, type.Id, checkIn, checkOut).Count;
                throw new BookingException($"Sorry, only {left} {type.Name} room(s) are left for these dates.");
            }
            takenRoomIds.Add(room.Id);

            long amount = type.NightlyRateCents * cart.Nights;

            var reservation = new Reservation
            {
                CustomerEmail = guest.Email,
                RoomId = room.Id,
                CheckIn = checkIn,
                CheckOut = checkOut,
                Guests = line.Guests,
                Children = line.Children,
                NightlyRateCents = type.NightlyRateCents,     // the price is copied, a later price change doesn't touch it
                Status = ReservationStatus.Confirmed,
                Channel = "Online",
                Notes = specialRequest?.Trim() ?? "",
                CreatedOn = today,
                BookingRef = bookingRef,
                ReadySeen = false,      // the guest gets "Your room is ready" on the arrival day
                Invoice = new Invoice
                {
                    CustomerEmail = guest.Email,
                    IssuedOn = today,
                    DueOn = checkOut,
                    RoomDescription = $"{type.Name} room {room.Number}",
                    Nights = cart.Nights,
                    NightlyRateCents = type.NightlyRateCents,
                    CheckIn = checkIn,
                    CheckOut = checkOut
                }
            };

            // paid in full by card when booking
            reservation.Invoice.Transactions.Add(new PaymentEntry
            {
                Kind = TransactionKind.Payment,
                AmountCents = amount,
                Method = PaymentMethod.Card,
                RecordedOn = today,
                Reference = cardText,
                Notes = "Paid online when booking."
            });
            reservation.Invoice.History.Add(new InvoiceEvent { RecordedOn = today, Description = $"Invoice created and paid online ({cardText})." });

            db.Reservations.Add(reservation);
            saved.Add(reservation);
        }

        db.SaveChanges();

        // 2) the extras, each for its own room (checked again: limits may have changed since they were added)
        List<(ServiceOrder Order, Service Service)> newOrders = [];
        string? firstCode = null;
        int count = 0;

        foreach (var extra in cart.Extras)
        {
            if (!services.TryGetValue(extra.ServiceId, out var service) || extra.RoomIndex >= saved.Count)
            {
                throw new BookingException("One of the extras is no longer available. Please remove it and try again.");
            }

            var reservation = saved[extra.RoomIndex];
            var type = types[cart.Rooms[extra.RoomIndex].TypeId];
            var before = cart.Extras.TakeWhile(e => e != extra).Where(e => e.ServiceId == service.Id).ToList();

            string? reason = CheckExtra(db, cart, extra, service, type, before, now);
            if (reason != null)
            {
                throw new BookingException($"{service.Name}: {reason}");
            }

            // order numbers in a row: SO-YYMMDD-014, -015 ...
            firstCode ??= CodeMaker.Next(db, "SO");
            string orderNo = CodeMaker.Add(firstCode, count++);

            var order = new ServiceOrder
            {
                OrderNo = orderNo,
                GuestEmail = guest.Email,
                ServiceId = service.Id,
                ReservationId = reservation.Id,
                BookingRef = bookingRef,
                RoomNumber = db.Rooms.Find(reservation.RoomId)!.Number,
                ServiceTime = extra.Time,
                Quantity = extra.Quantity,
                Days = extra.Days,
                UnitPrice = service.Price,
                TotalPaid = ExtraPrice(extra, service),
                CardType = cardType,
                CardLast4 = last4,
                Note = string.IsNullOrWhiteSpace(extra.Note) ? null : extra.Note.Trim(),
                Status = "Confirmed",
                PaidAt = now
            };

            db.ServiceOrder.Add(order);
            newOrders.Add((order, service));
        }

        db.Activity.Add(new ActivityEntry
        {
            Title = "Online booking",
            Detail = $"{bookingRef}: {saved.Count} room(s), {checkIn:d MMM} – {checkOut:d MMM yyyy}, {newOrders.Count} extra(s).",
            Actor = guest.Name
        });

        db.SaveChanges();
        transaction.Commit();

        // 3) extras handled by a housekeeper get their delivery task (same as ordering from the Services page)
        foreach (var (order, service) in newOrders)
        {
            if (service.HandledBy == "Housekeeper")
            {
                TaskDispatcher.CreateServiceTask(db, order, service);
            }
        }

        return bookingRef;
    }

    // ===================== room cards =====================

    // amenities text -> list, e.g. "King bed, Sea view" -> ["King bed", "Sea view"]
    public static List<string> AmenityList(string? amenities)
    {
        return (amenities ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }

    // a Boxicon for an amenity word (bx-check when nothing matches)
    public static string AmenityIcon(string amenity)
    {
        string a = amenity.ToLower();

        if (a.Contains("bedroom") || a.Contains("bed")) return "bx-bed";
        if (a.Contains("bath")) return "bx-bath";
        if (a.Contains("shower")) return "bx-shower";
        if (a.Contains("sea") || a.Contains("view")) return "bx-water";
        if (a.Contains("balcony")) return "bx-building-house";
        if (a.Contains("wi-fi") || a.Contains("wifi")) return "bx-wifi";
        if (a.Contains("tv")) return "bx-tv";
        if (a.Contains("coffee") || a.Contains("nespresso")) return "bx-coffee";
        if (a.Contains("minibar") || a.Contains("bar")) return "bx-drink";
        if (a.Contains("lounge") || a.Contains("living")) return "bx-chair";
        if (a.Contains("butler")) return "bx-user-voice";
        if (a.Contains("daybed") || a.Contains("sofa")) return "bx-couch";

        return "bx-check";
    }
}
