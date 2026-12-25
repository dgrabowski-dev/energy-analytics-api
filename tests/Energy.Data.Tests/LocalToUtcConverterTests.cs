using Energy.Data.Import;

namespace Energy.Data.Tests;

public sealed class LocalToUtcConverterTests
{
    private static readonly TimeZoneInfo London = SiteClock.Zone("Europe/London");

    private static List<DateTime> Convert(params DateTime[] locals)
    {
        var converter = new LocalToUtcConverter(London);
        return locals.Select(l => converter.TryConvert(l, out var utc) ? utc : (DateTime?)null).OfType<DateTime>().ToList();
    }

    [Fact]
    public void Winter_time_equals_utc_and_summer_time_is_an_hour_ahead()
    {
        Assert.Equal(
            [new DateTime(2025, 1, 15, 12, 0, 0, DateTimeKind.Utc), new DateTime(2025, 7, 15, 11, 0, 0, DateTimeKind.Utc)],
            Convert(new DateTime(2025, 1, 15, 12, 0, 0), new DateTime(2025, 7, 15, 12, 0, 0)));
    }

    [Fact]
    public void The_hour_skipped_in_spring_is_dropped()
    {
        // Clocks go from 01:00 to 02:00 on 30 March 2025, so 01:00 local does not exist.
        var utc = Convert(new DateTime(2025, 3, 30, 0, 0, 0), new DateTime(2025, 3, 30, 1, 0, 0), new DateTime(2025, 3, 30, 2, 0, 0));

        Assert.Equal([new DateTime(2025, 3, 30, 0, 0, 0, DateTimeKind.Utc), new DateTime(2025, 3, 30, 1, 0, 0, DateTimeKind.Utc)], utc);
    }

    [Fact]
    public void The_hour_repeated_in_autumn_maps_to_two_different_utc_hours()
    {
        // Clocks go from 02:00 back to 01:00 on 26 October 2025, so 01:00 local happens twice.
        var oneAm = new DateTime(2025, 10, 26, 1, 0, 0);

        var utc = Convert(new DateTime(2025, 10, 26, 0, 0, 0), oneAm, oneAm, new DateTime(2025, 10, 26, 2, 0, 0));

        Assert.Equal(
            [
                new DateTime(2025, 10, 25, 23, 0, 0, DateTimeKind.Utc),
                new DateTime(2025, 10, 26, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2025, 10, 26, 1, 0, 0, DateTimeKind.Utc),
                new DateTime(2025, 10, 26, 2, 0, 0, DateTimeKind.Utc),
            ],
            utc);
    }

    [Fact]
    public void A_duplicated_row_is_dropped()
    {
        var noon = new DateTime(2025, 1, 15, 12, 0, 0);

        Assert.Single(Convert(noon, noon));
    }
}
