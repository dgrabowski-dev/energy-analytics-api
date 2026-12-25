using System.Globalization;

namespace Energy.Web.Components;

internal static class Format
{
    private static readonly CultureInfo Uk = CultureInfo.GetCultureInfo("en-GB");

    public static string Kwh(double value) => value >= 10_000 ? $"{(value / 1000).ToString("N1", Uk)} MWh" : $"{value.ToString("N0", Uk)} kWh";

    public static string Kw(double value) => $"{value.ToString("N1", Uk)} kW";

    public static string Percent(double fraction) => fraction.ToString("P0", Uk);

    public static string SignedPercent(double fraction) => (fraction > 0 ? "+" : string.Empty) + fraction.ToString("P1", Uk);

    public static string Gbp(double value) => value.ToString("C0", Uk);

    public static string Number(double value, string format = "N0") => value.ToString(format, Uk);

    public static string Date(DateOnly date) => date.ToString("d MMM yyyy", Uk);

    public static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
