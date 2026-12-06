using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using VIER.Models;

namespace VIER.Services;

public sealed class HotelService(DB db, HotelClock clock, Helper helper)
{
    public IQueryable<Reservation> ReservationQuery(bool tracking = false)
    {
        var query = db.Reservations.Include(x => x.Customer).Include(x => x.Room).ThenInclude(x => x.RoomType)
            .Include(x => x.Invoice).ThenInclude(x => x.Transactions)
            .Include(x => x.Invoice).ThenInclude(x => x.Adjustments)
            .Include(x => x.Invoice).ThenInclude(x => x.History).AsSplitQuery();
        return tracking ? query : query.AsNoTracking();
    }
    public IQueryable<Invoice> InvoiceQuery(bool tracking = false)
    {
        var query = db.Invoices.Include(x => x.Customer).Include(x => x.Reservation).ThenInclude(x => x.Room).ThenInclude(x => x.RoomType)
            .Include(x => x.Transactions).Include(x => x.Adjustments).Include(x => x.History).AsSplitQuery();
        return tracking ? query : query.AsNoTracking();
    }
    public Task<List<Guest>> Customers() => db.Customers.AsNoTracking().OrderBy(x => x.Name).ToListAsync();
    public Task<List<Room>> Rooms() => db.Rooms.AsNoTracking().Include(x => x.RoomType).OrderBy(x => x.Floor).ThenBy(x => x.Number).ToListAsync();
    public Task<List<Reservation>> Reservations() => ReservationQuery().OrderByDescending(x => x.CheckIn).ThenByDescending(x => x.Id).ToListAsync();
    public Task<List<Invoice>> Invoices() => InvoiceQuery().OrderByDescending(x => x.IssuedOn).ThenByDescending(x => x.Id).ToListAsync();
    public Task<Reservation?> Reservation(int id) => ReservationQuery().SingleOrDefaultAsync(x => x.Id == id);
    public Task<Invoice?> Invoice(int id) => InvoiceQuery().SingleOrDefaultAsync(x => x.Id == id);
    public Task<List<ActivityEntry>> RecentActivity() => db.Activity.AsNoTracking().OrderByDescending(x => x.Id).Take(20).ToListAsync();
    public static bool IsOpen(ReservationStatus status) => status is ReservationStatus.Confirmed or ReservationStatus.CheckedIn;
    public static string RoomState(Room room, IEnumerable<Reservation> reservations) => !room.IsActive || !room.RoomType.IsActive ? "Inactive" : reservations.Any(x => x.RoomId == room.Id && x.Status == ReservationStatus.CheckedIn) ? "Occupied" : room.OperationalStatus == OperationalStatus.Ready ? "Available" : room.OperationalStatus.ToString();

    private static void Require(bool condition, string message) { if (!condition) throw new BusinessRuleException(message); }
    private static string Clean(string? value, int maximum) => (value ?? "").Trim() is var result && result.Length <= maximum ? result : throw new BusinessRuleException($"Text must not exceed {maximum} characters.");
    private static void CheckVersion(Guid stored, Guid supplied) => Require(stored == supplied, "This record was changed by another request. Reload it before editing.");
    private void Audit(string title, string detail, string actor) => db.Activity.Add(new() { Title = title, Detail = detail, Actor = Clean(actor, 120) });
    private void InvoiceAudit(Invoice invoice, string description) { invoice.Version = Guid.NewGuid(); invoice.History.Add(new() { RecordedOn = clock.Today, Description = description }); }

    private async Task<T> Write<T>(Func<Task<T>> action)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await db.LockHotelWrites();
        var result = await action();
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return result;
    }

    public Task<Guest> SaveCustomer(CustomerForm form, string actor) => Write(async () =>
    {
        string name = Clean(form.Name, 100), email = Clean(form.Email, 100);
        Require(name.Length > 0 && new EmailAddressAttribute().IsValid(email), "Enter a name and a valid email address.");
        bool creating = string.IsNullOrWhiteSpace(form.OriginalEmail);
        Guest customer;
        if (creating)
        {
            email = email.ToLowerInvariant();
            Require(!await db.User.AnyAsync(x => x.Email.ToLower() == email), "An account with this email already exists.");
            customer = new Guest
            {
                Email = email,
                // A walk-in profile has no shared or predictable login password.
                HashedPassword = helper.HashPassword(Convert.ToHexString(RandomNumberGenerator.GetBytes(32)))
            };
            db.Customers.Add(customer);
        }
        else
        {
            customer = await db.Customers.SingleOrDefaultAsync(x => x.Email == form.OriginalEmail)
                ?? throw new BusinessRuleException("Customer not found.");
            CheckVersion(customer.Version, form.Version);
            Require(customer.Email == email, "The account email cannot be changed here.");
        }
        customer.Name = name;
        customer.Phone = Clean(form.Phone, 20);
        customer.Country = Clean(form.Country, 60);
        customer.Notes = Clean(form.Notes, 1000);
        customer.IsVip = form.IsVip;
        customer.IsActive = form.IsActive;
        customer.Version = Guid.NewGuid();
        Audit(creating ? "Customer added" : "Customer updated", customer.Name, actor);
        return customer;
    });

    public Task<Room> ChangeRoomStatus(int id, OperationalStatus status, string actor) => Write(async () =>
    {
        Require(Enum.IsDefined(status), "Choose a valid room status.");
        var room = await db.Rooms.SingleOrDefaultAsync(x => x.Id == id) ?? throw new BusinessRuleException("Room not found.");
        Require(!await db.Reservations.AnyAsync(x => x.RoomId == id && x.Status == ReservationStatus.CheckedIn), "An occupied room cannot change housekeeping status.");
        Require(room.IsActive, "Activate the room in inventory before assigning work.");
        TaskDispatcher.RefreshRoomStatus(db, room.Number);
        if (room.OperationalStatus == status) return room;
        Require(room.OperationalStatus == OperationalStatus.Ready, "Complete or cancel the open cleaning or repair on its board first.");
        Require(room.Number.Length <= 6, "The room number is too long for a housekeeping or maintenance task.");
        if (status == OperationalStatus.Maintenance)
        {
            Require(!await db.Reservations.AnyAsync(x => x.RoomId == id && x.Status == ReservationStatus.Confirmed), "Reassign upcoming reservations before starting maintenance.");
            Require(TaskDispatcher.CreateMaintenanceRequest(db, room.Number, "Other", "Normal", $"Requested by {actor} at the front desk.", null, null) != null,
                "A maintenance request is already open.");
        }
        else if (status == OperationalStatus.Cleaning)
        {
            Require(TaskDispatcher.CreateCleaningTask(db, room.Number, "Deep Clean", "Normal", $"Requested by {actor} at the front desk.") != null,
                "A cleaning task is already open.");
        }
        Audit("Room status updated", $"Room {room.Number}: {status}", actor);
        return room;
    });

    public async Task<List<Room>> AvailableRooms(DateOnly start, DateOnly end, int ignoreId = 0)
    {
        if (end <= start) return [];
        return await AvailableRoomQuery(start, end, ignoreId).AsNoTracking().OrderBy(x => x.Floor).ThenBy(x => x.Number).ToListAsync();
    }

    private IQueryable<Room> AvailableRoomQuery(DateOnly start, DateOnly end, int ignoreId) =>
        db.Rooms.Include(r => r.RoomType).Where(r => r.IsActive && r.RoomType.IsActive &&
            r.OperationalStatus != OperationalStatus.Maintenance &&
            (start > clock.Today || r.OperationalStatus != OperationalStatus.Cleaning) &&
            !r.Reservations.Any(b => b.Id != ignoreId &&
                (b.Status == ReservationStatus.Confirmed || b.Status == ReservationStatus.CheckedIn) &&
                b.CheckIn < end && b.CheckOut > start));

    private async Task<Reservation> ReservationForUpdate(int id)
    {
        var reservation = await ReservationQuery(true).SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new BusinessRuleException("Reservation not found.");
        Require(reservation.Invoice is not null, "Missing invoice. Review the billing record before changing this reservation.");
        return reservation;
    }

    public Task<Reservation> SaveReservation(ReservationForm form, string actor) => Write(async () =>
    {
        Require(form.CheckIn >= clock.Today && form.CheckOut > form.CheckIn && form.CheckOut.DayNumber - form.CheckIn.DayNumber <= 365, "Choose an arrival on or after the hotel date and a stay of 1–365 nights.");
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Email == form.CustomerEmail && x.IsActive)
            ?? throw new BusinessRuleException("Choose an active customer.");
        var room = await AvailableRoomQuery(form.CheckIn, form.CheckOut, form.Id).SingleOrDefaultAsync(x => x.Id == form.RoomId)
            ?? throw new BusinessRuleException("This room is unavailable. Check availability again.");
        Require(form.Guests >= 1 && form.Guests <= room.RoomType.Capacity, $"Room {room.Number} accommodates 1–{room.RoomType.Capacity} guests.");
        Require(form.Children >= 0 && form.Children < form.Guests, "Include at least one adult in the guest count.");
        var reservation = form.Id == 0 ? new Reservation { CreatedOn = clock.Today, Status = ReservationStatus.Confirmed } : await ReservationForUpdate(form.Id);
        bool moving = form.Id != 0 && reservation.RoomId != room.Id;
        long rate = form.Id != 0 && reservation.Room.RoomTypeId == room.RoomTypeId
            ? reservation.NightlyRateCents : room.RoomType.NightlyRateCents;
        if (form.Id != 0)
        {
            CheckVersion(reservation.Version, form.Version);
            Require(reservation.Status == ReservationStatus.Confirmed, "Only upcoming reservations can be edited.");
            bool changingGuest = reservation.CustomerEmail != customer.Email;
            bool changingDates = reservation.CheckIn != form.CheckIn || reservation.CheckOut != form.CheckOut;
            Require(!changingGuest || (reservation.BookingRef == null && reservation.Invoice.Transactions.Count == 0),
                "Keep the original guest on an online booking or a reservation with payment history.");
            if (changingDates && reservation.BookingRef != null)
                Require(!await db.Reservations.AnyAsync(r => r.BookingRef == reservation.BookingRef && r.Id != reservation.Id),
                    "Dates must stay together for all rooms in a group booking.");
            if (changingGuest || changingDates)
                Require(!await db.ServiceOrder.AnyAsync(o => o.ReservationId == reservation.Id && (changingGuest || o.Status != "Cancelled")),
                    "This change would separate the stay from its linked services.");
            Require(checked((form.CheckOut.DayNumber - form.CheckIn.DayNumber) * rate) + reservation.Invoice.Adjustments.Sum(x => x.AmountCents) >= 0, "Existing discounts exceed the revised room charge. Add a correcting charge first.");
            InvoiceAudit(reservation.Invoice, $"Reservation edited. Previous room: {reservation.Invoice.RoomDescription}; {reservation.Invoice.Nights} nights at {BillingRules.Money(reservation.Invoice.NightlyRateCents)}.");
        }
        else db.Reservations.Add(reservation);
        if (moving || reservation.CheckIn != form.CheckIn) reservation.ReadySeen = false;
        reservation.Customer = customer; reservation.CustomerEmail = customer.Email;
        reservation.Room = room; reservation.RoomId = room.Id;
        reservation.CheckIn = form.CheckIn; reservation.CheckOut = form.CheckOut;
        reservation.Guests = form.Guests; reservation.Children = form.Children;
        reservation.NightlyRateCents = rate; reservation.Notes = Clean(form.Notes, 1000); reservation.Version = Guid.NewGuid();
        if (form.Id == 0)
        {
            reservation.Invoice = new Invoice { Customer = customer, IssuedOn = clock.Today };
            InvoiceAudit(reservation.Invoice, "Invoice created with reservation.");
        }
        var invoice = reservation.Invoice;
        invoice.Customer = customer; invoice.CustomerEmail = customer.Email;
        invoice.DueOn = reservation.CheckOut; invoice.CheckIn = reservation.CheckIn; invoice.CheckOut = reservation.CheckOut;
        invoice.RoomDescription = $"{room.RoomType.Name} room {room.Number}"; invoice.Nights = reservation.Nights; invoice.NightlyRateCents = rate;
        if (moving) BookingLinks.MoveExtrasToRoom(db, reservation.Id, room.Number);
        Audit(form.Id == 0 ? "Reservation created" : "Reservation updated", $"{customer.Name} · Room {room.Number}", actor);
        return reservation;
    });

    public Task<Reservation> CheckIn(int id, string actor) => Write(async () =>
    {
        var reservation = await ReservationForUpdate(id);
        Require(reservation.Status == ReservationStatus.Confirmed, "Only confirmed reservations can be checked in.");
        Require(reservation.CheckIn <= clock.Today && reservation.CheckOut > clock.Today, "This reservation is outside its check-in window.");
        Require(reservation.Room.IsActive && reservation.Room.RoomType.IsActive && reservation.Room.OperationalStatus == OperationalStatus.Ready, "Prepare the room before check-in.");
        Require(!await db.Reservations.AnyAsync(x => x.Id != id && x.RoomId == reservation.RoomId && x.Status == ReservationStatus.CheckedIn), "The previous guest has not checked out of this room.");
        reservation.Status = ReservationStatus.CheckedIn;
        reservation.CheckedInAt = Clock.Now;
        reservation.ReadySeen = true;
        reservation.Version = Guid.NewGuid();
        InvoiceAudit(reservation.Invoice, $"Checked in at the front desk, room {reservation.Room.Number}.");
        Audit("Guest checked in", $"{reservation.Customer.Name} · Room {reservation.Room.Number}", actor);
        return reservation;
    });

    public Task<Reservation> CheckOut(int id, string actor, string email) => Write(async () =>
    {
        var reservation = await ReservationForUpdate(id);
        Require(reservation.Status == ReservationStatus.CheckedIn, "Only in-house guests can check out.");
        var total = BillingRules.Calculate(reservation.Invoice);
        Require(total.BalanceCents == 0 && total.RefundDueCents == 0, "Settle the invoice balance and any refund due before check-out.");
        BookingLinks.CheckOut(db, reservation, email, actor, Clock.Now);
        return reservation;
    });

    public Task<Reservation> Cancel(int id, string actor, string email) => Write(async () =>
    {
        var reservation = await ReservationForUpdate(id);
        Require(reservation.Status == ReservationStatus.Confirmed, "Only upcoming reservations can be cancelled.");
        reservation.Status = ReservationStatus.Cancelled; reservation.Version = Guid.NewGuid(); reservation.Invoice.IsCancelled = true;
        InvoiceAudit(reservation.Invoice, BillingRules.FrontDeskCredit);
        Audit("Reservation cancelled", $"{reservation.Code} · {reservation.Customer.Name}", actor);
        BookingLinks.CancelExtras(db, [reservation.Id], "Front desk cancellation", email, true, Clock.Now);
        TaskDispatcher.AssignHousekeeping(db);
        return reservation;
    });

    public Task<PaymentEntry> RecordPayment(PaymentForm form, string actor) => Write(async () =>
    {
        Require(form.RequestId != Guid.Empty, "The form has expired. Open a fresh payment form.");
        long amount = BillingRules.ToCents(form.Amount);
        string reference = Clean(form.Reference, 80), notes = Clean(form.Notes, 500);
        var kind = form.IsRefund ? TransactionKind.Refund : TransactionKind.Payment;
        var existing = await db.Transactions.SingleOrDefaultAsync(x => x.RequestId == form.RequestId);
        if (existing is not null)
        {
            Require(existing.InvoiceId == form.InvoiceId && existing.Kind == kind && existing.AmountCents == amount && existing.Method == form.Method && existing.RecordedOn == form.RecordedOn && existing.Reference == reference && existing.Notes == notes && existing.OriginalPaymentId == (form.IsRefund ? form.OriginalPaymentId : null), "This request was already used for another transaction.");
            return existing;
        }
        var invoice = await InvoiceQuery(true).SingleOrDefaultAsync(x => x.Id == form.InvoiceId) ?? throw new BusinessRuleException("Invoice not found.");
        Require(Enum.IsDefined(form.Method) && form.Method != PaymentMethod.NotRecorded, "Choose a valid payment method.");
        DateOnly earliest = invoice.IssuedOn;
        var totals = BillingRules.Calculate(invoice);
        if (form.IsRefund)
        {
            var original = invoice.Transactions.SingleOrDefault(x => x.Id == form.OriginalPaymentId && x.Kind == TransactionKind.Payment) ?? throw new BusinessRuleException("Choose the original payment to refund.");
            earliest = original.RecordedOn ?? invoice.IssuedOn;
            Require(notes.Length >= 3, "Enter a refund reason.");
            Require(amount <= Math.Min(totals.RefundDueCents, BillingRules.Unrefunded(invoice, original.Id)), "The refund exceeds the available credit or the original payment.");
        }
        else
        {
            Require(!invoice.IsCancelled, "Payments cannot be added to cancelled reservations.");
            Require(amount <= totals.BalanceCents, "The payment exceeds the outstanding balance.");
        }
        Require(form.RecordedOn >= earliest && form.RecordedOn <= clock.Today, $"Choose a date between {BillingRules.Date(earliest)} and {BillingRules.Date(clock.Today)}.");
        var entry = new PaymentEntry { InvoiceId = invoice.Id, Kind = kind, AmountCents = amount, Method = form.Method, RecordedOn = form.RecordedOn, Reference = reference, Notes = notes, OriginalPaymentId = form.IsRefund ? form.OriginalPaymentId : null, RequestId = form.RequestId };
        invoice.Transactions.Add(entry);
        InvoiceAudit(invoice, $"{kind} recorded: {BillingRules.Money(amount)} via {BillingRules.MethodLabel(form.Method)}.");
        Audit(form.IsRefund ? "Refund recorded" : "Payment recorded", $"{invoice.Code} · {BillingRules.Money(amount)}", actor); return entry;
    });

    public Task<Invoice> AddAdjustment(AdjustmentForm form, string actor) => Write(async () =>
    {
        var invoice = await InvoiceQuery(true).SingleOrDefaultAsync(x => x.Id == form.InvoiceId) ?? throw new BusinessRuleException("Invoice not found.");
        Require(!invoice.IsCancelled && IsOpen(invoice.Reservation.Status), "Adjustments are available on active reservations before check-out.");
        Require(Enum.IsDefined(form.Kind), "Choose a charge or discount.");
        string description = Clean(form.Description, 120); Require(description.Length >= 3, "Describe the charge or discount.");
        long amount = BillingRules.ToCents(form.Amount) * (form.Kind == AdjustmentKind.Discount ? -1 : 1);
        Require(BillingRules.Calculate(invoice).TotalCents + amount >= 0, "A discount cannot exceed the invoice total.");
        invoice.Adjustments.Add(new() { AmountCents = amount, Description = description, RecordedOn = clock.Today });
        InvoiceAudit(invoice, $"{form.Kind}: {description} ({BillingRules.Money(Math.Abs(amount))})."); Audit("Invoice adjusted", $"{invoice.Code} · {description}", actor); return invoice;
    });
}
