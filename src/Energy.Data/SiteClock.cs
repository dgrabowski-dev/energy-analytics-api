namespace Energy.Data;

/// <summary>Converts between stored UTC timestamps and a site's local time.</summary>
public static class SiteClock
{
    public static TimeZoneInfo Zone(string timeZoneId) => TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);

    public static DateTime ToLocal(DateTime utc, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);

    /// <summary>
    /// A UTC window that certainly contains every reading for the local dates [from, to). It is a day wider
    /// on each side, because offsets reach ±14 hours; the analysis drops readings outside the local dates.
    /// </summary>
    public static (DateTime FromUtc, DateTime ToUtc) UtcWindow(DateOnly from, DateOnly to) =>
        (from.AddDays(-1).ToDateTime(TimeOnly.MinValue), to.AddDays(1).ToDateTime(TimeOnly.MinValue));
}
