namespace Energy.Data.Entities;

/// <summary>An electricity meter. A site can have several (main supply, sub-meters, extensions).</summary>
public sealed class Meter
{
    public int Id { get; set; }

    public int SiteId { get; set; }

    public Site? Site { get; set; }

    public required string Code { get; set; }
}
