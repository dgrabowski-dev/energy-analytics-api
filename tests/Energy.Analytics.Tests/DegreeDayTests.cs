namespace Energy.Analytics.Tests;

public sealed class DegreeDayTests
{
    private static IEnumerable<TemperatureReading> Hourly(DateOnly date, double temperature, int hours = 24) =>
        Enumerable.Range(0, hours).Select(h => new TemperatureReading(date.ToDateTime(new TimeOnly(h, 0)), temperature));

    [Fact]
    public void Cold_day_has_heating_degree_days_only()
    {
        var day = Assert.Single(DegreeDays.FromObservations(Hourly(TestData.Monday, 10)));

        Assert.Equal(5.5, day.HeatingDegreeDays, precision: 10);
        Assert.Equal(0, day.CoolingDegreeDays);
    }

    [Fact]
    public void Warm_day_has_cooling_degree_days_only()
    {
        var day = Assert.Single(DegreeDays.FromObservations(Hourly(TestData.Monday, 20)));

        Assert.Equal(0, day.HeatingDegreeDays);
        Assert.Equal(2, day.CoolingDegreeDays, precision: 10);
    }

    [Fact]
    public void Degree_days_use_the_daily_mean()
    {
        var observations = Enumerable.Range(0, 24)
            .Select(h => new TemperatureReading(TestData.Monday.ToDateTime(new TimeOnly(h, 0)), h < 12 ? 4 : 12)); // mean 8

        Assert.Equal(7.5, Assert.Single(DegreeDays.FromObservations(observations)).HeatingDegreeDays, precision: 10);
    }

    [Fact]
    public void Days_with_too_few_observations_are_skipped()
    {
        var weather = DegreeDays.FromObservations(Hourly(TestData.Monday, 10).Concat(Hourly(TestData.Monday.AddDays(1), 10, hours: 6)));

        Assert.Equal(TestData.Monday, Assert.Single(weather).Date);
    }

    [Fact]
    public void Base_temperatures_are_configurable()
    {
        var day = Assert.Single(DegreeDays.FromObservations(Hourly(TestData.Monday, 10), new DegreeDayOptions { HeatingBaseC = 18 }));

        Assert.Equal(8, day.HeatingDegreeDays, precision: 10);
    }
}
