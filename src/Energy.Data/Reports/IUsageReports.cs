namespace Energy.Data.Reports;

public interface IUsageReports
{
    Task<IReadOnlyList<SiteInfo>> GetSitesAsync(CancellationToken cancellationToken);

    /// <summary>The first and last dates with readings (UTC), or nulls when nothing is imported.</summary>
    Task<DataCoverage> GetCoverageAsync(CancellationToken cancellationToken);

    Task<PortfolioReport> GetPortfolioAsync(Period period, CancellationToken cancellationToken);

    /// <summary>Null when the site does not exist.</summary>
    Task<SiteUsageReport?> GetSiteUsageAsync(int siteId, Period period, CancellationToken cancellationToken);

    /// <summary>Null when the site does not exist. Throws <see cref="Analytics.InsufficientDataException"/> when there is too little data to model.</summary>
    Task<WeatherNormalisedReport?> GetWeatherNormalisedAsync(int siteId, Period baseline, Period reporting, CancellationToken cancellationToken);
}
