namespace Energy.Analytics;

/// <summary>One reporting day: what was used, and what the baseline model expected given that day's weather.</summary>
public sealed record NormalisedDay(DateOnly Date, double HeatingDegreeDays, double CoolingDegreeDays, bool OpenDay, double ActualKwh, double ExpectedKwh);

public sealed record WeatherNormalisedComparison(
    RegressionModel Model,
    bool ModelIsReliable,
    double ExpectedKwh,
    double ActualKwh,
    IReadOnlyList<NormalisedDay> ReportingDays)
{
    /// <summary>Actual minus expected. Negative means less was used than the baseline behaviour predicts: a saving.</summary>
    public double DifferenceKwh => ActualKwh - ExpectedKwh;

    public double DifferencePercent => ExpectedKwh == 0 ? 0 : DifferenceKwh / ExpectedKwh;
}

/// <summary>
/// Compares two periods fairly when their weather differs. A model of daily use against heating and cooling
/// degree days and open/closed days is fitted on the baseline, then predicts what the reporting period
/// "should" have used. This is the whole-building approach of IPMVP Option C.
/// </summary>
public static class WeatherNormalisation
{
    public const string Hdd = "HDD";
    public const string Cdd = "CDD";
    public const string OpenDay = "OpenDay";
    public const int MinimumBaselineDays = 60;

    private static readonly string[] Predictors = [Hdd, Cdd, OpenDay];

    public static WeatherNormalisedComparison Compare(
        IEnumerable<DailyUsage> baselineUsage,
        IEnumerable<DailyUsage> reportingUsage,
        IEnumerable<DailyWeather> weather,
        OperatingSchedule schedule)
    {
        var weatherByDate = weather.ToDictionary(w => w.Date);

        var baseline = Join(baselineUsage, weatherByDate, schedule);
        if (baseline.Count < MinimumBaselineDays)
        {
            throw new InsufficientDataException(
                $"The baseline has {baseline.Count} complete days with weather; at least {MinimumBaselineDays} are needed.");
        }

        var model = LinearRegression.Fit(baseline.Select(d => d.Predictors).ToList(), baseline.Select(d => d.Kwh).ToList(), Predictors);

        var reporting = Join(reportingUsage, weatherByDate, schedule)
            .Select(d => new NormalisedDay(d.Date, d.Predictors[Hdd], d.Predictors[Cdd], d.Predictors[OpenDay] == 1, d.Kwh, model.Predict(d.Predictors)))
            .ToList();
        if (reporting.Count == 0)
        {
            throw new InsufficientDataException("The reporting period has no complete days with weather.");
        }

        return new WeatherNormalisedComparison(
            model,
            ModelIsReliable: IsReliable(model),
            reporting.Sum(d => d.ExpectedKwh),
            reporting.Sum(d => d.ActualKwh),
            reporting);
    }

    /// <summary>
    /// Our threshold for a daily model, not a standard: R² of at least 0.75 and CV(RMSE) of 25% or less.
    /// (ASHRAE Guideline 14 sets 15% for monthly models and 30% for hourly; daily sits between.)
    /// </summary>
    public static bool IsReliable(RegressionModel model) => model.RSquared >= 0.75 && model.CvRmse <= 0.25;

    private static List<(DateOnly Date, double Kwh, Dictionary<string, double> Predictors)> Join(
        IEnumerable<DailyUsage> usage, Dictionary<DateOnly, DailyWeather> weather, OperatingSchedule schedule) =>
        usage
            .Where(u => u.IsComplete && weather.ContainsKey(u.Date))
            .Select(u => (u.Date, u.Kwh, new Dictionary<string, double>
            {
                [Hdd] = weather[u.Date].HeatingDegreeDays,
                [Cdd] = weather[u.Date].CoolingDegreeDays,
                [OpenDay] = schedule.IsOpenDay(u.Date) ? 1 : 0,
            }))
            .ToList();
}

public sealed class InsufficientDataException : Exception
{
    public InsufficientDataException()
    {
    }

    public InsufficientDataException(string message)
        : base(message)
    {
    }

    public InsufficientDataException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
