using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class ExactLimitTests
{
    // sin x / x -> cos 0 / 1 = 1 after one step of L'Hôpital's rule; (1 - cos x) / x^2 -> sin x / (2x) -> cos x / 2 = 1/2.
    // Both values come from substituting 0 into elementary functions, so they are exact, not extrapolated.
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    public void Lhopital_limits_of_elementary_functions_are_exact(int which, int expectedDenominator)
    {
        var x = Expression.Variable("x");
        var f = which == 1 ? Fn.Sin(x) / x : (1 - Fn.Cos(x)) / (x * x);
        var r = Limits.Limit(f, x, Rational.Zero);
        Assert.True(r.IsExact);
        Assert.Equal(new Rational(1, expectedDenominator), r.Value);
    }

    // ∞ - ∞ with logarithms at 0+. Over the common denominator 1 + x:
    // -ln x/(1+x) - ln(1+x) + ln x = (x ln x - (1+x) ln(1+x))/(1+x), and x ln x -> 0, ln(1+x) -> 0, so the limit is 0.
    // x ln x - ln(1+x) + 1: both terms vanish (x ln x -> 0 by ln x/(1/x) and L'Hôpital: (1/x)/(-1/x²) = -x -> 0), limit 1.
    // ln(1/x) + ln x - x: ln(1/x) = -ln x, so the logarithms cancel exactly and the limit is 0.
    // ln(x² + x) - ln x = ln(x(x+1)) - ln x = ln(x+1) -> 0.
    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 0)]
    [InlineData(4, 0)]
    public void Infinity_minus_infinity_with_logarithms_at_zero_from_the_right(int which, int expected)
    {
        var x = Expression.Variable("x");
        var f = which switch
        {
            1 => -Fn.Log(x) / (1 + x) - Fn.Log(x + 1) + Fn.Log(x),
            2 => x * Fn.Log(x) - Fn.Log(1 + x) + 1,
            3 => Fn.Log(1 / x) + Fn.Log(x) - x,
            _ => Fn.Log(x * x + x) - Fn.Log(x),
        };
        var r = Limits.Limit(f, x, Rational.Zero, LimitDirection.Right);
        Assert.True(r.IsFinite && r.IsExact, r.Description);
        Assert.True(Rational.Abs(r.Value!.Value - expected) < new Rational(1, 1_000_000), $"{r.Value} by {r.Description}");
    }

    // ln x - ln(2x) + 1/x = -ln 2 + 1/x: the logarithms cancel up to the constant -ln 2 and 1/x -> +∞ at 0+.
    [Fact]
    public void Logarithms_that_cancel_leave_the_pole_of_one_over_x()
    {
        var x = Expression.Variable("x");
        var r = Limits.Limit(Fn.Log(x) - Fn.Log(2 * x) + 1 / x, x, Rational.Zero, LimitDirection.Right);
        Assert.True(r.Exists, r.Description);
        Assert.Equal(1, r.Infinity);
    }
}
