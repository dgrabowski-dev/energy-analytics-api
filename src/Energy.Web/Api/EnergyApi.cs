using Energy.Analytics;
using Energy.Data.Reports;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Energy.Web.Api;

public static class EnergyApi
{
    public static IEndpointRouteBuilder MapEnergyApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Energy");

        api.MapGet("/sites", async (IUsageReports reports, CancellationToken ct) => TypedResults.Ok(await reports.GetSitesAsync(ct)))
            .WithSummary("Lists the sites.");

        api.MapGet("/portfolio/out-of-hours", GetPortfolio)
            .WithSummary("Ranks every site by out-of-hours energy above its baseload.");

        api.MapGet("/sites/{siteId:int}/usage", GetSiteUsage)
            .WithSummary("Daily use, baseload, out-of-hours split and load profile for one site.");

        api.MapGet("/sites/{siteId:int}/weather-normalised", GetWeatherNormalised)
            .WithSummary("Compares a reporting period with a baseline, adjusted for weather and open days.");

        return app;
    }

    private static async Task<Results<Ok<PortfolioReport>, ProblemHttpResult>> GetPortfolio(
        DateOnly? from, DateOnly? to, IUsageReports reports, IOptions<ReportOptions> options, CancellationToken ct)
    {
        if (!Period.TryCreate(from, to, options.Value.MaxPeriodDays, out var period, out var error))
        {
            return BadPeriod(error);
        }

        return TypedResults.Ok(await reports.GetPortfolioAsync(period, ct));
    }

    private static async Task<Results<Ok<SiteUsageReport>, NotFound, ProblemHttpResult>> GetSiteUsage(
        int siteId, DateOnly? from, DateOnly? to, IUsageReports reports, IOptions<ReportOptions> options, CancellationToken ct)
    {
        if (!Period.TryCreate(from, to, options.Value.MaxPeriodDays, out var period, out var error))
        {
            return BadPeriod(error);
        }

        return await reports.GetSiteUsageAsync(siteId, period, ct) is { } report ? TypedResults.Ok(report) : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<WeatherNormalisedReport>, NotFound, ProblemHttpResult>> GetWeatherNormalised(
        int siteId,
        DateOnly? baselineFrom,
        DateOnly? baselineTo,
        DateOnly? reportingFrom,
        DateOnly? reportingTo,
        IUsageReports reports,
        IOptions<ReportOptions> options,
        CancellationToken ct)
    {
        var max = options.Value.MaxPeriodDays;
        if (!Period.TryCreate(baselineFrom, baselineTo, max, out var baseline, out var error)
            || !Period.TryCreate(reportingFrom, reportingTo, max, out var reporting, out error))
        {
            return BadPeriod(error);
        }

        try
        {
            return await reports.GetWeatherNormalisedAsync(siteId, baseline, reporting, ct) is { } report ? TypedResults.Ok(report) : TypedResults.NotFound();
        }
        catch (InsufficientDataException ex)
        {
            return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status422UnprocessableEntity, title: "Not enough data to build a weather model.");
        }
    }

    private static ProblemHttpResult BadPeriod(string? error) =>
        TypedResults.Problem(error, statusCode: StatusCodes.Status400BadRequest, title: "Invalid period.");
}
