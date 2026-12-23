using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Integrands $\frac{A + By}{D}$ on $y^2 = P(x)$ with $P$ of degree 5 or 6 (genus 2): the reduction by exact differentials decides the cases without residues.
/// </summary>
public class HyperellipticReductionTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static Expression C(int n, int d = 1) => Expression.Constant(new Rational(n, d));
    private static Expression Pw(int k) => Expression.Pow(x, k);
    private static readonly Expression P5 = Pw(5) + 1;
    private static readonly Expression P6 = Pw(6) + 1;

    private static RischResult Decide(Expression f) => RischIntegration.Integrate(f, "x");

    private static void AssertElementary(Expression f, params Rational[] points)
    {
        var r = Decide(f);
        Assert.Equal(RischOutcome.Elementary, r.Outcome);
        var dF = r.Antiderivative!.Differentiate("x");
        foreach (var p in points.Length > 0 ? points : [new Rational(1, 3), new Rational(3, 2), new Rational(2)])
        {
            var ctx = EvaluationContext.Of(("x", p)).WithDigits(30);
            var d = dF.Evaluate(ctx) - f.Evaluate(ctx);
            Assert.True(Rational.Abs(d) < new Rational(1, 1_000_000_000), $"{f}: derivative differs at {p}");
        }
    }

    // d/dx sqrt(x^5+1) = 5x^4/(2 sqrt(x^5+1)): an exact differential
    [Fact]
    public void Exact_quintic_differential_is_elementary()
    {
        AssertElementary(C(5, 2) * Pw(4) / Expression.Sqrt(P5));
        AssertElementary(C(3) * Pw(5) / Expression.Sqrt(P6));   // d/dx sqrt(x^6+1) = 3x^5/sqrt(x^6+1)
    }

    // x^m dx / y on y^2 = x^5 + 1: remainders of degree <= 3 have no residue (infinity is a branch point) and are not exact
    [Fact]
    public void First_and_second_kind_on_the_quintic_are_not_elementary()
    {
        foreach (var m in new[] { 0, 1, 2, 3 })
        {
            Assert.Equal(RischOutcome.NotElementary, Decide((m == 0 ? C(1) : Pw(m)) / Expression.Sqrt(P5)).Outcome);
        }
        // (5x^4 + 1)/(2y) = exact part + 1/(2y)
        Assert.Equal(RischOutcome.NotElementary, Decide((C(5) * Pw(4) + 1) / (C(2) * Expression.Sqrt(P5))).Outcome);
        // sqrt(P) = P/y = (2/7)(x y)' * ... + (5/7)/y-type remainder: non-zero, not exact
        Assert.Equal(RischOutcome.NotElementary, Decide(Expression.Sqrt(P5)).Outcome);
    }

    // sextic: residues at the two points at infinity of N dx/y with deg N <= 4 are proportional to sum N_k s_{k-2}, s = series of (1 + t^6)^(-1/2) = 1 - t^6/2 ...
    [Fact]
    public void Sextic_without_residue_at_infinity_is_not_elementary()
    {
        foreach (var m in new[] { 0, 1, 3, 4 })
        {
            Assert.Equal(RischOutcome.NotElementary, Decide((m == 0 ? C(1) : Pw(m)) / Expression.Sqrt(P6)).Outcome);
        }
    }

    // x^2 dx / sqrt(x^6+1) = d(x^3)/(3 sqrt(x^6+1)): genus 0 after u = x^3, found elsewhere; here only: no error and elementary
    [Fact]
    public void Sextic_with_residue_stays_elementary_through_substitution()
        => AssertElementary(Pw(2) / Expression.Sqrt(P6));

    // Pell unit on y^2 = A^2 - 1 with A = x^3 + x (P = x^6 + 2x^4 + x^2 - 1): u = A + y has norm 1, d ln u = A' dx / y = (3x^2 + 1) dx / y
    [Fact]
    public void Pell_unit_gives_an_elementary_integral_with_residue_at_infinity()
    {
        var P = Pw(6) + C(2) * Pw(4) + Pw(2) - 1;
        AssertElementary((C(3) * Pw(2) + 1) / Expression.Sqrt(P), new Rational(3, 2), new Rational(2), new Rational(3));   // P > 0 for x > 0.7
        AssertElementary(C(5) * (C(3) * Pw(2) + 1) / Expression.Sqrt(P), new Rational(3, 2), new Rational(2), new Rational(3));
    }

    // x^2/sqrt(x^6+x+1): residue 1 at the two points at infinity; the class of (inf+ - inf-) has no torsion
    // (the divisor is not principal at the order bound from the point counts), so no Pell unit exists
    [Fact]
    public void Residue_at_infinity_without_torsion_is_not_elementary()
        => Assert.Equal(RischOutcome.NotElementary, Decide(Pw(2) / Expression.Sqrt(Pw(6) + x + 1)).Outcome);

    // third kind at the rational points (0, +-1) of y^2 = x^5 + 1: u = (y - 1)/(y + 1) has divisor 5((0,1) - (0,-1)) and d ln u = 5 dx / (x y)
    [Fact]
    public void Third_kind_with_a_torsion_divisor_is_elementary()
    {
        AssertElementary(1 / (x * Expression.Sqrt(P5)));
        AssertElementary(3 / (x * Expression.Sqrt(P5)));
        AssertElementary(1 / (x * Expression.Sqrt(P6)));   // t = x^3 gives dt / (3 t sqrt(t^2 + 1))
    }

    // (0, +-1) on y^2 = x^5 + x + 1: the class of the difference has no torsion (not principal at the order bound)
    [Fact]
    public void Third_kind_without_torsion_is_not_elementary()
        => Assert.Equal(RischOutcome.NotElementary, Decide(1 / (x * Expression.Sqrt(Pw(5) + x + 1))).Outcome);

    // third kind over x = 2: P(2) = 33 is not a square, the points are not rational: undecided
    [Fact]
    public void Simple_pole_over_an_irrational_point_is_undecided()
        => Assert.Equal(RischOutcome.Undecided, Decide(1 / ((x - 2) * Expression.Sqrt(P5))).Outcome);

    // d/dx [ y/(x+1) ] with a branch point at x = -1: (5/2 x^4 (x+1) - (x^5+1)) / ((x+1)^2 y)
    [Fact]
    public void Branch_point_pole_of_an_exact_differential()
        => AssertElementary((C(5, 2) * Pw(4) * (x + 1) - P5) / (Expression.Pow(x + 1, 2) * Expression.Sqrt(P5)));

    // rational part and algebraic part together: log x + sqrt(x^5+1)
    [Fact]
    public void Rational_and_algebraic_part_are_integrated_separately()
        => AssertElementary(1 / x + C(5, 2) * Pw(4) / Expression.Sqrt(P5));

    // y in the numerator: (x^4 * y)'... : y * 5x^4 / (2 (x^5 + 1)) = 5x^4/(2y)
    [Fact]
    public void Radical_in_the_numerator_is_normalised()
        => AssertElementary(C(5, 2) * Pw(4) * Expression.Sqrt(P5) / P5);
}
