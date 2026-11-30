using Microsoft.Extensions.Options;

namespace VierHotel.Web.Services;

public sealed class HotelOptions
{
    public string Name { get; set; } = "Vier";
    public string? DemoDate { get; set; }
    public int UtcOffsetHours { get; set; } = 8;
    public bool SeedSampleData { get; set; } = true;
}

public sealed class HotelClock(IOptions<HotelOptions> settings)
{
    public HotelOptions Options => settings.Value;
    public DateOnly Today => DateOnly.TryParse(Options.DemoDate, out var date) ? date : DateOnly.FromDateTime(DateTime.UtcNow.AddHours(Options.UtcOffsetHours));
    public bool IsDemo => !string.IsNullOrWhiteSpace(Options.DemoDate);
}

public sealed class BusinessRuleException(string message) : Exception(message);
