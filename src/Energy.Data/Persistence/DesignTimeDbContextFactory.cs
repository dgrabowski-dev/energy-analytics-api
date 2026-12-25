using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Energy.Data.Persistence;

/// <summary>Lets `dotnet ef` build the model without starting the web app.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<EnergyDbContext>
{
    public EnergyDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Energy")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=Energy;Integrated Security=True;TrustServerCertificate=True";
        return new EnergyDbContext(new DbContextOptionsBuilder<EnergyDbContext>().UseSqlServer(connectionString).Options);
    }
}
