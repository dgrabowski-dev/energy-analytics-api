using Energy.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Energy.Data.Persistence;

public sealed class EnergyDbContext(DbContextOptions<EnergyDbContext> options) : DbContext(options)
{
    public DbSet<Site> Sites => Set<Site>();

    public DbSet<Meter> Meters => Set<Meter>();

    public DbSet<Reading> Readings => Set<Reading>();

    public DbSet<WeatherStation> WeatherStations => Set<WeatherStation>();

    public DbSet<WeatherObservation> WeatherObservations => Set<WeatherObservation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Site>(site =>
        {
            site.HasIndex(s => s.Code).IsUnique();
            site.Property(s => s.Code).HasMaxLength(100);
            site.Property(s => s.Name).HasMaxLength(200);
            site.Property(s => s.PrimaryUse).HasMaxLength(100);
            site.Property(s => s.TimeZoneId).HasMaxLength(64);
            site.HasMany(s => s.Meters).WithOne(m => m.Site).HasForeignKey(m => m.SiteId);
        });

        modelBuilder.Entity<Meter>(meter =>
        {
            meter.HasIndex(m => m.Code).IsUnique();
            meter.Property(m => m.Code).HasMaxLength(100);
        });

        modelBuilder.Entity<Reading>(reading =>
        {
            // The clustered key serves the main access pattern: one meter, a range of time.
            reading.HasKey(r => new { r.MeterId, r.TimestampUtc });
            reading.Property(r => r.TimestampUtc).HasColumnType("datetime2(0)");
            reading.HasOne<Meter>().WithMany().HasForeignKey(r => r.MeterId);
        });

        modelBuilder.Entity<WeatherStation>(station =>
        {
            station.HasIndex(s => s.Code).IsUnique();
            station.Property(s => s.Code).HasMaxLength(100);
        });

        modelBuilder.Entity<WeatherObservation>(observation =>
        {
            observation.HasKey(o => new { o.StationId, o.TimestampUtc });
            observation.Property(o => o.TimestampUtc).HasColumnType("datetime2(0)");
            observation.HasOne<WeatherStation>().WithMany().HasForeignKey(o => o.StationId);
        });
    }
}
