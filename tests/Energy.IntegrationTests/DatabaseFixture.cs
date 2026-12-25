using Energy.Data.Import;
using Energy.Data.Persistence;
using Energy.Data.Reports;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Energy.IntegrationTests.DatabaseFixture))]

namespace Energy.IntegrationTests;

/// <summary>
/// One database for the whole run, migrated and loaded with a 20-site synthetic portfolio (about 700,000 readings).
/// By default it runs in a SQL Server container. Set ENERGY_TEST_SQLSERVER to a connection string to use an
/// existing server instead (for example LocalDB on Windows); a uniquely named database is created and dropped.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    public const int SiteCount = 20;

    private MsSqlContainer? container;

    public SyntheticPortfolio Portfolio { get; } = new(siteCount: SiteCount);

    public string ConnectionString { get; private set; } = "";

    /// <summary>Site ids in the order of <see cref="SyntheticPortfolio.Sites"/>.</summary>
    public IReadOnlyDictionary<string, int> SiteIdsByCode { get; private set; } = new Dictionary<string, int>();

    public async ValueTask InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable("ENERGY_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server))
        {
            container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
            await container.StartAsync();
            server = container.GetConnectionString();
        }

        ConnectionString = new SqlConnectionStringBuilder(server) { InitialCatalog = $"EnergyTests_{Guid.NewGuid():N}" }.ConnectionString;

        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
        await new Importer(db).ImportSyntheticAsync(Portfolio, CancellationToken.None);
        SiteIdsByCode = await db.Sites.ToDictionaryAsync(s => s.Code, s => s.Id);
    }

    public EnergyDbContext CreateDbContext(params Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<EnergyDbContext>()
            .UseSqlServer(ConnectionString, sql => sql.CommandTimeout(300))
            .AddInterceptors(interceptors)
            .Options);

    public static UsageReports Reports(EnergyDbContext db, ReadingSourceKind kind) =>
        new(db, kind == ReadingSourceKind.Baseline ? new BaselineReadingSource(db) : new SetBasedReadingSource(db), Options.Create(new ReportOptions()));

    public async ValueTask DisposeAsync()
    {
        if (container is not null)
        {
            await container.DisposeAsync();
            return;
        }

        await using var db = CreateDbContext();
        await db.Database.EnsureDeletedAsync();
    }
}
