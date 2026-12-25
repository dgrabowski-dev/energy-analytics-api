namespace Energy.Analytics;

/// <summary>When a building is occupied, in its local time. Used to split use into open and out-of-hours.</summary>
public sealed record OperatingSchedule(IReadOnlySet<DayOfWeek> OpenDays, TimeOnly Opens, TimeOnly Closes)
{
    public static readonly OperatingSchedule WeekdaysEightToSix = new(
        new HashSet<DayOfWeek> { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday },
        new TimeOnly(8, 0),
        new TimeOnly(18, 0));

    public bool IsOpenDay(DateOnly date) => OpenDays.Contains(date.DayOfWeek);

    /// <summary>Whether an interval starting at <paramref name="localStart"/> falls in opening hours.</summary>
    public bool IsOpen(DateTime localStart)
    {
        var time = TimeOnly.FromDateTime(localStart);
        return OpenDays.Contains(localStart.DayOfWeek) && time >= Opens && time < Closes;
    }
}
