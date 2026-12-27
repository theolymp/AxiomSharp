using System.Numerics;
using System.Reflection;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using Xunit.Abstractions;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// $\int (A + Bx)/\sqrt{P}$ and $\int (A + Bx)/((x - p)\sqrt{P})$ for a quartic with four rational roots, with the third kind $\Pi$: antiderivatives are
/// differentiated at exact points of every interval; definite integrals are compared with quadrature after a trigonometric substitution
/// that removes the singularities at the roots.
/// </summary>
public class EllipticThirdKindTests(ITestOutputHelper output)
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Expression t = Expression.Variable("t");

    private static Expression C(int n, int d = 1) => Expression.Constant(new Rational(n, d));
    private static Rational R(int n, int d = 1) => new(n, d);
    private static Rational Eval(Expression e, Rational at) => e.Evaluate(EvaluationContext.Of(("x", at)).WithDigits(45));
    private static Rational Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(45));

    private static void Close(Rational expected, Rational actual, int digits) =>
        Assert.True(Rational.Abs(expected - actual) < 1 / Rational.Pow(10, digits), $"{expected.ToDouble():R} != {actual.ToDouble():R}");

    private static Expression Root(Expression p) => Expression.Sqrt(p);

    // x(x - 1)(x - 2)(x - 4), factors deliberately out of order; positive on x < 0, (1, 2) and x > 4
    private static Expression P => (x - 2) * x * (x - 4) * (x - 1);

    private static Expression? OnInterval(Expression f, Rational a, Rational b) =>
        (Expression?)typeof(Antiderivatives).GetMethod("EllipticOnInterval", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [f.Tidy(), "x", a, b]);

    private void CheckInterval(Expression f, Rational a, Rational b)
    {
        var F = OnInterval(f, a, b);
        Assert.NotNull(F);
        output.WriteLine($"{f} on ({a}, {b}) -> {F}");
        var dF = F.Differentiate("x");
        var mid = (a + b) / 2;
        foreach (var p in new[] { a, mid, b })
        {
            Close(Eval(f, p), Eval(dF, p), 25);
            // the antiderivative itself is real there
            Eval(F, p);
        }
    }

    // ∫_a^b g(x)/√(q(x)(x - a)(b - x)) dx = ∫_0^π g/√q dθ with x = (a + b)/2 - (b - a)/2·cos θ
    private static Rational BetweenRoots(Func<Expression, Expression> g, Func<Expression, Expression> q, Rational a, Rational b)
    {
        var v = Expression.Constant((a + b) / 2) - Expression.Constant((b - a) / 2) * Expression.Cos(t);
        return NumericalIntegration.GaussianQuadrature(g(v) / Root(q(v)), "t", 0, RationalMath.Pi(50), 40, EvaluationContext.Empty.WithDigits(45)).Value;
    }

    private static Rational Smooth(Expression g, Rational a, Rational b) =>
        NumericalIntegration.GaussianQuadrature(g, "t", a, b, 40, EvaluationContext.Empty.WithDigits(45)).Value;

    private static Rational Definite(Expression f, Rational? a, Rational? b)
    {
        var r = ImproperIntegrals.Evaluate(f, x, a, b);
        Assert.Equal(Convergence.Convergent, r.Convergence);
        return Value(r.Exact!);
    }

    [Fact]
    public void Linear_numerator_on_every_interval()
    {
        foreach (var f in new[] { x / Root(P), (C(3) - 2 * x) / Root(P) })
        {
            CheckInterval(f, R(41, 10), R(90));
            CheckInterval(f, R(-50), R(-1, 9));
            CheckInterval(f, R(11, 10), R(19, 10));
        }

        // negative leading coefficient: (0, 1) and (2, 4)
        var g = (1 + x) / Root(C(-3) * x * (x - 1) * (x - 2) * (x - 4));
        CheckInterval(g, R(1, 10), R(9, 10));
        CheckInterval(g, R(21, 10), R(39, 10));

        // Integrate gives the form of x > 4; its Π is infinite at infinity, so below 0 it has no value instead of a wrong one
        var F = (x / Root(P)).Integrate("x");
        var dF = F.Differentiate("x");
        Close(Eval(x / Root(P), 7), Eval(dF, 7), 25);
        Assert.ThrowsAny<ArgumentException>(() => Eval(F, -3));
    }

    [Fact]
    public void Pole_on_every_interval()
    {
        // poles in the gaps (1/2, 3), below the smallest root, above the largest and inside the middle interval
        foreach (var p in new[] { R(1, 2), R(3), R(-3), R(6), R(3, 2) })
        {
            var pole = Expression.Constant(p);
            var f = 1 / ((x - pole) * Root(P));
            foreach (var (a, b) in new[] { (R(41, 10), R(50)), (R(-50), R(-1, 9)), (R(11, 10), R(19, 10)) })
            {
                // cut at the pole
                var parts = p >= a && p <= b ? new[] { (a, p - R(1, 10)), (p + R(1, 10), b) } : [(a, b)];
                foreach (var (from, to) in parts)
                {
                    CheckInterval(f, from, to);
                }
            }
        }

        // a linear numerator over the pole, negative leading coefficient, and the pole written as 2x - 1
        var g = (2 + x) / ((2 * x - 1) * Root(-1 * P));
        CheckInterval(g, R(1, 10), R(4, 10));
        CheckInterval(g, R(6, 10), R(9, 10));
        CheckInterval(g, R(21, 10), R(39, 10));
    }

    [Fact]
    public void Definite_integrals_from_root_to_root()
    {
        // on (1, 2): P = (x - 1)(2 - x)·x(4 - x)
        static Expression Q(Expression v) => v * (4 - v);
        Close(BetweenRoots(v => v, Q, 1, 2), Definite(x / Root(P), 1, 2), 18);
        Close(BetweenRoots(v => 1 / (v - 3), Q, 1, 2), Definite(1 / ((x - 3) * Root(P)), 1, 2), 18);
        // -P on (0, 1) = x(1 - x)·(2 - x)(4 - x)
        Close(BetweenRoots(v => 1 + 2 * v, v => (2 - v) * (4 - v), 0, 1), Definite((1 + 2 * x) / Root(-1 * P), 0, 1), 18);
    }

    [Fact]
    public void Definite_integrals_to_infinity_with_a_pole_outside()
    {
        // t = 1/(x - 3) maps (4, ∞) onto (0, 1), and t = 1 - s² removes the root at x = 4 (t = 1):
        // x - 3 = 1/t gives dx/((x - p)√P) = t dt/√((1 + 3t)(1 + 2t)(1 + t)(1 - t)) with p = 3
        var integral = Smooth(2 * (1 - t * t) / Root((4 - 3 * t * t) * (3 - 2 * t * t) * (2 - t * t)), 0, 1);
        Close(integral, Definite(1 / ((x - 3) * Root(P)), 4, null), 15);
    }

    [Fact]
    public void Definite_integrals_beyond_the_outer_roots()
    {
        // x = 4 + s² on (4, 6) and x = -s² on (-2, 0) remove the root at the end
        var root2 = RationalMath.Sqrt(2, 50);
        var u = 4 + t * t;
        var v = -1 * t * t;
        var above = 2 / Root(u * (u - 1) * (u - 2));
        var below = 2 / Root((1 - v) * (2 - v) * (4 - v));
        Close(Smooth(u * above, 0, root2), Definite(x / Root(P), 4, 6), 18);
        Close(Smooth(v * below, 0, root2), Definite(x / Root(P), -2, 0), 18);
        Close(Smooth(above / (u - 7), 0, root2), Definite(1 / ((x - 7) * Root(P)), 4, 6), 18);
        Close(Smooth(below / (v - 3), 0, root2), Definite(1 / ((x - 3) * Root(P)), -2, 0), 18);
    }

    [Fact]
    public void Definite_integral_from_minus_infinity_with_a_pole_outside()
    {
        // t = 1/(3 - x) maps (-∞, 0) onto (0, 1/3) and gives -∫ t dt/√((1 - 3t)(1 - 2t)(1 - t)(1 + t)); t = (1 - s²)/3 removes the root
        var w = (1 - t * t) / 3;
        var integral = Smooth(C(2, 3) * w / Root((1 - 2 * w) * (1 - w) * (1 + w)), 0, 1);
        Close(-integral, Definite(1 / ((x - 3) * Root(P)), null, 0), 15);
    }

    [Fact]
    public void Divergent_cases_get_no_value()
    {
        // x/√P behaves like 1/x at both infinities
        foreach (var (a, b) in new (Rational?, Rational?)[] { (R(5), null), (R(4), null), (null, R(-1)), (null, R(0)) })
        {
            var r = ImproperIntegrals.Evaluate(x / Root(P), x, a, b);
            Assert.Equal(Convergence.Divergent, r.Convergence);
            Assert.Null(r.Value);
        }

        // a pole inside the range or at its end: no principal value
        foreach (var (p, a, b) in new (int, Rational?, Rational?)[] { (6, R(5), R(9)), (6, R(4), null), (6, R(6), R(7)), (-3, null, R(0)) })
        {
            var f = 1 / ((x - p) * Root(P));
            Assert.Equal(Convergence.Divergent, ImproperIntegrals.Evaluate(f, x, a, b).Convergence);
        }

        var g = 1 / ((x - 6) * Root(P));
        Assert.ThrowsAny<Exception>(() => new DefiniteIntegral(g, (VariableExpression)x, C(5), C(7)).Compute());
    }

    [Fact]
    public void Even_quartic_keeps_the_elementary_result()
    {
        // x dx/√((x² - 1)(x² - 4)) is a logarithm in u = x²
        var f = x / Root((x * x - 1) * (x * x - 4));
        Assert.DoesNotContain("Elliptic", f.Integrate("x").ToString());
        Assert.Null(OnInterval(f, 3, 5));
        var definite = new DefiniteIntegral(f, (VariableExpression)x, C(3), C(5)).Compute();
        Assert.DoesNotContain("Elliptic", definite.ToString());
        // ½ ln(u - 5/2 + √((u - 1)(u - 4))) at u = 25 and 9
        Close((RationalMath.Ln(R(45, 2) + RationalMath.Sqrt(504, 50), 45) - RationalMath.Ln(R(13, 2) + RationalMath.Sqrt(40, 50), 45)) / 2, Value(definite), 30);
    }
}
