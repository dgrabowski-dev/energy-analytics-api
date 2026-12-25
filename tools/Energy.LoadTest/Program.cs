using System.Diagnostics;
using System.Globalization;

// A small closed-loop load generator for the performance work: N workers each send a request,
// wait for the response, and send the next one. It reports throughput and latency percentiles.
//
//   dotnet run -c Release --project tools/Energy.LoadTest -- <url> [--concurrency 8] [--duration 30] [--warmup 5]
//
// Closed-loop tools understate latency when the server stalls (coordinated omission), so treat the
// percentiles as a comparison between versions on the same machine, not as an SLO measurement.

if (args.Length == 0 || !Uri.TryCreate(args[0], UriKind.Absolute, out var url))
{
    Console.Error.WriteLine("Usage: Energy.LoadTest <url> [--concurrency 8] [--duration 30] [--warmup 5]");
    return 2;
}

var concurrency = Option("--concurrency", 8);
var duration = TimeSpan.FromSeconds(Option("--duration", 30));
var warmup = TimeSpan.FromSeconds(Option("--warmup", 5));

using var http = new HttpClient(new SocketsHttpHandler { MaxConnectionsPerServer = concurrency }) { Timeout = TimeSpan.FromMinutes(5) };

Console.WriteLine($"GET {url}");
Console.WriteLine($"{concurrency} workers, {warmup.TotalSeconds:N0} s warm-up, {duration.TotalSeconds:N0} s measured");

await RunAsync(warmup, record: null);
var latencies = new List<double>();
var errors = 0;
var clock = Stopwatch.StartNew();
await RunAsync(duration, record: (ms, ok) =>
{
    lock (latencies)
    {
        latencies.Add(ms);
        errors += ok ? 0 : 1;
    }
});
var elapsed = clock.Elapsed;

if (latencies.Count == 0)
{
    Console.WriteLine("No requests completed.");
    return 1;
}

latencies.Sort();
double Percentile(double p) => latencies[Math.Min(latencies.Count - 1, (int)Math.Ceiling(p * latencies.Count) - 1)];

Console.WriteLine();
Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"requests   {latencies.Count} ({errors} errors)"));
Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"throughput {latencies.Count / elapsed.TotalSeconds:N1} req/s"));
Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"latency    p50 {Percentile(0.50):N0} ms | p95 {Percentile(0.95):N0} ms | p99 {Percentile(0.99):N0} ms | max {latencies[^1]:N0} ms"));
return errors == 0 ? 0 : 1;

async Task RunAsync(TimeSpan length, Action<double, bool>? record)
{
    using var stop = new CancellationTokenSource(length);
    await Task.WhenAll(Enumerable.Range(0, concurrency).Select(async _ =>
    {
        while (!stop.IsCancellationRequested)
        {
            var started = Stopwatch.GetTimestamp();
            bool ok;
            try
            {
                using var response = await http.GetAsync(url, HttpCompletionOption.ResponseContentRead);
                ok = response.IsSuccessStatusCode;
            }
            catch (HttpRequestException)
            {
                ok = false;
            }

            record?.Invoke(Stopwatch.GetElapsedTime(started).TotalMilliseconds, ok);
        }
    }));
}

int Option(string name, int fallback)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? int.Parse(args[index + 1], CultureInfo.InvariantCulture) : fallback;
}
