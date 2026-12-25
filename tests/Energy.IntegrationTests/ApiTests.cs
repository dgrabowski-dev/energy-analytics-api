using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Energy.IntegrationTests;

public sealed class ApiTests : IDisposable
{
    private const string Year = "from=2025-01-01&to=2026-01-01";

    private readonly DatabaseFixture fixture;
    private readonly Factory factory;

    public ApiTests(DatabaseFixture fixture)
    {
        this.fixture = fixture;
        factory = new Factory(fixture.ConnectionString);
    }

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task Portfolio_report_ranks_sites_by_waste()
    {
        using var client = CreateClient();

        var json = await client.GetFromJsonAsync<JsonElement>($"/api/portfolio/out-of-hours?{Year}", TestContext.Current.CancellationToken);

        var waste = json.GetProperty("sites").EnumerateArray().Select(s => s.GetProperty("excessOutOfHoursKwh").GetDouble()).ToList();
        Assert.Equal(DatabaseFixture.SiteCount, waste.Count);
        Assert.Equal(waste.OrderByDescending(w => w), waste);
        Assert.True(json.GetProperty("totalExcessOutOfHoursCostGbp").GetDouble() > 0);
    }

    [Theory]
    [InlineData("/api/portfolio/out-of-hours?from=2025-01-01")]
    [InlineData("/api/portfolio/out-of-hours?from=2025-02-01&to=2025-01-01")]
    [InlineData("/api/portfolio/out-of-hours?from=2020-01-01&to=2025-01-01")]
    public async Task Invalid_periods_are_rejected_with_problem_details(string url)
    {
        using var client = CreateClient();

        var response = await client.GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Unknown_site_is_404()
    {
        using var client = CreateClient();

        var response = await client.GetAsync($"/api/sites/999999/usage?{Year}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Not_enough_baseline_data_is_422()
    {
        using var client = CreateClient();
        var id = fixture.SiteIdsByCode["SYN-001"];

        var response = await client.GetAsync(
            $"/api/sites/{id}/weather-normalised?baselineFrom=2023-01-01&baselineTo=2024-01-01&reportingFrom=2025-01-01&reportingTo=2026-01-01",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/health")]
    [InlineData("/openapi/v1.json")]
    public async Task Pages_and_health_respond(string url)
    {
        using var client = CreateClient();

        var response = await client.GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Site_page_renders_charts()
    {
        using var client = CreateClient();

        var html = await client.GetStringAsync($"/sites/{fixture.SiteIdsByCode["SYN-002"]}?{Year}", TestContext.Current.CancellationToken);

        Assert.Contains("<svg", html, StringComparison.Ordinal);
        Assert.Contains("Average demand by hour of day", html, StringComparison.Ordinal);
    }

    private HttpClient CreateClient() => factory.CreateClient();

    private sealed class Factory(string connectionString) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Energy", connectionString);
            builder.UseSetting("Reports:CacheDuration", "00:00:00");
        }
    }
}
