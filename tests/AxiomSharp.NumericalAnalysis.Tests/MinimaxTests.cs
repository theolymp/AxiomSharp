using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumericalAnalysis;
using Xunit;

namespace AxiomSharp.NumericalAnalysis.Tests;

public class MinimaxTests
{
    [Fact]
    public void Discrete_minimum_is_exact()
    {
        // the line for x^2 at 0, 1, 2, 3: the errors of 3x - 1 are 1, -1, -1, 1 and alternate at 0, 1 (or 2), 3
        var r = Interpolation.MinimaxPolynomial([3, 1, 0, 2], [9, 1, 0, 4], 1);
        Assert.Equal(Polynomial.Of(-1, 3), r.Polynomial);
        Assert.Equal(Rational.One, r.Error);
        Assert.Equal(r.Error, r.LowerBound);
        Assert.Equal(3, r.AlternationPoints.Count);
    }

    [Fact]
    public void Discrete_minimum_satisfies_the_alternation_condition()
    {
        // 1/x on 41 points of [1, 2]; the condition is necessary and sufficient, so checking it proves the minimum
        Rational[] xs = [.. Enumerable.Range(0, 41).Select(i => 1 + new Rational(i, 40))];
        Rational[] ys = [.. xs.Select(x => 1 / x)];
        for (int n = 0; n <= 5; n++)
        {
            var r = Interpolation.MinimaxPolynomial(xs, ys, n);
            Assert.Equal(r.LowerBound, r.Error);
            Assert.All(xs, x => Assert.True(Rational.Abs(1 / x - r.Polynomial.Evaluate(x)) <= r.Error));
            var errors = r.AlternationPoints.Select(x => 1 / x - r.Polynomial.Evaluate(x)).ToArray();
            Assert.Equal(n + 2, errors.Length);
            Assert.All(errors, e => Assert.Equal(r.Error, Rational.Abs(e)));
            Assert.All(errors.Zip(errors.Skip(1)), e => Assert.Equal(e.First, -e.Second));
        }
    }

    [Fact]
    public void Level_zero_at_the_start_is_overcome()
    {
        // an even function and an odd number of coefficients: the symmetric reference of four points has level 0.
        // |x| on [-1, 1] has the best parabola x^2 + 1/8 with error 1/8 (at 0, +-1/2, +-1)
        var r = Interpolation.MinimaxPolynomial(Rational.Abs, -1, 1, 2);
        Assert.True(Rational.Abs(r.Error - new Rational(1, 8)) < new Rational(1, 1_000_000_000));
        Assert.True(Rational.Abs(r.Polynomial[2] - 1) < new Rational(1, 1_000_000));
    }

    [Fact]
    public void Monomial_gives_the_Chebyshev_polynomial()
    {
        // x^4 minus its best cubic is T_4/8 = x^4 - x^2 + 1/8, error 1/8
        var x = Expression.Variable("x");
        var r = Interpolation.MinimaxPolynomial(x * x * x * x, x, -1, 1, 3);
        var small = new Rational(1, 1_000_000_000_000);
        Assert.True(Rational.Abs(r.Error - new Rational(1, 8)) < small);
        Assert.True(Rational.Abs(r.Polynomial[2] - 1) < new Rational(1, 1_000_000));
        Assert.True(Rational.Abs(r.Polynomial[0] + new Rational(1, 8)) < new Rational(1, 1_000_000));
    }

    [Fact]
    public void Best_line_for_the_exponential_function()
    {
        // on [0, 1] the slope is m = e - 1 and the inner extremum is ln m; with the line m x + c:
        // e(0) = 1 - c = E, e(ln m) = m - m ln m - c = -E, so E = (1 - m + m ln m)/2
        var x = Expression.Variable("x");
        var r = Interpolation.MinimaxPolynomial(Expression.Exp(x), x, 0, 1, 1);
        double m = Math.E - 1;
        Assert.Equal((1 - m + m * Math.Log(m)) / 2, r.Error.ToDouble(), 14);
        Assert.Equal(m, r.Polynomial[1].ToDouble(), 12);
        Assert.Equal(Math.Log(m), r.AlternationPoints[1].ToDouble(), 7);
        Assert.True(r.Error <= r.LowerBound * (1 + new Rational(1, 1_000_000_000)));
    }

    [Fact]
    public void Higher_degree_and_polynomials_of_low_degree()
    {
        var x = Expression.Variable("x");
        var r = Interpolation.MinimaxPolynomial(Expression.Exp(x), x, -1, 1, 8);
        // the leading term of the error is 1/(2^8 9!) = 1.076e-8
        Assert.InRange(r.Error.ToDouble(), 1.07e-8, 1.11e-8);
        Assert.True(r.Error <= r.LowerBound * (1 + new Rational(1, 1_000_000_000)));

        var own = Interpolation.MinimaxPolynomial(x * x + 1, x, 0, 1, 3);
        Assert.True(own.Error < new Rational(1, 1_000_000_000_000));
    }

    [Fact]
    public void Arguments_are_checked()
    {
        Assert.Throws<ArgumentException>(() => Interpolation.MinimaxPolynomial([0, 1], [0, 1], 1));
        Assert.Throws<ArgumentException>(() => Interpolation.MinimaxPolynomial([0, 0, 1], [0, 1, 1], 1));
        Assert.Throws<ArgumentException>(() => Interpolation.MinimaxPolynomial(t => t, 1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Interpolation.MinimaxPolynomial(t => t, 0, 1, -1));
    }
}
