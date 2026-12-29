using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;
using Xunit;

namespace AxiomSharp.Statistics.Tests;

public class BootstrapAndPowerTests
{
    private static Rational R(long n, long d) => new(n, d);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExactBootstrapMatchesAllResamples(bool median)
    {
        Rational[] data = [1, 2, 2, 7, 11];
        var exact = median ? Bootstrap.ExactMedian(data) : Bootstrap.ExactMean(data);
        var counts = new SortedDictionary<Rational, int>();
        for (int code = 0; code < 3125; code++)
        {
            var sample = Enumerable.Range(0, 5).Select(i => data[code / (int)Math.Pow(5, i) % 5]).Order().ToArray();
            var value = median ? sample[2] : sample.Aggregate(Rational.Zero, (a, b) => a + b) / 5;
            counts[value] = counts.GetValueOrDefault(value) + 1;
        }

        Assert.Equal(counts.Select(c => new BootstrapAtom(c.Key, R(c.Value, 3125))), exact.Atoms);
        Assert.True(exact.IsExact);
    }

    [Fact]
    public void BootstrapMomentsIntervalsAndSeeds()
    {
        Rational[] data = [3, 5, 8, 13];
        var exact = Bootstrap.ExactMean(data);
        // mean of the resample mean = sample mean, variance = population variance / n
        Assert.Equal(R(29, 4), exact.Mean);
        Assert.Equal(R((17 * 17) + (9 * 9) + (3 * 3) + (23 * 23), 16 * 4 * 4), exact.Variance);
        var (low, high) = exact.PercentileInterval(R(9, 10));
        Assert.True(low < exact.Mean && exact.Mean < high);
        var first = Bootstrap.Resample(data, s => s.Max(), 200, 5);
        Assert.Equal(first.Atoms, Bootstrap.Resample(data, s => s.Max(), 200, 5).Atoms);
        Assert.False(first.IsExact);
        Assert.Throws<ArgumentException>(() => Bootstrap.ExactMean([.. Enumerable.Range(0, 20).Select(i => (Rational)i)]));
    }

    [Fact]
    public void ZTestPowerAndSampleSize()
    {
        // one-sided with shift equal to the critical value has power 1/2; here d sqrt(n) = 0
        Assert.Equal(0.05, PowerAnalysis.ZTest(0, 10, R(1, 20)).ToDouble(), 1e-9);
        int n = PowerAnalysis.ZTestSampleSize(R(1, 2), R(4, 5), R(1, 20));
        // (1.959964 + 0.841621)^2 / 0.25 = 31.4
        Assert.Equal(32, n);
        Assert.True(PowerAnalysis.ZTest(R(1, 2), n - 1, R(1, 20)) < R(4, 5));
        Assert.Equal(PowerAnalysis.ZTest(R(1, 2), 9, R(1, 20), Alternative.Greater), PowerAnalysis.ZTest(R(-1, 2), 9, R(1, 20), Alternative.Less));
    }

    [Fact]
    public void TTestPowerAgreesWithNumericalIntegration()
    {
        // second route: P(|T| > c) = E over the chi-square variable V of the normal tails at c sqrt(V/nu)
        const int n = 12, nu = 11;
        double delta = 0.8 * Math.Sqrt(n), c = new StudentTDistribution(nu).Quantile(R(39, 40)).ToDouble();
        double Phi(double x) => SpecialFunctions.Erfc(Rational.FromDouble(-x / Math.Sqrt(2)), 20).ToDouble() / 2;
        double sum = 0, weight = 0;
        for (int i = 1; i < 1600; i++)
        {
            double s = i * 0.002;                       // s = sqrt(V/nu), density proportional to s^(nu-1) exp(-nu s^2/2)
            double density = Math.Pow(s, nu - 1) * Math.Exp(-nu * s * s / 2);
            sum += density * (Phi(delta - (c * s)) + Phi(-delta - (c * s)));
            weight += density;
        }

        Assert.Equal(sum / weight, PowerAnalysis.TTest(R(4, 5), n, R(1, 20)).ToDouble(), 1e-9);
    }

    [Fact]
    public void TTestPowerAtZeroEffectAndSampleSizes()
    {
        Assert.Equal(0.05, PowerAnalysis.TTest(0, 8, R(1, 20)).ToDouble(), 1e-9);
        Assert.Equal(0.01, PowerAnalysis.TTest(0, 8, R(1, 100), Alternative.Greater, twoSample: true).ToDouble(), 1e-9);
        int one = PowerAnalysis.TTestSampleSize(R(1, 2), R(4, 5), R(1, 20));
        int two = PowerAnalysis.TTestSampleSize(R(1, 2), R(4, 5), R(1, 20), twoSample: true);
        Assert.Equal((34, 64), (one, two));
        // a huge effect at a tiny level: no size within the noncentrality limit reaches the power
        Assert.Throws<InvalidOperationException>(() => PowerAnalysis.TTestSampleSize(15, R(4, 5), R(1, 1_000_000_000)));
        Assert.True(PowerAnalysis.TTest(R(1, 2), one - 1, R(1, 20)) < R(4, 5));
        // the first 20 places do not depend on the working precision
        Assert.Equal(PowerAnalysis.TTest(3, 40, R(1, 20), digits: 20), RationalMath.Round(PowerAnalysis.TTest(3, 40, R(1, 20), digits: 35), 20));
    }

    [Fact]
    public void BinomialPowerIsExact()
    {
        // n = 5, p0 = 1/2, one-sided 5%: reject only at 5 successes (1/32)
        Assert.Equal(R(243, 1024), PowerAnalysis.BinomialTest(R(1, 2), R(3, 4), 5, R(1, 20), Alternative.Greater));
        Assert.Equal(R(243, 1024), PowerAnalysis.BinomialTest(R(1, 2), R(1, 4), 5, R(1, 20), Alternative.Less));
        Assert.Equal(Rational.Zero, PowerAnalysis.BinomialTest(R(1, 2), R(3, 4), 5, R(1, 20)));
        int n = PowerAnalysis.BinomialTestSampleSize(R(1, 2), R(3, 4), R(4, 5), R(1, 20));
        Assert.True(PowerAnalysis.BinomialTest(R(1, 2), R(3, 4), n, R(1, 20)) >= R(4, 5));
        Assert.True(PowerAnalysis.BinomialTest(R(1, 2), R(3, 4), n - 1, R(1, 20)) < R(4, 5));
        // (1.959964 sqrt(0.455) + 0.841621 sqrt(0.45))^2 / 0.04 = 88.9 for p = 0.25 and 0.45
        Assert.Equal(89, PowerAnalysis.TwoProportionsSampleSizeNormalApproximation(R(1, 4), R(9, 20), R(4, 5), R(1, 20)));
        Assert.Throws<ArgumentException>(() => PowerAnalysis.ZTestSampleSize(0, R(4, 5), R(1, 20)));
    }
}
