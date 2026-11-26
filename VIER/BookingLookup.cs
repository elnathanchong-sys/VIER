namespace VIER;

// one guest stay, the only booking details the Additional Service module needs
public class StayInfo
{
    public string BookingRef { get; set; } = "";
    public string GuestEmail { get; set; } = "";
    public string RoomNumber { get; set; } = "";
    public DateTime CheckIn { get; set; }
    public DateTime CheckOut { get; set; }
    public int Guests { get; set; }

    // the guest is in the hotel right now
    public bool IsCurrent => CheckIn <= DateTime.Now && DateTime.Now < CheckOut;

    // the stay is over
    public bool HasEnded => DateTime.Now >= CheckOut;

    public string Label => $"{BookingRef} · Room {RoomNumber} · {CheckIn:d MMM} – {CheckOut:d MMM yyyy}";
}

// what my modules ask the Booking module (Jefferson)
public interface IBookingLookup
{
    // stays of this guest that have not ended yet
    List<StayInfo> StaysFor(string guestEmail);

    // one stay by its booking reference (null if not found)
    StayInfo? Find(string bookingRef);
}

// TEMPORARY: fake bookings until Jefferson's Booking table exists.
// To switch to the real bookings, write a class that reads his table, implements IBookingLookup,
// and change the one line in Program.cs: builder.Services.AddScoped<IBookingLookup, TempBookingLookup>();
public class TempBookingLookup : IBookingLookup
{
    // dates are worked out from today, so the demo always has a current stay
    private static List<StayInfo> AllStays()
    {
        DateTime today = DateTime.Today;

        return
        [
            // Tan Wei Ming is staying now
            new StayInfo
            {
                BookingRef = "BK-1001", GuestEmail = "guest@vier.com", RoomNumber = "305", Guests = 2,
                CheckIn = today.AddDays(-1).AddHours(14), CheckOut = today.AddDays(3).AddHours(12)
            },
            // ... and has another stay later
            new StayInfo
            {
                BookingRef = "BK-1002", GuestEmail = "guest@vier.com", RoomNumber = "412", Guests = 2,
                CheckIn = today.AddDays(12).AddHours(14), CheckOut = today.AddDays(15).AddHours(12)
            },
            // Sarah Lee arrives in 5 days
            new StayInfo
            {
                BookingRef = "BK-1003", GuestEmail = "guest2@vier.com", RoomNumber = "210", Guests = 3,
                CheckIn = today.AddDays(5).AddHours(14), CheckOut = today.AddDays(8).AddHours(12)
            },
        ];
    }

    public List<StayInfo> StaysFor(string guestEmail)
    {
        return AllStays()
            .Where(s => s.GuestEmail == guestEmail && !s.HasEnded)
            .OrderBy(s => s.CheckIn)
            .ToList();
    }

    public StayInfo? Find(string bookingRef)
    {
        return AllStays().FirstOrDefault(s => s.BookingRef == bookingRef);
    }
}
