namespace Energy.Data.Reports;

/// <summary>Hourly site totals in the UTC window [fromUtc, toUtc), ordered by site and then time.</summary>
public interface IReadingSource
{
    IAsyncEnumerable<SiteHour> ReadAsync(IReadOnlyCollection<int>? siteIds, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);
}
