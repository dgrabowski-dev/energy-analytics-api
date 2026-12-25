using System.Runtime.CompilerServices;
using Energy.Data.Entities;
using Energy.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Energy.Data.Reports;

/// <summary>
/// The first, naive version, kept on purpose so the optimised version can be compared against it. Do not copy it.
/// It loads each site with its meters, then runs one query per meter (N+1), materialises tracked
/// <see cref="Reading"/> entities, and groups them in memory.
/// </summary>
public sealed class BaselineReadingSource(EnergyDbContext db) : IReadingSource
{
    public async IAsyncEnumerable<SiteHour> ReadAsync(IReadOnlyCollection<int>? siteIds, DateTime fromUtc, DateTime toUtc, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var sites = await db.Sites
            .Include(s => s.Meters)
            .Where(s => siteIds == null || siteIds.Contains(s.Id))
            .OrderBy(s => s.Id)
            .ToListAsync(cancellationToken);

        foreach (var site in sites)
        {
            var readings = new List<Reading>();
            foreach (var meter in site.Meters)
            {
                readings.AddRange(await db.Readings
                    .Where(r => r.MeterId == meter.Id && r.TimestampUtc >= fromUtc && r.TimestampUtc < toUtc)
                    .ToListAsync(cancellationToken));
            }

            foreach (var hour in readings.GroupBy(r => r.TimestampUtc).OrderBy(g => g.Key))
            {
                yield return new SiteHour(site.Id, hour.Key, hour.Sum(r => r.Kwh));
            }
        }
    }
}
