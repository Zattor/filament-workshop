namespace FilamentWorkshop.Core;

/// <summary>
/// The time as the instance sees it. Instants are kept and stored in UTC;
/// the instance's time zone only matters when a date or time is shown or a day is counted.
/// </summary>
public sealed class InstanceClock(TimeProvider timeProvider, TimeZoneInfo timeZone)
{
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();

    /// <summary>Today's date in the instance's time zone.</summary>
    public DateOnly Today => DateOnly.FromDateTime(ToInstanceTime(UtcNow).DateTime);

    /// <summary>The instant as a clock on the instance's wall shows it.</summary>
    public DateTimeOffset ToInstanceTime(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, timeZone);
}
