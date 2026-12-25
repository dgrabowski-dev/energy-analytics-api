using System.Linq.Expressions;
using Energy.Analytics;
using Energy.Data.Entities;
using Energy.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Energy.Data.Reports;

/// <summary>Turns hourly site totals into reports. The analysis is the same whichever <see cref="IReadingSource"/> is used.</summary>
public sealed class UsageReports(EnergyDbContext db, IReadingSource readings, IOptions<ReportOptions> options) : IUsageReports
{
    private readonly ReportOptions options = options.Value;

    public async Task<IReadOnlyList<SiteInfo>> GetSitesAsync(CancellationToken cancellationToken) =>
        await db.Sites.AsNoTracking().OrderBy(s => s.Name).Select(ToInfo).ToListAsync(cancellationToken);

    public async Task<DataCoverage> GetCoverageAsync(CancellationToken cancellationToken)
    {
        var timestamps = db.Readings.AsNoTracking().Select(r => (DateTime?)r.TimestampUtc);
        var first = await timestamps.MinAsync(cancellationToken);
        var last = await timestamps.MaxAsync(cancellationToken);
        return new DataCoverage(first is { } f ? DateOnly.FromDateTime(f) : null, last is { } l ? DateOnly.FromDateTime(l) : null);
    }

    public async Task<PortfolioReport> GetPortfolioAsync(Period period, CancellationToken cancellationToken)
    {
        var sites = await db.Sites.AsNoTracking().Select(ToInfo).ToDictionaryAsync(s => s.Id, cancellationToken);
        var (fromUtc, toUtc) = SiteClock.UtcWindow(period.From, period.To);

        var analyses = new Dictionary<int, SiteAnalysis>();
        SiteAnalysis? current = null;
        await foreach (var hour in readings.ReadAsync(null, fromUtc, toUtc, cancellationToken))
        {
            if (current?.Site.Id != hour.SiteId)
            {
                current = analyses[hour.SiteId] = new SiteAnalysis(sites[hour.SiteId], period);
            }

            current.Add(hour);
        }

        var rows = sites.Values
            .Select(site =>
            {
                var usage = analyses.TryGetValue(site.Id, out var analysis) ? analysis.Complete() : new SiteAnalysis(site, period).Complete();
                return new PortfolioRow(
                    site.Id,
                    site.Code,
                    site.Name,
                    site.PrimaryUse,
                    site.FloorAreaM2,
                    usage.TotalKwh,
                    site.FloorAreaM2 is > 0 ? usage.TotalKwh / site.FloorAreaM2 : null,
                    usage.BaseloadKw,
                    usage.BaseloadShare,
                    usage.OutOfHoursShare,
                    usage.ExcessOutOfHoursKwh,
                    usage.ExcessOutOfHoursKwh * options.UnitRatePencePerKwh / 100,
                    usage.CompleteDays);
            })
            .OrderByDescending(r => r.ExcessOutOfHoursKwh)
            .ThenBy(r => r.Name)
            .ToList();

        return new PortfolioReport(period, options.UnitRatePencePerKwh, rows);
    }

    public async Task<SiteUsageReport?> GetSiteUsageAsync(int siteId, Period period, CancellationToken cancellationToken)
    {
        if (await FindAsync(siteId, cancellationToken) is not { } site)
        {
            return null;
        }

        var analysis = await AnalyseAsync(site, period, cancellationToken);
        return new SiteUsageReport(site, period, analysis.Complete(), analysis.Profile(), options.UnitRatePencePerKwh);
    }

    public async Task<WeatherNormalisedReport?> GetWeatherNormalisedAsync(int siteId, Period baseline, Period reporting, CancellationToken cancellationToken)
    {
        if (await FindAsync(siteId, cancellationToken) is not { } site)
        {
            return null;
        }

        if (site.WeatherStationId is not { } stationId)
        {
            throw new InsufficientDataException("The site has no weather station, so its use cannot be weather-normalised.");
        }

        var baselineUsage = (await AnalyseAsync(site, baseline, cancellationToken)).Complete();
        var reportingUsage = (await AnalyseAsync(site, reporting, cancellationToken)).Complete();
        var weather = (await WeatherAsync(site, stationId, baseline, cancellationToken))
            .Concat(await WeatherAsync(site, stationId, reporting, cancellationToken));

        var result = WeatherNormalisation.Compare(baselineUsage.Days, reportingUsage.Days, weather, site.Schedule());
        var coefficients = result.Model.Coefficients;

        return new WeatherNormalisedReport(
            site,
            baseline,
            reporting,
            result.Model.Intercept,
            coefficients[WeatherNormalisation.Hdd],
            coefficients[WeatherNormalisation.Cdd],
            coefficients[WeatherNormalisation.OpenDay],
            result.Model.RSquared,
            result.Model.CvRmse,
            result.ModelIsReliable,
            result.ActualKwh,
            result.ExpectedKwh,
            result.DifferenceKwh,
            result.DifferencePercent,
            result.ReportingDays
                .GroupBy(d => (d.Date.Year, d.Date.Month))
                .Select(m => new MonthlyComparison(m.Key.Year, m.Key.Month, m.Sum(d => d.ActualKwh), m.Sum(d => d.ExpectedKwh)))
                .ToList());
    }

    // Filter and sort on the entity, then project: EF cannot translate a Where or OrderBy on a constructed record.
    private static readonly Expression<Func<Site, SiteInfo>> ToInfo =
        s => new SiteInfo(s.Id, s.Code, s.Name, s.PrimaryUse, s.FloorAreaM2, s.TimeZoneId, s.WeatherStationId, s.OpenDays, s.Opens, s.Closes);

    private Task<SiteInfo?> FindAsync(int siteId, CancellationToken cancellationToken) =>
        db.Sites.AsNoTracking().Where(s => s.Id == siteId).Select(ToInfo).SingleOrDefaultAsync(cancellationToken);

    private async Task<SiteAnalysis> AnalyseAsync(SiteInfo site, Period period, CancellationToken cancellationToken)
    {
        var (fromUtc, toUtc) = SiteClock.UtcWindow(period.From, period.To);
        var analysis = new SiteAnalysis(site, period);
        await foreach (var hour in readings.ReadAsync([site.Id], fromUtc, toUtc, cancellationToken))
        {
            analysis.Add(hour);
        }

        return analysis;
    }

    private async Task<List<DailyWeather>> WeatherAsync(SiteInfo site, int stationId, Period period, CancellationToken cancellationToken)
    {
        var zone = SiteClock.Zone(site.TimeZoneId);
        var (fromUtc, toUtc) = SiteClock.UtcWindow(period.From, period.To);
        var observations = await db.WeatherObservations.AsNoTracking()
            .Where(o => o.StationId == stationId && o.TimestampUtc >= fromUtc && o.TimestampUtc < toUtc)
            .Select(o => new { o.TimestampUtc, o.TemperatureC })
            .ToListAsync(cancellationToken);

        return DegreeDays.FromObservations(observations
                .Select(o => new TemperatureReading(SiteClock.ToLocal(o.TimestampUtc, zone), o.TemperatureC))
                .Where(o => DateOnly.FromDateTime(o.LocalTime) >= period.From && DateOnly.FromDateTime(o.LocalTime) < period.To))
            .ToList();
    }

    /// <summary>Converts one site's hours to local time, keeps those in the period, and feeds the analysis.</summary>
    private sealed class SiteAnalysis(SiteInfo site, Period period)
    {
        private readonly TimeZoneInfo zone = SiteClock.Zone(site.TimeZoneId);
        private readonly OperatingSchedule schedule = site.Schedule();
        private readonly UsageAccumulator usage = new(site.Schedule());
        private readonly double[] openSum = new double[24], closedSum = new double[24];
        private readonly int[] openCount = new int[24], closedCount = new int[24];

        public SiteInfo Site { get; } = site;

        public void Add(SiteHour hour)
        {
            var local = SiteClock.ToLocal(hour.TimestampUtc, zone);
            var date = DateOnly.FromDateTime(local);
            if (date < period.From || date >= period.To)
            {
                return;
            }

            usage.Add(new IntervalReading(local, hour.Kwh));
            if (schedule.IsOpenDay(date))
            {
                openSum[local.Hour] += hour.Kwh;
                openCount[local.Hour]++;
            }
            else
            {
                closedSum[local.Hour] += hour.Kwh;
                closedCount[local.Hour]++;
            }
        }

        public UsageSummary Complete() => usage.Complete();

        /// <summary>Hourly data, so each hour's kWh is also its average kW.</summary>
        public LoadProfile Profile() => new(
            openSum.Select((sum, h) => openCount[h] == 0 ? 0 : sum / openCount[h]).ToList(),
            closedSum.Select((sum, h) => closedCount[h] == 0 ? 0 : sum / closedCount[h]).ToList());
    }
}
