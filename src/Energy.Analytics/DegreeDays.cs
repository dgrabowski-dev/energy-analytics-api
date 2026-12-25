namespace Energy.Analytics;

/// <summary>A day's mean temperature and degree days.</summary>
public sealed record DailyWeather(DateOnly Date, double MeanTemperatureC, double HeatingDegreeDays, double CoolingDegreeDays);

public sealed record DegreeDayOptions
{
    public static readonly DegreeDayOptions Default = new();

    /// <summary>15.5 °C is the conventional UK heating base temperature.</summary>
    public double HeatingBaseC { get; init; } = 15.5;

    /// <summary>A common cooling base. Buildings differ, so treat it as a setting, not a constant.</summary>
    public double CoolingBaseC { get; init; } = 18.0;

    /// <summary>Days with fewer hourly observations than this are skipped.</summary>
    public int MinimumObservations { get; init; } = 18;
}

public static class DegreeDays
{
    /// <summary>
    /// Daily degree days by the mean-temperature method: HDD = max(0, base - daily mean).
    /// Simple and transparent. The UK Met Office method, which uses daily max and min, gives slightly different values.
    /// </summary>
    public static IReadOnlyList<DailyWeather> FromObservations(IEnumerable<TemperatureReading> observations, DegreeDayOptions? options = null)
    {
        options ??= DegreeDayOptions.Default;

        return observations
            .GroupBy(o => DateOnly.FromDateTime(o.LocalTime))
            .Where(day => day.Count() >= options.MinimumObservations)
            .Select(day =>
            {
                var mean = day.Average(o => o.TemperatureC);
                return new DailyWeather(
                    day.Key,
                    mean,
                    Math.Max(0, options.HeatingBaseC - mean),
                    Math.Max(0, mean - options.CoolingBaseC));
            })
            .OrderBy(d => d.Date)
            .ToList();
    }
}
