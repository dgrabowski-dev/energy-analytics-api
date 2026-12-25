namespace Energy.Data.Entities;

/// <summary>A source of temperature data shared by nearby sites (in BDG2, one per campus).</summary>
public sealed class WeatherStation
{
    public int Id { get; set; }

    public required string Code { get; set; }
}

public sealed class WeatherObservation
{
    public int StationId { get; set; }

    public DateTime TimestampUtc { get; set; }

    public double TemperatureC { get; set; }
}
