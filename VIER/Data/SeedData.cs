//-----------------------Boooking and Resrvation module_-----------------------------
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using VierHotel.Web.Models;
using VierHotel.Web.Services;

namespace VierHotel.Web.Data;

public static class SeedData
{
    internal static async Task Load(HotelDbContext db, HotelClock clock, string sourcePath)
    {
        using var source = JsonDocument.Parse(await File.ReadAllTextAsync(sourcePath));
        var root = source.RootElement;
        int offset = clock.Today.DayNumber - new DateOnly(2026, 11, 12).DayNumber;
        DateOnly Shift(string value) => DateOnly.Parse(value).AddDays(offset);
        string Text(JsonElement item, string key) => item.TryGetProperty(key, out var value) ? value.GetString() ?? "" : "";
        var customers = root.GetProperty("customers").EnumerateArray().Select(x => new Customer
        {
            Id = int.Parse(Text(x, "id")[1..]), Name = Text(x, "name"), Email = Text(x, "email"), NormalizedEmail = Text(x, "email").ToUpperInvariant(),
            Phone = Text(x, "phone"), Country = Text(x, "country"), Notes = Text(x, "notes"), IsVip = x.GetProperty("vip").GetBoolean()
        }).ToDictionary(x => x.Id);
        var rooms = root.GetProperty("rooms").EnumerateArray().Select(x => new Room
        {
            Id = int.Parse(Text(x, "id")), Number = Text(x, "number"), Floor = x.GetProperty("floor").GetInt32(), Capacity = x.GetProperty("capacity").GetInt32(),
            Type = Enum.Parse<RoomType>(Text(x, "type")), NightlyRateCents = x.GetProperty("rate").GetInt64() * 100,
            OperationalStatus = Text(x, "operationalStatus") switch { "cleaning" => OperationalStatus.Cleaning, "maintenance" => OperationalStatus.Maintenance, _ => OperationalStatus.Ready }
        }).ToDictionary(x => x.Id);
        await InsertWithIds(db, customers.Values);
        await InsertWithIds(db, rooms.Values);
        var reservations = new List<Reservation>();
        var invoices = new List<Invoice>();
        var payments = new List<PaymentEntry>();
        var history = new List<InvoiceEvent>();
        int receiptId = 1000;
        foreach (var item in root.GetProperty("bookings").EnumerateArray())
        {
            int id = int.Parse(Text(item, "id")[3..]), customerId = int.Parse(Text(item, "guestId")[1..]), roomId = int.Parse(Text(item, "roomId"));
            var booking = new Reservation
            {
                Id = id, Customer = customers[customerId], Room = rooms[roomId], CheckIn = Shift(Text(item, "checkin")), CheckOut = Shift(Text(item, "checkout")),
                Guests = item.GetProperty("guests").GetInt32(), NightlyRateCents = item.GetProperty("rate").GetInt64() * 100, Channel = Text(item, "channel"), Notes = Text(item, "notes"),
                CreatedOn = Shift(Text(item, "createdAt")), Status = Text(item, "status") switch { "checked-in" => ReservationStatus.CheckedIn, "checked-out" => ReservationStatus.CheckedOut, "cancelled" => ReservationStatus.Cancelled, _ => ReservationStatus.Confirmed }
            };
            var invoice = new Invoice
            {
                Id = id, ReservationId = id, CustomerId = customerId, IssuedOn = booking.CreatedOn < booking.CheckIn ? booking.CreatedOn : booking.CheckIn, DueOn = booking.CheckOut,
                RoomDescription = $"{booking.Room.Type} room {booking.Room.Number}", Nights = booking.Nights, NightlyRateCents = booking.NightlyRateCents,
                CheckIn = booking.CheckIn, CheckOut = booking.CheckOut, IsCancelled = booking.Status == ReservationStatus.Cancelled
            };
            history.Add(new() { InvoiceId = id, RecordedOn = clock.Today, Description = "Original sample reservation imported into the C# database." });
            if (Text(item, "payment") == "Paid") payments.Add(new()
            {
                Id = ++receiptId, InvoiceId = id, Kind = TransactionKind.Payment, AmountCents = booking.Nights * booking.NightlyRateCents, Method = PaymentMethod.NotRecorded, IsImported = true,
                Notes = "Imported from the original sample Paid status. The payment date and method were not recorded."
            });
            reservations.Add(booking);
            invoices.Add(invoice);
        }
        await InsertWithIds(db, reservations);
        await InsertWithIds(db, invoices);
        await InsertWithIds(db, payments);
        db.InvoiceEvents.AddRange(history);
        db.Activity.Add(new() { Title = "Vier is ready", Detail = "Original sample customers, rooms, reservations and payment records imported.", Actor = "System" });
        await db.SaveChangesAsync();
    }

    private static async Task InsertWithIds<T>(HotelDbContext db, IEnumerable<T> records) where T : class
    {
        string table = db.Model.FindEntityType(typeof(T))!.GetTableName()!;
        string identifier = db.GetService<ISqlGenerationHelper>().DelimitIdentifier(table, "dbo");
        string enable = $"SET IDENTITY_INSERT {identifier} ON";
        string disable = $"SET IDENTITY_INSERT {identifier} OFF";
        await db.Database.ExecuteSqlRawAsync(enable);
        try
        {
            db.Set<T>().AddRange(records);
            await db.SaveChangesAsync();
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync(disable);
        }
    }
}
