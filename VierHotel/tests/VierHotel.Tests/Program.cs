using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VierHotel.Web.Data;
using VierHotel.Web.Models;
using VierHotel.Web.Services;
using VierHotel.Web.ViewModels;

// Each fixture owns a uniquely named SQL Server LocalDB database.
var tests = new List<(string Name, Func<Task> Run)>();
void Test(string name, Func<Task> run) => tests.Add((name, run));
void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new Exception($"Expected {expected}, got {actual}.");
}
async Task Reject(Func<Task> operation)
{
    try { await operation(); }
    catch (BusinessRuleException) { return; }
    throw new Exception("Expected the business rule to reject this operation.");
}

Test("Reservation and invoice are created together with rate snapshots", async () =>
{
    await using var f = await Fixture.Create();
    var b = await f.Book(); var read = (await f.Hotel.Reservation(b.Id))!;
    Equal(2, read.Nights); Equal(20000L, BillingRules.Calculate(read.Invoice).TotalCents);
    Equal(read.CustomerId, read.Invoice.CustomerId); Equal(1, await f.Db.Invoices.CountAsync());
});
Test("Overlapping bookings are rejected without creating another invoice", async () =>
{
    await using var f = await Fixture.Create(); await f.Book();
    await Reject(async () => await f.Book(start: f.Today.AddDays(1), end: f.Today.AddDays(3)));
    Equal(1, await f.Db.Reservations.CountAsync()); Equal(1, await f.Db.Invoices.CountAsync());
});
Test("Departure-day boundary permits the next booking", async () =>
{
    await using var f = await Fixture.Create(); await f.Book();
    await f.Book(start: f.Today.AddDays(2), end: f.Today.AddDays(3));
    Equal(2, await f.Db.Reservations.CountAsync());
});
Test("Invalid dates, excessive stay and over-capacity guests are rejected", async () =>
{
    await using var f = await Fixture.Create();
    await Reject(async () => await f.Book(end: f.Today));
    await Reject(async () => await f.Book(start: f.Today.AddDays(-1)));
    await Reject(async () => await f.Book(end: f.Today.AddDays(366)));
    await Reject(async () => await f.Hotel.SaveReservation(f.BookingForm(guests: 3), "Test"));
    Equal(0, await f.Db.Reservations.CountAsync());
});
Test("Room cleaning blocks same-day bookings but permits future stays", async () =>
{
    await using var f = await Fixture.Create();
    await f.Hotel.ChangeRoomStatus(f.Room.Id, OperationalStatus.Cleaning, "Test");
    await Reject(async () => await f.Book());
    Equal(0, (await f.Hotel.AvailableRooms(f.Today, f.Today.AddDays(1))).Count);
    await f.Book(start: f.Today.AddDays(1), end: f.Today.AddDays(3));
});
Test("Maintenance blocks booking and cannot start with upcoming bookings", async () =>
{
    await using var f = await Fixture.Create();
    await f.Hotel.ChangeRoomStatus(f.Room.Id, OperationalStatus.Maintenance, "Test");
    await Reject(async () => await f.Book());
    await f.Hotel.ChangeRoomStatus(f.Room.Id, OperationalStatus.Ready, "Test"); await f.Book();
    await Reject(async () => await f.Hotel.ChangeRoomStatus(f.Room.Id, OperationalStatus.Maintenance, "Test"));
});
Test("Check-in requires a ready room and the correct date window", async () =>
{
    await using var f = await Fixture.Create(); var b = await f.Book();
    await f.Hotel.ChangeRoomStatus(f.Room.Id, OperationalStatus.Cleaning, "Test");
    await Reject(async () => await f.Hotel.CheckIn(b.Id, "Test"));
    await f.Hotel.ChangeRoomStatus(f.Room.Id, OperationalStatus.Ready, "Test");
    await f.Hotel.CheckIn(b.Id, "Test");
    Equal(ReservationStatus.CheckedIn, (await f.Hotel.Reservation(b.Id))!.Status);
    await Reject(async () => await f.Hotel.ChangeRoomStatus(f.Room.Id, OperationalStatus.Cleaning, "Test"));
    await Reject(async () => await f.Hotel.Cancel(b.Id, "Test"));
});
Test("A future guest cannot check in early", async () =>
{
    await using var f = await Fixture.Create(); var b = await f.Book(start: f.Today.AddDays(2), end: f.Today.AddDays(4));
    await Reject(async () => await f.Hotel.CheckIn(b.Id, "Test"));
});
Test("Partial payment leaves a balance and blocks checkout", async () =>
{
    await using var f = await Fixture.Create(); var b = await f.Book(); await f.Hotel.CheckIn(b.Id, "Test");
    await f.Pay(b, 50m); var t = BillingRules.Calculate((await f.Hotel.Invoice(b.Invoice.Id))!);
    Equal(15000L, t.BalanceCents); Equal("Partially paid", t.Status);
    await Reject(async () => await f.Hotel.CheckOut(b.Id, "Test"));
});
Test("Settled checkout retains invoice and sends room to cleaning", async () =>
{
    await using var f = await Fixture.Create(); var b = await f.Book(); await f.Hotel.CheckIn(b.Id, "Test");
    await f.Pay(b, 200m); await f.Hotel.CheckOut(b.Id, "Test");
    var read = (await f.Hotel.Reservation(b.Id))!;
    Equal(ReservationStatus.CheckedOut, read.Status); Equal(f.Today, read.ActualCheckOut!.Value);
    Equal(OperationalStatus.Cleaning, read.Room.OperationalStatus); Equal("Paid", BillingRules.Calculate(read.Invoice).Status);
    await Reject(async () => await f.Hotel.AddAdjustment(new() { InvoiceId = b.Invoice.Id, Amount = 1, Description = "Late extra" }, "Test"));
});
Test("Zero, negative, excess and fractional-cent payments are rejected", async () =>
{
    await using var f = await Fixture.Create(); var b = await f.Book();
    foreach (decimal amount in new[] { 0m, -1m, 200.01m, 1.001m }) await Reject(async () => await f.Pay(b, amount));
    Equal(0, await f.Db.Transactions.CountAsync());
});
Test("Invalid payment methods and dates are rejected", async () =>
{
    await using var f = await Fixture.Create(); var b = await f.Book(); var form = f.PaymentForm(b, 20);
    form.Method = PaymentMethod.NotRecorded; await Reject(async () => await f.Hotel.RecordPayment(form, "Test"));
    form.Method = PaymentMethod.Cash; form.RecordedOn = f.Today.AddDays(1); await Reject(async () => await f.Hotel.RecordPayment(form, "Test"));
    form.RecordedOn = f.Today.AddDays(-1); await Reject(async () => await f.Hotel.RecordPayment(form, "Test"));
});
Test("Repeated payment submission is idempotent; changed reuse is rejected", async () =>
{
    await using var f = await Fixture.Create(); var b = await f.Book(); var form = f.PaymentForm(b, 50);
    var first = await f.Hotel.RecordPayment(form, "Test"); var second = await f.Hotel.RecordPayment(form, "Test");
    Equal(first.Id, second.Id); Equal(1, await f.Db.Transactions.CountAsync());
    form.Amount = 60; await Reject(async () => await f.Hotel.RecordPayment(form, "Test"));
});
Test("Charges and discounts calculate correctly", async () =>
{
    await using var f = await Fixture.Create(); var b = await f.Book();
    await f.Hotel.AddAdjustment(new() { InvoiceId = b.Invoice.Id, Kind = AdjustmentKind.Charge, Description = "Breakfast", Amount = 30 }, "Test");
    await f.Hotel.AddAdjustment(new() { InvoiceId = b.Invoice.Id, Kind = AdjustmentKind.Discount, Description = "Loyalty", Amount = 10 }, "Test");
    Equal(22000L, BillingRules.Calculate((await f.Hotel.Invoice(b.Invoice.Id))!).TotalCents);
    await Reject(async () => await f.Hotel.AddAdjustment(new() { InvoiceId = b.Invoice.Id, Kind = AdjustmentKind.Discount, Description = "Too much", Amount = 221 }, "Test"));
});
Test("Paid cancellation retains booking and payment and creates refund due", async () =>
{
    await using var f = await Fixture.Create(); var b = await f.Book(); await f.Pay(b, 200); await f.Hotel.Cancel(b.Id, "Test");
    var read = (await f.Hotel.Reservation(b.Id))!; var totals = BillingRules.Calculate(read.Invoice);
    Equal(ReservationStatus.Cancelled, read.Status); Equal(0L, totals.TotalCents); Equal(20000L, totals.RefundDueCents);
    Equal(1, await f.Db.Transactions.CountAsync()); Equal(1, await f.Db.Reservations.CountAsync());
    await Reject(async () => await f.Pay(b, 1));
    await f.Book(); // The cancelled booking releases inventory.
});
Test("Refund links to original payment and cannot exceed payment or credit", async () =>
{
    await using var f = await Fixture.Create(); var b = await f.Book(); var payment = await f.Pay(b, 100); await f.Pay(b, 100); await f.Hotel.Cancel(b.Id, "Test");
    var form = f.PaymentForm(b, 101); form.IsRefund = true; form.OriginalPaymentId = payment.Id; form.Notes = "Cancelled stay";
    await Reject(async () => await f.Hotel.RecordPayment(form, "Test"));
    form.Amount = 60; var refund = await f.Hotel.RecordPayment(form, "Test");
    Equal(payment.Id, refund.OriginalPaymentId!.Value);
    var invoice = (await f.Hotel.Invoice(b.Invoice.Id))!;
    Equal(4000L, BillingRules.Unrefunded(invoice,payment.Id)); Equal(14000L, BillingRules.Calculate(invoice).RefundDueCents);
    form.RequestId = Guid.NewGuid(); form.Amount = 41; await Reject(async () => await f.Hotel.RecordPayment(form, "Test"));
});
Test("Refund cannot borrow a payment from another invoice", async () =>
{
    await using var f = await Fixture.Create(); var first = await f.Book(); var payment = await f.Pay(first, 200); await f.Hotel.Cancel(first.Id, "Test");
    var second = await f.Book(); await f.Pay(second, 200); await f.Hotel.Cancel(second.Id, "Test");
    var form = f.PaymentForm(second, 50); form.IsRefund = true; form.OriginalPaymentId = payment.Id; form.Notes = "Wrong invoice";
    await Reject(async () => await f.Hotel.RecordPayment(form, "Test"));
});
Test("A fully refunded cancellation is settled without deleting entries", async () =>
{
    await using var f = await Fixture.Create(); var b = await f.Book(); var payment = await f.Pay(b, 200); await f.Hotel.Cancel(b.Id, "Test");
    var form = f.PaymentForm(b, 200); form.IsRefund = true; form.OriginalPaymentId = payment.Id; form.Notes = "Cancelled stay";
    await f.Hotel.RecordPayment(form, "Test"); var t = BillingRules.Calculate((await f.Hotel.Invoice(b.Invoice.Id))!);
    Equal(0L, t.RefundDueCents); Equal(0L, t.NetPaidCents); Equal("Cancelled", t.Status); Equal(2, await f.Db.Transactions.CountAsync());
});
Test("Discount after payment creates refundable credit and blocks checkout", async () =>
{
    await using var f = await Fixture.Create(); var b = await f.Book(); await f.Hotel.CheckIn(b.Id, "Test"); var paid = await f.Pay(b, 200);
    await f.Hotel.AddAdjustment(new() { InvoiceId = b.Invoice.Id, Kind = AdjustmentKind.Discount, Description = "Guest goodwill", Amount = 30 }, "Test");
    await Reject(async () => await f.Hotel.CheckOut(b.Id, "Test"));
    var form = f.PaymentForm(b, 31); form.IsRefund = true; form.OriginalPaymentId = paid.Id; form.Notes = "Goodwill refund";
    await Reject(async () => await f.Hotel.RecordPayment(form, "Test"));
    form.Amount = 30; await f.Hotel.RecordPayment(form, "Test"); await f.Hotel.CheckOut(b.Id, "Test");
    Equal(ReservationStatus.CheckedOut, (await f.Hotel.Reservation(b.Id))!.Status);
});
Test("A stale edit cannot overwrite a reservation", async () =>
{
    await using var f = await Fixture.Create(); var b = await f.Book(); var form = f.BookingForm(); form.Id = b.Id; form.Version = b.Version;
    await f.Hotel.SaveReservation(form, "Test");
    await Reject(async () => await f.Hotel.SaveReservation(form, "Test"));
});
Test("Changing the room rate leaves previous reservation rates unchanged", async () =>
{
    await using var f = await Fixture.Create(); var b = await f.Book();
    await f.Hotel.SaveRoom(new() { Id = f.Room.Id, Version = f.Room.Version, Number = "101", Floor = 1, Capacity = 2, NightlyRate = 150 }, "Test");
    var form = f.BookingForm(); form.Id = b.Id; form.Version = b.Version; await f.Hotel.SaveReservation(form, "Test");
    Equal(10000L, (await f.Hotel.Reservation(b.Id))!.NightlyRateCents);
    var next = await f.Book(start:f.Today.AddDays(2),end:f.Today.AddDays(3)); Equal(15000L, next.NightlyRateCents);
});
Test("Paid reservations cannot be reassigned to another customer", async () =>
{
    await using var f = await Fixture.Create(); var b = await f.Book(); await f.Pay(b, 50);
    var other = await f.Hotel.SaveCustomer(new() { Name = "Other", Email = "other@example.test" }, "Test");
    var form = f.BookingForm(); form.Id = b.Id; form.Version = b.Version; form.CustomerId = other.Id;
    await Reject(async () => await f.Hotel.SaveReservation(form, "Test"));
});
Test("Customer email uniqueness is case insensitive", async () =>
{
    await using var f = await Fixture.Create();
    await Reject(async () => await f.Hotel.SaveCustomer(new() { Name = "Duplicate", Email = "GUEST@EXAMPLE.TEST" }, "Test"));
    Equal(1, await f.Db.Customers.CountAsync());
});
Test("Inactive customers and rooms cannot receive bookings", async () =>
{
    await using var f = await Fixture.Create();
    await f.Hotel.SaveCustomer(new() { Id=f.Customer.Id, Version=f.Customer.Version, Name=f.Customer.Name, Email=f.Customer.Email, IsActive=false }, "Test");
    await Reject(async () => await f.Book());
    await f.Hotel.SaveCustomer(new() { Id=f.Customer.Id, Version=f.Customer.Version, Name=f.Customer.Name, Email=f.Customer.Email, IsActive=true }, "Test");
    await f.Hotel.SaveRoom(new() { Id=f.Room.Id, Version=f.Room.Version, Number="101", Floor=1, Capacity=2, NightlyRate=100, IsActive=false }, "Test");
    await Reject(async () => await f.Book());
});
Test("Rooms with active bookings cannot be deactivated or undersized", async () =>
{
    await using var f = await Fixture.Create(); await f.Hotel.SaveReservation(f.BookingForm(guests:2), "Test");
    await Reject(async () => await f.Hotel.SaveRoom(new() { Id=f.Room.Id, Version=f.Room.Version, Number="101", Floor=1, Capacity=2, NightlyRate=100, IsActive=false }, "Test"));
    await Reject(async () => await f.Hotel.SaveRoom(new() { Id=f.Room.Id, Version=f.Room.Version, Number="101", Floor=1, Capacity=1, NightlyRate=100 }, "Test"));
});
Test("Sample import is repeatable without duplicates and preserves unknown payment metadata", async () =>
{
    await using var f = await Fixture.Create(empty:true);
    await HotelDatabase.Initialize(f.Db, f.Clock, AppContext.BaseDirectory);
    await HotelDatabase.Initialize(f.Db, f.Clock, AppContext.BaseDirectory);
    Equal(28, await f.Db.Customers.CountAsync()); Equal(24, await f.Db.Rooms.CountAsync()); Equal(31, await f.Db.Reservations.CountAsync());
    var payments = await f.Db.Transactions.ToListAsync();
    Equal(true, payments.Count > 0 && payments.All(p => p.IsImported && p.RecordedOn == null && p.Method == PaymentMethod.NotRecorded));
});
Test("CSV quotes text and neutralises spreadsheet formulas", () =>
{
    string csv = System.Text.Encoding.UTF8.GetString(Csv.Write([new[] { "=1+1", "Quoted \"name\"", "Normal" }]));
    Equal(true, csv.Contains("\"'=1+1\"")); Equal(true,csv.Contains("\"Quoted \"\"name\"\"\"")); return Task.CompletedTask;
});
Test("A LocalDB hotel started empty keeps saved customers across restarts", async () =>
{
    await using var f = await Fixture.Create(empty: true);
    var emptyHotel = new HotelClock(Options.Create(new HotelOptions { SeedSampleData = false }));
    await HotelDatabase.Initialize(f.Db, emptyHotel, AppContext.BaseDirectory);
    Equal(0, await f.Db.Customers.CountAsync());
    var guest = await f.Hotel.SaveCustomer(new() { Name = "Returning Guest", Email = "returning@example.test" }, "Test");

    await using var reopened = new HotelDbContext(f.DbOptions);
    await HotelDatabase.Initialize(reopened, f.Clock, AppContext.BaseDirectory);
    var savedGuest = await reopened.Customers.SingleAsync();
    Equal(guest.Id, savedGuest.Id);
    Equal(guest.Email, savedGuest.Email);
    Equal(0, await reopened.Rooms.CountAsync());
});
Test("Concurrent overlapping creates commit exactly one booking", async () =>
{
    await using var f = await Fixture.Create();
    var outcomes = await Task.WhenAll(Enumerable.Range(0,6).Select(async _ =>
    {
        await using var db = new HotelDbContext(f.DbOptions);
        var service = new HotelService(db, f.Clock);
        try { await service.SaveReservation(f.BookingForm(), "Test"); return true; }
        catch (BusinessRuleException) { return false; }
    }));
    Equal(1, outcomes.Count(x => x));
    Equal(1, await f.Db.Reservations.CountAsync()); Equal(1, await f.Db.Invoices.CountAsync());
});

try
{
    await using var server = new SqlConnection(Fixture.ConnectionString("master"));
    await server.OpenAsync();
}
catch (SqlException error)
{
    Console.Error.WriteLine($"Cannot run the integration suite on (localdb)\\MSSQLLocalDB: {error.Message}");
    return 1;
}

int passed = 0;
foreach (var test in tests)
{
    try { await test.Run(); passed++; Console.WriteLine($"PASS {test.Name}"); }
    catch (Exception error) { Console.WriteLine($"FAIL {test.Name}\n{error}"); }
}
Console.WriteLine($"\n{passed}/{tests.Count} tests passed.");
return passed == tests.Count ? 0 : 1;

sealed class Fixture : IAsyncDisposable
{
    public DbContextOptions<HotelDbContext> DbOptions { get; }
    public HotelDbContext Db { get; }
    public HotelClock Clock { get; }
    public HotelService Hotel { get; }
    public Customer Customer { get; private set; } = null!;
    public Room Room { get; private set; } = null!;
    public DateOnly Today => Clock.Today;
    public static string ConnectionString(string catalog) => new SqlConnectionStringBuilder
    {
        DataSource = @"(localdb)\MSSQLLocalDB", InitialCatalog = catalog,
        IntegratedSecurity = true, TrustServerCertificate = true, Pooling = false
    }.ConnectionString;
    private Fixture()
    {
        DbOptions = new DbContextOptionsBuilder<HotelDbContext>()
            .UseSqlServer(ConnectionString($"VierHotelTest_{Guid.NewGuid():N}")).Options;
        Db = new(DbOptions);
        Clock=new(Options.Create(new HotelOptions{ DemoDate="2026-11-12", SeedSampleData=true }));
        Hotel=new(Db,Clock);
    }
    public static async Task<Fixture> Create(bool empty=false)
    {
        var f = new Fixture();
        await f.Db.Database.EnsureCreatedAsync();
        try
        {
            if (!empty)
            {
                f.Customer=await f.Hotel.SaveCustomer(new(){Name="Test Guest",Email="guest@example.test"},"Test");
                f.Room=await f.Hotel.SaveRoom(new(){Number="101",Floor=1,Capacity=2,NightlyRate=100},"Test");
            }
            return f;
        }
        catch { await f.DisposeAsync(); throw; }
    }
    public ReservationForm BookingForm(int guests=1) => new(){CustomerId=Customer.Id,RoomId=Room.Id,CheckIn=Today,CheckOut=Today.AddDays(2),Guests=guests};
    public Task<Reservation> Book(DateOnly? start=null,DateOnly? end=null)
    {
        var form=BookingForm(); form.CheckIn=start??Today; form.CheckOut=end??Today.AddDays(2); return Hotel.SaveReservation(form,"Test");
    }
    public PaymentForm PaymentForm(Reservation booking,decimal amount) => new(){InvoiceId=booking.Invoice.Id,Amount=amount,Method=PaymentMethod.Cash,RecordedOn=Today};
    public Task<PaymentEntry> Pay(Reservation booking,decimal amount) => Hotel.RecordPayment(PaymentForm(booking,amount),"Test");
    public async ValueTask DisposeAsync()
    {
        try { await Db.Database.EnsureDeletedAsync(); }
        finally { await Db.DisposeAsync(); }
    }
}
