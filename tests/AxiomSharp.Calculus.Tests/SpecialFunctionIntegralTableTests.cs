using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class SpecialFunctionIntegralTableTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static Rational V(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(40));
    private static Rational Pi => RationalMath.Pi(40);

    private static void Close(Rational expected, Rational actual, Rational tol) =>
        Assert.True(Rational.Abs(expected - actual) < tol, $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    private static readonly Rational Quadrature = new(1, 1_000_000_000);

    [Fact]
    public void Gamma_and_beta_integrals_agree_with_quadrature()
    {
        // Γ(5) = 4! = 24, Γ(5/2) = (3/2)(1/2)√π = 3√π/4
        Assert.Equal(new Rational(24), V(SpecialFunctionIntegrals.GammaIntegral(5)));
        Close(3 * RationalMath.Sqrt(Pi, 40) / 4, V(SpecialFunctionIntegrals.Gamma(new Rational(5, 2))), new Rational(1, 1_000_000_000_000_000_000));
        // the table value against the improper integral ∫_0^∞ x^{1/2} e^{-x} dx (numerically)
        var gamma = ImproperIntegrals.Evaluate(Expression.Sqrt(x) * Expression.Exp(-x), x, 0, null);
        Close(V(SpecialFunctionIntegrals.GammaIntegral(new Rational(3, 2))), gamma.Value!.Value, Quadrature);
        // B(1/2, 3/2) = Γ(1/2)Γ(3/2)/Γ(2) = √π · √π/2 = π/2; ∫_0^1 x^{-1/2}(1-x)^{1/2} dx numerically
        var beta = SpecialFunctionIntegrals.BetaIntegral(new Rational(1, 2), new Rational(3, 2));
        Close(Pi / 2, V(beta), new Rational(1, 1_000_000_000_000_000_000));
        var numeric = ImproperIntegrals.Evaluate(Expression.Sqrt(1 - x) / Expression.Sqrt(x), x, 0, 1);
        Close(Pi / 2, numeric.Value!.Value, Quadrature);
        // B(2, 3) = 1!·2!/4! = 1/12 = ∫_0^1 x(1-x)² dx = 1/2 - 2/3 + 1/4
        Assert.Equal(new Rational(1, 12), V(SpecialFunctionIntegrals.BetaIntegral(2, 3)));
    }

    [Fact]
    public void Moments_and_Wallis_integrals()
    {
        // ∫_0^∞ x² e^{-x²} dx = Γ(3/2)/2 = √π/4 (also by parts from ∫ e^{-x²} = √π/2)
        var g2 = SpecialFunctionIntegrals.GaussianMoment(2, 1);
        Close(RationalMath.Sqrt(Pi, 40) / 4, V(g2), new Rational(1, 1_000_000_000_000_000_000));
        Close(V(g2), ImproperIntegrals.Evaluate(x * x * Expression.Exp(-(x * x)), x, 0, null).Value!.Value, Quadrature);
        // ∫_0^∞ x³ e^{-2x²} dx = Γ(2)/(2·2²) = 1/8 (substitute t = x²: ½∫ t e^{-2t} dt = ½·1/4)
        Assert.Equal(new Rational(1, 8), V(SpecialFunctionIntegrals.GaussianMoment(3, 2)));
        // ∫_0^∞ x³ e^{-2x} dx = 3!/2⁴ = 3/8
        Assert.Equal(new Rational(3, 8), V(SpecialFunctionIntegrals.ExponentialMoment(3, 2)));
        // Wallis against exact integration: ∫_0^{π/2} sin⁵ = 4/5·2/3 = 8/15, ∫_0^{π/2} sin⁴ = 3/4·1/2·π/2 = 3π/16
        var five = IteratedIntegrals.Integrate(Expression.Pow(Expression.Sin(x), 5), new IntegrationLimits(x, 0, Expression.Pi / 2));
        Assert.True(five.IsExact);
        Assert.Equal(new Rational(8, 15), five.Value);
        Assert.Equal(new Rational(8, 15), V(SpecialFunctionIntegrals.WallisIntegral(5)));
        var four = IteratedIntegrals.Integrate(Expression.Pow(Expression.Sin(x), 4), new IntegrationLimits(x, 0, Expression.Pi / 2));
        Close(V(SpecialFunctionIntegrals.WallisIntegral(4)), four.Value, new Rational(1, 1_000_000_000_000_000_000));
        Close(3 * Pi / 16, V(SpecialFunctionIntegrals.WallisIntegral(4)), new Rational(1, 1_000_000_000_000_000_000));
        // Dirichlet and Fresnel values
        Close(-Pi / 2, V(SpecialFunctionIntegrals.DirichletIntegral(-3)), new Rational(1, 1_000_000_000_000_000_000));
        Close(RationalMath.Sqrt(Pi / 8, 40), V(SpecialFunctionIntegrals.FresnelComplete()), new Rational(1, 1_000_000_000_000_000_000));
    }

    [Fact]
    public void Bessel_antiderivatives_differentiate_back()
    {
        // F(x) = x² J_2(x) must satisfy F' = x² J_1(x); F(x) = -J_1(x)/x must satisfy F' = J_2(x)/x (central differences)
        var h = new Rational(1, 10_000_000_000);
        var p = new Rational(13, 10);
        Rational D(Expression F) => (V(F.Substitute("x", p + h)) - V(F.Substitute("x", p - h))) / (2 * h);
        var raising = SpecialFunctionIntegrals.BesselRaisingIntegral(2, x);
        Close(V((x * x * Expression.Function("besselj1", x)).Substitute("x", p)), D(raising), new Rational(1, 1_000_000_000_000));
        var lowering = SpecialFunctionIntegrals.BesselLoweringIntegral(1, x);
        Close(V((Expression.Function("besselj2", x) / x).Substitute("x", p)), D(lowering), new Rational(1, 1_000_000_000_000));
    }
}
