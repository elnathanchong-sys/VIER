//-----------------------Boooking and Resrvation module_-----------------------------
using Microsoft.EntityFrameworkCore;
using VierHotel.Web.Models;

namespace VierHotel.Web.Data;

public sealed class HotelDbContext(DbContextOptions<HotelDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceAdjustment> Adjustments => Set<InvoiceAdjustment>();
    public DbSet<PaymentEntry> Transactions => Set<PaymentEntry>();
    public DbSet<InvoiceEvent> InvoiceEvents => Set<InvoiceEvent>();
    public DbSet<ActivityEntry> Activity => Set<ActivityEntry>();

    // Take the lock before availability or balance reads, including for an empty room.
    // SQL Server releases this database-local lock when the transaction ends.
    internal Task LockHotelWrites() => Database.ExecuteSqlRawAsync("""
        DECLARE @result int;
        EXEC @result = sys.sp_getapplock @Resource = N'VierHotel.Writes',
             @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 25000;
        IF @result < 0 THROW 50001, 'Could not acquire the hotel write lock.', 1;
        """);

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Customer>().HasIndex(x => x.NormalizedEmail).IsUnique();
        model.Entity<Room>().HasIndex(x => x.Number).IsUnique();
        model.Entity<PaymentEntry>().HasIndex(x => x.RequestId).IsUnique();
        model.Entity<Reservation>().HasIndex(x => new { x.RoomId, x.CheckIn, x.CheckOut });
        model.Entity<Reservation>().HasOne(x => x.Invoice).WithOne(x => x.Reservation).HasForeignKey<Invoice>(x => x.ReservationId);
        model.Entity<PaymentEntry>().HasOne(x => x.OriginalPayment).WithMany().HasForeignKey(x => x.OriginalPaymentId);
        model.Entity<Customer>().Property(x => x.Version).IsConcurrencyToken();
        model.Entity<Room>().Property(x => x.Version).IsConcurrencyToken();
        model.Entity<Reservation>().Property(x => x.Version).IsConcurrencyToken();
        model.Entity<Invoice>().Property(x => x.Version).IsConcurrencyToken();
        foreach (var relation in model.Model.GetEntityTypes().SelectMany(x => x.GetForeignKeys())) relation.DeleteBehavior = DeleteBehavior.Restrict;
        model.Entity<Room>().ToTable(t => t.HasCheckConstraint("CK_Room_Rate", "NightlyRateCents > 0 AND Capacity > 0"));
        model.Entity<Reservation>().ToTable(t => t.HasCheckConstraint("CK_Reservation_Dates", "CheckOut > CheckIn AND Guests > 0"));
        model.Entity<PaymentEntry>().ToTable(t => t.HasCheckConstraint("CK_Payment_Amount", "AmountCents > 0"));
    }
}
