using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VIER.Models;

// =====================================================================
// ROOM & INVENTORY + BOOKING & RESERVATION tables
// Based on the Booking & Reservation module's own design (VierHotel project):
// money in cents (long), enums, Guid Version for the concurrency check.
//
// Changes from that design (needed for the guest side and VIER):
// - Customer table removed: a reservation / invoice links to the shared Guest account by email
// - RoomType is now a table (name, photo, description, price, capacity) instead of a fixed list,
//   so Room has RoomTypeId and no own Type / Capacity / NightlyRateCents
// - RoomTypeFeature: the 3 photo blocks under "View room details"
// - Reservation: Children, BookingRef (groups the rooms of one online booking), ReadySeen
// - ReservationStatus: NoShow added at the end (guest never arrived)
// =====================================================================

public enum ReservationStatus { Confirmed, CheckedIn, CheckedOut, Cancelled, NoShow }
public enum OperationalStatus { Ready, Cleaning, Maintenance }
public enum TransactionKind { Payment, Refund }
public enum PaymentMethod { Cash, Card, BankTransfer, EWallet, NotRecorded }
public enum AdjustmentKind { Charge, Discount }

// ---------------------------------------------------------------------
// Room & Inventory
// ---------------------------------------------------------------------

// a kind of room the guest books, e.g. "Deluxe Sea View"
[Index(nameof(Name), IsUnique = true)]
public class RoomType
{
    public int Id { get; set; }
    [MaxLength(40)]
    public string Name { get; set; } = "";
    [MaxLength(500)]
    public string Description { get; set; } = "";
    [MaxLength(300)]
    public string? Amenities { get; set; }          // comma separated, e.g. "King bed, Sea view, Balcony"
    public int Capacity { get; set; }               // most guests in one room (adults + children)
    public long NightlyRateCents { get; set; }      // price for one night, e.g. 38000 = RM 380.00
    [MaxLength(200)]
    public string? ImagePath { get; set; }          // main photo, e.g. /uploads/rooms/abc.jpg
    public bool IsActive { get; set; } = true;      // inactive types are hidden from guests but kept
    public DateTime CreatedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();

    // Navigation
    public List<Room> Rooms { get; set; } = [];
    public List<RoomTypeFeature> Features { get; set; } = [];

    // RM shown on screen
    [NotMapped] public decimal NightlyRate => NightlyRateCents / 100m;
}

// one of the (up to 3) feature blocks under "View room details"
public class RoomTypeFeature
{
    public int Id { get; set; }
    public int RoomTypeId { get; set; }
    public int SortOrder { get; set; }              // 1, 2 or 3
    [MaxLength(60)]
    public string Title { get; set; } = "";
    [MaxLength(300)]
    public string Text { get; set; } = "";
    [MaxLength(200)]
    public string? ImagePath { get; set; }

    // Navigation
    public RoomType RoomType { get; set; } = null!;
}

// one real room, e.g. 305
public sealed class Room
{
    public int Id { get; set; }
    [MaxLength(12)]
    public string Number { get; set; } = "";
    public int Floor { get; set; }
    public int RoomTypeId { get; set; }
    public OperationalStatus OperationalStatus { get; set; }   // Ready / Cleaning / Maintenance, set by the system
    [MaxLength(200)]
    public string? Notes { get; set; }              // e.g. "near the lift"
    public bool IsActive { get; set; } = true;
    public Guid Version { get; set; } = Guid.NewGuid();

    // Navigation
    public RoomType RoomType { get; set; } = null!;
    public List<Reservation> Reservations { get; set; } = [];
}

// ---------------------------------------------------------------------
// Booking & Reservation (one reservation = one room)
// ---------------------------------------------------------------------

public sealed class Reservation
{
    public int Id { get; set; }
    [MaxLength(100)]
    public string CustomerEmail { get; set; } = "";
    public Guest Customer { get; set; } = null!;
    public int RoomId { get; set; }
    public Room Room { get; set; } = null!;
    public DateOnly CheckIn { get; set; }           // check-in from 3:00 pm
    public DateOnly CheckOut { get; set; }          // check-out by 11:00 am
    public DateOnly? ActualCheckOut { get; set; }
    public int Guests { get; set; }                 // everyone in the room (adults + children)
    public int Children { get; set; }               // how many of the guests are children
    public long NightlyRateCents { get; set; }      // copied from the room type when booked
    public ReservationStatus Status { get; set; }
    [MaxLength(40)]
    public string Channel { get; set; } = "Direct"; // "Online" for guest bookings
    [MaxLength(1000)]
    public string Notes { get; set; } = "";         // guest's special request goes here
    public DateOnly CreatedOn { get; set; }
    [MaxLength(13)]
    public string? BookingRef { get; set; }         // BK-YYMMDD-###, the same for all rooms of one online booking
    public DateTime? CheckedInAt { get; set; }
    public bool ReadySeen { get; set; } = true;     // false = the guest still has to see "Your room is ready"
    public Guid Version { get; set; } = Guid.NewGuid();

    // Navigation
    public Invoice Invoice { get; set; } = null!;

    [NotMapped] public string Code => $"VR-{Id:0000}";
    [NotMapped] public int Nights => CheckOut.DayNumber - CheckIn.DayNumber;
    [NotMapped] public int Adults => Guests - Children;
}

public sealed class Invoice
{
    public int Id { get; set; }
    public int ReservationId { get; set; }
    public Reservation Reservation { get; set; } = null!;
    [MaxLength(100)]
    public string CustomerEmail { get; set; } = "";
    public Guest Customer { get; set; } = null!;
    public DateOnly IssuedOn { get; set; }
    public DateOnly DueOn { get; set; }
    [MaxLength(120)]
    public string RoomDescription { get; set; } = "";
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
    [MaxLength(120)]
    public string Description { get; set; } = "";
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
    [MaxLength(80)]
    public string Reference { get; set; } = "";     // online card payments: "Visa •••• 4242"
    [MaxLength(500)]
    public string Notes { get; set; } = "";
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
    [MaxLength(1500)]
    public string Description { get; set; } = "";
}

public sealed class ActivityEntry
{
    public int Id { get; set; }
    public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;
    [MaxLength(80)]
    public string Title { get; set; } = "";
    [MaxLength(500)]
    public string Detail { get; set; } = "";
    [MaxLength(120)]
    public string Actor { get; set; } = "";
}

// ===================== Booking & Reservation: notices for guests =====================
// e.g. "Island tour was cancelled because the hotel stopped offering it" or "Island tour is back".
// Shown with the red dot and on My Stay / My bookings until the guest presses "Got it".
// Only the facts are saved; the sentence is built in the guest's language (helper.cs keys GN...).
[Index(nameof(GuestEmail), nameof(Seen))]
public class GuestNotice
{
    public int Id { get; set; }

    [MaxLength(100)]
    public string GuestEmail { get; set; } = "";
    public Guest? Guest { get; set; }

    [MaxLength(20)]
    public string Kind { get; set; } = "Cancelled";      // Cancelled or Back

    [MaxLength(20)]
    public string About { get; set; } = "Service";       // Service, RoomType or Booking

    public int AboutId { get; set; }                     // the service / room type / room id

    [MaxLength(100)]
    public string Name { get; set; } = "";               // service or room type name

    [MaxLength(200)]
    public string? Codes { get; set; }                   // order no(s) or booking ref

    [MaxLength(60)]
    public string? Dates { get; set; }                   // booking dates, e.g. 12 Dec – 14 Dec 2026

    [Column(TypeName = "decimal(10,2)")]
    public decimal Refund { get; set; }

    [MaxLength(200)]
    public string? Link { get; set; }                    // where "Order again" / "Book again" goes

    public DateTime CreatedAt { get; set; } = Clock.Now;
    public bool Seen { get; set; }
}
