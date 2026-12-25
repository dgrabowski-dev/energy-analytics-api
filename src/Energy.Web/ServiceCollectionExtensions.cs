using Energy.Data.Persistence;
using Energy.Data.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

namespace Energy.Web;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddEnergyReports(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Energy")
            ?? throw new InvalidOperationException("Connection string 'Energy' is not configured.");

        services.AddDbContextPool<EnergyDbContext>(options => options.UseSqlServer(connectionString, sql => sql.CommandTimeout(120)));

        services.AddOptions<ReportOptions>()
            .Bind(configuration.GetSection(ReportOptions.Section))
            .Validate(o => o.UnitRatePencePerKwh >= 0 && o.CacheDuration >= TimeSpan.Zero && o.MaxPeriodDays > 0, "Reports settings are out of range.")
            .ValidateOnStart();

        services.AddScoped<IReadingSource>(sp =>
        {
            var db = sp.GetRequiredService<EnergyDbContext>();
            return sp.GetRequiredService<IOptions<ReportOptions>>().Value.ReadingSource == ReadingSourceKind.Baseline
                ? new BaselineReadingSource(db)
                : new SetBasedReadingSource(db);
        });

        services.AddHybridCache();
        services.AddScoped<UsageReports>();
        services.AddScoped<IUsageReports>(sp =>
        {
            var reports = sp.GetRequiredService<UsageReports>();
            var duration = sp.GetRequiredService<IOptions<ReportOptions>>().Value.CacheDuration;
            return duration > TimeSpan.Zero ? new CachedUsageReports(reports, sp.GetRequiredService<HybridCache>(), duration) : reports;
        });

        return services;
    }
}
