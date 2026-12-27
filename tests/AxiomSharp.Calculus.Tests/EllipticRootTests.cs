using System.Numerics;
using System.Reflection;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using Xunit.Abstractions;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// $\int (A + Bx)/\sqrt{P}$ for cubics and quartics, reduced at the roots of $P$: every antiderivative is differentiated at exact points of each
/// interval it claims; definite integrals are compared with quadrature of a smooth form of the same integral or with a known constant.
/// </summary>
public class EllipticRootTests(ITestOutputHelper output)
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 28));

    private static Expression C(int n, int d = 1) => Expression.Constant(new Rational(n, d));
    private static Rational R(int n, int d = 1) => new(n, d);
    private static Rational Eval(Expression e, Rational at) => e.Evaluate(EvaluationContext.Of(("x", at)).WithDigits(45));
    private static Rational Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(45));

    private static void Close(Rational expected, Rational actual, Rational? tol = null) =>
        Assert.True(Rational.Abs(expected - actual) < (tol ?? Tol), $"{expected.ToDouble():R} != {actual.ToDouble():R}");

    private static Expression Root(Expression p) => Expression.Sqrt(p);

    // the antiderivative of the interval that contains [a, b] (what the definite integral puts the limits into)
    private static Expression OnInterval(Expression f, Rational a, Rational b) =>
        (Expression)typeof(Antiderivatives).GetMethod("EllipticOnInterval", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [f.Tidy(), "x", a, b])!;

    private void CheckDerivative(Expression f, Expression F, params Rational[] points)
    {
        output.WriteLine($"{f} -> {F}");
        var dF = F.Differentiate("x");
        foreach (var p in points)
        {
            Close(Eval(f, p), Eval(dF, p));
        }
    }

    // Gauss-Legendre with 40 nodes on a smooth integrand in t
    private static Rational Quadrature(Expression g, Rational a, Rational b) =>
        NumericalIntegration.GaussianQuadrature(g, "t", a, b, 40, EvaluationContext.Empty.WithDigits(45)).Value;

    [Fact]
    public void Cubic_with_three_roots_on_the_unbounded_interval()
    {
        // x³ - x, roots 1, 0, -1: sin²φ = 2/(x + 1), k² = 1/2, F = -√2 F(φ, k) for x > 1; x/√P adds the second kind and 2√P/(x + 1)
        var p = x * x * x - x;
        foreach (var f in new[] { 1 / Root(p), x / Root(p), (C(2) - C(3, 5) * x) / Root(p) })
        {
            CheckDerivative(f, f.Integrate("x"), R(11, 10), R(2), R(7), R(100));
        }

        // negative leading coefficient: x - x³ > 0 for x < -1, the mirrored substitution
        var q = x - x * x * x;
        foreach (var f in new[] { 1 / Root(q), (1 + 2 * x) / Root(q) })
        {
            CheckDerivative(f, f.Integrate("x"), R(-11, 10), R(-2), R(-9));
        }

        // other roots and a leading factor: 3(x - 5)(x - 2)(x + 1/2), unbounded interval x > 5
        var g = (1 - x) / Root(C(3) * (x - 5) * (x - 2) * (x + C(1, 2)));
        CheckDerivative(g, g.Integrate("x"), R(11, 2), R(8), R(30));
    }

    [Fact]
    public void Cubic_with_three_roots_on_the_bounded_interval()
    {
        // between the two lower roots sin²φ = (x - e₃)/(e₂ - e₃) with the same modulus
        var f = 1 / Root(x * x * x - x);
        var g = (1 + 2 * x) / Root(x * x * x - x);
        foreach (var h in new[] { f, g })
        {
            CheckDerivative(h, OnInterval(h, R(-9, 10), R(-1, 10)), R(-9, 10), R(-1, 2), R(-1, 10));
        }

        // x - x³ > 0 on (0, 1)
        var k = (1 + 2 * x) / Root(x - x * x * x);
        CheckDerivative(k, OnInterval(k, R(1, 10), R(9, 10)), R(1, 10), R(1, 2), R(9, 10));
    }

    [Fact]
    public void Quartic_with_four_roots_on_every_interval()
    {
        // x(x - 1)(x - 2)(x - 4) > 0 on x > 4, on x < 0 (one form through infinity) and on (1, 2)
        var f = 1 / Root(x * (x - 1) * (x - 2) * (x - 4));
        CheckDerivative(f, f.Integrate("x"), R(5), R(40), R(-1, 7), R(-30));
        CheckDerivative(f, OnInterval(f, R(11, 10), R(19, 10)), R(11, 10), R(3, 2), R(19, 10));
        // negative leading coefficient: (2, 4) and (0, 1)
        var g = 1 / Root(C(-2) * x * (x - 1) * (x - 2) * (x - 4));
        CheckDerivative(g, g.Integrate("x"), R(21, 10), R(3), R(39, 10));
        CheckDerivative(g, OnInterval(g, R(1, 10), R(9, 10)), R(1, 10), R(1, 2), R(9, 10));
    }

    [Fact]
    public void Cubic_with_one_root_and_a_complex_pair()
    {
        // x³ + 1 = (x + 1)(x² - x + 1): s² = 3, cos φ = (√3 - x - 1)/(√3 + x + 1), k² = 1/2 + √3/4, valid for all x > -1
        var f = 1 / Root(x * x * x + 1);
        CheckDerivative(f, f.Integrate("x"), R(-9, 10), R(0), R(1, 2), R(3), R(50));
        // 1 - x³ > 0 for x < 1
        var g = C(5, 2) / Root(1 - x * x * x);
        CheckDerivative(g, g.Integrate("x"), R(-40), R(-1), R(0), R(9, 10));
        // 2(x - 2)(x² + x + 3)
        var h = 1 / Root(C(2) * (x - 2) * (x * x + x + 3));
        CheckDerivative(h, h.Integrate("x"), R(21, 10), R(5), R(20));
    }

    [Fact]
    public void Lemniscate_constant_from_both_intervals()
    {
        // ∫_1^∞ dx/√(x³ - x) = Γ(1/4)²/(2√(2π)) = 2.622057554292119810464839589891..., and x = -1/u maps (-1, 0) onto (1, ∞)
        var lemniscate = Rational.Parse("2622057554292119810464839589891119413682754951431") / Rational.Pow(10, 48);
        var f = 1 / Root(x * x * x - x);
        foreach (var (a, b) in new (Rational?, Rational?)[] { (R(1), null), (R(-1), R(0)) })
        {
            var r = ImproperIntegrals.Evaluate(f, x, a, b);
            Assert.Equal(Convergence.Convergent, r.Convergence);
            Close(lemniscate, Value(r.Exact!));
        }
    }

    [Fact]
    public void Definite_integrals_inside_an_interval_agree_with_quadrature()
    {
        var t = Expression.Variable("t");
        var f = (1 + 2 * x) / Root(x * x * x - x);
        var g = (1 + 2 * t) / Root(t * t * t - t);
        foreach (var (a, b) in new[] { (R(2), R(3)), (R(-3, 4), R(-1, 4)) })
        {
            var exact = new DefiniteIntegral(f, (VariableExpression)x, Expression.Constant(a), Expression.Constant(b)).Compute();
            Close(Quadrature(g, a, b), Value(exact), 1 / Rational.Pow(10, 18));
        }
    }

    [Fact]
    public void Definite_integrals_from_root_to_root()
    {
        // ∫_{-1}^0 x dx/√(x³ - x): x = (cos θ - 1)/2 removes both end singularities: dx/√((x + 1)(-x)) = dθ, left x/√(1 - x) with θ in (0, π)
        var t = Expression.Variable("t");
        var u = (Expression.Cos(t) - 1) / 2;
        var pi = RationalMath.Pi(50);
        var second = ImproperIntegrals.Evaluate(x / Root(x * x * x - x), x, -1, 0);
        Close(Quadrature(u / Root(1 - u), 0, pi), Value(second.Exact!), 1 / Rational.Pow(10, 18));

        // x(x - 1)(x - 2)(x - 4) on (1, 2): x = 3/2 + cos θ/2 leaves 1/√(x(4 - x)); the integral over x > 4 and over x < 0 together is the same period
        var v = C(3, 2) + Expression.Cos(t) / 2;
        var f = 1 / Root(x * (x - 1) * (x - 2) * (x - 4));
        var period = Quadrature(1 / Root(v * (4 - v)), 0, pi);
        Close(period, Value(ImproperIntegrals.Evaluate(f, x, 1, 2).Exact!), 1 / Rational.Pow(10, 18));
        var outside = Value(ImproperIntegrals.Evaluate(f, x, 4, null).Exact!) + Value(ImproperIntegrals.Evaluate(f, x, null, 0).Exact!);
        Close(period, outside, 1 / Rational.Pow(10, 18));
    }

    [Fact]
    public void Definite_integral_with_a_complex_pair()
    {
        // ∫_{-1}^∞ dx/√(x³ + 1): x = u² - 1 gives 2∫_0^∞ du/√(u⁴ - 3u² + 3), and u = √3/v maps (1, ∞) onto (0, √3) with the same integrand
        var t = Expression.Variable("t");
        var g = 1 / Root(Expression.Pow(t, 4) - 3 * t * t + 3);
        var root3 = RationalMath.Sqrt(3, 50);
        var expected = 2 * (Quadrature(g, 0, 1) + Quadrature(g, 0, root3 / 2) + Quadrature(g, root3 / 2, root3));
        var r = ImproperIntegrals.Evaluate(1 / Root(x * x * x + 1), x, -1, null);
        Close(expected, Value(r.Exact!), 1 / Rational.Pow(10, 12));
    }

    [Fact]
    public void Even_quartic_beyond_its_larger_roots()
    {
        // (x² - 1)(x² - 4) > 0 for x > 2; t = 1/x maps (2, ∞) onto (0, 1/2): dx/√P = dt/√((1 - t²)(1 - 4t²))
        var t = Expression.Variable("t");
        var f = 1 / Root((x * x - 1) * (x * x - 4));
        var r = ImproperIntegrals.Evaluate(f, x, 3, null);
        Close(Quadrature(1 / Root((1 - t * t) * (1 - 4 * t * t)), 0, R(1, 3)), Value(r.Exact!), 1 / Rational.Pow(10, 15));
    }

    [Fact]
    public void Divergent_and_uncovered_cases()
    {
        // x/√(x³ - x) behaves like 1/√x at infinity
        Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(x / Root(x * x * x - x), x, 1, null).Convergence);
        // third kind (x over a quartic), irrational roots, the second kind with a complex pair, degree 2 in the numerator
        Assert.Null(Antiderivatives.TryIntegrate(x / Root(x * (x - 1) * (x - 2) * (x - 4)), "x"));
        Assert.Null(Antiderivatives.TryIntegrate(1 / Root(x * x * x - 3 * x + 1), "x"));
        Assert.Null(Antiderivatives.TryIntegrate(x / Root(x * x * x + 1), "x"));
        Assert.Null(Antiderivatives.TryIntegrate(x * x / Root(x * x * x - x), "x"));
    }
}
