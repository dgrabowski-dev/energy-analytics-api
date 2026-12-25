namespace Energy.Analytics;

public static class Statistics
{
    /// <summary>
    /// Percentile by linear interpolation between closest ranks (the method Excel's PERCENTILE.INC and
    /// NumPy's default use). <paramref name="values"/> is sorted in place.
    /// </summary>
    public static double Percentile(Span<double> values, double fraction)
    {
        if (values.IsEmpty)
        {
            throw new ArgumentException("No values.", nameof(values));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(fraction, 0.0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(fraction, 1.0);

        values.Sort();
        var rank = fraction * (values.Length - 1);
        var lower = (int)Math.Floor(rank);
        var upper = (int)Math.Ceiling(rank);
        return values[lower] + ((rank - lower) * (values[upper] - values[lower]));
    }

    public static double Median(IEnumerable<double> values)
    {
        var array = values.ToArray();
        return array.Length == 0 ? double.NaN : Percentile(array, 0.5);
    }
}
