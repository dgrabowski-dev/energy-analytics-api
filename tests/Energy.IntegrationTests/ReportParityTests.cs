using Energy.Data.Reports;

namespace Energy.IntegrationTests;

/// <summary>
/// The optimised reading source must give the same answers as the naive one. This is what makes the
/// performance work safe: the load test compares speed, these tests check correctness.
/// </summary>
public sealed class ReportParityTests(DatabaseFixture fixture)
{
    private static readonly Period Year = new(new DateOnly(2025, 1, 1), new DateOnly(2026, 1, 1));

    [Fact]
    public async Task Portfolio_report_is_identical()
    {
        var baseline = await ReportAsync(ReadingSourceKind.Baseline, r => r.GetPortfolioAsync(Year, TestContext.Current.CancellationToken));
        var setBased = await ReportAsync(ReadingSourceKind.SetBased, r => r.GetPortfolioAsync(Year, TestContext.Current.CancellationToken));

        Assert.Equal(baseline.Sites.Select(s => s.SiteId), setBased.Sites.Select(s => s.SiteId));
        foreach (var (expected, actual) in baseline.Sites.Zip(setBased.Sites))
        {
            Assert.Equal(expected.TotalKwh, actual.TotalKwh, tolerance: 1e-6);
            Assert.Equal(expected.BaseloadKw, actual.BaseloadKw, tolerance: 1e-9);
            Assert.Equal(expected.ExcessOutOfHoursKwh, actual.ExcessOutOfHoursKwh, tolerance: 1e-6);
            Assert.Equal(expected.CompleteDays, actual.CompleteDays);
        }
    }

    [Fact]
    public async Task Site_report_is_identical_including_daylight_saving_days()
    {
        var siteId = fixture.SiteIdsByCode["SYN-003"]; // three meters
        var baseline = await ReportAsync(ReadingSourceKind.Baseline, r => r.GetSiteUsageAsync(siteId, Year, TestContext.Current.CancellationToken));
        var setBased = await ReportAsync(ReadingSourceKind.SetBased, r => r.GetSiteUsageAsync(siteId, Year, TestContext.Current.CancellationToken));

        Assert.NotNull(baseline);
        Assert.NotNull(setBased);
        Assert.Equal(365, setBased.Usage.Days.Count);
        Assert.Equal(baseline.Usage.Days.Select(d => (d.Date, d.Intervals)), setBased.Usage.Days.Select(d => (d.Date, d.Intervals)));
        Assert.Equal(23, setBased.Usage.Days.Single(d => d.Date == new DateOnly(2025, 3, 30)).Intervals);
        Assert.Equal(25, setBased.Usage.Days.Single(d => d.Date == new DateOnly(2025, 10, 26)).Intervals);
        Assert.Equal(baseline.Profile.OpenDayKw, setBased.Profile.OpenDayKw, new ToleranceComparer(1e-9));
    }

    private async Task<T> ReportAsync<T>(ReadingSourceKind kind, Func<UsageReports, Task<T>> run)
    {
        await using var db = fixture.CreateDbContext();
        return await run(DatabaseFixture.Reports(db, kind));
    }

    private sealed class ToleranceComparer(double tolerance) : IEqualityComparer<double>
    {
        public bool Equals(double x, double y) => Math.Abs(x - y) <= tolerance;

        public int GetHashCode(double obj) => 0;
    }
}
