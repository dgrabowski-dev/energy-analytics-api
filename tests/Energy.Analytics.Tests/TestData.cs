namespace Energy.Analytics.Tests;

internal static class TestData
{
    /// <summary>A Monday.</summary>
    public static readonly DateOnly Monday = new(2026, 3, 2);

    /// <summary>Hourly readings for one day, with the kWh for each hour chosen by <paramref name="kwhAtHour"/>.</summary>
    public static IEnumerable<IntervalReading> Day(DateOnly date, Func<int, double> kwhAtHour, int hours = 24) =>
        Enumerable.Range(0, hours).Select(h => new IntervalReading(date.ToDateTime(new TimeOnly(h, 0)), kwhAtHour(h)));

    /// <summary>2 kWh every hour, plus 8 kWh more during 08:00 to 18:00.</summary>
    public static double OfficeHour(int hour) => hour is >= 8 and < 18 ? 10 : 2;
}
