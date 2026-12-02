namespace VIER;

// the hotel clock: every page and rule reads the time from here instead of DateTime.Now.
// Normally it is just the real time (Offset = 0). The TEMPORARY demo clock in the Demo folder
// can move it for presentations; deleting that folder leaves this as the real time.
public static class Clock
{
    private static readonly object locker = new();
    private static TimeSpan offset = TimeSpan.Zero;

    public static DateTime Now
    {
        get
        {
            lock (locker)
            {
                return DateTime.Now + offset;
            }
        }
    }

    public static DateTime Today => Now.Date;

    // how far the clock is moved from the real time (never before the real time)
    public static TimeSpan Offset
    {
        get
        {
            lock (locker)
            {
                return offset;
            }
        }
        set
        {
            lock (locker)
            {
                offset = value < TimeSpan.Zero ? TimeSpan.Zero : value;
            }
        }
    }
}
