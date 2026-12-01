using VIER.Models;

namespace VIER;

// rules shared by the room pages and the guest booking pages
public static class BookingRules
{
    // a reservation that still holds its room (not cancelled, not finished)
    public static bool HoldsRoom(ReservationStatus status)
    {
        return status == ReservationStatus.Confirmed || status == ReservationStatus.CheckedIn;
    }

    // RM shown on screen from cents, e.g. 38000 -> "RM 380.00"
    public static string Money(long cents)
    {
        return Helper.RM(cents / 100m);
    }
}
