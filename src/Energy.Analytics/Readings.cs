namespace Energy.Analytics;

/// <summary>Energy used in one interval, starting at a local (site wall-clock) time.</summary>
public readonly record struct IntervalReading(DateTime LocalStart, double Kwh);

/// <summary>An air temperature observation at a local time.</summary>
public readonly record struct TemperatureReading(DateTime LocalTime, double TemperatureC);
