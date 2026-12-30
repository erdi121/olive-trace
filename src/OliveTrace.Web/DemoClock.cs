namespace OliveTrace.Web;

/// <summary>
/// The sample data ends on 30 November 2026. The demo goes on the next morning, or the olives that
/// wait for the press would seem to wait for months. All times are the local time of the mill.
/// </summary>
/// <remarks>A real mill would use <see cref="TimeProvider.System"/> here.</remarks>
public sealed class DemoClock : TimeProvider
{
    private TimeSpan behind;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override DateTimeOffset GetUtcNow() => System.GetUtcNow() - behind;

    /// <summary>Sets the clock to the morning after the last recorded event.</summary>
    public void ContinueAfter(DateTimeOffset lastEvent) =>
        StartAt(new DateTimeOffset(lastEvent.UtcDateTime.Date, TimeSpan.Zero).AddDays(1).AddHours(7.5));

    public void StartAt(DateTimeOffset now) => behind = System.GetUtcNow() - now;
}
