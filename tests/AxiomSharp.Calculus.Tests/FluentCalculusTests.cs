using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class FluentCalculusTests
{
    private static Rational At(Expression e, int x, int y = 0) =>
        e.Evaluate(new Dictionary<string, Rational> { ["x"] = x, ["y"] = y });

    [Fact]
    public void Differentiate_WithOrder()
    {
        var x = Expression.Variable("x");
        var f = x * x * x;                       // x^3
        At(f.Differentiate(x, 2), 2).Should().Be(new Rational(12));        // 6x at 2
        At(f.Differentiate("x", 3), 5).Should().Be(new Rational(6));
        At(f.Differentiate(x, 0), 2).Should().Be(new Rational(8));
    }

    [Fact]
    public void Integrate_RangeAndTuples()
    {
        var (x, y) = (Expression.Variable("x"), Expression.Variable("y"));
        At((x * x).Integrate(x, 0..3), 0).Should().Be(new Rational(9));              // x^3/3 from 0 to 3
        Assert.Throws<ArgumentException>(() => x.Integrate(x, 0..));
        // outermost first: int_0^1 int_0^x x dy dx = int_0^1 x^2 dx = 1/3 (the reversed order would leave a free x)
        var r = x.Integrate((x, 0, 1), (y, 0, x));
        r.IsExact.Should().BeTrue();
        r.Value.Should().Be(new Rational(1, 3));
    }

    [Fact]
    public void GradientHessianLaplacian()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var f = x * x * y + y * y;               // x^2 y + y^2
        var g = f.Gradient(x, y);                // (2xy, x^2 + 2y)
        At(g[0], 3, 2).Should().Be(new Rational(12));
        At(g[1], 3, 2).Should().Be(new Rational(13));
        var h = f.Hessian(x, y);                 // [[2y, 2x],[2x, 2]]
        At(h[0, 1], 3, 2).Should().Be(new Rational(6));
        At(f.Laplacian(x, y), 3, 2).Should().Be(new Rational(6));   // 2y + 2
    }

    [Fact]
    public void TaylorAndDefiniteIntegral()
    {
        var x = Expression.Variable("x");
        // Taylor of x^3 about 1 of order 3 is x^3 itself: at x=2 -> 8
        At((x * x * x).Taylor(x, at: 1, order: 3), 2).Should().Be(new Rational(8));
        // int_0^2 x^2 dx = 8/3
        At(Expression.Pow(x, 2).Integrate(x, 0, 2), 0).Should().Be(new Rational(8, 3));
    }
}
