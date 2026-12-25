using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;
using Xunit;

namespace AxiomSharp.Statistics.Tests;

/// <summary>Roots of tiny variances must be accurate relative to their size, not only to a fixed number of decimal places.</summary>
public class TinyScaleTests
{
    private static readonly Rational Scale = new(1, System.Numerics.BigInteger.Pow(10, 40));

    private static readonly Rational[] X = [1, 2, 4, 8, 9];
    private static readonly Rational[] Y = [2, 3, 3, 7, 11];

    private static Rational[] Scaled(Rational[] values) => [.. values.Select(v => v * Scale)];

    private static void Same(Rational expected, Rational actual)
        => Assert.True(Rational.Abs(actual - expected) <= Rational.Abs(expected) / 1_000_000_000_000L,
            $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    [Fact]
    public void StandardDeviationScalesWithTheData()
        => Same(DescriptiveStatistics.StandardDeviation(X) * Scale, DescriptiveStatistics.StandardDeviation(Scaled(X)));

    [Fact]
    public async Task SkewnessDoesNotDependOnTheScale()
    {
        var expected = DescriptiveStatistics.Skewness(X);
        Same(expected, DescriptiveStatistics.Skewness(Scaled(X)));
        Same(expected, await DescriptiveStatistics.SkewnessAsync(Scaled(X)));
    }

    [Fact]
    public void CorrelationAndZScoresDoNotDependOnTheScale()
    {
        Same(DescriptiveStatistics.Correlation(X, Y), DescriptiveStatistics.Correlation(Scaled(X), Scaled(Y)));
        Same(DescriptiveStatistics.ZScores(X)[0], DescriptiveStatistics.ZScores(Scaled(X))[0]);
    }

    // the slope and its standard error are unchanged when x and y are scaled alike; the intercept error scales with the data
    [Fact]
    public void RegressionStandardErrorsScaleWithTheData()
    {
        var plain = Regression.Simple(X, Y);
        var tiny = Regression.Simple(Scaled(X), Scaled(Y));
        Same(plain.StandardErrors[1], tiny.StandardErrors[1]);
        Same(plain.StandardErrors[0] * Scale, tiny.StandardErrors[0]);
    }

    [Fact]
    public void GeometricMeanOfTinyValuesIsNotZero()
        => Same(DescriptiveStatistics.GeometricMean([1, 2]) * Scale, DescriptiveStatistics.GeometricMean([Scale, 2 * Scale]));

    // 0.1 has no finite binary expansion, so the rounded mean of seven copies differs from 0.1
    [Fact]
    public void ConstantDoubleDataIsRecognisedDespiteRoundingOfTheMean()
    {
        double[] constant = [0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1];
        Assert.Equal(0.0, DescriptiveStatistics.Variance<double>(constant));
        Assert.Throws<ArgumentException>(() => DescriptiveStatistics.Skewness<double>(constant));
        Assert.Throws<ArgumentException>(() => DescriptiveStatistics.Kurtosis<double>(constant));
        Assert.Throws<ArgumentException>(() => DescriptiveStatistics.Correlation<double>(constant, [1, 2, 3, 4, 5, 6, 7]));
    }
}
