using Energy.Data.Reports;

namespace Energy.IntegrationTests;

/// <summary>Guards the main performance fix: the number of queries must not grow with the number of sites.</summary>
public sealed class QueryCountTests(DatabaseFixture fixture)
{
    private static readonly Period Month = new(new DateOnly(2025, 3, 1), new DateOnly(2025, 4, 1));

    [Fact]
    public async Task Portfolio_report_runs_two_queries_whatever_the_number_of_sites()
    {
        var counter = new CommandCounter();
        await using var db = fixture.CreateDbContext(counter);

        await DatabaseFixture.Reports(db, ReadingSourceKind.SetBased).GetPortfolioAsync(Month, TestContext.Current.CancellationToken);

        Assert.Equal(2, counter.Count); // sites, then all readings grouped by site and hour
    }

    [Fact]
    public async Task Baseline_runs_a_query_per_meter()
    {
        var counter = new CommandCounter();
        await using var db = fixture.CreateDbContext(counter);
        var meters = fixture.Portfolio.Sites.Sum(s => s.MeterShares.Count);

        await DatabaseFixture.Reports(db, ReadingSourceKind.Baseline).GetPortfolioAsync(Month, TestContext.Current.CancellationToken);

        // Documents the N+1 pattern the optimised version removed: sites + sites-with-meters + one per meter.
        Assert.Equal(2 + meters, counter.Count);
    }
}
