using Microsoft.Extensions.Caching.Hybrid;

namespace Energy.Data.Reports;

/// <summary>
/// Caches reports with HybridCache, which also stops a stampede: if many requests ask for the same
/// uncached report at once, it is computed once and the others wait for that result.
/// Readings are historical and only change on import, so a short expiry is enough.
/// </summary>
public sealed class CachedUsageReports(IUsageReports inner, HybridCache cache, TimeSpan duration) : IUsageReports
{
    public const string Tag = "reports";

    private readonly HybridCacheEntryOptions entryOptions = new() { Expiration = duration, LocalCacheExpiration = duration };
    private readonly string[] tags = [Tag];

    public async Task<IReadOnlyList<SiteInfo>> GetSitesAsync(CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync("sites", async ct => await inner.GetSitesAsync(ct), entryOptions, tags, cancellationToken);

    public async Task<DataCoverage> GetCoverageAsync(CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync("coverage", async ct => await inner.GetCoverageAsync(ct), entryOptions, tags, cancellationToken);

    public async Task<PortfolioReport> GetPortfolioAsync(Period period, CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync($"portfolio:{period}", async ct => await inner.GetPortfolioAsync(period, ct), entryOptions, tags, cancellationToken);

    public async Task<SiteUsageReport?> GetSiteUsageAsync(int siteId, Period period, CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync($"site:{siteId}:{period}", async ct => await inner.GetSiteUsageAsync(siteId, period, ct), entryOptions, tags, cancellationToken);

    // Not cached: a failed model (InsufficientDataException) should not be remembered, and the query is per site.
    public Task<WeatherNormalisedReport?> GetWeatherNormalisedAsync(int siteId, Period baseline, Period reporting, CancellationToken cancellationToken) =>
        inner.GetWeatherNormalisedAsync(siteId, baseline, reporting, cancellationToken);
}
