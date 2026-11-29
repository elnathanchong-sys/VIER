using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using VierHotel.Web.Services;

namespace VierHotel.Web.Data;

public static class HotelDatabase
{
    public static string ConnectionString(IConfiguration configuration, string contentRoot)
    {
        var configured = configuration.GetConnectionString("Hotel")
            ?? throw new InvalidOperationException("Configure ConnectionStrings:Hotel for SQL Server LocalDB.");
        var settings = new SqlConnectionStringBuilder(configured);
        if (string.IsNullOrWhiteSpace(settings.InitialCatalog))
            throw new InvalidOperationException("The hotel connection must name its database.");
        if (settings.AttachDBFilename.Length > 0)
            settings.AttachDBFilename = Path.GetFullPath(settings.AttachDBFilename, contentRoot);
        return settings.ConnectionString;
    }

    public static async Task Initialize(HotelDbContext db, HotelClock clock, string contentRoot)
    {
        var settings = new SqlConnectionStringBuilder(db.Database.GetConnectionString());
        var masterSettings = new SqlConnectionStringBuilder(settings.ConnectionString)
        {
            InitialCatalog = "master", AttachDBFilename = "", Pooling = false
        };
        // Serialize the first launch even before the hotel database exists.
        await using var master = new SqlConnection(masterSettings.ConnectionString);
        await master.OpenAsync();
        await using var check = master.CreateCommand();
        check.CommandText = """
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = @resource, @LockMode = 'Exclusive',
                 @LockOwner = 'Session', @LockTimeout = 25000;
            IF @result < 0 THROW 50002, 'Could not acquire the database setup lock.', 1;
            SELECT physical_name FROM sys.master_files WHERE database_id = DB_ID(@catalog) AND file_id = 1;
            """;
        check.Parameters.Add("@resource", SqlDbType.NVarChar, 255).Value = "VierHotel.Setup." + settings.InitialCatalog;
        check.Parameters.Add("@catalog", SqlDbType.NVarChar, 128).Value = settings.InitialCatalog;
        var attachedFile = await check.ExecuteScalarAsync() as string;
        if (settings.AttachDBFilename.Length > 0)
        {
            if (attachedFile is not null && !string.Equals(Path.GetFullPath(attachedFile), settings.AttachDBFilename, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Database '{settings.InitialCatalog}' is already attached to '{attachedFile}'. Select a different database name for this project copy.");
            if (attachedFile is null && !File.Exists(settings.AttachDBFilename))
                await db.GetService<IRelationalDatabaseCreator>().CreateAsync();
        }
        await db.Database.EnsureCreatedAsync();

        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockHotelWrites();
        var initialized = await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM sys.extended_properties
            WHERE class = 0 AND name = N'VierHotel.Initialized'
            """).SingleAsync();
        if (initialized == 0)
        {
            if (await db.Customers.AnyAsync() || await db.Rooms.AnyAsync() || await db.Activity.AnyAsync())
                throw new InvalidOperationException("This database already contains hotel records and has no setup marker. Check the configured LocalDB database.");

            if (clock.Options.SeedSampleData)
                await SeedData.Load(db, clock, Path.Combine(contentRoot, "Data", "seed-data.json"));

            await db.Database.ExecuteSqlRawAsync("EXEC sys.sp_addextendedproperty @name=N'VierHotel.Initialized', @value=1");
        }
        await transaction.CommitAsync();
    }
}
