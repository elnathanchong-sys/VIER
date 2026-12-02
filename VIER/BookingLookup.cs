using Microsoft.EntityFrameworkCore;
using VIER.Models;

namespace VIER;

// one room of one booking (= one Reservation): the booking details the service and housekeeping parts need
public class StayInfo
{
    public int ReservationId { get; set; }          // which room of the booking (used in the forms)
    public string BookingRef { get; set; } = "";    // BK-YYMMDD-### (online) or VR-0012 (front desk)
    public string GuestEmail { get; set; } = "";
    public string RoomNumber { get; set; } = "";
    public string RoomType { get; set; } = "";
    public ReservationStatus Status { get; set; }
    public DateTime CheckIn { get; set; }           // check-in date at 3:00 pm
    public DateTime CheckOut { get; set; }          // check-out date at 11:00 am
    public int Guests { get; set; }

    // the guest is in the room right now (checked in)
    public bool IsCurrent => Status == ReservationStatus.CheckedIn;

    // the stay is over (left, never came, cancelled, or past check-out time)
    public bool HasEnded => Status == ReservationStatus.CheckedOut || Status == ReservationStatus.NoShow ||
                            Status == ReservationStatus.Cancelled || DateTime.Now >= CheckOut;

    // Booking & Reservation: like real hotels, the room number is only told at check-in
    // (before that the guest sees the room type, so the hotel can still move the booking to another room)
    public bool ShowNumber => Status == ReservationStatus.CheckedIn || Status == ReservationStatus.CheckedOut;
    public string RoomText => ShowNumber ? $"Room {RoomNumber}" : RoomType;

    public string Label => $"{BookingRef} · {RoomText} · {CheckIn:d MMM} – {CheckOut:d MMM yyyy}";
}

// what the service and housekeeping parts need from the Booking & Reservation module
public interface IBookingLookup
{
    // rooms of this guest's bookings that have not ended yet (earliest first)
    List<StayInfo> StaysFor(string guestEmail);

    // one room of a booking by its reservation id (null if not found)
    StayInfo? Find(int reservationId);

    // rooms with a guest checked in on this day (used for the daily cleaning)
    List<StayInfo> StaysOn(DateTime day);
}

// reads the real bookings (Reservation table)
public class DbBookingLookup(DB db) : IBookingLookup
{
    // hotel times: bookings only store the dates
    public const int CheckInHour = 15;     // 3:00 pm
    public const int CheckOutHour = 11;    // 11:00 am

    // reservations with their room and room type
    private IQueryable<Reservation> WithRoom()
    {
        return db.Reservations.Include(r => r.Room).ThenInclude(m => m.RoomType);
    }

    // one reservation as a stay
    private static StayInfo ToStay(Reservation r)
    {
        return new StayInfo
        {
            ReservationId = r.Id,
            BookingRef = r.BookingRef ?? r.Code,
            GuestEmail = r.CustomerEmail,
            RoomNumber = r.Room.Number,
            RoomType = r.Room.RoomType.Name,
            Status = r.Status,
            CheckIn = r.CheckIn.ToDateTime(new TimeOnly(CheckInHour, 0)),
            CheckOut = r.CheckOut.ToDateTime(new TimeOnly(CheckOutHour, 0)),
            Guests = r.Guests
        };
    }

    public List<StayInfo> StaysFor(string guestEmail)
    {
        return WithRoom()
            .Where(r => r.CustomerEmail == guestEmail &&
                        (r.Status == ReservationStatus.Confirmed || r.Status == ReservationStatus.CheckedIn))
            .ToList()
            .Select(ToStay)
            .Where(s => !s.HasEnded)
            .OrderBy(s => s.CheckIn)
            .ToList();
    }

    public StayInfo? Find(int reservationId)
    {
        var r = WithRoom().FirstOrDefault(x => x.Id == reservationId);
        return r == null ? null : ToStay(r);
    }

    public List<StayInfo> StaysOn(DateTime day)
    {
        var date = DateOnly.FromDateTime(day);

        return WithRoom()
            .Where(r => r.Status == ReservationStatus.CheckedIn && r.CheckIn <= date && r.CheckOut >= date)
            .ToList()
            .Select(ToStay)
            .ToList();
    }
}
