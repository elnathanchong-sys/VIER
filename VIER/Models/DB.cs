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

    // =====================================================================
    // ROOM & INVENTORY + BOOKING & RESERVATION (tables in BookingModels.cs)
    // names follow the Booking & Reservation module's own project
    // =====================================================================
    public DbSet<RoomType> RoomTypes { get; set; }
    public DbSet<RoomTypeFeature> RoomTypeFeatures { get; set; }
    public DbSet<Room> Rooms { get; set; }
    public DbSet<Reservation> Reservations { get; set; }
    public DbSet<Invoice> Invoices { get; set; }
    public DbSet<InvoiceAdjustment> Adjustments { get; set; }
    public DbSet<PaymentEntry> Transactions { get; set; }
    public DbSet<InvoiceEvent> InvoiceEvents { get; set; }
    public DbSet<ActivityEntry> Activity { get; set; }
    public DbSet<GuestNotice> GuestNotices { get; set; }

    // the module's customers are the shared Guest accounts
    public DbSet<Guest> Customers => Set<Guest>();

    // one writer at a time while checking room availability or balances
    // (SQL Server lock, released when the transaction ends; from the module's own project)
    public Task LockHotelWrites() => Database.ExecuteSqlRawAsync("""
        DECLARE @result int;
        EXEC @result = sys.sp_getapplock @Resource = N'VierHotel.Writes',
             @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 25000;
        IF @result < 0 THROW 50001, 'Could not acquire the hotel write lock.', 1;
        """);

    // rules for the room and booking tables (links, unique numbers, concurrency checks)
    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);

        model.Entity<Room>().HasIndex(x => x.Number).IsUnique();
        model.Entity<Room>().HasOne(x => x.RoomType).WithMany(x => x.Rooms).HasForeignKey(x => x.RoomTypeId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<RoomTypeFeature>().HasOne(x => x.RoomType).WithMany(x => x.Features).HasForeignKey(x => x.RoomTypeId).OnDelete(DeleteBehavior.Cascade);

        model.Entity<Reservation>().HasIndex(x => new { x.RoomId, x.CheckIn, x.CheckOut });
        model.Entity<Reservation>().HasIndex(x => x.BookingRef);
        model.Entity<Reservation>().HasOne(x => x.Customer).WithMany(x => x.Reservations).HasForeignKey(x => x.CustomerEmail).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Reservation>().HasOne(x => x.Room).WithMany(x => x.Reservations).HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Reservation>().HasOne(x => x.Invoice).WithOne(x => x.Reservation).HasForeignKey<Invoice>(x => x.ReservationId).OnDelete(DeleteBehavior.Restrict);

        model.Entity<Invoice>().HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerEmail).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InvoiceAdjustment>().HasOne(x => x.Invoice).WithMany(x => x.Adjustments).HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<PaymentEntry>().HasIndex(x => x.RequestId).IsUnique();
        model.Entity<PaymentEntry>().HasOne(x => x.Invoice).WithMany(x => x.Transactions).HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<PaymentEntry>().HasOne(x => x.OriginalPayment).WithMany().HasForeignKey(x => x.OriginalPaymentId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<InvoiceEvent>().HasOne(x => x.Invoice).WithMany(x => x.History).HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);

        // stops two people from changing the same record at the same time
        model.Entity<Guest>().Property(x => x.Version).IsConcurrencyToken();
        model.Entity<RoomType>().Property(x => x.Version).IsConcurrencyToken();
        model.Entity<Room>().Property(x => x.Version).IsConcurrencyToken();
        model.Entity<Reservation>().Property(x => x.Version).IsConcurrencyToken();
        model.Entity<Invoice>().Property(x => x.Version).IsConcurrencyToken();

        // checks inside the database
        model.Entity<RoomType>().ToTable(t => t.HasCheckConstraint("CK_RoomType_Rate", "NightlyRateCents > 0 AND Capacity > 0"));
        model.Entity<Reservation>().ToTable(t => t.HasCheckConstraint("CK_Reservation_Dates", "CheckOut > CheckIn AND Guests > 0 AND Children >= 0 AND Children < Guests"));
        model.Entity<PaymentEntry>().ToTable(t => t.HasCheckConstraint("CK_Payment_Amount", "AmountCents > 0"));
    }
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
    // Booking & Reservation: extra guest details used by the front desk
    // (the module's Customer table is now these Guest accounts)
    [MaxLength(60)]
    public string? Country { get; set; }
    [MaxLength(1000)]
    public string? Notes { get; set; }
    public bool IsVip { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid Version { get; set; } = Guid.NewGuid();

    // Navigation
    public List<Reservation> Reservations { get; set; } = [];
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
[Index(nameof(TicketNo), IsUnique = true)]
public class MaintenanceRequest
{
    // Column
    [Key]
    public int Id { get; set; }
    [MaxLength(13)]
    public string TicketNo { get; set; }        // MR-YYMMDD-### (made by CodeMaker)
    [MaxLength(6)]
    public string RoomNumber { get; set; }      // checked against the Room table in the forms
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
    public string? BookingRef { get; set; }     // only when a guest reported it (BK-... or VR-... of the stay)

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
[Index(nameof(OrderNo), IsUnique = true)]
public class ServiceOrder
{
    // Column
    [Key]
    public int Id { get; set; }
    [MaxLength(13)]
    public string OrderNo { get; set; }         // SO-YYMMDD-### (made by CodeMaker)
    [MaxLength(20)]
    public string BookingRef { get; set; }      // the stay's booking ref (BK-... or VR-...), shown to guests and staff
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
    public int? ReservationId { get; set; }     // the room (reservation) the order is for

    // Navigation
    [ForeignKey("GuestEmail")]
    public User Guest { get; set; }
    [ForeignKey("ReservationId")]
    public Reservation? Reservation { get; set; }
    [ForeignKey("ServiceId")]
    public Service Service { get; set; }
    [ForeignKey("CancelledByEmail")]
    public User? CancelledBy { get; set; }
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
