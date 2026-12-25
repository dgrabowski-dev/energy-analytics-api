using Microsoft.EntityFrameworkCore;

namespace Energy.IntegrationTests;

public sealed class ImportTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task Every_meter_has_one_reading_per_hour()
    {
        await using var db = fixture.CreateDbContext();
        var meters = fixture.Portfolio.Sites.Sum(s => s.MeterShares.Count);

        var readings = await db.Readings.CountAsync(TestContext.Current.CancellationToken);
        var perMeter = await db.Readings.GroupBy(r => r.MeterId).Select(g => g.Count()).Distinct().ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(meters * fixture.Portfolio.Hours, readings);
        Assert.Equal([fixture.Portfolio.Hours], perMeter);
    }

    [Fact]
    public async Task Stored_energy_matches_what_was_generated()
    {
        await using var db = fixture.CreateDbContext();
        var code = fixture.Portfolio.Sites[4].Code;

        var stored = await db.Readings
            .Where(r => db.Meters.Any(m => m.Id == r.MeterId && m.Site!.Code == code))
            .SumAsync(r => r.Kwh, TestContext.Current.CancellationToken);

        Assert.Equal(fixture.Portfolio.SiteDemandKw(4).Sum(), stored, tolerance: 1); // readings are rounded to 3 decimals
    }
}
