using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;
using Xunit;

namespace AxiomSharp.Statistics.Tests;

public class ExactThresholdTests
{
    private static readonly Rational Tiny = new(BigInteger.One, BigInteger.Pow(10, 30));

    [Fact]
    public async Task SkewnessAndKurtosisOfConstantDataThrow()
    {
        // m2 = 0, so g1 = m3 / m2^(3/2) and g2 = m4 / m2^2 are undefined
        Rational[] constant = [2, 2, 2, 2];
        Assert.Throws<ArgumentException>(() => DescriptiveStatistics.Skewness(constant));
        Assert.Throws<ArgumentException>(() => DescriptiveStatistics.Kurtosis(constant));
        await Assert.ThrowsAsync<ArgumentException>(() => DescriptiveStatistics.SkewnessAsync(constant));
        await Assert.ThrowsAsync<ArgumentException>(() => DescriptiveStatistics.KurtosisAsync(constant));
    }

    [Fact]
    public void BayesFactorLabelsUseTheExactValue()
    {
        // 3 - 10^-30 is below the threshold 3, and 1/3 - 10^-30 below 1/3; as doubles both equal the threshold
        Assert.Equal("Weak evidence for M1", BayesianInference.InterpretBayesFactor(3 - Tiny));
        Assert.Equal("Weak evidence for M1", FixedBayesianInference.InterpretBayesFactor(3 - Tiny));
        Assert.Equal("Substantial evidence for M2", BayesianInference.InterpretBayesFactor(new Rational(1, 3) - Tiny));
        Assert.Equal("Substantial evidence for M2", FixedBayesianInference.InterpretBayesFactor(new Rational(1, 3) - Tiny));
        Assert.Equal("Weak evidence for M2", BayesianInference.InterpretBayesFactor(new Rational(1, 3)));
    }

    [Fact]
    public void ShapiroWilkCriticalValueFloorsTheLevelExactly()
    {
        // k = floor(alpha * 1000): alpha = 1/20 - 10^-30 gives 49, the same order statistic as alpha = 0.0495
        var below = AdvancedHypothesisTesting.ShapiroWilkMonteCarloPValue(new Rational(9, 10), 6, 1000, new Rational(1, 20) - Tiny);
        var fortyNine = AdvancedHypothesisTesting.ShapiroWilkMonteCarloPValue(new Rational(9, 10), 6, 1000, new Rational(99, 2000));
        Assert.Equal(fortyNine.Critical, below.Critical);
    }

    [Fact]
    public void CredibleIntervalPicksTheZScoreExactly()
    {
        // tail 0.05 + 10^-30 lies in the band (0.05, 0.10] with z = 1.282; 0.08 does too
        var mid = FixedBayesianInference.BetaBinomialConjugate(1, 1, 50, 100, new Rational(84, 100));
        var edge = FixedBayesianInference.BetaBinomialConjugate(1, 1, 50, 100, new Rational(9, 10) - 2 * Tiny);
        Assert.Equal(mid.CredibleIntervalLower, edge.CredibleIntervalLower);
    }
}
