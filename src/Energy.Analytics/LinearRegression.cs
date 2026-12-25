namespace Energy.Analytics;

/// <summary>A fitted model y = intercept + sum(coefficient x value), with goodness-of-fit measures.</summary>
public sealed record RegressionModel(
    double Intercept,
    IReadOnlyDictionary<string, double> Coefficients,
    int Observations,
    double RSquared,
    double CvRmse,
    double Nmbe)
{
    public double Predict(IReadOnlyDictionary<string, double> predictors) =>
        Intercept + Coefficients.Sum(c => c.Value * predictors[c.Key]);
}

/// <summary>Ordinary least squares by the normal equations. Fine for the handful of predictors used here.</summary>
public static class LinearRegression
{
    /// <summary>
    /// Fits the model. Predictors that never vary (for example cooling degree days in a Scottish winter) carry
    /// no information and would make the equations singular, so they are dropped with a coefficient of 0.
    /// </summary>
    public static RegressionModel Fit(IReadOnlyList<IReadOnlyDictionary<string, double>> rows, IReadOnlyList<double> y, IReadOnlyList<string> predictorNames)
    {
        if (rows.Count != y.Count)
        {
            throw new ArgumentException("Each row needs one observed value.", nameof(y));
        }

        var used = predictorNames.Where(name => rows.Select(r => r[name]).Distinct().Skip(1).Any()).ToList();
        var k = used.Count + 1; // + intercept
        if (rows.Count <= k)
        {
            throw new ArgumentException($"Need more than {k} observations to fit {k} parameters.", nameof(rows));
        }

        // Build X'X and X'y, with a leading column of ones for the intercept.
        var xtx = new double[k, k];
        var xty = new double[k];
        var x = new double[k];
        for (var i = 0; i < rows.Count; i++)
        {
            x[0] = 1;
            for (var j = 0; j < used.Count; j++)
            {
                x[j + 1] = rows[i][used[j]];
            }

            for (var a = 0; a < k; a++)
            {
                xty[a] += x[a] * y[i];
                for (var b = 0; b < k; b++)
                {
                    xtx[a, b] += x[a] * x[b];
                }
            }
        }

        var beta = Solve(xtx, xty);
        var coefficients = predictorNames.ToDictionary(name => name, name => used.Contains(name) ? beta[used.IndexOf(name) + 1] : 0.0);
        var model = new RegressionModel(beta[0], coefficients, rows.Count, 0, 0, 0);

        // Goodness of fit. CV(RMSE) and NMBE follow ASHRAE Guideline 14, with n - p degrees of freedom.
        var mean = y.Average();
        double ssRes = 0, ssTot = 0, bias = 0;
        for (var i = 0; i < rows.Count; i++)
        {
            var residual = y[i] - model.Predict(rows[i]);
            ssRes += residual * residual;
            ssTot += (y[i] - mean) * (y[i] - mean);
            bias += residual;
        }

        var dof = rows.Count - k;
        return model with
        {
            RSquared = ssTot == 0 ? 1 : 1 - (ssRes / ssTot),
            CvRmse = Math.Sqrt(ssRes / dof) / mean,
            Nmbe = bias / (dof * mean),
        };
    }

    /// <summary>Gaussian elimination with partial pivoting.</summary>
    private static double[] Solve(double[,] a, double[] b)
    {
        var n = b.Length;
        var m = (double[,])a.Clone();
        var v = (double[])b.Clone();

        for (var col = 0; col < n; col++)
        {
            var pivot = col;
            for (var row = col + 1; row < n; row++)
            {
                if (Math.Abs(m[row, col]) > Math.Abs(m[pivot, col]))
                {
                    pivot = row;
                }
            }

            if (Math.Abs(m[pivot, col]) < 1e-12)
            {
                throw new InvalidOperationException("The predictors are collinear; the model cannot be fitted.");
            }

            if (pivot != col)
            {
                for (var j = 0; j < n; j++)
                {
                    (m[col, j], m[pivot, j]) = (m[pivot, j], m[col, j]);
                }

                (v[col], v[pivot]) = (v[pivot], v[col]);
            }

            for (var row = col + 1; row < n; row++)
            {
                var factor = m[row, col] / m[col, col];
                for (var j = col; j < n; j++)
                {
                    m[row, j] -= factor * m[col, j];
                }

                v[row] -= factor * v[col];
            }
        }

        var result = new double[n];
        for (var row = n - 1; row >= 0; row--)
        {
            var sum = v[row];
            for (var j = row + 1; j < n; j++)
            {
                sum -= m[row, j] * result[j];
            }

            result[row] = sum / m[row, row];
        }

        return result;
    }
}
