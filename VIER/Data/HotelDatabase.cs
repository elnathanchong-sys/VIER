//-----------------------Boooking and Resrvation module_-----------------------------
using System.Data;
using System.Security.Cryptography;
using System.Text;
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

    public static async Task<string> Initialize(HotelDbContext db, HotelClock clock, string contentRoot)
    {
        var settings = new SqlConnectionStringBuilder(db.Database.GetConnectionString());
        var masterSettings = new SqlConnectionStringBuilder(settings.ConnectionString)
        {
            InitialCatalog = "master", AttachDBFilename = "", Pooling = false
        };
        await using var master = new SqlConnection(masterSettings.ConnectionString);
        await master.OpenAsync();

        if (settings.AttachDBFilename.Length > 0)
        {
            // Two launches can request the same file under different catalog names.
            await TakeSetupLock(master, "VierHotel.File." + FileFingerprint(settings.AttachDBFilename));
        }
        await TakeSetupLock(master, "VierHotel.Setup." + settings.InitialCatalog);
        if (settings.AttachDBFilename.Length > 0)
            await OpenProjectFile(master, db, settings);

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
        return settings.ConnectionString;
    }

    private static async Task TakeSetupLock(SqlConnection master, string resource)
    {
        await using var command = master.CreateCommand();
        command.CommandText = """
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = @resource, @LockMode = 'Exclusive',
                 @LockOwner = 'Session', @LockTimeout = 25000;
            IF @result < 0 THROW 50002, 'Could not acquire the database setup lock.', 1;
            """;
        command.Parameters.Add("@resource", SqlDbType.NVarChar, 255).Value = resource;
        await command.ExecuteNonQueryAsync();
    }

    private static async Task OpenProjectFile(SqlConnection master, HotelDbContext db, SqlConnectionStringBuilder settings)
    {
        string dataFile = settings.AttachDBFilename;
        await using var lookup = master.CreateCommand();
        lookup.CommandText = """
            SELECT (SELECT DB_NAME(database_id) FROM sys.master_files
                    WHERE file_id = 1 AND physical_name = @file),
                   DB_ID(@requested);
            """;
        lookup.Parameters.Add("@file", SqlDbType.NVarChar, 4000).Value = dataFile;
        lookup.Parameters.Add("@requested", SqlDbType.NVarChar, 128).Value = settings.InitialCatalog;
        string? attachedCatalog;
        bool requestedNameInUse;
        await using (var result = await lookup.ExecuteReaderAsync(CommandBehavior.SingleRow))
        {
            await result.ReadAsync();
            attachedCatalog = result.IsDBNull(0) ? null : result.GetString(0);
            requestedNameInUse = !result.IsDBNull(1);
        }

        settings.InitialCatalog = SelectCatalog(settings.InitialCatalog, dataFile, attachedCatalog, requestedNameInUse);
        if (attachedCatalog is null)
        {
            if (File.Exists(dataFile))
            {
                string logFile = Path.Combine(Path.GetDirectoryName(dataFile)!, Path.GetFileNameWithoutExtension(dataFile) + "_log.ldf");
                await using var attach = master.CreateCommand();
                attach.CommandText = AttachSql(db, settings.InitialCatalog, dataFile, File.Exists(logFile) ? logFile : null);
                await attach.ExecuteNonQueryAsync();
            }
            else
            {
                // Let EF create a fresh database at the requested project path.
                db.Database.SetConnectionString(settings.ConnectionString);
                await db.GetService<IRelationalDatabaseCreator>().CreateAsync();
            }
        }

        // The server now owns this registration. App requests connect by its actual name.
        settings.Remove("AttachDbFilename");
        db.Database.SetConnectionString(settings.ConnectionString);
    }

    internal static string SelectCatalog(string requested, string dataFile, string? attachedCatalog, bool requestedNameInUse)
    {
        if (attachedCatalog is not null) return attachedCatalog;
        return requestedNameInUse ? "VierHotel_" + FileFingerprint(dataFile) : requested;
    }

    private static string FileFingerprint(string path)
    {
        var fullPath = Path.GetFullPath(path);
        if (OperatingSystem.IsWindows()) fullPath = fullPath.ToUpperInvariant();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fullPath)))[..24];
    }

    internal static string AttachSql(HotelDbContext db, string catalog, string dataFile, string? logFile)
    {
        // CREATE DATABASE requires literals. Use the SQL Server provider to quote each value.
        var identifiers = db.GetService<ISqlGenerationHelper>();
        var strings = db.GetService<IRelationalTypeMappingSource>().GetMapping(typeof(string));
        string FileSpec(string path) => $"(FILENAME = {strings.GenerateSqlLiteral(path)})";
        var files = FileSpec(dataFile);
        if (logFile is not null) files += ", " + FileSpec(logFile);
        return $"CREATE DATABASE {identifiers.DelimitIdentifier(catalog)} ON {files} FOR ATTACH";
    }
}
