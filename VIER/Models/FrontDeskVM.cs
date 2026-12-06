using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using VIER.Services;

namespace VIER.Models;

public sealed record DashboardPage(DateOnly Today, List<Reservation> Reservations, List<Room> Rooms,
    List<ActivityEntry> Activity, string Period, string Tab);

public sealed record SearchPage(string Query, List<Guest> Customers, List<Reservation> Reservations, List<Invoice> Invoices);

public sealed record RoomsPage(List<Room> Rooms, List<Reservation> Reservations, string Floor, string Type, string Status);
public sealed record RoomDetailPage(Room Room, List<Reservation> Reservations);

public sealed record CustomerListPage(List<Guest> Items, int Total, int Page, string Search, string Category,
    int VipCount, int ReturningCount, IReadOnlyDictionary<string, long> NetPayments);
public sealed record CustomerDetailPage(Guest Customer, List<Reservation> Reservations);

public sealed class CustomerForm
{
    public string? OriginalEmail { get; set; }
    public Guid Version { get; set; }
    [Required, MaxLength(100)] public string Name { get; set; } = "";
    [Required, EmailAddress, MaxLength(100)] public string Email { get; set; } = "";
    [Required, MaxLength(20)] public string Phone { get; set; } = "";
    [MaxLength(60)] public string? Country { get; set; }
    [MaxLength(1000)] public string? Notes { get; set; }
    public bool IsVip { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed record ReservationListPage(List<Reservation> Items, int Total, int Page, string Search,
    string Status, string Type, string View, DateOnly CalendarStart, List<RoomType> Types);

public sealed class ReservationForm
{
    public int Id { get; set; }
    public Guid Version { get; set; }
    [Required, EmailAddress, MaxLength(100)] public string CustomerEmail { get; set; } = "";
    [Range(1, int.MaxValue)] public int RoomId { get; set; }
    [DataType(DataType.Date), BindRequired] public DateOnly CheckIn { get; set; }
    [DataType(DataType.Date), BindRequired] public DateOnly CheckOut { get; set; }
    [Range(1, int.MaxValue)] public int Guests { get; set; } = 1;
    [Range(0, int.MaxValue)] public int Children { get; set; }
    [MaxLength(1000)] public string? Notes { get; set; }

    [BindNever, ValidateNever] public List<Guest> Customers { get; set; } = [];
    [BindNever, ValidateNever] public List<Room> Rooms { get; set; } = [];
}

public sealed record BillingPage(List<Invoice> Invoices, List<PaymentEntry> Transactions,
    List<InvoiceTotals> AllTotals, int Total, int Page, string Tab, string Search, string Status, string Kind);

public sealed class PaymentForm
{
    [BindRequired] public Guid RequestId { get; set; } = Guid.NewGuid();
    [Range(1, int.MaxValue)] public int InvoiceId { get; set; }
    public bool IsRefund { get; set; }
    public int? OriginalPaymentId { get; set; }
    [BindRequired] public decimal Amount { get; set; }
    [BindRequired] public PaymentMethod Method { get; set; }
    [DataType(DataType.Date), BindRequired] public DateOnly RecordedOn { get; set; }
    [MaxLength(80)] public string? Reference { get; set; }
    [MaxLength(500)] public string? Notes { get; set; }
    public string? ReturnTo { get; set; }

    [BindNever, ValidateNever] public List<Invoice> EligibleInvoices { get; set; } = [];
    [BindNever, ValidateNever] public Invoice? Invoice { get; set; }
}

public sealed class AdjustmentForm
{
    [Range(1, int.MaxValue)] public int InvoiceId { get; set; }
    [BindRequired] public AdjustmentKind Kind { get; set; }
    [BindRequired] public decimal Amount { get; set; }
    [Required, StringLength(120, MinimumLength = 3)] public string Description { get; set; } = "";
    [BindNever, ValidateNever] public Invoice? Invoice { get; set; }
}
