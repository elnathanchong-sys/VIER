using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VIER.Models;

#nullable disable warnings

public class DB(DbContextOptions options) : DbContext(options)
{
    public DbSet<User> User { get; set; }
    public DbSet<Guest> Guest { get; set; }
    public DbSet<Admin> Admin { get; set; }
    public DbSet<Manager> Manager { get; set; }
    public DbSet<Supervisor> Supervisor { get; set; }
    public DbSet<Housekeeper> Housekeeper { get; set; }
    public DbSet<Technician> Technician { get; set; }

    // Housekeeping & Maintenance
    public DbSet<HousekeepingTask> HousekeepingTask { get; set; }
    public DbSet<MaintenanceRequest> MaintenanceRequest { get; set; }

    // Additional Service Management
    public DbSet<Service> Service { get; set; }
    public DbSet<ServiceOrder> ServiceOrder { get; set; }

    // Website
    public DbSet<Banner> Banner { get; set; }
}

// shared user table (TEMPORARY fields for testing until the User & Account module is joined in)
public class User
{
    // Column
    [Key, MaxLength(100)]
    public string Email { get; set; }
    [MaxLength(100)]
    public string Name { get; set; }
    [MaxLength(100)]
    public string HashedPassword { get; set; }
    [MaxLength(20)]
    public string Phone { get; set; }
    [MaxLength(100)]
    public string Role => GetType().Name;
}

// all of these are saved in the same User table,
// the Discriminator column tells which one it is
public class Guest : User
{
}

public class Admin : User
{
}

public class Manager : User
{
}

// runs the task boards and the service board
public class Supervisor : User
{
}

public class Housekeeper : User
{
    // Navigation
    public List<HousekeepingTask> Tasks { get; set; } = [];
}

public class Technician : User
{
    // Navigation
    public List<MaintenanceRequest> Jobs { get; set; } = [];
}

// one cleaning task (or one service delivery) for one room
[Index(nameof(ServiceOrderId), IsUnique = true)]
public class HousekeepingTask
{
    // Column
    [Key]
    public int Id { get; set; }
    [MaxLength(6)]
    public string RoomNumber { get; set; }      // plain text for now (links to the Room table later)
    [MaxLength(20)]
    public string TaskType { get; set; }        // Checkout Clean, Daily Service, Deep Clean, Service Delivery
    [MaxLength(10)]
    public string Priority { get; set; }        // High, Normal, Low
    [MaxLength(15)]
    public string Status { get; set; }          // Queued, Assigned, In Progress, Completed, Cancelled
    [MaxLength(200)]
    public string? Notes { get; set; }
    [MaxLength(200)]
    public string? CancelReason { get; set; }

    public DateTime ReadyBy { get; set; }       // the room / delivery must be done by this time
    public DateTime CreatedAt { get; set; }
    public DateTime? AssignedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public DateTime? RaisedAt { get; set; }     // when the system raised it to High for running late

    // stops two people from changing the same task at the same time
    [Timestamp]
    public byte[] RowVersion { get; set; }

    // FK
    [MaxLength(100)]
    public string? AssignedToEmail { get; set; }
    public int? ServiceOrderId { get; set; }    // only for Service Delivery tasks (one task per order)

    // Navigation
    [ForeignKey("AssignedToEmail")]
    public Housekeeper? AssignedTo { get; set; }
    [ForeignKey("ServiceOrderId")]
    public ServiceOrder? ServiceOrder { get; set; }
}

// one maintenance request (something broken in a room)
public class MaintenanceRequest
{
    // Column
    [Key]
    public int Id { get; set; }
    [MaxLength(6)]
    public string RoomNumber { get; set; }      // plain text for now (links to the Room table later)
    [MaxLength(20)]
    public string Category { get; set; }        // Plumbing, Electrical, Air-conditioning, Furniture, Appliance, Other
    [MaxLength(10)]
    public string Priority { get; set; }        // High, Normal, Low
    [MaxLength(15)]
    public string Status { get; set; }          // Queued, Assigned, In Progress, Completed, Cancelled
    [MaxLength(500)]
    public string Description { get; set; }
    [MaxLength(500)]
    public string? FixNote { get; set; }        // what the technician fixed
    [MaxLength(200)]
    public string? CancelReason { get; set; }
    [MaxLength(20)]
    public string? BookingRef { get; set; }     // only when a guest reported it (links to the Booking table later)

    public DateTime ReadyBy { get; set; }       // should be fixed by this time
    public DateTime CreatedAt { get; set; }
    public DateTime? AssignedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public DateTime? RaisedAt { get; set; }     // when the system raised it to High for running late
    public bool CancelSeen { get; set; }        // the guest who reported it has seen the cancel notice

    // stops two people from changing the same request at the same time
    [Timestamp]
    public byte[] RowVersion { get; set; }

    // FK
    [MaxLength(100)]
    public string? AssignedToEmail { get; set; }
    [MaxLength(100)]
    public string? ReportedByEmail { get; set; }   // the supervisor or the guest who reported it

    // Navigation
    [ForeignKey("AssignedToEmail"), InverseProperty("Jobs")]
    public Technician? AssignedTo { get; set; }
    [ForeignKey("ReportedByEmail")]
    public User? ReportedBy { get; set; }

    // ticket number shown on screen, e.g. MR-0012
    public string TicketNo => "MR-" + Id.ToString("D4");
}

// an extra a guest can pay for (breakfast, laundry, airport transfer...)
[Index(nameof(Name), IsUnique = true)]
public class Service
{
    // Column
    [Key]
    public int Id { get; set; }
    [MaxLength(60)]
    public string Name { get; set; }
    [MaxLength(300)]
    public string? Description { get; set; }
    [Precision(8, 2)]
    public decimal Price { get; set; }
    [MaxLength(25)]
    public string ChargeUnit { get; set; }      // Per item, Per item per night, Per person, Per person per day, Per trip, Per order
    [MaxLength(10)]
    public string LimitType { get; set; }       // None, Per day, Per hour, Stock
    public int? LimitValue { get; set; }        // empty when LimitType is None
    public int MaxPerOrder { get; set; }
    public int CutOffHours { get; set; }        // must order / change / cancel this many hours before
    public int StandardMinutes { get; set; }    // how long the service normally takes
    public bool IsRefundable { get; set; }
    public bool IsTracked { get; set; }         // true = live stages in the tracker, false = receipt only
    [MaxLength(15)]
    public string HandledBy { get; set; }       // Housekeeper or Supervisor
    public bool IsActive { get; set; }          // inactive services are hidden from guests but kept
    [MaxLength(20)]
    public string Category { get; set; }        // Dining, In-room, Transport, Experiences
    [MaxLength(200)]
    public string? ImagePath { get; set; }      // e.g. /uploads/services/abc.jpg (empty = placeholder)
    public TimeSpan? OpensAt { get; set; }      // first time guests can pick (empty = 7:00 am)
    public TimeSpan? ClosesAt { get; set; }     // last time guests can pick (empty = 10:00 pm)
    public DateTime CreatedAt { get; set; }

    // Navigation
    public List<ServiceOrder> Orders { get; set; } = [];
}

// one paid order for one service
public class ServiceOrder
{
    // Column
    [Key]
    public int Id { get; set; }
    [MaxLength(20)]
    public string BookingRef { get; set; }      // test booking for now (links to the Booking table later)
    [MaxLength(6)]
    public string RoomNumber { get; set; }
    public DateTime ServiceTime { get; set; }   // must be within the stay
    public int Quantity { get; set; }
    public int Days { get; set; }               // more than 1 only for per night / per day services
    [Precision(8, 2)]
    public decimal UnitPrice { get; set; }      // price copied from the service when ordered
    [Precision(10, 2)]
    public decimal TotalPaid { get; set; }      // UnitPrice x Quantity x Days
    [MaxLength(10)]
    public string CardType { get; set; }        // Visa or MasterCard
    [MaxLength(4), Column(TypeName = "char(4)")]
    public string CardLast4 { get; set; }       // never the full card number or CVV
    [MaxLength(200)]
    public string? Note { get; set; }
    [MaxLength(15)]
    public string Status { get; set; }          // Confirmed, In Progress, Completed, Cancelled

    public DateTime PaidAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    [MaxLength(200)]
    public string? CancelReason { get; set; }
    [Precision(10, 2)]
    public decimal? RefundAmount { get; set; }
    public DateTime? RefundedAt { get; set; }
    public DateTime? OnTheWayAt { get; set; }   // housekeeper tapped "On my way" (deliveries only)
    public bool CancelSeen { get; set; }        // the guest has seen the hotel's cancel notice

    // stops two people from changing the same order at the same time
    [Timestamp]
    public byte[] RowVersion { get; set; }

    // FK
    [MaxLength(100)]
    public string GuestEmail { get; set; }
    public int ServiceId { get; set; }
    [MaxLength(100)]
    public string? CancelledByEmail { get; set; }

    // Navigation
    [ForeignKey("GuestEmail")]
    public User Guest { get; set; }
    [ForeignKey("ServiceId")]
    public Service Service { get; set; }
    [ForeignKey("CancelledByEmail")]
    public User? CancelledBy { get; set; }

    // order number shown on screen, e.g. SO-0007
    public string OrderNo => "SO-" + Id.ToString("D4");
}

// homepage carousel photo (the admin uploads these)
public class Banner
{
    // Column
    [Key]
    public int Id { get; set; }
    [MaxLength(100)]
    public string ImageFile { get; set; }       // file name inside wwwroot/uploads/banners
    [MaxLength(60)]
    public string Title { get; set; }
    [MaxLength(120)]
    public string? Subtitle { get; set; }
    public bool IsShown { get; set; }           // hidden banners stay in the database
    public int SortOrder { get; set; }          // 1 = first slide
    public DateTime UploadedAt { get; set; }
}
