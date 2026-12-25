namespace Energy.Analytics;

public sealed record AnalysisOptions
{
    public static readonly AnalysisOptions Default = new();

    /// <summary>Length of one meter interval. BDG2 and the synthetic data are hourly; UK smart meters are half-hourly.</summary>
    public TimeSpan Interval { get; init; } = TimeSpan.FromHours(1);

    /// <summary>
    /// Baseload is this percentile of a day's interval demand. A low percentile rather than the minimum,
    /// so one odd reading (a meter glitch, a brief power cut) does not define it.
    /// </summary>
    public double BaseloadPercentile { get; init; } = 0.10;

    /// <summary>Days with less than this share of their intervals are left out of baseload and models.</summary>
    public double MinimumDayCoverage { get; init; } = 0.8;

    public int IntervalsPerDay => (int)(TimeSpan.FromDays(1) / Interval);

    public double IntervalHours => Interval.TotalHours;
}
