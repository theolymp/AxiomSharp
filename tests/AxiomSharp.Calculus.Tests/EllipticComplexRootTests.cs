using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using Xunit.Abstractions;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// $\int dx/\sqrt{P}$ for quartics with complex roots: derivatives at exact points of the claimed intervals, and definite integrals across the
/// points where a naive amplitude would change branch, against quadrature of a smooth form of the same integral.
/// </summary>
public class EllipticComplexRootTests(ITestOutputHelper output)
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Expression t = Expression.Variable("t");

    private static Rational Tol(int digits) => 1 / Rational.Pow(10, digits);
    private static Expression Root(Expression p) => Expression.Sqrt(p);
    private static Rational Eval(Expression e, Rational at) => e.Evaluate(EvaluationContext.Of(("x", at)).WithDigits(45));
    private static Rational Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(45));

    private static void Close(Rational expected, Rational actual, int digits = 28) =>
        Assert.True(Rational.Abs(expected - actual) < Tol(digits), $"{expected.ToDouble():R} != {actual.ToDouble():R}");

    // Gauss-Legendre on pieces of length at most one half
    private static Rational Quadrature(Expression g, Rational a, Rational b)
    {
        int pieces = (int)Rational.Ceiling(2 * Rational.Abs(b - a)).Numerator;
        var h = (b - a) / pieces;
        var sum = Rational.Zero;
        for (int i = 0; i < pieces; i++)
        {
            sum += NumericalIntegration.GaussianQuadrature(g, "t", a + i * h, a + (i + 1) * h, 30, EvaluationContext.Empty.WithDigits(45)).Value;
        }

        return sum;
    }

    private void CheckDerivative(Expression f, params Rational[] points)
    {
        var F = f.Integrate("x");
        output.WriteLine($"{f} -> {F}");
        var dF = F.Differentiate("x");
        foreach (var p in points)
        {
            Close(Eval(f, p), Eval(dF, p));
        }
    }

    private static Expression Definite(Expression f, Rational a, Rational b) =>
        new DefiniteIntegral(f, (VariableExpression)x, Expression.Constant(a), Expression.Constant(b)).Compute();

    public static TheoryData<int[]> Pairs => new()
    {
        // leading coefficient, then b₁, c₁, b₂, c₂ of a(x² + b₁x + c₁)(x² + b₂x + c₂)
        { new[] { 1, 0, 1, 0, 2 } },      // even, rational factors
        { new[] { 1, 1, 1, -1, 1 } },     // x⁴ + x² + 1
        { new[] { 3, 1, 1, 0, 2 } },      // no symmetry
        { new[] { 1, 1, 1, -3, 4 } },
        { new[] { 2, 2, 2, 2, 5 } },      // a common linear coefficient: shift
        { new[] { 1, -1, 3, 4, 7 } },
    };

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Two_complex_pairs_over_the_whole_line(int[] p)
    {
        var (a, b1, c1, b2, c2) = (p[0], p[1], p[2], p[3], p[4]);
        var f = 1 / Root(a * (x * x + b1 * x + c1) * (x * x + b2 * x + c2));
        CheckDerivative(f, -50, -3, -1, new Rational(-1, 3), 0, new Rational(1, 3), 1, 3, 50);
        CheckContinuity(f, a * (t * t + b1 * t + c1) * (t * t + b2 * t + c2),
            // x = tan θ: dx/√P = dθ/√(P(tan θ) cos⁴θ), smooth on [-π/2, π/2]
            a * Homogeneous(b1, c1) * Homogeneous(b2, c2));
    }

    [Theory]
    [InlineData(1, 0, 1)]     // x⁴ + 1
    [InlineData(1, -1, 1)]    // x⁴ - x² + 1
    [InlineData(1, 3, 1)]     // x⁴ + 3x² + 1 = (x² + s₁)(x² + s₂) with irrational s
    [InlineData(2, 1, 3)]
    public void Even_quartics_over_the_whole_line(int a, int e, int g)
    {
        var f = 1 / Root(a * (Expression.Pow(x, 4) + e * x * x + g));
        CheckDerivative(f, -50, -3, -1, new Rational(-1, 3), 0, new Rational(1, 3), 1, 3, 50);
        var (s, c) = (Expression.Sin(t), Expression.Cos(t));
        CheckContinuity(f, a * (Expression.Pow(t, 4) + e * t * t + g),
            a * (Expression.Pow(s, 4) + e * s * s * c * c + g * Expression.Pow(c, 4)));
    }

    private static Expression Homogeneous(int b, int c) =>
        Expression.Pow(Expression.Sin(t), 2) + b * Expression.Sin(t) * Expression.Cos(t) + c * Expression.Pow(Expression.Cos(t), 2);

    private static void CheckContinuity(Expression f, Expression inT, Expression angular)
    {
        // across -1, 0 and 1, and across the ends α, β of the Möbius map
        foreach (var (a, b) in new (Rational, Rational)[] { (-3, 3), (new(-1, 2), 2) })
        {
            Close(Quadrature(1 / Root(inT), a, b), Value(Definite(f, a, b)), 22);
        }

        var half = RationalMath.Pi(50) / 2;
        var whole = ImproperIntegrals.Evaluate(f, x, null, null);
        Assert.Equal(Convergence.Convergent, whole.Convergence);
        Close(Quadrature(1 / Root(angular), -half, half), Value(whole.Exact!), 20);
        var split = Value(ImproperIntegrals.Evaluate(f, x, null, 1).Exact!) + Value(ImproperIntegrals.Evaluate(f, x, 1, null).Exact!);
        Close(Value(whole.Exact!), split, 28);
    }

    [Fact]
    public void Lemniscate_quarter_period()
    {
        // ∫_0^∞ dx/√(x⁴ + 1) = K(1/√2) = Γ(1/4)²/(4√π); Γ(1/4)²/(2√(2π)) = 2.6220575542921198104648395898911194136827549514316...
        var expected = Rational.Parse("2622057554292119810464839589891119413682754951431") / Rational.Pow(10, 48) / RationalMath.Sqrt(2, 50);
        var f = 1 / Root(Expression.Pow(x, 4) + 1);
        Close(expected, Value(ImproperIntegrals.Evaluate(f, x, 0, null).Exact!), 40);
        Close(2 * expected, Value(ImproperIntegrals.Evaluate(f, x, null, null).Exact!), 40);
    }

    [Fact]
    public void Two_roots_and_a_pair_with_positive_leading_coefficient()
    {
        // (x² - 1)(x² + x + 1) > 0 for x > 1 and x < -1; one amplitude serves both, through infinity
        var f = 1 / Root((x * x - 1) * (x * x + x + 1));
        CheckDerivative(f, new Rational(11, 10), 2, 9, 100, new Rational(-11, 10), -3, -100);
        var g = 1 / Root((t * t - 1) * (t * t + t + 1));
        Close(Quadrature(g, 2, 5), Value(Definite(f, 2, 5)), 22);
        Close(Quadrature(g, -5, -2), Value(Definite(f, -5, -2)), 22);
        // x = 1 + t² removes the root end
        var atRoot = 2 / Root((2 + t * t) * (Expression.Pow(1 + t * t, 2) + 2 + t * t));
        Close(Quadrature(atRoot, 0, 1), Value(ImproperIntegrals.Evaluate(f, x, 1, 2).Exact!), 22);
        // x = -2/u maps (-∞, -2) onto (0, 1)
        var atInfinity = 2 / Root((4 - t * t) * (4 - 2 * t + t * t));
        Close(Quadrature(atInfinity, 0, 1), Value(ImproperIntegrals.Evaluate(f, x, null, -2).Exact!), 22);
    }

    [Fact]
    public void Two_roots_and_a_pair_with_negative_leading_coefficient()
    {
        // (1 - x)(x + 2)(x² + 1) > 0 on (-2, 1)
        var f = 1 / Root((1 - x) * (x + 2) * (x * x + 1));
        CheckDerivative(f, new Rational(-19, 10), -1, 0, new Rational(1, 2), new Rational(9, 10));
        // x = -1/2 + (3/2) cos θ removes both root ends: dx/√((1 - x)(x + 2)) = dθ
        var v = new Rational(-1, 2) + new Rational(3, 2) * Expression.Cos(t);
        var whole = ImproperIntegrals.Evaluate(f, x, -2, 1);
        Close(Quadrature(1 / Root(v * v + 1), 0, RationalMath.Pi(50)), Value(whole.Exact!), 20);
    }

    [Fact]
    public void Fourth_root_of_unity_beyond_one()
    {
        // ∫_1^∞ dx/√(x⁴ - 1) = ∫_0^1 du/√(1 - u⁴) = ∫_0^{π/2} dθ/√(1 + cos²θ)
        var r = ImproperIntegrals.Evaluate(1 / Root(Expression.Pow(x, 4) - 1), x, 1, null);
        Close(Quadrature(1 / Root(1 + Expression.Pow(Expression.Cos(t), 2)), 0, RationalMath.Pi(50) / 2), Value(r.Exact!), 22);
    }

    [Fact]
    public void Uncovered_quartics_stay_unevaluated()
    {
        // irreducible without symmetry, four irrational roots, two irrational roots and a pair
        foreach (var p in new[] { Expression.Pow(x, 4) + 2 * x + 5, Expression.Pow(x, 4) - 4 * x * x + 1, Expression.Pow(x, 4) + x * x - 1 })
        {
            Assert.Null(Antiderivatives.TryIntegrate(1 / Root(p), "x"));
        }

        // P < 0 everywhere
        Assert.Null(Antiderivatives.TryIntegrate(1 / Root(-1 * (x * x + x + 1) * (x * x + 2)), "x"));
    }
}
