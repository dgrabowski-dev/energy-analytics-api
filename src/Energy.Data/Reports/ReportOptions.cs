namespace Energy.Data.Reports;

public enum ReadingSourceKind
{
    /// <summary>One grouped query, streamed without change tracking. The default.</summary>
    SetBased,

    /// <summary>The naive first version, kept so the optimised version can be compared against it.</summary>
    Baseline,
}

public sealed class ReportOptions
{
    public const string Section = "Reports";

    public ReadingSourceKind ReadingSource { get; set; } = ReadingSourceKind.SetBased;

    /// <summary>Illustrative unit rate for turning wasted kWh into pounds. Not a real tariff.</summary>
    public double UnitRatePencePerKwh { get; set; } = 24.5;

    /// <summary>How long reports are cached. Zero turns caching off.</summary>
    public TimeSpan CacheDuration { get; set; } = TimeSpan.FromMinutes(10);

    public int MaxPeriodDays { get; set; } = 731;
}
