using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

public class MoreDistributionTests
{
    private static double D(Rational r) => r.ToDouble();

    private static void Close(Rational expected, Rational actual, double tolerance = 1e-12)
        => Assert.True(Math.Abs(D(expected) - D(actual)) <= tolerance * Math.Max(1e-3, Math.Abs(D(expected))), $"{D(expected):R} vs {D(actual):R}");

    [Fact]
    public void NegativeBinomialMatchesItsMassFunction()
    {
        var d = new NegativeBinomialDistribution(3, new Rational(2, 5));
        Rational sum = 0;
        double mean = 0, second = 0;
        for (int k = 0; k <= 200; k++)
        {
            var mass = d.ProbabilityMass(k);
            sum += mass;
            mean += k * D(mass);
            second += k * (double)k * D(mass);
            if (k is 2 or 5 or 17)
            {
                Assert.Equal(sum, d.CumulativeProbability(k));
            }
        }

        Assert.Equal(D(d.Mean), mean, 1e-9);
        Assert.Equal(D(d.Variance), second - mean * mean, 1e-7);
        var geometric = new GeometricDistribution(new Rational(2, 5));
        var one = new NegativeBinomialDistribution(1, new Rational(2, 5));
        Assert.Equal(geometric.ProbabilityMass(4), one.ProbabilityMass(4));
        Assert.Equal(new Rational(5), new NegativeBinomialDistribution(5, 1).Quantile(new Rational(1, 2)));
        Assert.Equal(Rational.One, new NegativeBinomialDistribution(5, 1).ProbabilityMass(5));
    }

    [Fact]
    public void DiscreteUniformAndTriangularAreExact()
    {
        var u = new DiscreteUniformDistribution(-2, 3);
        Assert.Equal(new Rational(1, 6), u.ProbabilityMass(-2));
        Assert.Equal(new Rational(1, 2), u.CumulativeProbability(new Rational(1, 2)));
        Assert.Equal(new Rational(1, 2), u.Mean);
        Assert.Equal(new Rational(35, 12), u.Variance);
        Assert.Equal(Rational.One, new DiscreteUniformDistribution(4, 4).ProbabilityMass(4));

        var t = new TriangularDistribution(0, 4, 1);
        Assert.Equal(new Rational(1, 4), t.CumulativeProbability(1));
        Assert.Equal(new Rational(2, 3), t.CumulativeProbability(2));
        Assert.Equal((Rational)2, t.Quantile(new Rational(2, 3)));
        Assert.Equal(Rational.One, t.Quantile(new Rational(1, 4)));
        var edge = new TriangularDistribution(0, 2, 0);
        Assert.Equal(Rational.One, edge.ProbabilityDensity(0));
        Assert.Equal(new Rational(3, 4), edge.CumulativeProbability(1));
    }

    public static TheoryData<ContinuousDistribution, int, int> Continuous => new()
    {
        { new WeibullDistribution(new Rational(3, 2), 2), 1, 3 },
        { new WeibullDistribution(new Rational(1, 2), 1), 1, 5 },
        { new ParetoDistribution(2, new Rational(5, 2)), 3, 7 },
        { new LogNormalDistribution(new Rational(1, 2), new Rational(3, 4)), 1, 4 },
        { new CauchyDistribution(1, 2), -7, 3 },
        { new LaplaceDistribution(1, new Rational(1, 2)), -1, 3 },
        { new LogisticDistribution(1, 2), -5, 4 },
        { new TriangularDistribution(0, 4, 1), 2, 3 },
    };

    [Theory]
    [MemberData(nameof(Continuous))]
    public void DensityIsTheDerivativeAndQuantileInverts(ContinuousDistribution d, int from, int to)
    {
        var h = new Rational(1, 1_000_000_000);
        foreach (var x in new Rational[] { from, to, new Rational(from + to, 2) })
        {
            var slope = (d.CumulativeProbability(x + h) - d.CumulativeProbability(x - h)) / (2 * h);
            Close(d.ProbabilityDensity(x), slope, 1e-9);
            Close(Rational.One - d.CumulativeProbability(x), d.SurvivalProbability(x));
        }

        foreach (var p in new[] { new Rational(1, 1000), new Rational(1, 5), new Rational(1, 2), new Rational(9, 10), new Rational(999, 1000) })
        {
            Close(p, d.CumulativeProbability(d.Quantile(p)), 1e-12);
        }
    }

    [Fact]
    public void MissingMomentsThrow()
    {
        var cauchy = new CauchyDistribution(0, 1);
        Assert.Throws<InvalidOperationException>(() => cauchy.Mean);
        Assert.Throws<InvalidOperationException>(() => cauchy.Variance);
        Assert.Throws<InvalidOperationException>(() => new ParetoDistribution(1, 1).Mean);
        Assert.Throws<InvalidOperationException>(() => new ParetoDistribution(1, 2).Variance);
        Assert.Equal((Rational)2, new ParetoDistribution(1, 2).Mean);
    }

    [Fact]
    public void TailsKeepRelativeAccuracy()
    {
        var cauchy = new CauchyDistribution(0, 1);
        var big = (Rational)1_000_000_000_000;
        Close(Rational.One / (big * RationalMath.Pi(30)), cauchy.CumulativeProbability(-big));
        var p = new Rational(1, 1_000_000_000);
        Close(p, cauchy.CumulativeProbability(cauchy.Quantile(p)), 1e-12);
        var weibull = new WeibullDistribution(2, 1);
        var tiny = new Rational(1, 100_000_000);
        Close(tiny * tiny, weibull.CumulativeProbability(tiny));
        Assert.Equal(Rational.Zero, weibull.SurvivalProbability(100_000));
    }

    [Fact]
    public void MeansAgreeWithNumericalIntegrals()
    {
        // Weibull(2, 1): mean sqrt(pi)/2, variance 1 - pi/4
        var w = new WeibullDistribution(2, 1);
        Assert.Equal(Math.Sqrt(Math.PI) / 2, D(w.Mean), 1e-14);
        Assert.Equal(1 - Math.PI / 4, D(w.Variance), 1e-14);
        var l = new LogNormalDistribution(0, 1);
        Assert.Equal(Math.Exp(0.5), D(l.Mean), 1e-14);
        Assert.Equal((Math.E - 1) * Math.E, D(l.Variance), 1e-12);
        Assert.Equal(Math.PI * Math.PI / 3, D(new LogisticDistribution(0, 1).Variance), 1e-14);
    }

    [Fact]
    public void MultinomialSumsOverAllOutcomes()
    {
        var m = new MultinomialDistribution(5, new Rational(1, 2), new Rational(1, 3), new Rational(1, 6));
        Rational sum = 0, mean = 0, mixed = 0;
        for (int a = 0; a <= 5; a++)
        {
            for (int b = 0; a + b <= 5; b++)
            {
                var mass = m.ProbabilityMass(a, b, 5 - a - b);
                sum += mass;
                mean += a * mass;
                mixed += a * b * mass;
            }
        }

        Assert.Equal(Rational.One, sum);
        Assert.Equal(m.Mean[0], mean);
        Assert.Equal(m.Covariance[0, 1], mixed - m.Mean[0] * m.Mean[1]);
        Assert.Equal(Rational.Zero, m.ProbabilityMass(1, 1, 1));
        Assert.Throws<ArgumentException>(() => new MultinomialDistribution(2, new Rational(1, 2)));
        Assert.Throws<ArgumentException>(() => new MultinomialDistribution(2));
    }

    [Fact]
    public void InvalidParameters()
    {
        Assert.Throws<ArgumentException>(() => new WeibullDistribution(0, 1));
        Assert.Throws<ArgumentException>(() => new ParetoDistribution(0, 1));
        Assert.Throws<ArgumentException>(() => new LogNormalDistribution(0, 0));
        Assert.Throws<ArgumentException>(() => new CauchyDistribution(0, -1));
        Assert.Throws<ArgumentException>(() => new TriangularDistribution(1, 1, 1));
        Assert.Throws<ArgumentException>(() => new DiscreteUniformDistribution(2, 1));
        Assert.Throws<ArgumentException>(() => new NegativeBinomialDistribution(2, 0));
    }
}
