using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

public class SumsAndMeansTests
{
    private static Rational[] R(params int[] v) => v.Select(i => (Rational)i).ToArray();

    [Fact]
    public void ArithmeticAndGeometricSeries()
    {
        Assert.Equal(new Rational(5050), FiniteSums.Arithmetic(1, 1, 100));
        Assert.Equal(new Rational(1023), FiniteSums.Geometric(1, 2, 10));
        Assert.Equal(new Rational(5), FiniteSums.Geometric(5, 1, 1));
        Assert.Equal(new Rational(2), FiniteSums.InfiniteGeometric(1, new Rational(1, 2)));
        Assert.Throws<ArgumentException>(() => FiniteSums.InfiniteGeometric(1, 1));
    }

    [Fact]
    public void BernoulliNumbers_AreCorrect()
    {
        var b = FiniteSums.BernoulliNumbers(11);
        Assert.Equal(new Rational(-1, 2), b[1]);
        Assert.Equal(new Rational(1, 6), b[2]);
        Assert.Equal(Rational.Zero, b[3]);
        Assert.Equal(new Rational(-1, 30), b[4]);
        Assert.Equal(new Rational(1, 42), b[6]);
        Assert.Equal(new Rational(5, 66), b[10]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(8)]
    public void PowerSum_MatchesDirectSummation(int p)
    {
        for (int n = 0; n <= 12; n++)
        {
            BigInteger direct = 0;
            for (int k = 1; k <= n; k++)
            {
                direct += BigInteger.Pow(k, p);
            }

            Assert.Equal(new Rational(direct), FiniteSums.PowerSum(p, n));
        }
    }

    [Fact]
    public void PowerSumPolynomial_OfSquares()
    {
        // n^3/3 + n^2/2 + n/6
        Assert.Equal(new[] { Rational.Zero, new Rational(1, 6), new Rational(1, 2), new Rational(1, 3) },
            FiniteSums.PowerSumPolynomial(2));
    }

    [Fact]
    public void SumAndProductOfExpressions()
    {
        var k = Expression.Variable("k");
        Assert.Equal(new Rational(385), FiniteSums.Sum(k * k, k, 1, 10));
        Assert.Equal(new Rational(3628800), FiniteSums.Product(k, k, 1, 10));
        Assert.Equal(Rational.Zero, FiniteSums.Sum(k, k, 5, 1));
        var s = Steps.Capture(() => FiniteSums.Sum(k * k, k, 1, 3));
        Assert.Equal(4, s.Steps.Count); // three terms and the total
    }

    [Fact]
    public void Means_OfOneTwoFour()
    {
        var x = R(1, 2, 4);
        Assert.Equal(new Rational(7, 3), Means.Arithmetic(x));
        Assert.Equal(new Rational(2), Means.Geometric(x));          // cube root of 8
        Assert.Equal(new Rational(12, 7), Means.Harmonic(x));        // 3 / (1 + 1/2 + 1/4)
        Assert.Equal(new Rational(7), Means.Power(R(1, 7, 7, 13), 1));
        Assert.Equal(new Rational(12, 7), Means.Power(x, -1));
    }

    [Fact]
    public void QuadraticMean_ExactAndApproximate()
    {
        Assert.Equal(new Rational(5), Means.Quadratic(R(1, 7)));      // sqrt((1 + 49)/2) = 5
        var q = Means.Quadratic(R(1, 2), EvaluationContext.Empty.WithDigits(30)); // sqrt(5/2)
        Assert.True(Rational.Abs(q * q - new Rational(5, 2)) < new Rational(1, BigInteger.Pow(10, 25)));
    }

    [Fact]
    public void MeanChain_OrderedWithEqualityOnlyForEqualValues()
    {
        var rng = new Random(11);
        for (int t = 0; t < 40; t++)
        {
            var x = Enumerable.Range(0, rng.Next(2, 6)).Select(_ => (Rational)rng.Next(1, 30)).ToArray();
            var c = Means.Chain(x);
            Assert.True(c.IsOrdered);
            Assert.True(c.Harmonic <= c.Geometric && c.Geometric <= c.Arithmetic && c.Arithmetic <= c.Quadratic);
            Assert.Equal(x.All(v => v == x[0]), c.AllEqual);
            if (!c.AllEqual)
            {
                Assert.True(c.Harmonic < c.Arithmetic);
            }
        }
        var eq = Means.Chain(R(3, 3, 3));
        Assert.True(eq.AllEqual);
        Assert.Equal(new Rational(3), eq.Harmonic);
        Assert.Equal(new Rational(3), eq.Quadratic);
    }

    [Fact]
    public void WeightedMean_AndValidation()
    {
        Assert.Equal(new Rational(10, 3), Means.WeightedArithmetic(R(2, 6), R(2, 1)));
        Assert.Throws<ArgumentException>(() => Means.Harmonic(R(1, 0)));
        Assert.Throws<ArgumentException>(() => Means.Arithmetic(Array.Empty<Rational>()));
    }

    [Fact]
    public void ElementaryInequalities()
    {
        var cs = Inequalities.CauchySchwarz(R(1, 2, 3), R(4, 5, 6));
        Assert.Equal(new Rational(32 * 32), cs.Left);   // (4 + 10 + 18)^2
        Assert.Equal(new Rational(14 * 77), cs.Right);  // 14 * 77
        Assert.True(cs.Holds);
        var dep = Inequalities.CauchySchwarz(R(1, 2), R(2, 4));
        Assert.Equal(dep.Left, dep.Right);

        var b = Inequalities.Bernoulli(new Rational(1, 2), 3);   // (3/2)^3 = 27/8 >= 5/2
        Assert.Equal(new Rational(27, 8), b.Left);
        Assert.True(b.Holds);
        Assert.True(Inequalities.Triangle(R(3, -5, 2)).Holds);
    }
}
