namespace Energy.Analytics.Tests;

public sealed class UsageAnalysisTests
{
    private static readonly OperatingSchedule Office = OperatingSchedule.WeekdaysEightToSix;

    [Fact]
    public void Office_day_splits_into_open_and_out_of_hours()
    {
        var summary = UsageAccumulator.Analyse(TestData.Day(TestData.Monday, TestData.OfficeHour), Office);

        var day = Assert.Single(summary.Days);
        Assert.Equal((10 * 10) + (14 * 2), day.Kwh);
        Assert.Equal(100, day.OpenKwh);
        Assert.Equal(28, day.OutOfHoursKwh);
        Assert.Equal(2, day.BaseloadKw);
        Assert.Equal(10, day.PeakKw);
        Assert.Equal(0, day.ExcessOutOfHoursKwh); // out-of-hours use is exactly the always-on load
    }

    [Fact]
    public void Equipment_left_on_overnight_shows_as_excess_out_of_hours()
    {
        // Something draws an extra 4 kW from 18:00 to 22:00.
        var summary = UsageAccumulator.Analyse(TestData.Day(TestData.Monday, h => h is >= 18 and < 22 ? 6 : TestData.OfficeHour(h)), Office);

        Assert.Equal(4 * 4, summary.ExcessOutOfHoursKwh);
        Assert.Equal(2, summary.BaseloadKw);
    }

    [Fact]
    public void Every_weekend_hour_is_out_of_hours()
    {
        var saturday = TestData.Monday.AddDays(5);

        var day = Assert.Single(UsageAccumulator.Analyse(TestData.Day(saturday, TestData.OfficeHour), Office).Days);

        Assert.Equal(0, day.OpenKwh);
        Assert.Equal(day.Kwh, day.OutOfHoursKwh);
    }

    [Fact]
    public void Baseload_ignores_a_single_glitch_reading()
    {
        // One reading of zero (a meter glitch) would set the minimum, but not the 10th percentile.
        var day = Assert.Single(UsageAccumulator.Analyse(TestData.Day(TestData.Monday, h => h == 3 ? 0 : TestData.OfficeHour(h)), Office).Days);

        Assert.Equal(2, day.BaseloadKw, precision: 10);
    }

    [Fact]
    public void Incomplete_days_count_towards_totals_but_not_baseload()
    {
        var readings = TestData.Day(TestData.Monday, _ => 2)
            .Concat(TestData.Day(TestData.Monday.AddDays(1), _ => 50, hours: 12)); // half a day of data

        var summary = UsageAccumulator.Analyse(readings, Office);

        Assert.Equal(1, summary.CompleteDays);
        Assert.Equal(1, summary.IncompleteDays);
        Assert.Equal(2, summary.BaseloadKw);
        Assert.Equal((24 * 2) + (12 * 50), summary.TotalKwh);
    }

    [Fact]
    public void Shares_are_fractions_of_the_total()
    {
        var summary = UsageAccumulator.Analyse(
            Enumerable.Range(0, 7).SelectMany(d => TestData.Day(TestData.Monday.AddDays(d), TestData.OfficeHour)),
            Office);

        // Every day has the same profile (128 kWh), but at weekends all of it is out of hours.
        var total = 7 * 128.0;
        Assert.Equal(total, summary.TotalKwh);
        Assert.Equal(2 * 24 * 7 / total, summary.BaseloadShare, precision: 10);
        Assert.Equal(((5 * 28) + (2 * 128)) / total, summary.OutOfHoursShare, precision: 10);
    }

    [Fact]
    public void Half_hourly_data_is_converted_to_kilowatts_correctly()
    {
        var options = new AnalysisOptions { Interval = TimeSpan.FromMinutes(30) };
        var readings = Enumerable.Range(0, 48)
            .Select(i => new IntervalReading(TestData.Monday.ToDateTime(TimeOnly.MinValue).AddMinutes(30 * i), 1.5));

        var day = Assert.Single(UsageAccumulator.Analyse(readings, Office, options).Days);

        Assert.True(day.IsComplete);
        Assert.Equal(3, day.BaseloadKw); // 1.5 kWh in half an hour is 3 kW
    }

    [Fact]
    public void Readings_out_of_order_are_rejected_when_streamed()
    {
        var accumulator = new UsageAccumulator(Office);
        accumulator.Add(new IntervalReading(TestData.Monday.AddDays(1).ToDateTime(TimeOnly.MinValue), 1));

        Assert.Throws<ArgumentException>(() => accumulator.Add(new IntervalReading(TestData.Monday.ToDateTime(TimeOnly.MinValue), 1)));
    }
}
