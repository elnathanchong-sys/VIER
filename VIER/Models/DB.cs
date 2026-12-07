using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VIER.Models;

#nullable disable warnings

public class DB(DbContextOptions<DB> options) : DbContext(options)
{
    // Set to false when you want dbo.User to record accounts again
    public static bool BlockAccountWrites { get; set; } = false;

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

    // Lost & Found
    public DbSet<LostItem> LostItem { get; set; }

    // Website
    public DbSet<Banner> Banner { get; set; }

    public override int SaveChanges()
    {
        DiscardAccountChanges();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        DiscardAccountChanges();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void DiscardAccountChanges()
    {
        if (!BlockAccountWrites) return;

        foreach (var entry in ChangeTracker.Entries<User>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            {
                entry.State = EntityState.Detached;
            }
        }
    }
}

// temporary user table for testing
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

    // Profile fields
    public DateTime? DateOfBirth { get; set; }
    [MaxLength(20)]
    public string? Gender { get; set; }
    [MaxLength(100)]
    public string? Country { get; set; }
    public DateTime DateCreated { get; set; } = DateTime.Now;

    // Blacklist fields
    public bool IsBlacklisted { get; set; } = false;
    public bool IsBlacklistedForever { get; set; } = false;
    public DateTime? BlacklistedUntil { get; set; }
    [MaxLength(1000)]
    public string? BlacklistReason { get; set; }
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

// one cleaning task for one room
public class HousekeepingTask
{
    // Column
    [Key]
    public int Id { get; set; }
    [MaxLength(6)]
    public string RoomNumber { get; set; }      // plain text for now (Lee's Room table later)
    [MaxLength(20)]
    public string TaskType { get; set; }        // Checkout Clean, Daily Service, Deep Clean
    [MaxLength(10)]
    public string Priority { get; set; }        // High, Normal, Low
    [MaxLength(15)]
    public string Status { get; set; }          // Queued, Assigned, In Progress, Completed, Cancelled
    [MaxLength(200)]
    public string? Notes { get; set; }
    [MaxLength(200)]
    public string? CancelReason { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? AssignedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? CancelledAt { get; set; }

    // stops two people from changing the same task at the same time
    [Timestamp]
    public byte[] RowVersion { get; set; }

    // FK
    [MaxLength(100)]
    public string? AssignedToEmail { get; set; }

    // Navigation
    [ForeignKey("AssignedToEmail")]
    public Housekeeper? AssignedTo { get; set; }
}

// one maintenance request (something broken in a room)
public class MaintenanceRequest
{
    // Column
    [Key]
    public int Id { get; set; }
    [MaxLength(6)]
    public string RoomNumber { get; set; }      // plain text for now (Lee's Room table later)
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

    public DateTime CreatedAt { get; set; }
    public DateTime? AssignedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? CancelledAt { get; set; }

    // stops two people from changing the same request at the same time
    [Timestamp]
    public byte[] RowVersion { get; set; }

    // FK
    [MaxLength(100)]
    public string? AssignedToEmail { get; set; }
    [MaxLength(100)]
    public string? ReportedByEmail { get; set; }   // manager now, guest later

    // Navigation
    [ForeignKey("AssignedToEmail"), InverseProperty("Jobs")]
    public Technician? AssignedTo { get; set; }
    [ForeignKey("ReportedByEmail")]
    public User? ReportedBy { get; set; }

    // ticket number shown on screen, e.g. MR-0012
    public string TicketNo => "MR-" + Id.ToString("D4");
}

// lost and found item
public class LostItem
{
    // Column
    [Key]
    public int Id { get; set; }
    [MaxLength(100)]
    public string ItemName { get; set; }
    [MaxLength(100)]
    public string Location { get; set; }
    [MaxLength(500)]
    public string? Description { get; set; }
    [MaxLength(150)]
    public string? ImageFile { get; set; }
    public DateTime DateFound { get; set; } = DateTime.Now;
}

// homepage carousel photo (the manager uploads these)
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