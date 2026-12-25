using System.Diagnostics;
using Energy.Data.Import;
using Energy.Data.Persistence;
using Microsoft.EntityFrameworkCore;

// Usage:
//   dotnet run --project tools/Energy.Import -- synthetic [--sites 40] [--seed 2026] [--reset]
//   dotnet run --project tools/Energy.Import -- bdg2 --data <path to BDG2 data folder> --site Panther [--reset]
// The connection string comes from --connection or the ConnectionStrings__Energy environment variable.

if (args.Length == 0 || args[0] is not ("synthetic" or "bdg2"))
{
    Console.Error.WriteLine("Usage: Energy.Import synthetic|bdg2 [--connection <cs>] [--reset] [--sites N] [--seed N] [--data <dir>] [--site <BDG2 site id>]");
    return 2;
}

var options = ParseOptions(args.Skip(1));
var connectionString = options.GetValueOrDefault("connection") ?? Environment.GetEnvironmentVariable("ConnectionStrings__Energy");
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Set --connection or the ConnectionStrings__Energy environment variable.");
    return 2;
}

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

var dbOptions = new DbContextOptionsBuilder<EnergyDbContext>()
    .UseSqlServer(connectionString, sql => sql.CommandTimeout(600))
    .Options;
await using var db = new EnergyDbContext(dbOptions);

if (options.ContainsKey("reset"))
{
    Console.WriteLine("Dropping the database...");
    await db.Database.EnsureDeletedAsync(cancellation.Token);
}

Console.WriteLine("Applying migrations...");
await db.Database.MigrateAsync(cancellation.Token);

var stopwatch = Stopwatch.StartNew();
var importer = new Importer(db);
ImportResult result;
if (args[0] == "synthetic")
{
    var portfolio = new SyntheticPortfolio(
        siteCount: int.Parse(options.GetValueOrDefault("sites") ?? "40", System.Globalization.CultureInfo.InvariantCulture),
        seed: int.Parse(options.GetValueOrDefault("seed") ?? "2026", System.Globalization.CultureInfo.InvariantCulture));
    Console.WriteLine($"Generating {portfolio.Sites.Count} synthetic sites, {portfolio.From:yyyy-MM-dd} to {portfolio.To:yyyy-MM-dd}...");
    result = await importer.ImportSyntheticAsync(portfolio, cancellation.Token);
}
else
{
    var data = options.GetValueOrDefault("data") ?? throw new ArgumentException("--data is required for bdg2.");
    var site = options.GetValueOrDefault("site") ?? throw new ArgumentException("--site is required for bdg2 (for example Panther).");
    Console.WriteLine($"Importing BDG2 site '{site}' from {data}...");
    result = await importer.ImportBdg2Async(data, site, cancellation.Token);
}

Console.WriteLine($"Imported {result.Sites} sites, {result.Readings:N0} readings and {result.WeatherObservations:N0} weather observations in {stopwatch.Elapsed.TotalSeconds:N1} s.");
return 0;

static Dictionary<string, string?> ParseOptions(IEnumerable<string> args)
{
    var options = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
    string? pending = null;
    foreach (var arg in args)
    {
        if (arg.StartsWith("--", StringComparison.Ordinal))
        {
            pending = arg[2..];
            options[pending] = null;
        }
        else if (pending is not null)
        {
            options[pending] = arg;
            pending = null;
        }
    }

    return options;
}
