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

// what the service and housekeeping parts need from the Booking & Reservation module
public interface IBookingLookup
{
    // stays of this guest that have not ended yet
    List<StayInfo> StaysFor(string guestEmail);

    // one stay by its booking reference (null if not found)
    StayInfo? Find(string bookingRef);

    // every stay that has a guest in the hotel on this day (used for the daily cleaning)
    List<StayInfo> StaysOn(DateTime day);
}

// TEMPORARY: test bookings until the Booking & Reservation table is in DB.cs.
// To switch to the real bookings, write a class that reads his table, implements IBookingLookup,
// and change the one line in Program.cs: builder.Services.AddScoped<IBookingLookup, TempBookingLookup>();
public class TempBookingLookup : IBookingLookup
{
    // test data: dates are worked out from today, so there is always a current stay
    private static List<StayInfo> AllStays()
    {
        DateTime today = DateTime.Today;

        List<StayInfo> stays =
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

        // test data: 29 more guests, so the hotel has 30 rooms in use today (60 rooms: floors 1-6, rooms x01-x10)
        string[] rooms =
        [
            "101", "102", "104", "106", "108", "109",
            "201", "203", "204", "205", "207", "209",
            "301", "302", "303", "306", "308", "310",
            "401", "402", "404", "406", "407", "409",
            "501", "503", "505", "507", "510"
        ];

        for (int i = 0; i < rooms.Length; i++)
        {
            // every 7th guest arrives today, the next one leaves today, the rest are in the middle of their stay
            int arriveDay = i % 7 == 0 ? 0 : -1 - (i % 3);
            int leaveDay = i % 7 == 1 ? 0 : 1 + (i % 4);

            stays.Add(new StayInfo
            {
                BookingRef = $"BK-{2001 + i}",
                GuestEmail = $"demo{i + 1}@vier.com",
                RoomNumber = rooms[i],
                Guests = 1 + (i % 3),
                CheckIn = today.AddDays(arriveDay).AddHours(14),
                CheckOut = today.AddDays(leaveDay).AddHours(12)
            });
        }

        return stays;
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

    public List<StayInfo> StaysOn(DateTime day)
    {
        // the stay started on or before this day and ends on or after it
        return AllStays()
            .Where(s => s.CheckIn.Date <= day.Date && s.CheckOut.Date >= day.Date)
            .ToList();
    }
}
