using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using E = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class LimitCasesTests
{
    private static readonly VariableExpression x = new("x");
    private static readonly VariableExpression a = new("a");
    private static readonly VariableExpression b = new("b");

    private static string Show(ParameterCases<LimitValue> c)
        => string.Join(" | ", c.Select(k => $"{k.Value} [{string.Join(", ", k.Requirements.Select(r => r.Condition))}]"));

    [Fact]
    public void Each_sign_of_a_letter_has_its_value()
    {
        // x^a and e^{ax}: ∞, 1, 0 for a >, =, < 0
        foreach (var f in new[] { E.Pow(x, a), E.Exp(a * x) })
        {
            var c = Limits.LimitAtInfinityCases(f, x);
            Assert.Equal("+∞ [a > 0] | 0 [a < 0] | 1 [a = 0]", Show(c));
        }

        // atan(±∞) = ±π/2
        var atan = Limits.LimitAtInfinityCases(E.Atan(a * x), x);
        Assert.Equal(Math.PI / 2, atan.For(a.Is(3)).Symbolic!.Evaluate(EvaluationContext.Empty.WithDigits(20)).ToDouble(), 1e-12);
        Assert.Equal(-Math.PI / 2, atan.For(a.Is(-3)).Symbolic!.Evaluate(EvaluationContext.Empty.WithDigits(20)).ToDouble(), 1e-12);
        Assert.Equal(Rational.Zero, atan.For(a.Is(0)).Value);

        // leading coefficient a of the numerator, 1 of the denominator
        var q = Limits.LimitAtInfinityCases((a * x * x + x) / (x * x + 1), x);
        Assert.Equal((Rational)7, q.For(a.Is(7)).Value);
        Assert.Equal((Rational)(-2), q.For(a.Is(-2)).Value);
        Assert.Equal(Rational.Zero, q.For(a.Is(0)).Value);

        // x^a -> 0+
        var zero = Limits.LimitCases(E.Pow(x, a), x, 0, LimitDirection.Right);
        Assert.Equal(Rational.Zero, zero.For(a.Is(2)).Value);
        Assert.Equal(1, zero.For(a.Is(-2)).Infinity);
        Assert.Equal(Rational.One, zero.For(a.Is(0)).Value);
    }

    [Fact]
    public void Both_roots_of_the_deciding_polynomial_are_cases()
    {
        // e^{(a² - 1)x}
        var c = Limits.LimitAtInfinityCases(E.Exp((a * a - 1) * x), x);
        Assert.Equal(4, c.Count);
        Assert.Equal(1, c.For(a.Is(2)).Infinity);
        Assert.Equal(1, c.For(a.Is(-2)).Infinity);
        Assert.Equal(Rational.Zero, c.For(a.Is(new Rational(1, 2))).Value);
        Assert.Equal(Rational.One, c.For(a.Is(1)).Value);
        Assert.Equal(Rational.One, c.For(a.Is(-1)).Value);
    }

    [Fact]
    public void Without_a_case_distinction_there_is_one_case()
    {
        // sin(ax)/x -> a for every a
        var only = Assert.Single(Limits.LimitCases(E.Sin(a * x) / x, x, 0));
        Assert.Empty(only.Requirements);
        Assert.Equal("a", only.Value.ToString());
    }

    [Fact]
    public void The_plain_limit_still_refuses()
    {
        var e = Assert.Throws<NotSupportedException>(() => Limits.LimitAtInfinity(E.Exp(a * x), x));
        Assert.Contains("LimitCases", e.Message);
    }

    [Fact]
    public void An_exponential_beats_a_power_with_a_letter_as_exponent()
    {
        // e^{ax}/x^b: a decides; at a = 0 it is x^{-b}
        var c = Limits.LimitAtInfinityCases(E.Exp(a * x) / E.Pow(x, b), x);
        Assert.Equal(1, c.For(a.Is(1), b.Is(7)).Infinity);
        Assert.Equal(Rational.Zero, c.For(a.Is(-1), b.Is(-7)).Value);
        Assert.Equal(Rational.Zero, c.For(a.Is(0), b.Is(2)).Value);
        Assert.Equal(1, c.For(a.Is(0), b.Is(-2)).Infinity);
        Assert.Equal(Rational.One, c.For(a.Is(0), b.Is(0)).Value);
        Assert.Equal(Rational.Zero, Assert.Single(Limits.LimitAtInfinityCases(E.Pow(x, b) * E.Exp(-x), x)).Value.Value);
    }

    [Fact]
    public void A_power_of_x_beats_a_power_of_the_logarithm()
    {
        // ln(x)^b / x^a
        var c = Limits.LimitAtInfinityCases(E.Pow(E.Log(x), b) / E.Pow(x, a), x);
        Assert.Equal(Rational.Zero, c.For(a.Is(new Rational(1, 100)), b.Is(50)).Value);
        Assert.Equal(1, c.For(a.Is(-1), b.Is(-50)).Infinity);
        Assert.Equal(1, c.For(a.Is(0), b.Is(1)).Infinity);
        Assert.Equal(Rational.Zero, c.For(a.Is(0), b.Is(-1)).Value);
        Assert.Equal(Rational.One, c.For(a.Is(0), b.Is(0)).Value);
    }

    [Fact]
    public void A_divisor_with_a_letter_must_not_vanish()
    {
        var c = Limits.LimitCases(E.Sin(a * x) / (b * x), x, 0);
        var only = Assert.Single(c);
        Assert.Equal("b ≠ 0", Assert.Single(only.Requirements).Condition.ToString());
        Assert.Throws<InvalidOperationException>(() => c.For(b.Is(0)));
    }

    [Fact]
    public void A_power_with_x_in_the_exponent_needs_a_positive_base()
    {
        var c = Limits.LimitAtInfinityCases(E.Pow(a, x), x);
        Assert.All(c, k => Assert.Equal("a > 0", k.Requirements[0].Condition.ToString()));
        var e = Assert.Throws<InvalidOperationException>(() => c.For(a.Is(-2)));
        Assert.Contains("a > 0", e.Message);
    }
}
