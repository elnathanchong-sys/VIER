using System.ComponentModel.DataAnnotations;
using System.Data;
using Microsoft.EntityFrameworkCore;
using VierHotel.Web.Data;
using VierHotel.Web.Models;
using VierHotel.Web.ViewModels;

namespace VierHotel.Web.Services;

public sealed class HotelService(HotelDbContext db, HotelClock clock)
{
    public IQueryable<Reservation> ReservationQuery(bool tracking = false)
    {
        var query = db.Reservations.Include(x => x.Customer).Include(x => x.Room)
            .Include(x => x.Invoice).ThenInclude(x => x.Transactions)
            .Include(x => x.Invoice).ThenInclude(x => x.Adjustments)
            .Include(x => x.Invoice).ThenInclude(x => x.History).AsSplitQuery();
        return tracking ? query : query.AsNoTracking();
    }
    public IQueryable<Invoice> InvoiceQuery(bool tracking = false)
    {
        var query = db.Invoices.Include(x => x.Customer).Include(x => x.Reservation).ThenInclude(x => x.Room)
            .Include(x => x.Transactions).Include(x => x.Adjustments).Include(x => x.History).AsSplitQuery();
        return tracking ? query : query.AsNoTracking();
    }
    public Task<List<Customer>> Customers() => db.Customers.AsNoTracking().OrderBy(x => x.Name).ToListAsync();
    public Task<List<Room>> Rooms() => db.Rooms.AsNoTracking().OrderBy(x => x.Floor).ThenBy(x => x.Number).ToListAsync();
    public Task<List<Reservation>> Reservations() => ReservationQuery().OrderByDescending(x => x.CheckIn).ThenByDescending(x => x.Id).ToListAsync();
    public Task<List<Invoice>> Invoices() => InvoiceQuery().OrderByDescending(x => x.IssuedOn).ThenByDescending(x => x.Id).ToListAsync();
    public Task<Reservation?> Reservation(int id) => ReservationQuery().SingleOrDefaultAsync(x => x.Id == id);
    public Task<Invoice?> Invoice(int id) => InvoiceQuery().SingleOrDefaultAsync(x => x.Id == id);
    public Task<List<ActivityEntry>> RecentActivity() => db.Activity.AsNoTracking().OrderByDescending(x => x.Id).Take(20).ToListAsync();
    public static bool IsOpen(ReservationStatus status) => status is ReservationStatus.Confirmed or ReservationStatus.CheckedIn;
    public static string RoomState(Room room, IEnumerable<Reservation> reservations) => !room.IsActive ? "Inactive" : reservations.Any(x => x.RoomId == room.Id && x.Status == ReservationStatus.CheckedIn) ? "Occupied" : room.OperationalStatus == OperationalStatus.Ready ? "Available" : room.OperationalStatus.ToString();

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

    public Task<Customer> SaveCustomer(CustomerForm form, string actor) => Write(async () =>
    {
        string name = Clean(form.Name, 80), email = Clean(form.Email, 120).ToLowerInvariant(), normalized = email.ToUpperInvariant();
        Require(name.Length > 0 && new EmailAddressAttribute().IsValid(email), "Enter a name and a valid email address.");
        Require(!await db.Customers.AnyAsync(x => x.Id != form.Id && x.NormalizedEmail == normalized), "A customer with this email already exists.");
        var customer = form.Id == 0 ? new Customer() : await db.Customers.SingleOrDefaultAsync(x => x.Id == form.Id) ?? throw new BusinessRuleException("Customer not found.");
        if (form.Id != 0) CheckVersion(customer.Version, form.Version); else db.Customers.Add(customer);
        customer.Name = name; customer.Email = email; customer.NormalizedEmail = normalized;
        customer.Phone = Clean(form.Phone, 30); customer.Country = Clean(form.Country, 60); customer.Notes = Clean(form.Notes, 1000);
        customer.IsVip = form.IsVip; customer.IsActive = form.IsActive; customer.Version = Guid.NewGuid();
        Audit(form.Id == 0 ? "Customer added" : "Customer updated", customer.Name, actor);
        return customer;
    });

    public Task<Room> SaveRoom(RoomForm form, string actor) => Write(async () =>
    {
        string number = Clean(form.Number, 12).ToUpperInvariant();
        Require(System.Text.RegularExpressions.Regex.IsMatch(number, "^[A-Z0-9-]{1,12}$"), "Use letters, digits or hyphens for the room number.");
        Require(form.Floor is >= 1 and <= 99 && form.Capacity is >= 1 and <= 10 && Enum.IsDefined(form.Type), "Choose a valid floor, capacity and room type.");
        long rate = BillingRules.ToCents(form.NightlyRate);
        Require(!await db.Rooms.AnyAsync(x => x.Id != form.Id && x.Number == number), "That room number already exists.");
        var room = form.Id == 0 ? new Room() : await db.Rooms.SingleOrDefaultAsync(x => x.Id == form.Id) ?? throw new BusinessRuleException("Room not found.");
        if (form.Id != 0)
        {
            CheckVersion(room.Version, form.Version);
            var active = await db.Reservations.Where(x => x.RoomId == room.Id && (x.Status == ReservationStatus.Confirmed || x.Status == ReservationStatus.CheckedIn)).ToListAsync();
            Require(form.IsActive || active.Count == 0, "Reassign active reservations before deactivating this room.");
            Require(active.All(x => x.Guests <= form.Capacity), "The capacity is below the guest count of an existing reservation.");
        }
        else db.Rooms.Add(room);
        room.Number = number; room.Floor = form.Floor; room.Type = form.Type; room.Capacity = form.Capacity; room.NightlyRateCents = rate; room.IsActive = form.IsActive; room.Version = Guid.NewGuid();
        Audit(form.Id == 0 ? "Room added" : "Room updated", $"Room {room.Number}", actor);
        return room;
    });

    public Task<Room> ChangeRoomStatus(int id, OperationalStatus status, string actor) => Write(async () =>
    {
        Require(Enum.IsDefined(status), "Choose a valid room status.");
        var room = await db.Rooms.SingleOrDefaultAsync(x => x.Id == id) ?? throw new BusinessRuleException("Room not found.");
        Require(!await db.Reservations.AnyAsync(x => x.RoomId == id && x.Status == ReservationStatus.CheckedIn), "An occupied room cannot change housekeeping status.");
        if (status == OperationalStatus.Maintenance) Require(!await db.Reservations.AnyAsync(x => x.RoomId == id && x.Status == ReservationStatus.Confirmed), "Reassign upcoming reservations before starting maintenance.");
        room.OperationalStatus = status; room.Version = Guid.NewGuid(); Audit("Room status updated", $"Room {room.Number}: {status}", actor);
        return room;
    });

    public async Task<List<Room>> AvailableRooms(DateOnly start, DateOnly end, int ignoreId = 0)
    {
        if (end <= start) return [];
        var conflicts = await db.Reservations.Where(x => x.Id != ignoreId && (x.Status == ReservationStatus.Confirmed || x.Status == ReservationStatus.CheckedIn) && x.CheckIn < end && x.CheckOut > start).Select(x => x.RoomId).ToListAsync();
        return await db.Rooms.AsNoTracking().Where(x => x.IsActive && x.OperationalStatus != OperationalStatus.Maintenance && !conflicts.Contains(x.Id) && (start > clock.Today || x.OperationalStatus != OperationalStatus.Cleaning)).OrderBy(x => x.Floor).ThenBy(x => x.Number).ToListAsync();
    }

    public Task<Reservation> SaveReservation(ReservationForm form, string actor) => Write(async () =>
    {
        Require(form.CheckIn >= clock.Today && form.CheckOut > form.CheckIn && form.CheckOut.DayNumber - form.CheckIn.DayNumber <= 365, "Choose an arrival on or after the hotel date and a stay of 1–365 nights.");
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == form.CustomerId) ?? throw new BusinessRuleException("Choose a customer.");
        var room = await db.Rooms.SingleOrDefaultAsync(x => x.Id == form.RoomId) ?? throw new BusinessRuleException("Choose a room.");
        Require(customer.IsActive && room.IsActive, "Choose an active customer and room.");
        Require(form.Guests >= 1 && form.Guests <= room.Capacity, $"Room {room.Number} accommodates 1–{room.Capacity} guests.");
        Require(room.OperationalStatus != OperationalStatus.Maintenance && (form.CheckIn > clock.Today || room.OperationalStatus != OperationalStatus.Cleaning), "The selected room is unavailable or needs cleaning.");
        Require(!await db.Reservations.AnyAsync(x => x.Id != form.Id && x.RoomId == room.Id && (x.Status == ReservationStatus.Confirmed || x.Status == ReservationStatus.CheckedIn) && x.CheckIn < form.CheckOut && x.CheckOut > form.CheckIn), "This room is already reserved for part of the selected stay.");
        var reservation = form.Id == 0 ? new Reservation { CreatedOn = clock.Today, Status = ReservationStatus.Confirmed } : await ReservationQuery(true).SingleOrDefaultAsync(x => x.Id == form.Id) ?? throw new BusinessRuleException("Reservation not found.");
        long rate = form.Id != 0 && reservation.RoomId == room.Id ? reservation.NightlyRateCents : room.NightlyRateCents;
        if (form.Id != 0)
        {
            CheckVersion(reservation.Version, form.Version);
            Require(reservation.Status == ReservationStatus.Confirmed, "Only upcoming reservations can be edited.");
            Require(reservation.CustomerId == customer.Id || reservation.Invoice.Transactions.Count == 0, "Keep the original customer on a reservation with payment history.");
            Require(checked((form.CheckOut.DayNumber - form.CheckIn.DayNumber) * rate) + reservation.Invoice.Adjustments.Sum(x => x.AmountCents) >= 0, "Existing discounts exceed the revised room charge. Add a correcting charge first.");
            InvoiceAudit(reservation.Invoice, $"Reservation edited. Previous room: {reservation.Invoice.RoomDescription}; {reservation.Invoice.Nights} nights at {BillingRules.Money(reservation.Invoice.NightlyRateCents)}.");
        }
        else db.Reservations.Add(reservation);
        reservation.Customer = customer; reservation.Room = room; reservation.CheckIn = form.CheckIn; reservation.CheckOut = form.CheckOut; reservation.Guests = form.Guests;
        reservation.NightlyRateCents = rate; reservation.Notes = Clean(form.Notes, 1000); reservation.Version = Guid.NewGuid();
        if (form.Id == 0)
        {
            reservation.Invoice = new Invoice { Customer = customer, IssuedOn = clock.Today };
            InvoiceAudit(reservation.Invoice, "Invoice created with reservation.");
        }
        var invoice = reservation.Invoice;
        invoice.Customer = customer; invoice.DueOn = reservation.CheckOut; invoice.CheckIn = reservation.CheckIn; invoice.CheckOut = reservation.CheckOut;
        invoice.RoomDescription = $"{room.Type} room {room.Number}"; invoice.Nights = reservation.Nights; invoice.NightlyRateCents = rate;
        Audit(form.Id == 0 ? "Reservation created" : "Reservation updated", $"{customer.Name} · Room {room.Number}", actor);
        return reservation;
    });

    public Task<Reservation> CheckIn(int id, string actor) => Write(async () =>
    {
        var reservation = await ReservationQuery(true).SingleOrDefaultAsync(x => x.Id == id) ?? throw new BusinessRuleException("Reservation not found.");
        Require(reservation.Status == ReservationStatus.Confirmed, "Only confirmed reservations can be checked in.");
        Require(reservation.CheckIn <= clock.Today && reservation.CheckOut > clock.Today, "This reservation is outside its check-in window.");
        Require(reservation.Room.IsActive && reservation.Room.OperationalStatus == OperationalStatus.Ready, "Prepare the room before check-in.");
        Require(!await db.Reservations.AnyAsync(x => x.Id != id && x.RoomId == reservation.RoomId && x.Status == ReservationStatus.CheckedIn), "The previous guest has not checked out of this room.");
        reservation.Status = ReservationStatus.CheckedIn; reservation.Version = Guid.NewGuid(); Audit("Guest checked in", $"{reservation.Customer.Name} · Room {reservation.Room.Number}", actor); return reservation;
    });

    public Task<Reservation> CheckOut(int id, string actor) => Write(async () =>
    {
        var reservation = await ReservationQuery(true).SingleOrDefaultAsync(x => x.Id == id) ?? throw new BusinessRuleException("Reservation not found.");
        Require(reservation.Status == ReservationStatus.CheckedIn, "Only in-house guests can check out.");
        var total = BillingRules.Calculate(reservation.Invoice);
        Require(total.BalanceCents == 0 && total.RefundDueCents == 0, "Settle the invoice balance and any refund due before check-out.");
        reservation.Status = ReservationStatus.CheckedOut; reservation.ActualCheckOut = clock.Today; reservation.Version = Guid.NewGuid();
        reservation.Room.OperationalStatus = OperationalStatus.Cleaning; reservation.Room.Version = Guid.NewGuid();
        Audit("Guest checked out", $"{reservation.Customer.Name} · Room {reservation.Room.Number} needs cleaning", actor); return reservation;
    });

    public Task<Reservation> Cancel(int id, string actor) => Write(async () =>
    {
        var reservation = await ReservationQuery(true).SingleOrDefaultAsync(x => x.Id == id) ?? throw new BusinessRuleException("Reservation not found.");
        Require(reservation.Status == ReservationStatus.Confirmed, "Only upcoming reservations can be cancelled.");
        reservation.Status = ReservationStatus.Cancelled; reservation.Version = Guid.NewGuid(); reservation.Invoice.IsCancelled = true;
        InvoiceAudit(reservation.Invoice, "Reservation cancelled. Full bill credited under the sample policy. Payments are retained until refunds are recorded.");
        Audit("Reservation cancelled", $"{reservation.Code} · {reservation.Customer.Name}", actor); return reservation;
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
        Require(!invoice.IsCancelled && invoice.Reservation.Status != ReservationStatus.CheckedOut, "Adjustments are available on active reservations before check-out.");
        Require(Enum.IsDefined(form.Kind), "Choose a charge or discount.");
        string description = Clean(form.Description, 120); Require(description.Length >= 3, "Describe the charge or discount.");
        long amount = BillingRules.ToCents(form.Amount) * (form.Kind == AdjustmentKind.Discount ? -1 : 1);
        Require(BillingRules.Calculate(invoice).TotalCents + amount >= 0, "A discount cannot exceed the invoice total.");
        invoice.Adjustments.Add(new() { AmountCents = amount, Description = description, RecordedOn = clock.Today });
        InvoiceAudit(invoice, $"{form.Kind}: {description} ({BillingRules.Money(Math.Abs(amount))})."); Audit("Invoice adjusted", $"{invoice.Code} · {description}", actor); return invoice;
    });
}
