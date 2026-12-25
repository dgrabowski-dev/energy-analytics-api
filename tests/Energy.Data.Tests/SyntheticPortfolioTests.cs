using Energy.Analytics;
using Energy.Data.Import;

namespace Energy.Data.Tests;

public sealed class SyntheticPortfolioTests
{
    [Fact]
    public void The_same_seed_gives_the_same_data()
    {
        var first = new SyntheticPortfolio(siteCount: 5);
        var second = new SyntheticPortfolio(siteCount: 5);

        // Records compare their collection members by reference, so compare the values.
        Assert.Equal(first.Sites.Select(Describe), second.Sites.Select(Describe));
        Assert.Equal(first.SiteDemandKw(3), second.SiteDemandKw(3));
    }

    private static string Describe(SyntheticSite site) =>
        $"{site with { Schedule = OperatingSchedule.WeekdaysEightToSix, MeterShares = [] }} {string.Join('/', site.Schedule.OpenDays.Order())} {string.Join('/', site.MeterShares)}";

    [Fact]
    public void A_different_seed_gives_different_data()
    {
        Assert.NotEqual(new SyntheticPortfolio(siteCount: 5, seed: 1).SiteDemandKw(0), new SyntheticPortfolio(siteCount: 5, seed: 2).SiteDemandKw(0));
    }

    [Fact]
    public void Two_years_of_hourly_data_cover_every_utc_hour_once()
    {
        var portfolio = new SyntheticPortfolio(siteCount: 1);

        Assert.Equal((365 + 366) * 24, portfolio.Hours); // 2024 is a leap year
        Assert.Equal(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc), portfolio.StartUtc);
    }

    [Fact]
    public void Readings_split_each_hour_across_meters_without_losing_energy()
    {
        var portfolio = new SyntheticPortfolio(siteCount: 3, from: new DateOnly(2025, 1, 1), to: new DateOnly(2025, 1, 8));
        var site = 2; // three meters
        var meters = portfolio.Sites[site].MeterShares.Count;
        int[][] ids = [[1], [2, 3], [4, 5, 6]];

        var readings = portfolio.Readings(ids).Where(r => r.MeterId >= 4).ToList();

        Assert.Equal(3, meters);
        Assert.Equal(meters * portfolio.Hours, readings.Count);
        var demand = portfolio.SiteDemandKw(site);
        Assert.Equal(demand.Sum(), readings.Sum(r => r.Kwh), precision: 0);
    }

    [Fact]
    public void Planted_behaviours_are_where_the_comments_say()
    {
        var portfolio = new SyntheticPortfolio(siteCount: 40);

        Assert.All(portfolio.SitesWithPlantedWaste, s => Assert.NotEqual("Leisure", s.PrimaryUse));
        Assert.Equal(8, portfolio.SitesWithPlantedWaste.Count());
        Assert.All(portfolio.SitesWithRetrofit, s => Assert.Equal(new DateOnly(2025, 6, 1), s.RetrofitDate));
    }
}
