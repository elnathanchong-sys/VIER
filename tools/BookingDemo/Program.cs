using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using VIER.Models;
using VIER.Services;

namespace VIER.BookingDemo;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args is not ([] or ["--preview"] or ["--apply"] or ["--preview-phones"] or ["--update-phones"]))
        {
            Console.Error.WriteLine("Usage: dotnet run --project tools/BookingDemo -- [--preview | --apply | --preview-phones | --update-phones]");
            return 2;
        }

        try
        {
            var target = LocalDatabase();
            Console.WriteLine($"LocalDB target: {target.DataSource} / {target.InitialCatalog}");
            var options = new DbContextOptionsBuilder<DB>().UseSqlServer(target.ConnectionString).Options;
            await using var db = new DB(options);
            if (target.AttachDBFilename.Length > 0)
            {
                var file = await db.Database.SqlQueryRaw<string>(
                    "SELECT physical_name AS [Value] FROM sys.database_files WHERE file_id = 1").SingleAsync();
                if (!Path.GetFullPath(file).Equals(target.AttachDBFilename, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("LocalDB is attached to a different VIER database file.");
            }
            var result = args is ["--preview-phones"] or ["--update-phones"]
                ? await Seeder.UpdatePhonesAsync(db, args is ["--update-phones"])
                : await Seeder.RunAsync(db, args is ["--apply"]);
            Console.WriteLine(result);
            return 0;
        }
        catch (SqlException ex)
        {
            Console.Error.WriteLine($"LocalDB error {ex.Number}. Check that the local VIER database and tables exist.");
        }
        catch (DbUpdateException)
        {
            Console.Error.WriteLine("Could not save the demo. Check the local schema and existing records.");
        }
        catch (ArgumentException)
        {
            Console.Error.WriteLine("Check VIER's development connection string.");
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine(ex.Message);
        }
        return 1;
    }

    private static SqlConnectionStringBuilder LocalDatabase()
    {
        // Read VIER's development settings without launching the web app or its background jobs.
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "VIER", "VIER.csproj")))
            root = root.Parent;
        if (root == null) throw new InvalidOperationException("Run the tool from a VIER checkout.");
        var project = Path.Combine(root.FullName, "VIER");
        var config = new ConfigurationBuilder().SetBasePath(project)
            .AddJsonFile("appsettings.json")
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddUserSecrets(typeof(DB).Assembly, optional: true)
            .AddEnvironmentVariables().Build();

        const string server = @"(localdb)\MSSQLLocalDB";
        var local = new SqlConnectionStringBuilder
        {
            DataSource = server, InitialCatalog = "VIER_DB", IntegratedSecurity = true,
            TrustServerCertificate = true, ConnectTimeout = 10
        };
        var file = Path.GetFullPath(Path.Combine(project, "VIER_DB.mdf"));
        var configured = config.GetConnectionString("DB");
        if (string.IsNullOrEmpty(configured))
            local.AttachDBFilename = file;
        else
        {
            var source = new SqlConnectionStringBuilder(configured);
            // Only copy approved local values. Never pass through remote connection options.
            if (!source.DataSource.Equals(server, StringComparison.OrdinalIgnoreCase) ||
                !source.IntegratedSecurity || source.InitialCatalog is not ("VIER_DB" or "VIER_DB_Local") ||
                (source.AttachDBFilename.Length > 0 && !source.AttachDBFilename.Equals(file, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Only VIER_DB or VIER_DB_Local on the default Windows LocalDB instance is supported.");
            local.InitialCatalog = source.InitialCatalog;
            local.AttachDBFilename = source.AttachDBFilename;
        }
        if (local.AttachDBFilename.Length > 0 && !File.Exists(file))
            throw new InvalidOperationException("VIER_DB.mdf is missing. Check which local database VIER uses first.");
        return local;
    }
}

internal static class Seeder
{
    // Keep normal imports insert-only. Only replace the original numbered placeholders
    // on matching sample profiles, even if somebody has edited another guest's phone.
    public static async Task<string> UpdatePhonesAsync(DB db, bool apply)
    {
        var samples = BookingDemoData.Guests();
        var emails = samples.Select(g => g.Email).ToArray();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (apply && db.Database.IsSqlServer()) await db.LockHotelWrites();
        var existing = await db.Customers.Where(g => emails.Contains(g.Email)).ToDictionaryAsync(g => g.Email);
        var count = 0;
        for (var i = 0; i < samples.Length; i++)
        {
            var sample = samples[i];
            if (!existing.TryGetValue(sample.Email, out var guest) || guest.Name != sample.Name ||
                guest.Country != sample.Country || guest.Notes != sample.Notes || guest.Phone != $"000-000 {i:0000}")
                continue;

            count++;
            if (!apply) continue;
            guest.Phone = sample.Phone;
            guest.Version = Guid.NewGuid();
        }
        if (!apply) return $"Preview: {count} original demo phone numbers to replace. No changes made.";
        if (count > 0) await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return $"Updated {count} demo phone numbers.";
    }

    public static async Task<string> RunAsync(DB db, bool apply)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (apply && db.Database.IsSqlServer()) await db.LockHotelWrites();

        // The original local sample and this tool use the same audit actor. Dates and
        // room assignments can change after check-in, so don't use those as identifiers.
        if (await db.Activity.AnyAsync(a => a.Actor == BookingDemoData.Actor))
            return "Manage Booking demo already present. No records added.";

        var guests = BookingDemoData.Guests();
        var emails = guests.Select(g => g.Email).ToArray();
        var matches = await db.User.Where(u => emails.Contains(u.Email)).ToListAsync();
        foreach (var user in matches)
        {
            // Some PCs already have the single walk-in example created before the full demo.
            if (user is not Guest guest || guest.Email != guests[0].Email || guest.Name != guests[0].Name ||
                guest.Notes != guests[0].Notes || !guest.IsActive ||
                await db.Reservations.AnyAsync(r => r.CustomerEmail == guest.Email))
                throw new InvalidOperationException("A demo email is already in use. No records added.");
            guests[0] = guest;
        }

        var types = BookingDemoData.RoomTypes();
        var rooms = types.SelectMany(t => t.Rooms).ToDictionary(r => int.Parse(r.Number));
        await AvoidInventoryConflicts(db, types, rooms);
        var stays = BookingDemoData.Stays(guests, rooms, new HotelClock().Today);
        var summary = $"{guests.Length - matches.Count} guest profiles, {types.Length} room types, " +
            $"{rooms.Count} rooms, {stays.Count} stays, {stays.Count} invoices and " +
            $"{stays.Sum(r => r.Invoice.Transactions.Count)} simulated payment/refund entries.";
        if (!apply) return $"Preview: {summary} No changes made. Run with --apply to add this data.";

        void Log(string title, string detail) => db.Activity.Add(new ActivityEntry
        {
            Actor = BookingDemoData.Actor, Title = title, Detail = detail
        });
        foreach (var guest in guests.Except(matches.OfType<Guest>()))
        {
            db.Customers.Add(guest);
            Log("Customer added", guest.Name);
        }
        db.RoomTypes.AddRange(types);
        db.Reservations.AddRange(stays);
        await SaveNewRows(db);

        foreach (var stay in stays)
        {
            var title = stay.Status switch
            {
                ReservationStatus.CheckedIn => "Guest checked in",
                ReservationStatus.CheckedOut => "Guest checked out",
                ReservationStatus.Cancelled => "Reservation cancelled",
                ReservationStatus.NoShow => "No-show",
                _ => "Reservation confirmed"
            };
            Log(title, $"{stay.Customer.Name} · {stay.Code} · Room {stay.Room.Number}");
            if (stay.Invoice.IsCancelled)
            {
                var due = BillingRules.Calculate(stay.Invoice).RefundDueCents > 0;
                Log(due ? "Refund due" : "Refund recorded", $"{stay.Invoice.Code} · {stay.Customer.Name}");
            }
            else if (stay.Invoice.Adjustments.Count > 0)
                Log("Invoice adjusted", $"{stay.Invoice.Code} · {stay.Customer.Name}");
        }
        await SaveNewRows(db);
        await transaction.CommitAsync();
        return $"Added {summary}";
    }

    private static async Task SaveNewRows(DB db)
    {
        if (db.ChangeTracker.Entries().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("An existing record would change. Import cancelled.");
        await db.SaveChangesAsync();
    }

    private static async Task AvoidInventoryConflicts(DB db, RoomType[] types, Dictionary<int, Room> rooms)
    {
        // Room numbers also appear as plain text on task boards and service orders.
        var used = await db.Rooms.Select(r => r.Number)
            .Union(db.HousekeepingTask.Select(t => t.RoomNumber))
            .Union(db.MaintenanceRequest.Select(t => t.RoomNumber))
            .Union(db.ServiceOrder.Select(o => o.RoomNumber))
            .ToListAsync();
        var numbers = new HashSet<string>(used.Select(n => n.Trim()), StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(await db.RoomTypes.Select(t => t.Name).ToListAsync(), StringComparer.OrdinalIgnoreCase);
        foreach (var type in types)
        {
            var name = type.Name;
            for (int i = 1; !names.Add(type.Name); i++)
                type.Name = $"{name} (Demo {i})";
        }
        foreach (var (original, room) in rooms)
        {
            for (int i = 1; !numbers.Add(room.Number); i++)
            {
                if (i > 99) throw new InvalidOperationException("No free demo room number. Import cancelled.");
                room.Number = $"D{i}{original}";
            }
        }
    }
}
