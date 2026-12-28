using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Statistics.Tests;

/// <summary>Relative accuracy and termination of quantile and survival functions at extreme arguments.</summary>
public class DistributionPrecisionTests
{
    private static void AssertRelative(Rational expected, Rational actual, int digits)
        => Assert.True(Rational.Abs(actual / expected - 1) < Rational.Pow(10, -digits), $"{actual} instead of {expected}");

    [Fact]
    public void ExponentialOrderStatistic_SurvivalKeepsRelativeDigits()
    {
        // one value: P(X > 100) = e^-100
        AssertRelative(RationalMath.Exp(-100, 90), new ExponentialOrderStatistic(1, 1, 1).SurvivalProbability(100), 28);
        // the maximum of two: 1 - (1 - e^-y)^2 = 2 e^-y - e^-2y
        var e = RationalMath.Exp(-80, 120);
        AssertRelative(2 * e - e * e, new ExponentialOrderStatistic(2, 2, 1).SurvivalProbability(80), 28);
        Assert.Equal(1, new ExponentialOrderStatistic(1, 2, 1).SurvivalProbability(0));
        var middle = new ExponentialOrderStatistic(3, 7, new Rational(2, 3));
        AssertRelative(1, middle.SurvivalProbability(1) + middle.CumulativeProbability(1), 28);
    }

    [Fact]
    public void Quantiles_KeepRelativeDigitsNextToTheMedian()
    {
        // with h = 10^-50 the first order terms are pi h, 2 h and 4 h; the corrections are of relative order h
        var h = Rational.Pow(10, -50);
        var p = new Rational(1, 2) + h;
        AssertRelative(RationalMath.Pi(40) * h, new CauchyDistribution(0, 1).Quantile(p), 28);
        AssertRelative(2 * h, new LaplaceDistribution(0, 1).Quantile(p), 28);
        AssertRelative(4 * h, new LogisticDistribution(0, 1).Quantile(p), 28);
        AssertRelative(-4 * h, new LogisticDistribution(0, 1).Quantile(1 - p), 28);
    }

    [Fact]
    public void Quantiles_LargeScaleAndExactPoints()
    {
        // b ln(2/4) = -b ln 2
        var b = Rational.Pow(10, 30);
        AssertRelative(-b * RationalMath.Ln(2, 60), new LaplaceDistribution(0, b).Quantile(new Rational(1, 4)), 28);
        // tan(-pi/4) = -1 cancels the location exactly
        Assert.Equal(0, new CauchyDistribution(5, 5).Quantile(new Rational(1, 4)));
        Assert.Equal(10, new CauchyDistribution(5, 5).Quantile(new Rational(3, 4)));
        Assert.Equal(7, new LaplaceDistribution(7, 3).Quantile(new Rational(1, 2)));
        Assert.Equal(7, new LogisticDistribution(7, 3).Quantile(new Rational(1, 2)));
    }

    [Fact]
    public void DiscreteUniform_QuantileOfHugeRange()
    {
        // n = 2m + 1 values: a + ceil(3n/4) - 1 = m/2 for m = 9 * 10^18
        const long m = 9_000_000_000_000_000_000;
        var huge = new DiscreteUniformDistribution(-m, m);
        Assert.Equal(m / 2, huge.Quantile(new Rational(3, 4)));
        Assert.Equal(-m, huge.Quantile(0));
        Assert.Equal(m, huge.Quantile(1));
        var die = new DiscreteUniformDistribution(1, 6);
        Assert.Equal(3, die.Quantile(new Rational(1, 2)));
        Assert.Equal(4, die.Quantile(new Rational(501, 1000)));
    }

    [Fact]
    public void OrderStatistics_OfLargeSamples()
    {
        // symmetric around 1/2: F of the 500th of 999 at 1/2 is exactly 1/2
        Assert.Equal(new Rational(1, 2), new UniformOrderStatistic(500, 999).CumulativeProbability(new Rational(1, 2)));
        Assert.Equal(new Rational(1, 2), new UniformOrderStatistic(500, 999).Quantile(new Rational(1, 2)));
        // the minimum of 1000: 1 - e^-1000
        AssertRelative(1, new ExponentialOrderStatistic(1, 1000, 1).CumulativeProbability(1), 28);
        Assert.InRange(new UniformOrderStatistic(500, 1000).Quantile(new Rational(1, 2)).ToDouble(), 0.4990, 0.5);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MultinomialDistribution(0, new Rational(1, 2), new Rational(1, 2)));
    }

    [Fact]
    public void NegativeBinomial_QuantileOfRareSuccess()
    {
        // one success with p = 10^-4: the median is ceil(ln(1/2) / ln(1 - p)) = 6932
        Assert.Equal(6932, new NegativeBinomialDistribution(1, new Rational(1, 10_000)).Quantile(new Rational(1, 2)));
    }
}
