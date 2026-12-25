using Energy.Analytics;

namespace Energy.Data.Entities;

public sealed class Site
{
    public int Id { get; set; }

    /// <summary>Stable external identifier, for example the BDG2 building id.</summary>
    public required string Code { get; set; }

    public required string Name { get; set; }

    public required string PrimaryUse { get; set; }

    public double? FloorAreaM2 { get; set; }

    /// <summary>IANA or Windows time zone id. Readings are stored in UTC and shown in this zone.</summary>
    public required string TimeZoneId { get; set; }

    public int? WeatherStationId { get; set; }

    public WeatherStation? WeatherStation { get; set; }

    /// <summary>Bit flags, one per <see cref="DayOfWeek"/> (bit 0 = Sunday).</summary>
    public int OpenDays { get; set; } = WeekdayFlags;

    public TimeOnly Opens { get; set; } = new(8, 0);

    public TimeOnly Closes { get; set; } = new(18, 0);

    public List<Meter> Meters { get; set; } = [];

    public const int WeekdayFlags = 0b0111110;

    public OperatingSchedule Schedule() => new(DaysFromFlags(OpenDays), Opens, Closes);

    public static int FlagsFromDays(IEnumerable<DayOfWeek> days) => days.Aggregate(0, (flags, day) => flags | (1 << (int)day));

    public static HashSet<DayOfWeek> DaysFromFlags(int flags) =>
        Enum.GetValues<DayOfWeek>().Where(day => (flags & (1 << (int)day)) != 0).ToHashSet();
}
