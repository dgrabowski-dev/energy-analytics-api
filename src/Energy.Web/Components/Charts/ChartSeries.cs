namespace Energy.Web.Components.Charts;

/// <summary>One series. <paramref name="Slot"/> is the categorical colour slot (1 or 2), fixed per meaning, never per rank.</summary>
public sealed record ChartSeries(string Name, int Slot, IReadOnlyList<double> Values);

internal static class ChartScale
{
    /// <summary>A rounded axis maximum and step, so gridlines land on readable numbers.</summary>
    public static (double Max, double Step) Nice(double dataMax, int ticks = 4)
    {
        if (dataMax <= 0 || !double.IsFinite(dataMax))
        {
            return (1, 0.25);
        }

        var rough = dataMax / ticks;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(rough)));
        var step = new[] { 1, 2, 2.5, 5, 10 }.Select(m => m * magnitude).First(s => s >= rough);
        return (Math.Ceiling(dataMax / step) * step, step);
    }

    public static string Axis(double value) =>
        value >= 1000 ? $"{value / 1000:0.#}k" : value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
