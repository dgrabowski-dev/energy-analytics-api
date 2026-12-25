using Energy.Analytics;

namespace Energy.Data.Reports;

/// <summary>A range of local dates, From inclusive and To exclusive.</summary>
public sealed record Period(DateOnly From, DateOnly To)
{
    public int Days => To.DayNumber - From.DayNumber;

    public static bool TryCreate(DateOnly? from, DateOnly? to, int maxDays, out Period period, out string? error)
    {
        period = new Period(from ?? default, to ?? default);
        error = (from, to) switch
        {
            (null, _) or (_, null) => "Both 'from' and 'to' are required (yyyy-MM-dd).",
            _ when period.Days <= 0 => "'to' must be after 'from'.",
            _ when period.Days > maxDays => $"The period can be at most {maxDays} days.",
            _ => null,
        };
        return error is null;
    }

    public override string ToString() => $"{From:yyyy-MM-dd}..{To:yyyy-MM-dd}";
}

public sealed record DataCoverage(DateOnly? First, DateOnly? Last)
{
    /// <summary>The latest twelve months with data, used when a dashboard request names no period.</summary>
    public Period? LatestYear => Last is { } last ? new Period(last.AddDays(1).AddYears(-1), last.AddDays(1)) : null;
}

public sealed record SiteInfo(
    int Id,
    string Code,
    string Name,
    string PrimaryUse,
    double? FloorAreaM2,
    string TimeZoneId,
    int? WeatherStationId,
    int OpenDays,
    TimeOnly Opens,
    TimeOnly Closes)
{
    public OperatingSchedule Schedule() => new(Entities.Site.DaysFromFlags(OpenDays), Opens, Closes);
}

/// <summary>Total energy for one site in one UTC hour, summed across its meters.</summary>
public readonly record struct SiteHour(int SiteId, DateTime TimestampUtc, double Kwh);

/// <summary>Average demand by hour of the day, split into open days and closed days.</summary>
public sealed record LoadProfile(IReadOnlyList<double> OpenDayKw, IReadOnlyList<double> ClosedDayKw);

public sealed record SiteUsageReport(SiteInfo Site, Period Period, UsageSummary Usage, LoadProfile Profile, double UnitRatePencePerKwh)
{
    public double ExcessOutOfHoursCostGbp => Usage.ExcessOutOfHoursKwh * UnitRatePencePerKwh / 100;
}

public sealed record PortfolioRow(
    int SiteId,
    string Code,
    string Name,
    string PrimaryUse,
    double? FloorAreaM2,
    double TotalKwh,
    double? KwhPerM2,
    double BaseloadKw,
    double BaseloadShare,
    double OutOfHoursShare,
    double ExcessOutOfHoursKwh,
    double ExcessOutOfHoursCostGbp,
    int CompleteDays);

/// <summary>Every site in the period, ranked by out-of-hours energy above baseload: the cheapest savings first.</summary>
public sealed record PortfolioReport(Period Period, double UnitRatePencePerKwh, IReadOnlyList<PortfolioRow> Sites)
{
    public double TotalKwh => Sites.Sum(s => s.TotalKwh);

    public double TotalExcessOutOfHoursKwh => Sites.Sum(s => s.ExcessOutOfHoursKwh);

    public double TotalExcessOutOfHoursCostGbp => Sites.Sum(s => s.ExcessOutOfHoursCostGbp);
}

public sealed record MonthlyComparison(int Year, int Month, double ActualKwh, double ExpectedKwh);

public sealed record WeatherNormalisedReport(
    SiteInfo Site,
    Period Baseline,
    Period Reporting,
    double Intercept,
    double KwhPerHeatingDegreeDay,
    double KwhPerCoolingDegreeDay,
    double ExtraKwhPerOpenDay,
    double RSquared,
    double CvRmse,
    bool ModelIsReliable,
    double ActualKwh,
    double ExpectedKwh,
    double DifferenceKwh,
    double DifferencePercent,
    IReadOnlyList<MonthlyComparison> Months);
