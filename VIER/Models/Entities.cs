//-----------------------Boooking and Resrvation module_-----------------------------
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VierHotel.Web.Models;

public enum ReservationStatus { Confirmed, CheckedIn, CheckedOut, Cancelled }
public enum RoomType { Standard, Deluxe, Suite }
public enum OperationalStatus { Ready, Cleaning, Maintenance }
public enum TransactionKind { Payment, Refund }
public enum PaymentMethod { Cash, Card, BankTransfer, EWallet, NotRecorded }
public enum AdjustmentKind { Charge, Discount }

public sealed class Customer
{
    public int Id { get; set; }
    [MaxLength(80)] public string Name { get; set; } = "";
    [MaxLength(120)] public string Email { get; set; } = "";
    [MaxLength(120)] public string NormalizedEmail { get; set; } = "";
    [MaxLength(30)] public string Phone { get; set; } = "";
    [MaxLength(60)] public string Country { get; set; } = "";
    [MaxLength(1000)] public string Notes { get; set; } = "";
    public bool IsVip { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid Version { get; set; } = Guid.NewGuid();
    public List<Reservation> Reservations { get; set; } = [];
}

public sealed class Room
{
    public int Id { get; set; }
    [MaxLength(12)] public string Number { get; set; } = "";
    public int Floor { get; set; }
    public RoomType Type { get; set; }
    public int Capacity { get; set; }
    public long NightlyRateCents { get; set; }
    public OperationalStatus OperationalStatus { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid Version { get; set; } = Guid.NewGuid();
    public List<Reservation> Reservations { get; set; } = [];
}

public sealed class Reservation
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public int RoomId { get; set; }
    public Room Room { get; set; } = null!;
    public DateOnly CheckIn { get; set; }
    public DateOnly CheckOut { get; set; }
    public DateOnly? ActualCheckOut { get; set; }
    public int Guests { get; set; }
    public long NightlyRateCents { get; set; }
    public ReservationStatus Status { get; set; }
    [MaxLength(40)] public string Channel { get; set; } = "Direct";
    [MaxLength(1000)] public string Notes { get; set; } = "";
    public DateOnly CreatedOn { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public Invoice Invoice { get; set; } = null!;
    [NotMapped] public string Code => $"VR-{Id:0000}";
    [NotMapped] public int Nights => CheckOut.DayNumber - CheckIn.DayNumber;
}

public sealed class Invoice
{
    public int Id { get; set; }
    public int ReservationId { get; set; }
    public Reservation Reservation { get; set; } = null!;
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public DateOnly IssuedOn { get; set; }
    public DateOnly DueOn { get; set; }
    [MaxLength(120)] public string RoomDescription { get; set; } = "";
    public int Nights { get; set; }
    public long NightlyRateCents { get; set; }
    public DateOnly CheckIn { get; set; }
    public DateOnly CheckOut { get; set; }
    public bool IsCancelled { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public List<InvoiceAdjustment> Adjustments { get; set; } = [];
    public List<PaymentEntry> Transactions { get; set; } = [];
    public List<InvoiceEvent> History { get; set; } = [];
    [NotMapped] public string Code => $"INV-{Id:0000}";
}

public sealed class InvoiceAdjustment
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;
    [MaxLength(120)] public string Description { get; set; } = "";
    public long AmountCents { get; set; }
    public DateOnly RecordedOn { get; set; }
}

public sealed class PaymentEntry
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;
    public TransactionKind Kind { get; set; }
    public long AmountCents { get; set; }
    public PaymentMethod Method { get; set; }
    public DateOnly? RecordedOn { get; set; }
    [MaxLength(80)] public string Reference { get; set; } = "";
    [MaxLength(500)] public string Notes { get; set; } = "";
    public int? OriginalPaymentId { get; set; }
    public PaymentEntry? OriginalPayment { get; set; }
    public Guid RequestId { get; set; } = Guid.NewGuid();
    public bool IsImported { get; set; }
    [NotMapped] public string Code => $"{(Kind == TransactionKind.Payment ? "PAY" : "RFD")}-{Id:0000}";
}

public sealed class InvoiceEvent
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;
    public DateOnly RecordedOn { get; set; }
    [MaxLength(1500)] public string Description { get; set; } = "";
}

public sealed class ActivityEntry
{
    public int Id { get; set; }
    public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;
    [MaxLength(80)] public string Title { get; set; } = "";
    [MaxLength(500)] public string Detail { get; set; } = "";
    [MaxLength(120)] public string Actor { get; set; } = "";
}

