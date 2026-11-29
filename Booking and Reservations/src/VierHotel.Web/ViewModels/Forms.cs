using System.ComponentModel.DataAnnotations;
using VierHotel.Web.Models;

namespace VierHotel.Web.ViewModels;

public sealed class CustomerForm
{
    public int Id { get; set; }
    public Guid Version { get; set; }
    [Required, StringLength(80)] public string Name { get; set; } = "";
    [Required, EmailAddress, StringLength(120)] public string Email { get; set; } = "";
    [StringLength(30)] public string? Phone { get; set; }
    [StringLength(60)] public string? Country { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
    public bool IsVip { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class RoomForm
{
    public int Id { get; set; }
    public Guid Version { get; set; }
    [Required, StringLength(12), RegularExpression("^[A-Za-z0-9-]+$")] public string Number { get; set; } = "";
    [Range(1, 99)] public int Floor { get; set; } = 1;
    [EnumDataType(typeof(RoomType))] public RoomType Type { get; set; }
    [Range(1, 10)] public int Capacity { get; set; } = 2;
    [Range(typeof(decimal), "0.01", "9999999.99")] public decimal NightlyRate { get; set; } = 220;
    public bool IsActive { get; set; } = true;
}

public sealed class ReservationForm
{
    public int Id { get; set; }
    public Guid Version { get; set; }
    [Range(1, int.MaxValue), Display(Name = "Customer")] public int CustomerId { get; set; }
    [Range(1, int.MaxValue), Display(Name = "Room")] public int RoomId { get; set; }
    [DataType(DataType.Date)] public DateOnly CheckIn { get; set; }
    [DataType(DataType.Date)] public DateOnly CheckOut { get; set; }
    [Range(1, 10)] public int Guests { get; set; } = 1;
    [StringLength(1000)] public string? Notes { get; set; }
    public List<Customer> Customers { get; set; } = [];
    public List<Room> Rooms { get; set; } = [];
}

public sealed class PaymentForm
{
    [Range(1, int.MaxValue)] public int InvoiceId { get; set; }
    public Guid RequestId { get; set; } = Guid.NewGuid();
    public bool IsRefund { get; set; }
    public int? OriginalPaymentId { get; set; }
    [Range(typeof(decimal), "0.01", "9999999.99")] public decimal Amount { get; set; }
    [EnumDataType(typeof(PaymentMethod))] public PaymentMethod Method { get; set; }
    [DataType(DataType.Date)] public DateOnly RecordedOn { get; set; }
    [StringLength(80)] public string? Reference { get; set; }
    [StringLength(500)] public string? Notes { get; set; }
    public string? ReturnTo { get; set; }
    public Invoice? Invoice { get; set; }
    public List<Invoice> EligibleInvoices { get; set; } = [];
}

public sealed class AdjustmentForm
{
    public int InvoiceId { get; set; }
    [EnumDataType(typeof(AdjustmentKind))] public AdjustmentKind Kind { get; set; }
    [Required, StringLength(120, MinimumLength = 3)] public string Description { get; set; } = "";
    [Range(typeof(decimal), "0.01", "9999999.99")] public decimal Amount { get; set; }
    public Invoice? Invoice { get; set; }
}

