using Energy.Data.Reports;

namespace Energy.IntegrationTests;

/// <summary>The synthetic portfolio has behaviours planted in it. These tests check the reports find them.</summary>
public sealed class KnownAnswerTests(DatabaseFixture fixture)
{
    private static readonly Period Year2024 = new(new DateOnly(2024, 1, 1), new DateOnly(2025, 1, 1));
    private static readonly Period Year2025 = new(new DateOnly(2025, 1, 1), new DateOnly(2026, 1, 1));

    [Fact]
    public async Task Sites_with_planted_after_hours_waste_have_the_highest_waste_share()
    {
        await using var db = fixture.CreateDbContext();
        var report = await DatabaseFixture.Reports(db, ReadingSourceKind.SetBased).GetPortfolioAsync(Year2025, TestContext.Current.CancellationToken);
        var planted = fixture.Portfolio.SitesWithPlantedWaste.Select(s => s.Code).ToHashSet();

        var topByShare = report.Sites
            .OrderByDescending(s => s.ExcessOutOfHoursKwh / s.TotalKwh)
            .Take(planted.Count)
            .Select(s => s.Code);

        Assert.Equal(planted, topByShare.ToHashSet());
    }

    [Fact]
    public async Task Weather_normalisation_finds_the_retrofits_and_nothing_else()
    {
        await using var db = fixture.CreateDbContext();
        var reports = DatabaseFixture.Reports(db, ReadingSourceKind.SetBased);
        var retrofitted = fixture.Portfolio.SitesWithRetrofit.Select(s => s.Code).ToHashSet();

        foreach (var site in fixture.Portfolio.Sites)
        {
            var result = await reports.GetWeatherNormalisedAsync(fixture.SiteIdsByCode[site.Code], Year2024, Year2025, TestContext.Current.CancellationToken);

            Assert.NotNull(result);
            Assert.True(result.ModelIsReliable, $"{site.Code}: R² {result.RSquared:N2}, CV(RMSE) {result.CvRmse:P0}");
            if (retrofitted.Contains(site.Code))
            {
                // 15% off the open-hours load from June: a few percent of the whole year.
                Assert.InRange(result.DifferencePercent, -0.08, -0.02);
            }
            else
            {
                Assert.InRange(result.DifferencePercent, -0.015, 0.015);
            }
        }
    }

    [Fact]
    public async Task Too_short_a_baseline_is_reported_not_guessed()
    {
        await using var db = fixture.CreateDbContext();
        var reports = DatabaseFixture.Reports(db, ReadingSourceKind.SetBased);
        var shortBaseline = new Period(new DateOnly(2024, 1, 1), new DateOnly(2024, 2, 1));

        await Assert.ThrowsAsync<Energy.Analytics.InsufficientDataException>(() =>
            reports.GetWeatherNormalisedAsync(fixture.SiteIdsByCode["SYN-001"], shortBaseline, Year2025, TestContext.Current.CancellationToken));
    }
}
