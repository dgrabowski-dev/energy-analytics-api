namespace Energy.Analytics.Tests;

public sealed class RegressionTests
{
    private static readonly string[] Names = ["HDD", "CDD", "OpenDay"];

    private static Dictionary<string, double> Row(double hdd, double cdd, double open) =>
        new() { ["HDD"] = hdd, ["CDD"] = cdd, ["OpenDay"] = open };

    [Fact]
    public void Exact_data_recovers_the_true_coefficients()
    {
        var rows = new List<IReadOnlyDictionary<string, double>>();
        var y = new List<double>();
        for (var i = 0; i < 100; i++)
        {
            var hdd = i % 15;
            var cdd = i % 4;
            var open = i % 7 < 5 ? 1 : 0;
            rows.Add(Row(hdd, cdd, open));
            y.Add(100 + (8 * hdd) + (3 * cdd) + (40 * open));
        }

        var model = LinearRegression.Fit(rows, y, Names);

        Assert.Equal(100, model.Intercept, precision: 6);
        Assert.Equal(8, model.Coefficients["HDD"], precision: 6);
        Assert.Equal(3, model.Coefficients["CDD"], precision: 6);
        Assert.Equal(40, model.Coefficients["OpenDay"], precision: 6);
        Assert.Equal(1, model.RSquared, precision: 9);
        Assert.Equal(0, model.CvRmse, precision: 6);
    }

    [Fact]
    public void Predictor_that_never_varies_is_dropped_rather_than_breaking_the_fit()
    {
        // A Scottish winter: no cooling degree days at all.
        var rows = Enumerable.Range(0, 50).Select(i => (IReadOnlyDictionary<string, double>)Row(i % 12, 0, i % 7 < 5 ? 1 : 0)).ToList();
        var y = rows.Select(r => 50 + (5 * r["HDD"]) + (20 * r["OpenDay"])).ToList();

        var model = LinearRegression.Fit(rows, y, Names);

        Assert.Equal(0, model.Coefficients["CDD"]);
        Assert.Equal(5, model.Coefficients["HDD"], precision: 6);
    }

    [Fact]
    public void Noise_lowers_r_squared_and_raises_cv_rmse()
    {
        var random = new Random(42);
        var rows = Enumerable.Range(0, 200).Select(i => (IReadOnlyDictionary<string, double>)Row(i % 15, 0, i % 7 < 5 ? 1 : 0)).ToList();
        var y = rows.Select(r => 100 + (8 * r["HDD"]) + (40 * r["OpenDay"]) + ((random.NextDouble() - 0.5) * 40)).ToList();

        var model = LinearRegression.Fit(rows, y, Names);

        Assert.InRange(model.RSquared, 0.7, 0.99);
        Assert.InRange(model.CvRmse, 0.01, 0.25);
        Assert.InRange(model.Coefficients["HDD"], 7, 9);
        Assert.InRange(Math.Abs(model.Nmbe), 0, 1e-9); // OLS with an intercept has zero mean residual
    }

    [Fact]
    public void Too_few_observations_is_an_error()
    {
        var rows = new List<IReadOnlyDictionary<string, double>> { Row(1, 0, 1), Row(2, 0, 0), Row(3, 0, 1) };

        Assert.Throws<ArgumentException>(() => LinearRegression.Fit(rows, [1, 2, 3], Names));
    }
}
