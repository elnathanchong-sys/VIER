using Microsoft.EntityFrameworkCore;
using VIER.Models;

namespace VIER;

// ===================== Booking & Reservation: what happens around a stay =====================
// online check-in / check-out, cancelling a booking, and the clean-up of the work linked to a stay
// (extras, delivery tasks, cleaning). The front desk can call the same methods.
public static class BookingLinks
{
    // ===================== check-in =====================

    // null = the guest can check in now, otherwise the reason (shown under the room)
    // empty text = nothing to show (e.g. already checked in or cancelled)
    public static string? CheckInBlock(DB db, Reservation r, DateTime now)
    {
        if (r.Status != ReservationStatus.Confirmed)
        {
            return "";
        }

        var today = DateOnly.FromDateTime(now);
        var opens = BookingRules.CheckInTime(r.CheckIn);

        if (today < r.CheckIn)
        {
            return $"Online check-in opens at 3:00 pm on {r.CheckIn:ddd d MMM}.";
        }

        if (now < opens)
        {
            return "Online check-in opens at 3:00 pm today.";
        }

        // too late: the stay is over (step 6 marks it as no-show)
        if (now >= BookingRules.CheckOutTime(r.CheckOut))
        {
            return "";
        }

        string number = r.Room.Number;

        if (!r.Room.IsActive || r.Room.OperationalStatus == OperationalStatus.Maintenance)
        {
            return "Your room needs a little more work first. The front desk will contact you, or move you to another room.";
        }

        // the last guest of this room hasn't left yet
        bool lastGuestStill = db.Reservations.Any(x => x.RoomId == r.RoomId && x.Id != r.Id && x.Status == ReservationStatus.CheckedIn);

        if (r.Room.OperationalStatus == OperationalStatus.Cleaning || lastGuestStill)
        {
            var clean = TaskDispatcher.OpenRoomClean(db, number);
            if (clean != null && clean.ReadyBy > now)
            {
                return $"Your room is being prepared – ready at about {clean.ReadyBy:h:mm tt}.";
            }
            return "Your room is being prepared – it will be ready shortly.";
        }

        return null;
    }

    // rooms of this guest that became ready today and the guest hasn't been told yet
    // (the red dot in the header and the "Your room is ready" box)
    public static IQueryable<Reservation> ReadyNotices(DB db, string email, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        bool open = now.Hour >= BookingRules.CheckInHour;

        return db.Reservations
            .Include(r => r.Room)
            .Where(r => open && r.CustomerEmail == email && !r.ReadySeen &&
                        r.Status == ReservationStatus.Confirmed && r.CheckIn == today &&
                        r.Room.IsActive && r.Room.OperationalStatus == OperationalStatus.Ready &&
                        !db.Reservations.Any(x => x.RoomId == r.RoomId && x.Id != r.Id && x.Status == ReservationStatus.CheckedIn));
    }

    // the guest checks in online (the room must be Ready)
    public static void CheckIn(DB db, Reservation r, Guest guest, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);

        r.Status = ReservationStatus.CheckedIn;
        r.CheckedInAt = now;
        r.ReadySeen = true;
        r.Version = Guid.NewGuid();

        if (r.Invoice != null)
        {
            r.Invoice.History.Add(new InvoiceEvent { RecordedOn = today, Description = $"Checked in online, room {r.Room.Number}." });
        }

        db.Activity.Add(new ActivityEntry
        {
            Title = "Online check-in",
            Detail = $"{guest.Name} checked in to room {r.Room.Number} ({r.BookingRef ?? r.Code}).",
            Actor = guest.Name
        });

        db.SaveChanges();
    }

    // ===================== check-out =====================

    // what is still owed for this room (front-desk charges added after booking, or a front-desk booking not paid yet)
    public static decimal Balance(Reservation r)
    {
        if (r.Invoice == null)
        {
            return 0;
        }

        decimal paid = (BookingDetailsVM.PaidCents(r.Invoice) - BookingDetailsVM.RefundedCents(r.Invoice)) / 100m;
        return BookingDetailsVM.RoomCharge(r) - paid;
    }

    // the guest checks out (early is fine, unused nights are not refunded)
    // email = who did it (the guest or a staff member), actor = their name for the activity log
    public static void CheckOut(DB db, Reservation r, string email, string actor, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);

        r.Status = ReservationStatus.CheckedOut;
        r.ActualCheckOut = today;
        r.Version = Guid.NewGuid();

        if (r.Invoice != null)
        {
            r.Invoice.History.Add(new InvoiceEvent { RecordedOn = today, Description = $"Checked out, room {r.Room.Number}." });
        }

        db.Activity.Add(new ActivityEntry
        {
            Title = "Check-out",
            Detail = $"Room {r.Room.Number} ({r.BookingRef ?? r.Code}) checked out.",
            Actor = actor
        });

        db.SaveChanges();

        AfterCheckOut(db, r, email, now);
    }

    // after any check-out (online, front desk or the automatic 11:00 am one):
    // extras that haven't started are cancelled (refunded if the service is refundable),
    // today's daily clean is cancelled, and the room gets a checkout clean (-> Cleaning)
    public static void AfterCheckOut(DB db, Reservation r, string byEmail, DateTime now)
    {
        CancelExtras(db, [r.Id], "Guest checked out", byEmail, false, now);

        var dailies = db.HousekeepingTask
            .Where(t => t.RoomNumber == r.Room.Number && t.TaskType == "Daily Service" &&
                        (t.Status == "Queued" || t.Status == "Assigned"))
            .ToList();
        foreach (var t in dailies)
        {
            t.Status = "Cancelled";
            t.CancelReason = "Guest checked out";
            t.CancelledAt = now;
        }
        db.SaveChanges();

        TaskDispatcher.CreateCheckoutClean(db, r.Room.Number);
        TaskDispatcher.AssignHousekeeping(db);
    }

    // ===================== cancel a booking =====================

    // null = the whole booking can be cancelled now, otherwise why not
    public static string? CancelBlock(List<Reservation> rooms, DateTime now)
    {
        // front-desk bookings are changed at the front desk
        if (rooms[0].BookingRef == null)
        {
            return "This booking was made at the front desk. Please contact them to cancel.";
        }

        if (rooms.Any(r => r.Status != ReservationStatus.Confirmed))
        {
            return "This booking can't be cancelled online any more. Please contact the front desk.";
        }

        if (now >= BookingRules.CheckInTime(rooms[0].CheckIn))
        {
            return "Online cancellation closes at 3:00 pm on the arrival day. Please contact the front desk.";
        }

        return null;
    }

    // money the guest gets back if they cancel now
    // free window: everything; after it: only extras of refundable services
    public static decimal CancelRefund(List<Reservation> rooms, List<ServiceOrder> extras, DateTime now)
    {
        bool free = now <= BookingRules.FreeCancelUntil(rooms[0].CheckIn);
        decimal total = 0;

        if (free)
        {
            total += rooms.Where(r => r.Invoice != null)
                          .Sum(r => (BookingDetailsVM.PaidCents(r.Invoice) - BookingDetailsVM.RefundedCents(r.Invoice)) / 100m);
        }

        total += extras.Where(o => o.Status == "Confirmed" && (free || o.Service.IsRefundable)).Sum(o => o.TotalPaid);
        return total;
    }

    // cancels every room of the booking (refund rules as above)
    public static void Cancel(DB db, List<Reservation> rooms, Guest guest, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        bool free = now <= BookingRules.FreeCancelUntil(rooms[0].CheckIn);

        foreach (var r in rooms)
        {
            r.Status = ReservationStatus.Cancelled;
            r.Version = Guid.NewGuid();

            var inv = r.Invoice;
            if (inv == null)
            {
                continue;
            }

            inv.IsCancelled = true;
            inv.Version = Guid.NewGuid();

            long back = BookingDetailsVM.PaidCents(inv) - BookingDetailsVM.RefundedCents(inv);
            var payment = inv.Transactions.FirstOrDefault(t => t.Kind == TransactionKind.Payment);

            if (free && back > 0)
            {
                // the refund goes back to the same card
                inv.Transactions.Add(new PaymentEntry
                {
                    Kind = TransactionKind.Refund,
                    AmountCents = back,
                    Method = payment?.Method ?? PaymentMethod.Card,
                    RecordedOn = today,
                    Reference = payment?.Reference ?? "",
                    Notes = "Free cancellation (online).",
                    OriginalPaymentId = payment?.Id
                });
                inv.History.Add(new InvoiceEvent { RecordedOn = today, Description = $"Cancelled online by the guest, {BookingRules.Money(back)} refunded." });
            }
            else
            {
                inv.History.Add(new InvoiceEvent { RecordedOn = today, Description = "Cancelled online by the guest after the free cancellation time, no refund." });
            }
        }

        string code = rooms[0].BookingRef ?? rooms[0].Code;
        db.Activity.Add(new ActivityEntry
        {
            Title = "Booking cancelled",
            Detail = $"{code}: {rooms.Count} room(s) cancelled online{(free ? ", full refund" : ", no room refund")}.",
            Actor = guest.Name
        });

        db.SaveChanges();

        CancelExtras(db, rooms.Select(r => r.Id).ToList(), "Booking cancelled", guest.Email, free, now);
        TaskDispatcher.AssignHousekeeping(db);
    }

    // ===================== automatic jobs (step 6) =====================
    // run every few minutes by AutoJobs (and once when the website starts)

    public static void RunAuto(DB db, DateTime now)
    {
        AutoCheckOut(db, now);
        MarkNoShows(db, now);
        FixTodaysArrivals(db, now);
    }

    // 11:00 am on the departure day: guests still checked in are checked out
    // (the room gets a checkout clean; a bill that isn't settled stays on the invoice for the front desk)
    public static int AutoCheckOut(DB db, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var late = db.Reservations
            .Include(r => r.Room)
            .Include(r => r.Invoice)
            .Where(r => r.Status == ReservationStatus.CheckedIn && r.CheckOut <= today)
            .ToList()
            .Where(r => now >= BookingRules.CheckOutTime(r.CheckOut))
            .ToList();

        foreach (var r in late)
        {
            // the guest's own email: extras after check-out time just end, no "the hotel cancelled" notice
            CheckOut(db, r, r.CustomerEmail, "System (11:00 am check-out)", now);
        }

        return late.Count;
    }

    // a guest who never checked in by the end of the stay is a no-show
    // (rooms are not refunded; extras are cancelled and refunded if the service is refundable)
    public static int MarkNoShows(DB db, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var missed = db.Reservations
            .Include(r => r.Room)
            .Include(r => r.Invoice)
            .Where(r => r.Status == ReservationStatus.Confirmed && r.CheckOut <= today)
            .ToList()
            .Where(r => now >= BookingRules.CheckOutTime(r.CheckOut))
            .ToList();

        foreach (var r in missed)
        {
            r.Status = ReservationStatus.NoShow;
            r.Version = Guid.NewGuid();

            if (r.Invoice != null)
            {
                r.Invoice.History.Add(new InvoiceEvent { RecordedOn = today, Description = "No-show: the guest never checked in." });
            }

            db.Activity.Add(new ActivityEntry
            {
                Title = "No-show",
                Detail = $"{r.BookingRef ?? r.Code}: room {r.Room.Number} was never checked in.",
                Actor = "System"
            });
        }

        db.SaveChanges();

        if (missed.Count > 0)
        {
            // null = cancelled by the hotel, so the guest sees the notice on My Stay
            CancelExtras(db, missed.Select(r => r.Id).ToList(), "No-show", null, false, now);
            TaskDispatcher.AssignHousekeeping(db);
        }

        return missed.Count;
    }

    // guests arriving today whose room is being repaired get another room before they come
    public static void FixTodaysArrivals(DB db, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var arrivals = db.Reservations
            .Include(r => r.Room)
            .Include(r => r.Invoice)
            .Where(r => r.Status == ReservationStatus.Confirmed && r.CheckIn == today &&
                        (r.Room.OperationalStatus == OperationalStatus.Maintenance || !r.Room.IsActive))
            .ToList();

        foreach (var r in arrivals)
        {
            FixRoomForArrival(db, r, now);
        }
    }

    // ===================== repair clash: move a booking to another room =====================

    // a repair was opened in this room: move the bookings that arrive before it is fixed
    // (later bookings stay; on their arrival day they are moved if the room is still broken)
    public static void MoveOffRoom(DB db, string roomNumber, DateTime fixedBy, DateTime now)
    {
        var bookings = db.Reservations
            .Include(r => r.Room)
            .Include(r => r.Invoice)
            .Where(r => r.Room.Number == roomNumber && r.Status == ReservationStatus.Confirmed)
            .ToList()
            .Where(r => BookingRules.CheckInTime(r.CheckIn) < fixedBy && BookingRules.CheckOutTime(r.CheckOut) > now)
            .ToList();

        foreach (var r in bookings)
        {
            MoveReservation(db, r, $"room {roomNumber} is being repaired");
        }
    }

    // arriving today (or already arrival time) in a room that is being repaired or was taken out of use:
    // give the guest another free room before they check in
    public static void FixRoomForArrival(DB db, Reservation r, DateTime now)
    {
        if (r.Status != ReservationStatus.Confirmed || r.CheckIn > DateOnly.FromDateTime(now))
        {
            return;
        }

        if (r.Room.OperationalStatus == OperationalStatus.Maintenance || !r.Room.IsActive)
        {
            MoveReservation(db, r, $"room {r.Room.Number} is being repaired");
        }
    }

    // moves one booking to a free room: same type first, then a higher type at no extra cost
    // (the guest keeps the price they paid). Nothing free: the front desk sees it on the Rooms page.
    // returns true if the booking was moved
    public static bool MoveReservation(DB db, Reservation r, string why)
    {
        var oldRoom = r.Room;
        var oldType = db.RoomTypes.Find(oldRoom.RoomTypeId)!;

        // free rooms that are not being repaired (Ready ones first)
        Room? PickFree(int typeId)
        {
            return BookingRules.FreeRooms(db, typeId, r.CheckIn, r.CheckOut)
                .FirstOrDefault(x => x.Id != oldRoom.Id && x.OperationalStatus != OperationalStatus.Maintenance);
        }

        var newRoom = PickFree(oldType.Id);
        bool upgrade = false;

        if (newRoom == null)
        {
            // free upgrade: the next dearer types that still fit the guests
            var higher = db.RoomTypes
                .Where(t => t.IsActive && t.NightlyRateCents > oldType.NightlyRateCents && t.Capacity >= r.Guests)
                .OrderBy(t => t.NightlyRateCents)
                .ToList();

            foreach (var t in higher)
            {
                newRoom = PickFree(t.Id);
                if (newRoom != null)
                {
                    upgrade = true;
                    break;
                }
            }
        }

        if (newRoom == null)
        {
            return false;   // shown to the front desk as "needs a room" on the Rooms page
        }

        var newType = db.RoomTypes.Find(newRoom.RoomTypeId)!;
        var today = DateOnly.FromDateTime(Clock.Now);

        r.Room = newRoom;
        r.RoomId = newRoom.Id;
        r.Version = Guid.NewGuid();

        if (r.Invoice != null)
        {
            // the price stays the same, only the room changes
            r.Invoice.RoomDescription = $"{newType.Name} room {newRoom.Number}";
            r.Invoice.History.Add(new InvoiceEvent
            {
                RecordedOn = today,
                Description = $"Moved from room {oldRoom.Number} to {newRoom.Number}" + (upgrade ? $" (free upgrade to {newType.Name})" : "") + $" because {why}."
            });
        }

        db.Activity.Add(new ActivityEntry
        {
            Title = upgrade ? "Booking moved (free upgrade)" : "Booking moved",
            Detail = $"{r.BookingRef ?? r.Code}: room {oldRoom.Number} → {newRoom.Number} ({newType.Name}) because {why}.",
            Actor = "System"
        });

        db.SaveChanges();

        MoveExtrasToRoom(db, r.Id, newRoom.Number);
        return true;
    }

    // the extras (and their waiting delivery tasks) follow the booking to its new room
    public static void MoveExtrasToRoom(DB db, int reservationId, string newRoomNumber)
    {
        var orders = db.ServiceOrder
            .Where(o => o.ReservationId == reservationId && (o.Status == "Confirmed" || o.Status == "In Progress"))
            .ToList();

        foreach (var o in orders)
        {
            o.RoomNumber = newRoomNumber;

            var task = db.HousekeepingTask.FirstOrDefault(t => t.ServiceOrderId == o.Id && t.Status != "Completed" && t.Status != "Cancelled");
            if (task != null)
            {
                task.RoomNumber = newRoomNumber;
            }
        }

        db.SaveChanges();
    }

    // bookings that are stuck in a room under repair (nothing free to move them to):
    // arriving today or tomorrow, shown to the front desk on the Rooms page
    public static List<Reservation> NeedsRoom(DB db, DateTime now)
    {
        var soon = DateOnly.FromDateTime(now).AddDays(1);
        return db.Reservations
            .Include(r => r.Room).ThenInclude(m => m.RoomType)
            .Where(r => r.Status == ReservationStatus.Confirmed && r.CheckIn <= soon &&
                        (r.Room.OperationalStatus == OperationalStatus.Maintenance || !r.Room.IsActive))
            .OrderBy(r => r.CheckIn)
            .ToList();
    }

    // ===================== guest notices =====================

    // one notice for one guest (shown with the red dot until "Got it")
    public static void Notify(DB db, string email, string kind, string about, int aboutId, string name,
                              string? codes = null, string? dates = null, decimal refund = 0, string? link = null)
    {
        db.GuestNotices.Add(new GuestNotice
        {
            GuestEmail = email,
            Kind = kind,
            About = about,
            AboutId = aboutId,
            Name = name,
            Codes = codes,
            Dates = dates,
            Refund = refund,
            Link = link,
            CreatedAt = Clock.Now
        });
    }

    // guests whose LAST notice about this service / room type says "Cancelled" (they get the "it's back" notice)
    private static List<string> CancelledFor(DB db, string about, int aboutId)
    {
        return db.GuestNotices
            .Where(n => n.About == about && n.AboutId == aboutId)
            .ToList()
            .GroupBy(n => n.GuestEmail)
            .Select(g => g.OrderByDescending(n => n.Id).First())
            .Where(n => n.Kind == "Cancelled")
            .Select(n => n.GuestEmail)
            .ToList();
    }

    // ===================== a service turned off / on (Additional Services admin) =====================

    // turned off: every order that hasn't started is cancelled with a full refund, one notice per guest
    // returns (orders cancelled, guests told)
    public static (int Orders, int Guests) ServiceTurnedOff(DB db, Service service, string byEmail, DateTime now)
    {
        var orders = db.ServiceOrder
            .Where(o => o.ServiceId == service.Id && o.Status == "Confirmed")
            .ToList();

        string reason = $"{service.Name} is no longer offered by the hotel";
        foreach (var o in orders)
        {
            o.Status = "Cancelled";
            o.CancelledAt = now;
            o.CancelReason = reason;
            o.CancelledByEmail = byEmail;
            o.RefundAmount = o.TotalPaid;
            o.RefundedAt = now;
            o.CancelSeen = true;          // the guest gets the notice below instead
            CancelLinkedTask(db, o, $"{reason} ({o.OrderNo})");
        }

        foreach (var g in orders.GroupBy(o => o.GuestEmail))
        {
            string codes = string.Join(", ", g.Select(o => o.OrderNo));
            if (codes.Length > 200) codes = codes[..196] + " ...";
            Notify(db, g.Key, "Cancelled", "Service", service.Id, service.Name, codes, refund: g.Sum(o => o.TotalPaid));
        }

        db.SaveChanges();
        TaskDispatcher.AssignHousekeeping(db);
        return (orders.Count, orders.Select(o => o.GuestEmail).Distinct().Count());
    }

    // turned on again: guests it was cancelled for (who still have a stay) can order it again
    public static int ServiceTurnedOn(DB db, Service service)
    {
        var today = DateOnly.FromDateTime(Clock.Now);
        var guests = CancelledFor(db, "Service", service.Id)
            .Where(email => db.Reservations.Any(r => r.CustomerEmail == email && r.CheckOut >= today &&
                                                     (r.Status == ReservationStatus.Confirmed || r.Status == ReservationStatus.CheckedIn)))
            .ToList();

        foreach (var email in guests)
        {
            Notify(db, email, "Back", "Service", service.Id, service.Name, link: $"/Order/Create/{service.Id}");
        }

        db.SaveChanges();
        return guests.Count;
    }

    // ===================== a room / room type turned off / on (Room & Inventory admin) =====================

    // the hotel cancels one room of a booking: full refund of the room and its extras (the caller sends the notice)
    // returns the money refunded
    public static decimal CancelByHotel(DB db, Reservation r, string reason, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        decimal back = 0;

        r.Status = ReservationStatus.Cancelled;
        r.Version = Guid.NewGuid();

        var inv = r.Invoice;
        if (inv != null)
        {
            long cents = BookingDetailsVM.PaidCents(inv) - BookingDetailsVM.RefundedCents(inv);
            var payment = inv.Transactions.FirstOrDefault(t => t.Kind == TransactionKind.Payment);

            inv.IsCancelled = true;
            inv.Version = Guid.NewGuid();
            if (cents > 0)
            {
                inv.Transactions.Add(new PaymentEntry
                {
                    Kind = TransactionKind.Refund,
                    AmountCents = cents,
                    Method = payment?.Method ?? PaymentMethod.Card,
                    RecordedOn = today,
                    Reference = payment?.Reference ?? "",
                    Notes = "Cancelled by the hotel.",
                    OriginalPaymentId = payment?.Id
                });
                back += cents / 100m;
            }
            inv.History.Add(new InvoiceEvent { RecordedOn = today, Description = $"Cancelled by the hotel: {reason}. Full refund." });
        }

        db.Activity.Add(new ActivityEntry
        {
            Title = "Booking cancelled by the hotel",
            Detail = $"{r.BookingRef ?? r.Code}: room {r.Room.Number} cancelled because {reason}.",
            Actor = "System"
        });
        db.SaveChanges();

        // its extras: all refunded, and no separate "hotel cancelled" notice (the booking notice covers them)
        back += db.ServiceOrder.Where(o => o.ReservationId == r.Id && o.Status == "Confirmed").Sum(o => (decimal?)o.TotalPaid) ?? 0;
        CancelExtras(db, [r.Id], "Booking cancelled by the hotel", null, true, now);
        foreach (var o in db.ServiceOrder.Where(o => o.ReservationId == r.Id && o.Status == "Cancelled" && !o.CancelSeen).ToList())
        {
            o.CancelSeen = true;
        }
        db.SaveChanges();

        return back;
    }

    // upcoming bookings (not checked in yet) of these rooms, with what CancelByHotel / MoveReservation need
    private static List<Reservation> UpcomingIn(DB db, IQueryable<Reservation> query, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        return query
            .Include(r => r.Room).ThenInclude(m => m.RoomType)
            .Include(r => r.Invoice).ThenInclude(i => i!.Transactions)
            .Where(r => r.Status == ReservationStatus.Confirmed && r.CheckOut > today)
            .ToList();
    }

    // one notice per booking for the rooms the hotel cancelled
    private static void NotifyCancelled(DB db, List<(Reservation R, decimal Back)> done, string about, int aboutId)
    {
        foreach (var g in done.GroupBy(x => (x.R.CustomerEmail, Code: x.R.BookingRef ?? x.R.Code)))
        {
            var first = g.First().R;
            string types = string.Join(", ", g.Select(x => x.R.Room.RoomType.Name).Distinct());
            Notify(db, g.Key.CustomerEmail, "Cancelled", about, aboutId, types, g.Key.Code,
                   $"{first.CheckIn:d MMM} – {first.CheckOut:d MMM yyyy}", g.Sum(x => x.Back), "/Booking/Index");
        }
        db.SaveChanges();
    }

    // one room taken out of use: its upcoming bookings move to another free room (same type, else a free upgrade);
    // only if nothing is free the booking is cancelled with a full refund and the guest is told
    // returns (moved, cancelled)
    public static (int Moved, int Cancelled) RoomTurnedOff(DB db, Room room, DateTime now)
    {
        var list = UpcomingIn(db, db.Reservations.Where(r => r.RoomId == room.Id), now);
        List<(Reservation, decimal)> cancelled = [];
        int moved = 0;
        string why = $"room {room.Number} was taken out of use";

        foreach (var r in list)
        {
            if (MoveReservation(db, r, why))
            {
                moved++;
            }
            else
            {
                cancelled.Add((r, CancelByHotel(db, r, why, now)));
            }
        }

        NotifyCancelled(db, cancelled, "Booking", room.Id);
        TaskDispatcher.AssignHousekeeping(db);
        return (moved, cancelled.Count);
    }

    // a whole room type taken off the website: its upcoming bookings are cancelled (guests staying now stay)
    // returns (rooms cancelled, guests told)
    public static (int Rooms, int Guests) RoomTypeTurnedOff(DB db, RoomType type, DateTime now)
    {
        var list = UpcomingIn(db, db.Reservations.Where(r => r.Room.RoomTypeId == type.Id), now);
        string why = $"{type.Name} rooms are no longer available";

        List<(Reservation, decimal)> cancelled = [];
        foreach (var r in list)
        {
            cancelled.Add((r, CancelByHotel(db, r, why, now)));
        }

        NotifyCancelled(db, cancelled, "RoomType", type.Id);
        TaskDispatcher.AssignHousekeeping(db);
        return (cancelled.Count, list.Select(r => r.CustomerEmail).Distinct().Count());
    }

    // a room type back on the website: guests whose bookings were cancelled can book it again
    public static int RoomTypeTurnedOn(DB db, RoomType type)
    {
        var guests = CancelledFor(db, "RoomType", type.Id);
        foreach (var email in guests)
        {
            Notify(db, email, "Back", "RoomType", type.Id, type.Name, link: "/Booking/Index");
        }

        db.SaveChanges();
        return guests.Count;
    }

    // ===================== extras of a stay =====================

    // cancels the extras of these rooms that haven't started yet
    // refundAll = true: every one is refunded, false: only refundable services
    // byEmail = the guest (no "the hotel cancelled" notice) or a staff member (the guest gets the notice)
    public static void CancelExtras(DB db, List<int> reservationIds, string reason, string? byEmail, bool refundAll, DateTime now)
    {
        var orders = db.ServiceOrder
            .Include(o => o.Service)
            .Where(o => o.ReservationId != null && reservationIds.Contains(o.ReservationId.Value) && o.Status == "Confirmed")
            .ToList();

        foreach (var o in orders)
        {
            o.Status = "Cancelled";
            o.CancelledAt = now;
            o.CancelReason = reason;
            o.CancelledByEmail = byEmail;

            if (refundAll || o.Service.IsRefundable)
            {
                o.RefundAmount = o.TotalPaid;
                o.RefundedAt = now;
            }
            else
            {
                o.RefundAmount = 0;
            }

            CancelLinkedTask(db, o, $"{reason} ({o.OrderNo})");
        }

        db.SaveChanges();
    }

    // cancels the Service Delivery task of an order if it hasn't started
    public static void CancelLinkedTask(DB db, ServiceOrder order, string reason)
    {
        var task = db.HousekeepingTask.FirstOrDefault(t => t.ServiceOrderId == order.Id);
        if (task != null && TaskDispatcher.IsWaiting(task.Status))
        {
            task.Status = "Cancelled";
            task.CancelReason = reason;
            task.CancelledAt = Clock.Now;
        }
    }
}
