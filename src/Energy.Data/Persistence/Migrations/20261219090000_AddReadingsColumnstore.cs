using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Energy.Data.Persistence.Migrations
{
    /// <summary>
    /// A nonclustered columnstore index for the portfolio report, which scans every meter for a year.
    /// Hand-written: EF Core has no fluent API for columnstore indexes.
    /// Needs SQL Server 2016 SP1 or later (any edition), or Azure SQL Database at S3 / vCore or above.
    /// </summary>
    [DbContext(typeof(EnergyDbContext))]
    [Migration("20261219090000_AddReadingsColumnstore")]
    public partial class AddReadingsColumnstore : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE NONCLUSTERED COLUMNSTORE INDEX IX_Readings_Columnstore ON Readings (MeterId, TimestampUtc, Kwh);");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IX_Readings_Columnstore ON Readings;");
        }
    }
}
