namespace VIER.Services;

public sealed class HotelClock
{
    public DateOnly Today => DateOnly.FromDateTime(Clock.Now);
    public bool IsDemo => Clock.Offset != TimeSpan.Zero;
}

public sealed class BusinessRuleException(string message) : Exception(message);
