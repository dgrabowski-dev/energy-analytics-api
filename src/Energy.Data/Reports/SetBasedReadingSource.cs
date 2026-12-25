using System.Runtime.CompilerServices;
using Energy.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Energy.Data.Reports;

/// <summary>
/// One query for any number of sites. SQL Server sums the meters per hour and returns only the three
/// columns needed, and rows stream through without being tracked or buffered.
/// </summary>
public sealed class SetBasedReadingSource(EnergyDbContext db) : IReadingSource
{
    public async IAsyncEnumerable<SiteHour> ReadAsync(IReadOnlyCollection<int>? siteIds, DateTime fromUtc, DateTime toUtc, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var meters = db.Meters.AsNoTracking();
        if (siteIds is not null)
        {
            meters = meters.Where(m => siteIds.Contains(m.SiteId));
        }

        var hours = db.Readings.AsNoTracking()
            .Where(r => r.TimestampUtc >= fromUtc && r.TimestampUtc < toUtc)
            .Join(meters, r => r.MeterId, m => m.Id, (r, m) => new { m.SiteId, r.TimestampUtc, r.Kwh })
            .GroupBy(x => new { x.SiteId, x.TimestampUtc })
            .Select(g => new { g.Key.SiteId, g.Key.TimestampUtc, Kwh = g.Sum(x => x.Kwh) })
            .OrderBy(h => h.SiteId)
            .ThenBy(h => h.TimestampUtc)
            .Select(h => new SiteHour(h.SiteId, h.TimestampUtc, h.Kwh)) // last: EF cannot sort by members of a constructed type
            .AsAsyncEnumerable();

        await foreach (var hour in hours.WithCancellation(cancellationToken))
        {
            yield return hour;
        }
    }
}
