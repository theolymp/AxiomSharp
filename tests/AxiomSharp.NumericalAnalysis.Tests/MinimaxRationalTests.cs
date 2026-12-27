using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumericalAnalysis;
using Xunit;

namespace AxiomSharp.NumericalAnalysis.Tests;

public class MinimaxRationalTests
{
    private static readonly Rational Small = new(1, 1_000_000_000_000);

    [Fact]
    public void Data_of_a_rational_function_are_reproduced()
    {
        // (1 + 2x)/(2 + x) = (1/2 + x)/(1 + x/2): the largest coefficient of the denominator is 1
        Rational[] xs = [0, 1, 2, 3, 4, 5];
        var r = Interpolation.MinimaxRational(xs, [.. xs.Select(x => (1 + 2 * x) / (2 + x))], 1, 1);
        Assert.Equal(Rational.Zero, r.Error);
        Assert.Equal(Rational.Zero, r.LowerBound);
        Assert.Equal(Polynomial.Of(new Rational(1, 2), 1), r.Numerator);
        Assert.Equal(Polynomial.Of(1, new Rational(1, 2)), r.Denominator);
        Assert.True(r.PoleFree);
    }

    [Fact]
    public void Known_optimum()
    {
        // 1/(1+x) is 1, 1/2, 1/3 at 0, 1, 2; with 1/8 added, subtracted and added the errors alternate on 0 + 1 + 2 points,
        // which proves that 1/(1+x) is best
        var r = Interpolation.MinimaxRational([0, 1, 2], [new(9, 8), new(3, 8), new(11, 24)], 0, 1);
        Assert.True(Rational.Abs(r.Error - new Rational(1, 8)) < Small);
        Assert.True(r.LowerBound <= new Rational(1, 8) && r.Error - r.LowerBound < Small);
        Assert.True(Rational.Abs(r.Evaluate(3) - new Rational(1, 4)) < new Rational(1, 1_000_000));
        Assert.Equal(3, r.AlternationPoints.Count);
    }

    [Fact]
    public void A_pole_cannot_help_against_an_odd_function()
    {
        // an error below 1 at -1 and 1 needs c/q of different signs, but q > 0: the constant 0 with error 1 is best
        var r = Interpolation.MinimaxRational([-1, 0, 1], [-1, 0, 1], 0, 1);
        Assert.Equal(Rational.One, r.Error);
        Assert.True(r.Error - r.LowerBound < Small);

        var x = Expression.Variable("x");
        var f = Interpolation.MinimaxRational(x, x, -1, 1, 0, 1);
        Assert.True(f.PoleFree);
        Assert.True(Rational.Abs(f.Error - 1) < Small);
    }

    [Fact]
    public void A_pole_between_the_points_is_reported()
    {
        // 1/((x - 1/4)(x - 3/4)) is positive at 0, 1, 2, 3 and has two poles between 0 and 1
        Rational[] xs = [0, 1, 2, 3];
        var r = Interpolation.MinimaxRational(xs, [.. xs.Select(x => 1 / ((x - new Rational(1, 4)) * (x - new Rational(3, 4))))], 0, 2);
        Assert.Equal(Rational.Zero, r.Error);
        Assert.False(r.PoleFree);
    }

    [Fact]
    public void No_nearby_function_beats_the_lower_bound_on_random_data()
    {
        var random = new Random(7);
        for (int test = 0; test < 6; test++)
        {
            var (m, n) = (test % 3, 1 + test % 2);
            Rational[] xs = [.. Enumerable.Range(0, 8).Select(i => new Rational(i, 7))];
            Rational[] ys = [.. xs.Select(_ => new Rational(random.Next(1, 100), 100))];
            var r = Interpolation.MinimaxRational(xs, ys, m, n);
            Assert.True(r.LowerBound <= r.Error && r.Error - r.LowerBound <= r.Error * Small);
            Assert.All(xs.Zip(ys), v => Assert.True(Rational.Abs(v.Second - r.Evaluate(v.First)) <= r.Error));
            for (int trial = 0; trial < 200; trial++)
            {
                var scale = new Rational(1, (long)Math.Pow(10, 1 + trial % 4));
                var p = Polynomial.Of([.. Enumerable.Range(0, m + 1).Select(k => r.Numerator[k] + scale * random.Next(-9, 10))]);
                var q = Polynomial.Of([.. Enumerable.Range(0, n + 1).Select(k => r.Denominator[k] + scale * random.Next(-9, 10))]);
                if (xs.All(x => q.SignAt(x) > 0))
                {
                    Assert.True(xs.Zip(ys).Max(v => Rational.Abs(v.Second - p.Evaluate(v.First) / q.Evaluate(v.First))) >= r.LowerBound);
                }
            }
        }
    }

    [Fact]
    public void Exponential_function_on_an_interval()
    {
        var x = Expression.Variable("x");
        var r = Interpolation.MinimaxRational(Expression.Exp(x), x, -1, 1, 2, 2);
        Assert.True(r.PoleFree);
        Assert.True(r.Error - r.LowerBound <= r.Error * new Rational(1, 1_000_000_000));
        Assert.True(r.AlternationPoints.Count >= 6);
        // the error of the best quartic polynomial is about 5.5e-4, the best (2, 2) function is much closer
        Assert.InRange(r.Error.ToDouble(), 5e-5, 1.5e-4);
        for (int i = 0; i <= 200; i++)
        {
            var t = -1 + new Rational(i, 100);
            Assert.True(Math.Abs(Math.Exp(t.ToDouble()) - r.Evaluate(t).ToDouble()) <= r.Error.ToDouble() * (1 + 1e-6));
        }
    }

    [Fact]
    public void Denominator_degree_zero_is_the_best_polynomial()
    {
        var p = Interpolation.MinimaxPolynomial(Rational.Abs, -1, 1, 2);
        var r = Interpolation.MinimaxRational(Rational.Abs, -1, 1, 2, 0);
        Assert.True(Rational.Abs(r.Error - p.Error) < new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void Arguments_are_checked()
    {
        Assert.Throws<ArgumentException>(() => Interpolation.MinimaxRational([0, 1], [0, 1], 1, 1));
        Assert.Throws<ArgumentException>(() => Interpolation.MinimaxRational([0, 0, 1], [0, 1, 1], 0, 1));
        Assert.Throws<ArgumentException>(() => Interpolation.MinimaxRational(t => t, 1, 1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Interpolation.MinimaxRational(t => t, 0, 1, -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Interpolation.MinimaxRational([0, 1], [0, 1], 0, -1));
    }
}
