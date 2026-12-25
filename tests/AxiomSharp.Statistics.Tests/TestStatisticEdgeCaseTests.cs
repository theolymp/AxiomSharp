using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

public class TestStatisticEdgeCaseTests
{
    private static Rational[] Values(params int[] values) => values.Select(v => new Rational(v)).ToArray();

    [Fact]
    public void MannWhitneyVarianceDoesNotOverflowForLargeSamples()
    {
        // n1 n2 (n1+n2+1) = 1300·1300·2601 exceeds int. The samples interleave: U1 = 0+1+...+1299, U = U1 = 844350,
        // E[U] = 845000, so z = -650 / sqrt(n1 n2 (n+1) / 12) is about -0.0340 and p about 0.973.
        var first = Enumerable.Range(0, 1300).Select(i => new Rational(2 * i)).ToArray();
        var second = Enumerable.Range(0, 1300).Select(i => new Rational(2 * i + 1)).ToArray();
        var result = StatisticalTests.MannWhitneyUTest(first, second);
        Assert.Equal(new Rational(844350), result.TestStatistic);
        Assert.InRange(result.PValue.ToDouble(), 0.97, 0.98);
    }

    [Fact]
    public void WilcoxonStatisticAtItsMeanHasPValueOne()
    {
        // tied ranks: W+ = 1.5 + 3.5 + 5.5 = 10.5 = 6·7/4 (ties, so the normal approximation is used)
        var result = AdvancedHypothesisTesting.WilcoxonSignedRankTest(Values(1, -1, 2, -2, 3, -3));
        Assert.Equal(Rational.One, result.PValue);
    }

    [Fact]
    public void MannWhitneyStatisticAtItsMeanHasPValueOne()
    {
        // identical tied samples: U = 9/2 = 3·3/2
        var result = AdvancedHypothesisTesting.MannWhitneyUTest(Values(1, 2, 3), Values(1, 2, 3));
        Assert.Equal(Rational.One, result.PValue);
    }

    [Fact]
    public void KolmogorovSmirnovUsesLeftLimitsForDiscreteDistributions()
    {
        // The empirical distribution is exactly Bernoulli(1/2), so D = 0.
        var result = StatisticalTests.KolmogorovSmirnovTest(Values(0, 0, 0, 1, 1, 1), new BernoulliDistribution(new Rational(1, 2)));
        Assert.Equal(Rational.Zero, result.TestStatistic);
    }

    [Fact]
    public void AndersonDarlingRejectsAnExtremelyNonNormalLargeSample()
    {
        // two point masses: A² grows linearly with n and is far above 1.035
        var data = Enumerable.Range(0, 3000).Select(i => new Rational(i % 2)).ToArray();
        var result = AdvancedHypothesisTesting.AndersonDarlingNormalityTest(data);
        Assert.True(result.TestStatistic.ToDouble() > 320, result.TestStatistic.ToDouble().ToString());
        Assert.True(result.PValue.ToDouble() < 1e-6, result.PValue.ToDouble().ToString());
    }

    [Fact]
    public void AndersonDarlingCountsFarOutliers()
    {
        // 199 zeros-and-ones and one value far away: the largest z-score is about 14, where 1 - Φ(z) < 1e-20
        var data = Enumerable.Range(0, 199).Select(i => new Rational(i % 2)).Append(new Rational(100)).ToArray();
        double mean = data.Average(x => x.ToDouble());
        double sd = Math.Sqrt(data.Sum(x => Math.Pow(x.ToDouble() - mean, 2)) / 199);
        var z = data.Select(x => (x.ToDouble() - mean) / sd).OrderBy(x => x).ToArray();
        var normal = NormalDistribution.Standard();
        var context = AxiomSharp.Core.Expressions.EvaluationContext.Empty.WithDigits(80);
        double LogCdf(double v) => Math.Log(normal.CumulativeProbability(Rational.FromDouble(v, 1e-12), context).ToDouble());
        double sum = 0;
        for (int i = 0; i < 200; i++)
        {
            sum += (2 * i + 1) * (LogCdf(z[i]) + LogCdf(-z[199 - i]));
        }

        double expected = (-200 - sum / 200) * (1 + 0.75 / 200 + 2.25 / 40000);
        var result = AdvancedHypothesisTesting.AndersonDarlingNormalityTest(data);
        Assert.Equal(expected, result.TestStatistic.ToDouble(), 1e-3);
    }
}
