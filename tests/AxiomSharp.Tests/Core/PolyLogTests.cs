using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.Core;

/// <summary>
/// The expected values come from functional equations that relate different evaluation ranges (direct series, expansion at 1,
/// duplication below -1/2, inversion below -1) and from the classical values at 1/2, so no range is checked against itself.
/// </summary>
public class PolyLogTests
{
    private const int Digits = 50;
    private static readonly Rational Tolerance = 1 / Rational.Pow(10, 45);
    private static Rational Li(int s, Rational x) => RationalMath.PolyLog(s, x, Digits);
    private static Rational Ln(Rational x) => RationalMath.Ln(x, Digits);
    private static Rational Pi => RationalMath.Pi(Digits);
    private static Rational R(long p, long q = 1) => new(p, q);

    private static void Close(Rational expected, Rational actual) =>
        Assert.True(Rational.Abs(expected - actual) < Tolerance, $"{expected.ToDouble()} != {actual.ToDouble()}");

    [Fact]
    public void Dilogarithm_values_and_reflections()
    {
        var ln2 = Ln(2);
        Close(Pi * Pi / 12 - ln2 * ln2 / 2, Li(2, R(1, 2)));
        Close(-Pi * Pi / 12, Li(2, -1));
        Close(Pi * Pi / 6, Li(2, 1));
        // Euler: Li2(x) + Li2(1 - x) = π²/6 - ln x ln(1 - x); 9/10 uses the expansion at 1, 1/10 the series
        Close(Pi * Pi / 6 - Ln(R(9, 10)) * Ln(R(1, 10)), Li(2, R(9, 10)) + Li(2, R(1, 10)));
        var tiny = 1 / Rational.Pow(10, 30);
        Close(Pi * Pi / 6 - Ln(1 - tiny) * Ln(tiny), Li(2, 1 - tiny) + Li(2, tiny));
        // Landen: Li2(x) + Li2(x/(x - 1)) = -ln²(1 - x)/2; x = -7 and -1000 use the inversion
        Close(-Ln(8) * Ln(8) / 2, Li(2, -7) + Li(2, R(7, 8)));
        Close(-Ln(1001) * Ln(1001) / 2, Li(2, -1000) + Li(2, R(1000, 1001)));
    }

    [Fact]
    public void Higher_orders()
    {
        // Landen for Li3, z = 1/8: Li3(z) + Li3(1-z) + Li3(1-1/z) = ζ(3) + ln³z/6 + π² ln z/6 - ln²z ln(1-z)/2
        var l = Ln(R(1, 8));
        Close(Li(3, 1) + l * l * l / 6 + Pi * Pi * l / 6 - l * l * Ln(R(7, 8)) / 2, Li(3, R(1, 8)) + Li(3, R(7, 8)) + Li(3, -7));
        // duplication Li_s(x) + Li_s(-x) = 2^(1-s) Li_s(x²)
        Close(Li(5, R(81, 100)) / 16, Li(5, R(9, 10)) + Li(5, R(-9, 10)));
        Close(Pi * Pi * Pi * Pi / 90, Li(4, 1));
    }

    [Fact]
    public void Low_orders_are_elementary()
    {
        Close(-Ln(R(1, 2)), Li(1, R(1, 2)));
        Close(R(3, 2), Li(-2, R(1, 3)));   // x(1 + x)/(1 - x)³ at 1/3
        var x = Expression.Variable("x");
        Assert.Equal(R(3, 2), Fn.PolyLog(-2, x).Evaluate(EvaluationContext.Of(("x", R(1, 3)))));
    }

    [Fact]
    public void Expressions_simplify_special_values_and_print()
    {
        var li = Fn.PolyLog(2, Expression.Variable("x"));
        Assert.Equal("polylog2(x)", li.ToString());
        Assert.Contains("\\mathrm{Li}_{2}", li.ToLatex());
        foreach (var (s, at) in new[] { (2, R(1, 2)), (3, R(1, 2)), (2, R(-1)), (4, R(1)), (5, R(-1)) })
        {
            var simplified = Fn.PolyLog(s, Expression.Constant(at)).Simplify();
            Assert.DoesNotContain("polylog", simplified.ToString());
            Close(Li(s, at), simplified.Evaluate(EvaluationContext.Of().WithDigits(Digits)));
        }
    }

    [Fact]
    public void Arguments_above_one_have_no_real_value()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Li(2, R(3, 2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Li(1, 1));
    }
}
