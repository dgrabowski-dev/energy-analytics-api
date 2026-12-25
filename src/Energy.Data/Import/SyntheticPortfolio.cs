using Energy.Analytics;
using Energy.Data.Entities;

namespace Energy.Data.Import;

/// <summary>How a synthetic site uses energy. Every kW figure is a demand that holds for a whole hour.</summary>
public sealed record SyntheticSite(
    string Code,
    string Name,
    string PrimaryUse,
    double FloorAreaM2,
    int StationIndex,
    OperatingSchedule Schedule,
    double BaseloadKw,
    double OpenLoadKw,
    double HeatingKwPerDegree,
    double CoolingKwPerDegree,
    double LeftOnKw,
    DateOnly? RetrofitDate,
    double RetrofitSaving,
    IReadOnlyList<double> MeterShares);

/// <summary>
/// A reproducible, made-up portfolio of UK public and commercial buildings with behaviours planted in it:
/// equipment left on in the evenings, a lighting retrofit part-way through, sites with a large always-on load.
/// The same seed always gives the same data, so the reports can be tested against known answers.
/// </summary>
public sealed class SyntheticPortfolio
{
    public const string TimeZoneId = "Europe/London";
    public const double HeatingBaseC = 15.5;
    public const double CoolingBaseC = 18.0;

    private static readonly string[] Streets =
    [
        "Harbour Street", "Mill Lane", "Station Road", "Castle View", "Park Terrace", "Riverside", "Queens Walk", "Market Square",
        "Kirkgate", "Abbey Road", "Canal Wharf", "Victoria Place", "Hillside", "Bridge End", "Moor Lane", "Albert Quay",
        "Granary Row", "Foundry Way", "Elm Grove", "Chapel Street",
    ];

    private static readonly (string Use, string Suffix, OperatingSchedule Schedule, double KwPerM2Open)[] Types =
    [
        ("Office", "Offices", OperatingSchedule.WeekdaysEightToSix, 0.020),
        ("Education", "Primary School", new(Weekdays, new TimeOnly(8, 0), new TimeOnly(16, 0)), 0.018),
        ("Retail", "Shopping Arcade", new(MondayToSaturday, new TimeOnly(9, 0), new TimeOnly(18, 0)), 0.030),
        ("Leisure", "Leisure Centre", new(Everyday, new TimeOnly(6, 0), new TimeOnly(22, 0)), 0.025),
        ("Library", "Library", new(MondayToSaturday, new TimeOnly(9, 0), new TimeOnly(17, 0)), 0.015),
    ];

    private static HashSet<DayOfWeek> Weekdays => [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];

    private static HashSet<DayOfWeek> MondayToSaturday => [.. Weekdays, DayOfWeek.Saturday];

    private static HashSet<DayOfWeek> Everyday => [.. Enum.GetValues<DayOfWeek>()];

    private readonly int seed;
    private readonly TimeZoneInfo zone = SiteClock.Zone(TimeZoneId);
    private readonly double[][] temperatures;

    public SyntheticPortfolio(int siteCount = 40, DateOnly? from = null, DateOnly? to = null, int seed = 2026)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(siteCount, 1);
        this.seed = seed;
        From = from ?? new DateOnly(2024, 1, 1);
        To = to ?? new DateOnly(2026, 1, 1);
        StartUtc = TimeZoneInfo.ConvertTimeToUtc(From.ToDateTime(TimeOnly.MinValue), zone);
        Hours = (int)(TimeZoneInfo.ConvertTimeToUtc(To.ToDateTime(TimeOnly.MinValue), zone) - StartUtc).TotalHours;
        Sites = CreateSites(siteCount);
        temperatures = Stations.Select((_, index) => Temperatures(index)).ToArray();
    }

    public DateOnly From { get; }

    public DateOnly To { get; }

    public DateTime StartUtc { get; }

    public int Hours { get; }

    public IReadOnlyList<string> Stations { get; } = ["syn:north", "syn:midlands", "syn:south"];

    public IReadOnlyList<SyntheticSite> Sites { get; }

    /// <summary>Sites with planted after-hours waste: what the out-of-hours ranking should find.</summary>
    public IEnumerable<SyntheticSite> SitesWithPlantedWaste => Sites.Where(s => s.LeftOnKw > 0);

    /// <summary>Sites whose open-hours load drops after a retrofit: what weather normalisation should find.</summary>
    public IEnumerable<SyntheticSite> SitesWithRetrofit => Sites.Where(s => s.RetrofitDate is not null);

    /// <summary>Readings in clustered-key order (meter, then time), which is the fastest order to bulk insert.</summary>
    public IEnumerable<Reading> Readings(int[][] meterIdsBySite)
    {
        for (var s = 0; s < Sites.Count; s++)
        {
            var demand = SiteDemandKw(s);
            var site = Sites[s];
            for (var m = 0; m < site.MeterShares.Count; m++)
            {
                for (var h = 0; h < Hours; h++)
                {
                    yield return new Reading
                    {
                        MeterId = meterIdsBySite[s][m],
                        TimestampUtc = StartUtc.AddHours(h),
                        Kwh = Math.Round(demand[h] * site.MeterShares[m], 3),
                    };
                }
            }
        }
    }

    public IEnumerable<WeatherObservation> Weather(int[] stationIds)
    {
        for (var s = 0; s < Stations.Count; s++)
        {
            for (var h = 0; h < Hours; h++)
            {
                yield return new WeatherObservation { StationId = stationIds[s], TimestampUtc = StartUtc.AddHours(h), TemperatureC = Math.Round(temperatures[s][h], 1) };
            }
        }
    }

    /// <summary>Hourly demand in kW for one site, which is also its kWh for that hour.</summary>
    public double[] SiteDemandKw(int siteIndex)
    {
        var site = Sites[siteIndex];
        var random = new Random(seed + (1000 * (siteIndex + 1)));
        var demand = new double[Hours];

        for (var h = 0; h < Hours; h++)
        {
            var local = TimeZoneInfo.ConvertTimeFromUtc(StartUtc.AddHours(h), zone);
            var open = site.Schedule.IsOpen(local);
            var temperature = temperatures[site.StationIndex][h];

            var openLoad = open ? site.OpenLoadKw : 0;
            if (site.RetrofitDate is { } retrofit && DateOnly.FromDateTime(local) >= retrofit)
            {
                openLoad *= 1 - site.RetrofitSaving;
            }

            // Heating and cooling run at a setback out of hours.
            var heating = site.HeatingKwPerDegree * Math.Max(0, HeatingBaseC - temperature) * (open ? 1 : 0.4);
            var cooling = site.CoolingKwPerDegree * Math.Max(0, temperature - CoolingBaseC) * (open ? 1 : 0.2);
            // Planted waste: equipment left running for up to four hours after closing on open days.
            var closes = site.Schedule.Closes.Hour;
            var leftOn = site.Schedule.IsOpenDay(DateOnly.FromDateTime(local)) && local.Hour >= closes && local.Hour < closes + 4 ? site.LeftOnKw : 0;

            var noise = 1 + (0.05 * Gaussian(random));
            demand[h] = Math.Max(0, (site.BaseloadKw + openLoad + heating + cooling + leftOn) * noise);
        }

        return demand;
    }

    private List<SyntheticSite> CreateSites(int count)
    {
        var random = new Random(seed);
        var sites = new List<SyntheticSite>(count);
        var names = new HashSet<string>();

        for (var i = 0; i < count; i++)
        {
            var type = Types[i % Types.Length];
            var area = Math.Round((800 + (random.NextDouble() * 5200)) / 10) * 10;
            var openKw = area * type.KwPerM2Open;

            // Planted behaviours, spread across types: every 4th site leaves equipment on after closing (except
            // leisure centres, which close at 22:00 and leave too short a window before midnight to stand out),
            // every 5th has a lighting retrofit in June 2025, and every 7th has a large always-on load.
            var leftOn = i % 4 == 1 && type.Use != "Leisure" ? Math.Round(openKw * (0.35 + (0.2 * random.NextDouble())), 1) : 0;
            DateOnly? retrofit = i % 5 == 2 ? new DateOnly(2025, 6, 1) : null;
            var baseloadKw = area * (i % 7 == 3 ? 0.012 : 0.004 + (0.002 * random.NextDouble()));
            double[] shares = (i % 3) switch { 0 => [1.0], 1 => [0.7, 0.3], _ => [0.5, 0.3, 0.2] };

            // Shift the street on each pass through the list so names stay unique; number any that still repeat.
            var name = $"{Streets[(i + (i / Streets.Length * 7)) % Streets.Length]} {type.Suffix}";
            for (var n = 2; !names.Add(name); n++)
            {
                name = $"{Streets[(i + (i / Streets.Length * 7)) % Streets.Length]} {type.Suffix} {n}";
            }

            sites.Add(new SyntheticSite(
                Code: $"SYN-{i + 1:000}",
                Name: name,
                PrimaryUse: type.Use,
                FloorAreaM2: area,
                StationIndex: i % Stations.Count,
                Schedule: type.Schedule,
                BaseloadKw: Math.Round(baseloadKw, 1),
                OpenLoadKw: Math.Round(openKw, 1),
                HeatingKwPerDegree: Math.Round(area * 0.0008, 2),
                CoolingKwPerDegree: type.Use is "Office" or "Retail" ? Math.Round(area * 0.0012, 2) : 0,
                LeftOnKw: leftOn,
                RetrofitDate: retrofit,
                RetrofitSaving: retrofit is null ? 0 : 0.15,
                MeterShares: shares));
        }

        return sites;
    }

    /// <summary>A UK-like year: seasonal cycle, day-to-day weather that persists (AR(1)), and a daily cycle.</summary>
    private double[] Temperatures(int stationIndex)
    {
        var random = new Random(seed + stationIndex + 1);
        var offset = (stationIndex - 1) * 1.5; // north colder, south warmer
        var values = new double[Hours];
        var anomaly = 0.0;

        for (var h = 0; h < Hours; h++)
        {
            var utc = StartUtc.AddHours(h);
            if (utc.Hour == 0)
            {
                anomaly = (0.7 * anomaly) + (2.0 * Gaussian(random));
            }

            var seasonal = 10 + (6.5 * Math.Cos(2 * Math.PI * (utc.DayOfYear - 200) / 365.25));
            var daily = 3 * Math.Sin(2 * Math.PI * (utc.Hour - 9) / 24.0);
            values[h] = seasonal + offset + anomaly + daily;
        }

        return values;
    }

    private static double Gaussian(Random random) =>
        Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
}
