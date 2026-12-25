namespace Energy.Analytics.Tests;

public sealed class StatisticsTests
{
    [Theory]
    [InlineData(0.0, 1.0)]
    [InlineData(0.1, 1.9)]
    [InlineData(0.5, 5.5)]
    [InlineData(1.0, 10.0)]
    public void Percentile_interpolates_between_ranks(double fraction, double expected)
    {
        double[] values = [10, 9, 8, 7, 6, 5, 4, 3, 2, 1];

        Assert.Equal(expected, Statistics.Percentile(values, fraction), precision: 10);
    }

    [Fact]
    public void Median_of_an_even_count_is_the_mean_of_the_middle_two()
    {
        Assert.Equal(2.5, Statistics.Median([4.0, 1.0, 3.0, 2.0]));
    }

    [Fact]
    public void Percentile_of_nothing_is_an_error()
    {
        Assert.Throws<ArgumentException>(() => Statistics.Percentile([], 0.5));
    }
}
