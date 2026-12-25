namespace Energy.Analytics;

/// <summary>One local day of use, split by opening hours.</summary>
public sealed record DailyUsage(
    DateOnly Date,
    double Kwh,
    int Intervals,
    bool IsComplete,
    double BaseloadKw,
    double PeakKw,
    double OpenKwh,
    double OutOfHoursKwh,
    double ExcessOutOfHoursKwh);

/// <summary>Use over a period: totals, baseload and out-of-hours.</summary>
public sealed record UsageSummary(
    double TotalKwh,
    double PeakKw,
    double BaseloadKw,
    double BaseloadShare,
    double OutOfHoursKwh,
    double OutOfHoursShare,
    double ExcessOutOfHoursKwh,
    int CompleteDays,
    int IncompleteDays,
    IReadOnlyList<DailyUsage> Days);

/// <summary>
/// Turns interval readings into daily figures. Readings are fed in time order and processed one day at a
/// time, so a year of data for many sites can be streamed without holding it all in memory.
/// </summary>
public sealed class UsageAccumulator(OperatingSchedule schedule, AnalysisOptions? options = null)
{
    private readonly AnalysisOptions options = options ?? AnalysisOptions.Default;
    private readonly List<DailyUsage> days = [];
    private readonly List<IntervalReading> currentDay = [];
    private DateOnly? currentDate;

    public void Add(IntervalReading reading)
    {
        var date = DateOnly.FromDateTime(reading.LocalStart);
        if (currentDate is { } open && date != open)
        {
            if (date < open)
            {
                throw new ArgumentException("Readings must be added in time order.", nameof(reading));
            }

            CloseDay();
        }

        currentDate = date;
        currentDay.Add(reading);
    }

    public UsageSummary Complete()
    {
        CloseDay();

        var total = days.Sum(d => d.Kwh);
        var complete = days.Where(d => d.IsComplete).ToList();
        var baseloadKw = complete.Count == 0 ? 0 : Statistics.Median(complete.Select(d => d.BaseloadKw));
        var hours = days.Sum(d => d.Intervals) * options.IntervalHours;
        var outOfHours = days.Sum(d => d.OutOfHoursKwh);

        // The share of all energy that the always-on load accounts for.
        var baseloadShare = total > 0 ? Math.Min(1, baseloadKw * hours / total) : 0;

        return new UsageSummary(
            TotalKwh: total,
            PeakKw: days.Count == 0 ? 0 : days.Max(d => d.PeakKw),
            BaseloadKw: baseloadKw,
            BaseloadShare: baseloadShare,
            OutOfHoursKwh: outOfHours,
            OutOfHoursShare: total > 0 ? outOfHours / total : 0,
            ExcessOutOfHoursKwh: days.Sum(d => d.ExcessOutOfHoursKwh),
            CompleteDays: complete.Count,
            IncompleteDays: days.Count - complete.Count,
            Days: days.ToList());
    }

    public static UsageSummary Analyse(IEnumerable<IntervalReading> readings, OperatingSchedule schedule, AnalysisOptions? options = null)
    {
        var accumulator = new UsageAccumulator(schedule, options);
        foreach (var reading in readings.OrderBy(r => r.LocalStart))
        {
            accumulator.Add(reading);
        }

        return accumulator.Complete();
    }

    private void CloseDay()
    {
        if (currentDate is not { } date || currentDay.Count == 0)
        {
            return;
        }

        var demandKw = currentDay.Select(r => r.Kwh / options.IntervalHours).ToArray();
        var baseloadKw = Statistics.Percentile(demandKw.ToArray(), options.BaseloadPercentile);

        double openKwh = 0, outOfHoursKwh = 0;
        var outOfHoursIntervals = 0;
        foreach (var reading in currentDay)
        {
            if (schedule.IsOpen(reading.LocalStart))
            {
                openKwh += reading.Kwh;
            }
            else
            {
                outOfHoursKwh += reading.Kwh;
                outOfHoursIntervals++;
            }
        }

        // Out-of-hours energy above the always-on load: equipment, lighting or heating left running.
        var excess = Math.Max(0, outOfHoursKwh - (baseloadKw * outOfHoursIntervals * options.IntervalHours));

        days.Add(new DailyUsage(
            date,
            openKwh + outOfHoursKwh,
            currentDay.Count,
            IsComplete: currentDay.Count >= options.MinimumDayCoverage * options.IntervalsPerDay,
            baseloadKw,
            PeakKw: demandKw.Max(),
            openKwh,
            outOfHoursKwh,
            excess));

        currentDay.Clear();
        currentDate = null;
    }
}
