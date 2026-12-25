using Energy.Data.Entities;
using Energy.Data.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Energy.Data.Import;

/// <summary>Loads sites, readings and weather into the database. Readings go through <see cref="BulkWriter"/>.</summary>
public sealed class Importer(EnergyDbContext db)
{
    private static readonly (string, Type, Func<Reading, object>)[] ReadingColumns =
    [
        (nameof(Reading.MeterId), typeof(int), r => r.MeterId),
        (nameof(Reading.TimestampUtc), typeof(DateTime), r => r.TimestampUtc),
        (nameof(Reading.Kwh), typeof(double), r => r.Kwh),
    ];

    private static readonly (string, Type, Func<WeatherObservation, object>)[] WeatherColumns =
    [
        (nameof(WeatherObservation.StationId), typeof(int), o => o.StationId),
        (nameof(WeatherObservation.TimestampUtc), typeof(DateTime), o => o.TimestampUtc),
        (nameof(WeatherObservation.TemperatureC), typeof(double), o => o.TemperatureC),
    ];

    public async Task<ImportResult> ImportSyntheticAsync(SyntheticPortfolio portfolio, CancellationToken cancellationToken)
    {
        var stations = portfolio.Stations.Select(code => new WeatherStation { Code = code }).ToList();
        db.WeatherStations.AddRange(stations);
        await db.SaveChangesAsync(cancellationToken);

        var sites = portfolio.Sites.Select(spec => new Site
        {
            Code = spec.Code,
            Name = spec.Name,
            PrimaryUse = spec.PrimaryUse,
            FloorAreaM2 = spec.FloorAreaM2,
            TimeZoneId = SyntheticPortfolio.TimeZoneId,
            WeatherStationId = stations[spec.StationIndex].Id,
            OpenDays = Site.FlagsFromDays(spec.Schedule.OpenDays),
            Opens = spec.Schedule.Opens,
            Closes = spec.Schedule.Closes,
            Meters = Enumerable.Range(1, spec.MeterShares.Count).Select(i => new Meter { Code = $"{spec.Code}-M{i}" }).ToList(),
        }).ToList();
        db.Sites.AddRange(sites);
        await db.SaveChangesAsync(cancellationToken);

        var connection = await OpenAsync(cancellationToken);
        var meterIds = sites.Select(s => s.Meters.Select(m => m.Id).ToArray()).ToArray();
        var readings = await BulkWriter.WriteAsync(connection, "Readings", ReadingColumns, portfolio.Readings(meterIds), cancellationToken);
        var weather = await BulkWriter.WriteAsync(connection, "WeatherObservations", WeatherColumns, portfolio.Weather(stations.Select(s => s.Id).ToArray()), cancellationToken);
        await CompressColumnstoreAsync(cancellationToken);

        return new ImportResult(sites.Count, readings, weather);
    }

    public async Task<ImportResult> ImportBdg2Async(string dataDirectory, string siteId, CancellationToken cancellationToken)
    {
        List<Bdg2Building> buildings;
        using (var metadata = File.OpenText(Path.Combine(dataDirectory, "metadata", "metadata.csv")))
        {
            buildings = Bdg2Reader.ReadMetadata(metadata, siteId);
        }

        if (buildings.Count == 0)
        {
            throw new InvalidOperationException($"BDG2 has no buildings with electricity meters at site '{siteId}'.");
        }

        var existing = await db.Sites.Where(s => buildings.Select(b => b.BuildingId).Contains(s.Code)).Select(s => s.Code).ToListAsync(cancellationToken);
        if (existing.Count > 0)
        {
            throw new InvalidOperationException($"Already imported: {string.Join(", ", existing)}. Reset the database to import again.");
        }

        // BDG2 gives each building a time zone, but a campus shares one zone and one weather record.
        var zone = SiteClock.Zone(buildings[0].TimeZone);
        var station = new WeatherStation { Code = $"bdg2:{siteId}" };
        var sites = buildings.Select(b => new Site
        {
            Code = b.BuildingId,
            Name = b.BuildingId.Replace('_', ' '),
            PrimaryUse = b.PrimaryUse,
            FloorAreaM2 = b.FloorAreaM2,
            TimeZoneId = b.TimeZone,
            WeatherStation = station,
            Meters = [new Meter { Code = $"{b.BuildingId}/electricity" }],
        }).ToList();
        db.Sites.AddRange(sites);
        await db.SaveChangesAsync(cancellationToken);

        var meterByBuilding = sites.ToDictionary(s => s.Code, s => s.Meters[0].Id);
        var connection = await OpenAsync(cancellationToken);

        long readings;
        using (var electricity = File.OpenText(Path.Combine(dataDirectory, "meters", "cleaned", "electricity_cleaned.csv")))
        {
            readings = await BulkWriter.WriteAsync(connection, "Readings", ReadingColumns, Bdg2Readings(electricity, meterByBuilding, zone), cancellationToken);
        }

        long weather;
        using (var weatherFile = File.OpenText(Path.Combine(dataDirectory, "weather", "weather.csv")))
        {
            var converter = new LocalToUtcConverter(zone);
            var observations = Bdg2Reader.ReadWeather(weatherFile, siteId)
                .Select(o => converter.TryConvert(o.Local, out var utc) ? new WeatherObservation { StationId = station.Id, TimestampUtc = utc, TemperatureC = o.TemperatureC } : null)
                .OfType<WeatherObservation>();
            weather = await BulkWriter.WriteAsync(connection, "WeatherObservations", WeatherColumns, observations, cancellationToken);
        }

        await CompressColumnstoreAsync(cancellationToken);
        return new ImportResult(sites.Count, readings, weather);
    }

    private static IEnumerable<Reading> Bdg2Readings(TextReader electricity, Dictionary<string, int> meterByBuilding, TimeZoneInfo zone)
    {
        var converter = new LocalToUtcConverter(zone);
        foreach (var (local, values) in Bdg2Reader.ReadElectricity(electricity, meterByBuilding.Keys))
        {
            if (!converter.TryConvert(local, out var utc))
            {
                continue;
            }

            foreach (var (building, kwh) in values)
            {
                yield return new Reading { MeterId = meterByBuilding[building], TimestampUtc = utc, Kwh = kwh };
            }
        }
    }

    /// <summary>The last, partly filled batch stays in the delta store; compress it so reports scan only columnstore segments.</summary>
    private async Task CompressColumnstoreAsync(CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlRawAsync(
            "IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Readings_Columnstore') ALTER INDEX IX_Readings_Columnstore ON Readings REORGANIZE WITH (COMPRESS_ALL_ROW_GROUPS = ON);",
            cancellationToken);

    private async Task<SqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        return (SqlConnection)db.Database.GetDbConnection();
    }
}

public sealed record ImportResult(int Sites, long Readings, long WeatherObservations);
