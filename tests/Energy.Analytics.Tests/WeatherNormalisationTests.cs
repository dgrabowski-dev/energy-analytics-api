namespace Energy.Analytics.Tests;

public sealed class WeatherNormalisationTests
{
    private static readonly OperatingSchedule Office = OperatingSchedule.WeekdaysEightToSix;
    private static readonly DateOnly BaselineStart = new(2025, 1, 1);
    private static readonly DateOnly ReportingStart = new(2026, 1, 1);

    /// <summary>A year of weather: a seasonal cycle, shifted colder by <paramref name="colder"/> degrees.</summary>
    private static List<DailyWeather> Year(DateOnly start, double colder = 0) =>
        Enumerable.Range(0, 365).Select(i =>
        {
            var mean = 10 - colder + (8 * Math.Sin(2 * Math.PI * (i - 100) / 365));
            return new DailyWeather(start.AddDays(i), mean, Math.Max(0, 15.5 - mean), Math.Max(0, mean - 18));
        }).ToList();

    /// <summary>A building that uses 200 kWh a day, 12 kWh per heating degree day, and 300 kWh more on open days.</summary>
    private static List<DailyUsage> Use(IEnumerable<DailyWeather> weather, double factor = 1) =>
        weather.Select(w =>
        {
            var kwh = factor * (200 + (12 * w.HeatingDegreeDays) + (Office.IsOpenDay(w.Date) ? 300 : 0));
            return new DailyUsage(w.Date, kwh, 24, true, 0, 0, 0, 0, 0);
        }).ToList();

    [Fact]
    public void Colder_year_with_the_same_behaviour_shows_no_change()
    {
        var baselineWeather = Year(BaselineStart);
        var reportingWeather = Year(ReportingStart, colder: 2);

        var result = WeatherNormalisation.Compare(Use(baselineWeather), Use(reportingWeather), baselineWeather.Concat(reportingWeather), Office);

        // The raw totals differ, but only because of the weather.
        Assert.True(result.ActualKwh > Use(baselineWeather).Sum(d => d.Kwh));
        Assert.Equal(0, result.DifferencePercent, precision: 6);
        Assert.True(result.ModelIsReliable);
    }

    [Fact]
    public void Real_ten_percent_saving_is_found_despite_a_colder_year()
    {
        var baselineWeather = Year(BaselineStart);
        var reportingWeather = Year(ReportingStart, colder: 2);

        var result = WeatherNormalisation.Compare(Use(baselineWeather), Use(reportingWeather, factor: 0.9), baselineWeather.Concat(reportingWeather), Office);

        Assert.Equal(-0.10, result.DifferencePercent, precision: 6);
        Assert.Equal(365, result.ReportingDays.Count);
    }

    [Fact]
    public void Short_baseline_is_rejected()
    {
        var weather = Year(BaselineStart).Take(30).ToList();

        Assert.Throws<InsufficientDataException>(() => WeatherNormalisation.Compare(Use(weather), Use(weather), weather, Office));
    }

    [Fact]
    public void Days_without_weather_or_with_gaps_are_left_out()
    {
        var weather = Year(BaselineStart);
        var usage = Use(weather);
        usage[10] = usage[10] with { IsComplete = false };

        var result = WeatherNormalisation.Compare(usage, usage, weather.Where(w => w.Date != usage[20].Date), Office);

        Assert.Equal(363, result.ReportingDays.Count);
    }
}
