namespace Energy.Data.Entities;

/// <summary>
/// Energy used by one meter in the hour starting at <see cref="TimestampUtc"/>. The table's clustered key is
/// (MeterId, TimestampUtc), so a meter's readings for a date range sit together on disk.
/// </summary>
public sealed class Reading
{
    public int MeterId { get; set; }

    public DateTime TimestampUtc { get; set; }

    public double Kwh { get; set; }
}
