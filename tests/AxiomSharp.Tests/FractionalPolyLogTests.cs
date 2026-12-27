using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests;

public class FractionalPolyLogTests
{
    private static readonly Rational Tolerance = new(1, BigInteger.Pow(10, 28));

    private static Rational Li(Rational s, Rational x) => RationalMath.PolyLog(s, x, 30);

    // independent reference for |x| < 1: the defining series; the terms after k = last are below |x|^last last^2
    private static Rational Series(Rational s, Rational x, int last)
    {
        var sum = Rational.Zero;
        var power = Rational.One;
        for (int k = 1; k <= last; k++)
        {
            power *= x;
            sum += power * RationalMath.Pow(k, -s, 45);
        }

        return sum;
    }

    [Theory]
    [InlineData(3, 2, -3, 4, 300)]
    [InlineData(1, 2, -9, 10, 800)]
    [InlineData(5, 2, 9, 10, 800)]
    [InlineData(1, 3, 4, 5, 400)]
    [InlineData(-3, 2, 7, 10, 260)]
    [InlineData(7, 3, 1, 3, 100)]
    public void AgreesWithTheSeries(int p, int q, int num, int den, int terms)
    {
        Rational s = new(p, q), x = new(num, den);
        Assert.True(Rational.Abs(Li(s, x) - Series(s, x, terms)) < Tolerance);
    }

    // below -1 and near 1 the series does not help: the duplication formula Li_s(x) + Li_s(-x) = 2^(1-s) Li_s(x^2)
    // relates the two ways of computing
    [Theory]
    [InlineData(3, 2, 3, 1)]
    [InlineData(1, 2, 7, 1)]
    public void ContinuationBelowMinusOne(int p, int q, int num, int den)
    {
        // d/dx Li_s(x) = Li_{s-1}(x)/x at x = -3, by a central difference
        Rational s = new(p, q), x = -new Rational(num, den), h = new(1, BigInteger.Pow(10, 12));
        var difference = (RationalMath.PolyLog(s + 1, x + h, 50) - RationalMath.PolyLog(s + 1, x - h, 50)) / (2 * h);
        Assert.True(Rational.Abs(difference - Li(s, x) / x) < new Rational(1, BigInteger.Pow(10, 20)));
    }

    [Fact]
    public void AtOneIsZeta()
    {
        // zeta(3/2) = 2.612375348685488343348567567924...
        Assert.Equal(2.6123753486854883, Li(new(3, 2), 1).ToDouble(), 1e-15);
        // Li_s(x) increases to zeta(s), and zeta(3/2) - Li_{3/2}(1 - e) is about 2 sqrt(pi e)
        var e = new Rational(1, BigInteger.Pow(10, 6));
        var gap = Li(new(3, 2), 1) - Li(new(3, 2), 1 - e);
        Assert.Equal(2 * Math.Sqrt(Math.PI * 1e-6), gap.ToDouble(), 1e-5);
    }

    [Fact]
    public void Expressions()
    {
        var x = Expression.Variable("x");
        var li = Expression.PolyLog(new Rational(3, 2), x);
        Assert.Equal(Li(new(3, 2), -2), li.Evaluate(EvaluationContext.Empty.WithDigits(30).With("x", -2)));
        Assert.Contains("Li", li.ToLatex());
        Assert.Equal(Expression.PolyLog(2, x), Expression.PolyLog(new Rational(4, 2), x));
    }

    [Fact]
    public void OutsideTheRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Li(new(3, 2), 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => Li(new(1, 2), 1));
        Assert.Throws<NotSupportedException>(() => Li(new(3, 2), -1001));
        Assert.Throws<NotSupportedException>(() => Li(new(-1, 2), new Rational(9, 10)));
    }
}
