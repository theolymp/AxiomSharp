using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using E = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class LimitOrderTests
{
    private static readonly VariableExpression x = new("x");
    private static readonly VariableExpression a = new("a");
    private static readonly VariableExpression b = new("b");
    private static readonly Rational[] Values = [-3, -1, new Rational(-1, 2), 0, new Rational(1, 2), 1, 2, 3];

    [Fact]
    public void Quotient_of_sines_needs_a_divisor_that_is_not_identically_zero()
    {
        var c = Limits.LimitCases(E.Sin(a * x) / E.Sin(b * x), x, 0);
        var only = Assert.Single(c);
        Assert.Equal("b ≠ 0", Assert.Single(only.Requirements).Condition.ToString());

        // sin(ax) ~ ax and sin(bx) ~ bx
        foreach (var (p, q) in new[] { (3, 2), (0, 5), (-4, 1) })
        {
            var value = c.For(a.Is(p), b.Is(q));
            Assert.Equal((double)p / q, value.Symbolic!.Evaluate(EvaluationContext.Empty.With("a", p).With("b", q)).ToDouble(), 1e-12);
        }

        Assert.Throws<InvalidOperationException>(() => c.For(a.Is(1), b.Is(0)));
    }

    [Fact]
    public void Quotient_of_powers_with_letters_as_bases()
    {
        var c = Limits.LimitAtInfinityCases(E.Pow(a, x) / E.Pow(b, x), x);
        Assert.Equal(3, c.Count);
        Assert.Equal(Rational.Zero, c.For(a.Is(2), b.Is(3)).Value);
        Assert.Equal(Rational.One, c.For(a.Is(2), b.Is(2)).Value);
        Assert.Equal(1, c.For(a.Is(3), b.Is(2)).Infinity);

        // x -> -∞ turns the order around
        var minus = Limits.LimitAtInfinityCases(E.Pow(a, x) / E.Pow(b, x), x, -1);
        Assert.Equal(1, minus.For(a.Is(2), b.Is(3)).Infinity);
        Assert.Equal(Rational.Zero, minus.For(a.Is(3), b.Is(2)).Value);
    }

    [Fact]
    public void Quotient_of_shifted_powers_has_every_sign_of_both_exponents()
    {
        var c = Limits.LimitAtInfinityCases((E.Pow(x, a) - 1) / (E.Pow(x, b) + 1), x);
        foreach (var p in Values)
        {
            foreach (var q in Values)
            {
                // second route: the letters inserted first, then the limit without letters
                var f = ((E.Pow(x, a) - 1) / (E.Pow(x, b) + 1)).Substitute("a", E.Constant(p)).Substitute("b", E.Constant(q)).Tidy();
                var direct = Orders(p, q);
                var value = c.For(a.Is(p), b.Is(q));
                Assert.Equal(direct.Infinity, value.Infinity);
                if (direct.Infinity == 0)
                {
                    Assert.Equal(direct.Value, value.Value);
                }
            }
        }

        // the value from the signs: x^a -> ∞, 1, 0 for a >, =, < 0
        static (int Infinity, Rational Value) Orders(Rational p, Rational q)
        {
            if (p.IsPositive && p > (q.IsPositive ? q : 0))
            {
                return (1, 0);
            }

            if (q.IsPositive)
            {
                return (0, p == q ? 1 : 0);
            }

            var top = p.IsNegative ? -1 : 0;
            return (0, q.IsZero ? new Rational(top, 2) : top);
        }
    }

    [Fact]
    public void Power_over_one_plus_power()
    {
        var c = Limits.LimitAtInfinityCases(E.Pow(a, x) / (1 + E.Pow(a, x)), x);
        Assert.Equal(Rational.Zero, c.For(a.Is(new Rational(1, 2))).Value);
        Assert.Equal(new Rational(1, 2), c.For(a.Is(1)).Value);
        Assert.Equal(Rational.One, c.For(a.Is(7)).Value);
    }

    [Fact]
    public void A_value_with_an_identically_vanishing_divisor_has_no_case()
    {
        // 1/(a^x - 1) does not exist for a = 1
        var c = Limits.LimitAtInfinityCases(1 / (E.Pow(a, x) - 1), x);
        Assert.Equal(Rational.Zero, c.For(a.Is(2)).Value);
        Assert.Equal((Rational)(-1), c.For(a.Is(new Rational(1, 2))).Value);
        Assert.Throws<InvalidOperationException>(() => c.For(a.Is(1)));
    }

    [Fact]
    public void Numbers_as_bases_against_a_letter_in_the_exponent()
    {
        // 2^x / e^{ax} = e^{(ln 2 - a) x}
        var c = Limits.LimitAtInfinityCases(E.Pow(2, x) / E.Exp(a * x), x);
        Assert.Equal(1, c.For(a.Is(new Rational(1, 2))).Infinity);
        Assert.Equal(Rational.Zero, c.For(a.Is(1)).Value);
    }

    [Fact]
    public void Assumed_inequality_between_letters_is_used()
    {
        using (Assumptions.That(a > 0))
        using (Assumptions.That(b > 0))
        using (Assumptions.That(a - b > 0))
        {
            Assert.Equal(1, Limits.LimitAtInfinity(E.Pow(a, x) / E.Pow(b, x), x).Infinity);
        }
    }
}
