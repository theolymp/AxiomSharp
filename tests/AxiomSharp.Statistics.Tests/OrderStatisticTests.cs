using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

public class OrderStatisticTests
{
    private static Rational Q(int a, int b) => new(a, b);

    private static Rational Value(AxiomSharp.Core.Expressions.Expression e) => e.Evaluate(EvaluationContext.Empty);

    [Fact]
    public void DiscreteOrderStatisticsMatchEnumeration()
    {
        var die = new FiniteDistribution([3, 1, 2, 1], [Q(1, 2), Q(1, 6), Q(1, 3), 0]);
        Assert.Equal([1, 2, 3], die.Values);
        for (int k = 1; k <= 3; k++)
        {
            var expected = new Dictionary<Rational, Rational> { [1] = 0, [2] = 0, [3] = 0 };
            foreach (var a in die.Values)
            {
                foreach (var b in die.Values)
                {
                    foreach (var c in die.Values)
                    {
                        var sorted = new[] { a, b, c }.Order().ToArray();
                        expected[sorted[k - 1]] += die.ProbabilityMass(a) * die.ProbabilityMass(b) * die.ProbabilityMass(c);
                    }
                }
            }

            var order = die.OrderStatistic(k, 3);
            foreach (var (value, probability) in expected)
            {
                Assert.Equal(probability, order.ProbabilityMass(value));
            }
        }

        Assert.Equal(Q(7, 3), die.Mean);
        Assert.Equal((Rational)6, Value(die.RawMoment(2)));
        Assert.Equal((Rational)2, die.Quantile(Q(1, 2)));
        Assert.Equal((Rational)1, die.Quantile(0));
        Assert.Single(new FiniteDistribution([5], [1]).OrderStatistic(2, 4).Values);
    }

    [Fact]
    public void UniformOrderStatisticIsAScaledBeta()
    {
        var u = new UniformOrderStatistic(2, 5, 1, 3);
        var beta = new BetaDistribution(2, 4);
        Assert.Equal(1 + 2 * beta.Mean, u.Mean);
        Assert.Equal(4 * beta.Variance, u.Variance);
        Assert.Equal(u.Mean, Value(u.RawMoment(1)));
        Assert.Equal(u.Variance, Value(u.CentralMoment(2)));
        var h = Q(1, 100_000);
        var x = Q(17, 10);
        var slope = (u.CumulativeProbability(x + h) - u.CumulativeProbability(x - h)) / (2 * h);
        Assert.Equal(u.ProbabilityDensity(x).ToDouble(), slope.ToDouble(), 1e-8);
        Assert.Equal(Rational.Zero, u.CumulativeProbability(1));
        Assert.Equal(Rational.One, u.CumulativeProbability(3));
        Assert.Equal(Q(31, 32), new UniformOrderStatistic(1, 5).CumulativeProbability(Q(1, 2)));
    }

    [Fact]
    public void ExponentialOrderStatistic()
    {
        var max = new ExponentialOrderStatistic(3, 3, 2);
        Assert.Equal(Q(11, 12), max.Mean);          // (1 + 1/2 + 1/3) / 2
        Assert.Equal(Q(49, 144), max.Variance);
        Assert.Equal(max.Mean, Value(max.RawMoment(1)));
        Assert.Equal(max.Variance, Value(max.CentralMoment(2)));
        // E[max^3] = 36 (1/16 - 2/256 + 1/1296), from the density 6 (e^-2x - 2 e^-4x + e^-6x)
        Assert.Equal(Q(9, 4) * (1 - Q(1, 8) + Q(1, 81)), Value(max.RawMoment(3)));
        Assert.Equal(Math.Pow(1 - Math.Exp(-1.4), 3), max.CumulativeProbability(Q(7, 10)).ToDouble(), 1e-14);
        var mid = new ExponentialOrderStatistic(2, 4, Q(3, 2));
        var h = Q(1, 100_000);
        var slope = (mid.CumulativeProbability(1 + h) - mid.CumulativeProbability(1 - h)) / (2 * h);
        Assert.Equal(mid.ProbabilityDensity(1).ToDouble(), slope.ToDouble(), 1e-8);
        // the minimum is exponential with rate n lambda
        var min = new ExponentialOrderStatistic(1, 4, Q(3, 2));
        Assert.Equal(new ExponentialDistribution(6).CumulativeProbability(Q(1, 3)).ToDouble(), min.CumulativeProbability(Q(1, 3)).ToDouble(), 1e-14);
    }

    [Fact]
    public void InvalidInput()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new UniformOrderStatistic(0, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new UniformOrderStatistic(4, 3));
        Assert.Throws<ArgumentException>(() => new UniformOrderStatistic(1, 1, 2, 2));
        Assert.Throws<ArgumentException>(() => new ExponentialOrderStatistic(1, 1, 0));
        Assert.Throws<ArgumentException>(() => new FiniteDistribution([1], [Q(1, 2)]));
        Assert.Throws<ArgumentException>(() => new FiniteDistribution([], []));
    }
}
