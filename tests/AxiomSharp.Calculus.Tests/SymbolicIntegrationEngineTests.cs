using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Antiderivatives: each result is checked against a value computed by hand (fundamental theorem) or
/// against the defining property F' = f at sample points.
/// </summary>
public class SymbolicIntegrationEngineTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Rational Tol = new(1, System.Numerics.BigInteger.Pow(10, 20));

    private static Rational At(Expression e, Rational v) => e.Evaluate(EvaluationContext.Of(("x", v)).WithDigits(30));

    private static Expression Integral(Expression f)
    {
        var F = f.Integrate("x");
        Assert.False(F is MultiArgFunctionExpression, $"no antiderivative for {f}");
        // independent check F' = f at two points
        var dF = F.Differentiate("x");
        foreach (var p in new[] { new Rational(1, 3), new Rational(3, 7) })
        {
            Assert.True(Rational.Abs(At(dF, p) - At(f, p)) < Tol, $"F' != f at {p} for F = {F}");
        }

        return F;
    }

    private static void Close(Rational expected, Rational actual)
        => Assert.True(Rational.Abs(expected - actual) < Tol, $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    [Fact]
    public void Linear_argument_divides_by_the_inner_derivative()
    {
        // ∫ sin(2x) dx = -cos(2x)/2 (the old engine multiplied by 2)
        var F = Integral(Expression.Sin(2 * x));
        Assert.Equal(new Rational(-1, 2), At(F, 0));
        var cube = Integral(Expression.Pow(2 * x + 1, 3));
        Assert.Equal(new Rational(10), At(cube, 1) - At(cube, 0));
        Assert.Equal(new Rational(1, 3), At(Integral(Expression.Exp(3 * x - 6)), 2));
    }

    [Fact]
    public void Products_of_polynomials_are_expanded()
    {
        Assert.Equal(new Rational(9), At(Integral(x * x), 3));
        Assert.Equal(new Rational(-1, 6), At(Integral((x - 1) * (x + 1)), 1) - At(Integral((x - 1) * (x + 1)), 0) + new Rational(1, 2));
    }

    [Fact]
    public void Substitution_recognises_the_inner_derivative()
    {
        // ∫ x e^{x²} dx = e^{x²}/2
        Assert.Equal(new Rational(1, 2), At(Integral(x * Expression.Exp(x * x)), 0));
        // ∫ 2x cos(x²) dx = sin(x²)
        Assert.Equal(Rational.Zero, At(Integral(2 * x * Expression.Cos(x * x)), 0));
        // ∫ x/(x²+1) dx = ln(x²+1)/2
        Close(RationalMath.Ln(2, 30) / 2, At(Integral(x / (x * x + 1)), 1));
        // ∫ cos(x) sin(x)^3 dx = sin(x)^4/4
        Integral(Expression.Cos(x) * Expression.Pow(Expression.Sin(x), 3));
    }

    [Fact]
    public void Partial_fractions()
    {
        // ∫ 1/(x²+1) = arctan x
        Close(RationalMath.Pi(30) / 4, At(Integral(1 / (x * x + 1)), 1));
        // ∫_2^3 1/(x²-1) dx = ½ ln(3/2)
        var F = Integral(1 / (x * x - 1));
        Close(RationalMath.Ln(new Rational(3, 2), 30) / 2, At(F, 3) - At(F, 2));
        Integral((3 * x + 1) / ((x - 1) * (x + 2)));
        Integral((x * x * x + 1) / (x * x - 3 * x + 2));
        Integral(1 / (Expression.Pow(x - 1, 2) * (x * x + x + 1)));
        var parts = Integration.PartialFractions(3 * x + 1, (x - 1) * (x + 2), (VariableExpression)x);
        // (3x+1)/((x-1)(x+2)) = (4/3)/(x-1) + (5/3)/(x+2)
        Close(new Rational(4, 3) + new Rational(5, 12), At(parts, 2));
    }

    [Fact]
    public void Integration_by_parts()
    {
        // ∫ x² e^x dx = (x² - 2x + 2) e^x
        Assert.Equal(new Rational(2), At(Integral(x * x * Expression.Exp(x)), 0));
        // ∫ x ln x dx = x²/2 ln x - x²/4
        Assert.Equal(new Rational(-1, 4), At(Integral(x * Expression.Ln(x)), 1));
        // ∫ ln x dx = x ln x - x
        Assert.Equal(new Rational(-1), At(Integral(Expression.Ln(x)), 1));
        // ∫ e^x sin x dx = e^x (sin x - cos x)/2
        Assert.Equal(new Rational(-1, 2), At(Integral(Expression.Exp(x) * Expression.Sin(x)), 0));
        Integral(x * Expression.Atan(x));
        Integral(x * Expression.Sin(3 * x));
    }

    [Fact]
    public void Trigonometric_powers_and_roots_of_quadratics()
    {
        Assert.Equal(Rational.Zero, At(Integral(Expression.Pow(Expression.Sin(x), 2)), 0));
        Integral(Expression.Sin(2 * x) * Expression.Cos(3 * x));
        // ∫ 1/√(1-x²) = arcsin x: π/6 at 1/2
        Close(RationalMath.Pi(30) / 6, At(Integral(1 / Expression.Sqrt(1 - x * x)), new Rational(1, 2)));
        Integral(Expression.Sqrt(4 - x * x));
        Integral(1 / Expression.Sqrt(x * x + 2 * x + 5));
    }

    [Fact]
    public void Unknown_shapes_stay_unevaluated_and_cannot_be_evaluated()
    {
        var F = Expression.Sin(x * x).Integrate("x");
        Assert.IsType<MultiArgFunctionExpression>(F);
        Assert.Throws<NotSupportedException>(() => F.Evaluate(x.Is(1)));
        var G = Integration.Antiderivative(Expression.Exp(x * x), (VariableExpression)x);
        Assert.IsType<IndefiniteIntegral>(G);
        Assert.Throws<NotSupportedException>(() => G.Evaluate(x.Is(1)));
    }

    [Fact]
    public void Integration_reports_the_rules_it_applies()
    {
        var s = Steps.Capture(() => (x * Expression.Exp(x)).Integrate("x"));
        Assert.Contains(s.Steps, step => step.Rule?.Contains("parts") == true || step.Description.Contains("parts"));
        var t = Steps.Capture(() => (1 / (x * x - 1)).Integrate("x"));
        Assert.Contains(t.Steps, step => step.Rule == "partial fractions");
        var u = Steps.Capture(() => (x * Expression.Exp(x * x)).Integrate("x"));
        Assert.Contains(u.Steps, step => step.Rule == "substitution");
    }

    [Fact]
    public void Definite_integral_uses_the_engine()
    {
        // ∫_0^1 x e^x dx = 1
        var v = Integration.Integrate(x * Expression.Exp(x), (VariableExpression)x, 0, 1);
        Close(Rational.One, v.Evaluate(EvaluationContext.Empty.WithDigits(30)));
    }
}
