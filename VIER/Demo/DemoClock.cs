namespace VIER;

// ===================== TEMPORARY: Demo clock (presentation only, not for the real system) =====================
// moves the hotel clock (Clock.cs) during a demo, e.g. to 3:05 pm to show online check-in.
// Kept in memory only: restarting the website goes back to the real time.
// To remove it: delete the whole Demo folder (nothing else needs to change).
public static class DemoClock
{
    // switched on in appsettings.json: "DemoClock": { "Enabled": true } (missing = off)
    // read once, here, so the rest of the website needs no change for the demo clock
    private static readonly Lazy<bool> enabled = new(() =>
        new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables()
            .Build()
            .GetValue("DemoClock:Enabled", false));

    public static bool Enabled => enabled.Value;

    // true while the time is moved away from the real time
    public static bool Moved => Clock.Offset != TimeSpan.Zero;

    // move the hotel time to this moment: forward, or back again, but never before the real time
    // (going back does not undo anything that happened, e.g. a checked-out guest stays checked out)
    // returns null when done, otherwise why not
    public static string? MoveTo(DateTime target)
    {
        if (!Enabled)
        {
            return "The demo clock is turned off.";
        }

        if (target < DateTime.Now.AddMinutes(-1))
        {
            return "The demo clock can't go before the real time.";
        }

        if (target > DateTime.Now.AddDays(60))
        {
            return "The demo clock can move up to 60 days ahead.";
        }

        Clock.Offset = target - DateTime.Now;
        return null;
    }

    // back to the real time
    public static void Reset()
    {
        Clock.Offset = TimeSpan.Zero;
    }
}
