using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using AF = AxiomSharp.AdvancedFunctions.SpecialFunctions;
using Complex = System.Numerics.Complex;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Tests of AxiomSharp.AdvancedFunctions. Reference values are either exact identities
/// (recurrences, Wronskians, reflection formulas) or classical constants.
/// </summary>
public class AdvancedFunctionsTests
{
    private static readonly Rational Eps25 = new(1, System.Numerics.BigInteger.Pow(10, 25));
    private static Rational Pi => RationalMath.Pi(40);
    private static Rational SqrtPi => RationalMath.Sqrt(Pi, 40);
    // γ = 0.5772156649015328606065120900824024310422 (classical constant)
    private static readonly Rational EulerGamma = D("0.5772156649015328606065120900824024310422");

    /// <summary>Exact value of a decimal literal.</summary>
    private static Rational D(string s)
    {
        bool neg = s.StartsWith('-');
        if (neg)
        {
            s = s[1..];
        }

        int dot = s.IndexOf('.');
        var digits = s.Replace(".", "");
        var r = new Rational(System.Numerics.BigInteger.Parse(digits),
            System.Numerics.BigInteger.Pow(10, dot < 0 ? 0 : s.Length - dot - 1));
        return neg ? -r : r;
    }

    private static void Close(Rational expected, Rational actual, Rational? tol = null)
        => Assert.True(Rational.Abs(expected - actual) < (tol ?? Eps25), $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    [Fact]
    public void Bernoulli_numbers_follow_the_t_over_exp_minus_one_convention()
    {
        Assert.Equal(Rational.One, RationalSpecialFunctions.Bernoulli(0));
        Assert.Equal(new Rational(-1, 2), RationalSpecialFunctions.Bernoulli(1));
        Assert.Equal(new Rational(1, 6), RationalSpecialFunctions.Bernoulli(2));
        Assert.Equal(Rational.Zero, RationalSpecialFunctions.Bernoulli(3));
        Assert.Equal(new Rational(-1, 30), RationalSpecialFunctions.Bernoulli(4));
        Assert.Equal(new Rational(5, 66), RationalSpecialFunctions.Bernoulli(10));
        Assert.Equal(new Rational(-691, 2730), RationalSpecialFunctions.Bernoulli(12));
    }

    [Fact]
    public void Gamma_is_exact_for_integers_and_matches_sqrt_pi_at_half_integers()
    {
        Assert.Equal(new Rational(24), RationalSpecialFunctions.Gamma(5));
        Assert.Equal(new Rational(1), RationalSpecialFunctions.Gamma(1));
        Close(SqrtPi, RationalSpecialFunctions.Gamma(new Rational(1, 2)));
        Close(SqrtPi / 2, RationalSpecialFunctions.Gamma(new Rational(3, 2)));
        Close(-2 * SqrtPi, RationalSpecialFunctions.Gamma(new Rational(-1, 2)));
        Close(new Rational(4, 3) * SqrtPi, RationalSpecialFunctions.Gamma(new Rational(-3, 2)));
        // recurrence Γ(x+1) = x Γ(x) at x = 1/3
        var g = RationalSpecialFunctions.Gamma(new Rational(1, 3), 35);
        Close(g / 3, RationalSpecialFunctions.Gamma(new Rational(4, 3), 35));
        Assert.Throws<ArgumentException>(() => RationalSpecialFunctions.Gamma(-2));
    }

    [Fact]
    public void LnGamma_Beta_and_Digamma()
    {
        Close(RationalMath.Ln(362880, 40), RationalSpecialFunctions.LnGamma(10));
        Assert.Equal(new Rational(1, 12), RationalSpecialFunctions.Beta(2, 3));
        Close(Pi, RationalSpecialFunctions.Beta(new Rational(1, 2), new Rational(1, 2)));
        Close(-EulerGamma, RationalSpecialFunctions.Digamma(1));
        Close(Rational.One - EulerGamma, RationalSpecialFunctions.Digamma(2));
        // ψ(1/2) = -γ - 2 ln 2
        Close(-EulerGamma - 2 * RationalMath.Ln(2, 40), RationalSpecialFunctions.Digamma(new Rational(1, 2)));
    }

    [Fact]
    public void Polygamma_matches_zeta_values_and_the_recurrence()
    {
        // psi'(1) = zeta(2) and psi''(1) = -2 zeta(3)
        Close(RationalSpecialFunctions.Zeta(2, 40), RationalSpecialFunctions.Polygamma(1, 1));
        Close(-2 * RationalSpecialFunctions.Zeta(3, 40), RationalSpecialFunctions.Polygamma(2, 1));
        // psi'(x + 1) = psi'(x) - 1/x^2 at x = -1/2 (the argument below zero is shifted)
        var x = new Rational(-1, 2);
        Close(RationalSpecialFunctions.Polygamma(1, x) - 4, RationalSpecialFunctions.Polygamma(1, x + 1));
        Assert.Throws<ArgumentException>(() => RationalSpecialFunctions.Polygamma(1, -3));
    }

    [Fact]
    public void Zeta_is_exact_at_non_positive_integers_and_accurate_elsewhere()
    {
        Assert.Equal(new Rational(-1, 2), RationalSpecialFunctions.Zeta(0));
        Assert.Equal(new Rational(-1, 12), RationalSpecialFunctions.Zeta(-1));
        Assert.Equal(Rational.Zero, RationalSpecialFunctions.Zeta(-2));
        Assert.Equal(new Rational(1, 120), RationalSpecialFunctions.Zeta(-3));
        Close(Pi * Pi / 6, RationalSpecialFunctions.Zeta(2));
        Close(Rational.Pow(Pi, 4) / 90, RationalSpecialFunctions.Zeta(4));
        // ζ(1/2) = -1.4603545088095868128894991525152980125...
        Close(D("-1.4603545088095868128894991525152980125"), RationalSpecialFunctions.Zeta(new Rational(1, 2)));
        Assert.Throws<ArgumentException>(() => RationalSpecialFunctions.Zeta(1));
    }

    [Fact]
    public void Erf_matches_reference_values()
    {
        Assert.Equal(Rational.Zero, RationalSpecialFunctions.Erf(0));
        // erf(1) = 0.8427007929497148693412206350826092592961
        Close(D("0.8427007929497148693412206350826092592961"), RationalSpecialFunctions.Erf(1));
        Close(-D("0.8427007929497148693412206350826092592961"), RationalSpecialFunctions.Erf(-1));
        // erfc(3) = 2.209049699858544137277612958232037...e-5
        Close(D("0.00002209049699858544137277612958232037"), RationalSpecialFunctions.Erfc(3));
        Close(Rational.One, RationalSpecialFunctions.Erf(20));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(20)]
    public void Bessel_functions_satisfy_recurrence_and_Wronskians(int xi)
    {
        Rational x = xi;
        var tol = new Rational(1, System.Numerics.BigInteger.Pow(10, 24));
        // J_{n-1} + J_{n+1} = (2n/x) J_n
        for (int n = 1; n <= 4; n++)
        {
            var lhs = RationalSpecialFunctions.BesselJ(n - 1, x) + RationalSpecialFunctions.BesselJ(n + 1, x);
            Close(2 * n / x * RationalSpecialFunctions.BesselJ(n, x), lhs, tol);
        }
        // J_1 Y_0 - J_0 Y_1 = 2/(π x)
        var w = RationalSpecialFunctions.BesselJ(1, x) * RationalSpecialFunctions.BesselY(0, x)
              - RationalSpecialFunctions.BesselJ(0, x) * RationalSpecialFunctions.BesselY(1, x);
        Close(2 / (Pi * x), w, tol);
        // I_0 K_1 + I_1 K_0 = 1/x
        var wi = RationalSpecialFunctions.BesselI(0, x) * RationalSpecialFunctions.BesselK(1, x)
               + RationalSpecialFunctions.BesselI(1, x) * RationalSpecialFunctions.BesselK(0, x);
        Close(1 / x, wi, tol);
        // Neumann identity J_0 + 2 Σ J_2k = 1
        Rational sum = RationalSpecialFunctions.BesselJ(0, x);
        for (int k = 1; k <= 50; k++)
        {
            sum += 2 * RationalSpecialFunctions.BesselJ(2 * k, x);
        }

        Close(Rational.One, sum, tol);
    }

    [Fact]
    public void Bessel_reference_values()
    {
        Close(D("0.7651976865579665514497175261026632209093"), RationalSpecialFunctions.BesselJ(0, 1));
        Close(D("0.1149034849319004804696468813351666053454"), RationalSpecialFunctions.BesselJ(2, 1));
        Close(D("0.0882569642156769579829267660235151628278"), RationalSpecialFunctions.BesselY(0, 1));
        Close(D("0.4210244382407083333356273792126076092078"), RationalSpecialFunctions.BesselK(0, 1));
        Close(D("1.2660658777520083355982446252147175376076"), RationalSpecialFunctions.BesselI(0, 1));
        Assert.Equal(Rational.One, RationalSpecialFunctions.BesselJ(0, 0));
        Assert.Equal(Rational.Zero, RationalSpecialFunctions.BesselJ(3, 0));
    }

    [Fact]
    public void Elliptic_integrals_satisfy_Legendre_relation()
    {
        Close(Pi / 2, RationalSpecialFunctions.EllipticK(0));
        Close(Pi / 2, RationalSpecialFunctions.EllipticE(0));
        Assert.Equal(Rational.One, RationalSpecialFunctions.EllipticE(1));
        // E K' + E' K - K K' = π/2 for k = 3/5, k' = 4/5
        Rational k = new(3, 5), kp = new(4, 5);
        var K = RationalSpecialFunctions.EllipticK(k);
        var E = RationalSpecialFunctions.EllipticE(k);
        var Kp = RationalSpecialFunctions.EllipticK(kp);
        var Ep = RationalSpecialFunctions.EllipticE(kp);
        Close(Pi / 2, E * Kp + Ep * K - K * Kp);
    }

    [Fact]
    public void Registered_functions_are_evaluable_in_expressions()
    {
        SpecialFunctionRegistration.EnsureRegistered();
        var x = Expression.Variable("x");
        Assert.Equal(new Rational(24), Expression.Function("gamma", x).Evaluate(x.Is(5)));
        Assert.Equal(new Rational(120), Expression.Function("factorial", x).Evaluate(x.Is(5)));
        Assert.Equal(new Rational(-1, 12), Expression.Function("zeta", x).Evaluate(x.Is(-1)));
        Assert.Equal(Rational.Zero, Expression.Function("erf", x).Evaluate(x.Is(0)));
        var j2 = Expression.Function("BesselJ[2]", x).Evaluate(x.Is(1));
        Close(RationalSpecialFunctions.BesselJ(2, 1), j2);
        // accuracy follows the context
        var g = Expression.Function("gamma", x).Evaluate(EvaluationContext.Of(x.Is(new Rational(1, 2))).WithDigits(50));
        Assert.True(Rational.Abs(g - RationalMath.Sqrt(RationalMath.Pi(60), 60)) < new Rational(1, System.Numerics.BigInteger.Pow(10, 49)));
    }

    // ---- floating-point versions ----

    [Fact]
    public void Double_Bessel_functions_are_correct_for_all_orders()
    {
        Assert.Equal(0.11490348493190048, AF.BesselJ(2, 1.0), 14);
        Assert.Equal(-0.23406152818679364, AF.BesselJ(5, 10.0), 14);
        Assert.Equal(0.16702466434058316, AF.BesselJ(0, 20.0), 14);
        Assert.Equal(0.088256964215676958, AF.BesselY(0, 1.0), 14);
        Assert.Equal(0.42102443824070834, AF.BesselK(0, 1.0), 14);
        Assert.Equal(1.6248388986351774, AF.BesselK(2, 1.0), 13);
        Assert.Equal(0.13574766976703828, AF.BesselI(2, 1.0), 14);
        Assert.False(double.IsNaN(AF.BesselK(3, 2.0)));
    }

    [Fact]
    public void Double_error_function_is_accurate()
    {
        Assert.Equal(0.84270079294971487, AF.ErrorFunction(1.0), 15);
        Assert.InRange(AF.ErrorFunction(2.5) - 0.99959304798255504, -2e-15, 2e-15);
        Assert.Equal(2.209049699858544, AF.ComplementaryErrorFunction(3.0) * 1e5, 13);
        Assert.Equal(0.5, AF.ErrorFunction(AF.InverseErrorFunction(0.5)), 14);
        Assert.Equal(-0.999, AF.ErrorFunction(AF.InverseErrorFunction(-0.999)), 13);
    }

    [Fact]
    public void Double_elliptic_and_Jacobi_functions()
    {
        Assert.Equal(1.4674622093394272, AF.EllipticE(0.5), 14);
        Assert.Equal(Math.PI / 2, AF.EllipticE(0), 15);
        double k = 0.6, u = 0.7;
        var (sn, cn, dn) = AF.Jacobi(u, k);
        Assert.Equal(1.0, sn * sn + cn * cn, 14);
        Assert.Equal(1.0, dn * dn + k * k * sn * sn, 14);
        Assert.Equal(1.0, AF.JacobiSN(AF.EllipticK(k), k), 12);
        Assert.Equal(Math.Tanh(u), AF.JacobiSN(u, 1), 15);
        // derivative check: d/du sn = cn dn
        double h = 1e-5;
        var d = (AF.JacobiSN(u + h, k) - AF.JacobiSN(u - h, k)) / (2 * h);
        Assert.Equal(cn * dn, d, 9);
    }

    [Fact]
    public void Double_digamma_zeta_and_incomplete_beta()
    {
        Assert.Equal(-0.57721566490153286, AF.Digamma(1).Real, 14);
        Assert.Equal(-0.57721566490153286 - 2 * Math.Log(2), AF.Digamma(0.5).Real, 14);
        Assert.Equal(Math.PI * Math.PI / 6, AF.RiemannZeta(2).Real, 14);
        Assert.Equal(Math.Pow(Math.PI, 4) / 90, AF.RiemannZeta(4).Real, 14);
        Assert.Equal(-1.4603545088095868, AF.RiemannZeta(0.5).Real, 13);
        Assert.Equal(-1.0 / 12, AF.RiemannZeta(-1).Real, 14);
        Assert.Equal(Math.PI * Math.PI / 6, AF.HurwitzZeta(2, 1).Real, 14);
        // ζ(2, 1/2) = (2^2 - 1) ζ(2) = π²/2
        Assert.Equal(Math.PI * Math.PI / 2, AF.HurwitzZeta(2, 0.5).Real, 13);
        Assert.Equal(11.0 / 16, AF.IncompleteBeta(0.5, 2, 3), 14);
        Assert.Equal(0.9963, AF.IncompleteBeta(0.9, 2, 3), 14);
        Assert.Equal(AF.LogGamma(new Complex(30, 0)).Real, Math.Log(AF.Gamma(30.0)), 10);
    }

    [Fact]
    public void Bessel_functions_of_half_integer_and_fractional_order()
    {
        // spherical Bessel functions in closed form (the series of J_{±1/2} are those of sin x, cos x times √(2/(πx))):
        // J_{1/2} = √(2/(πx)) sin x, J_{-1/2} = √(2/(πx)) cos x, J_{3/2} = √(2/(πx)) (sin x / x - cos x),
        // I_{1/2} = √(2/(πx)) sinh x, Y_{1/2} = -J_{-1/2}, K_{1/2} = √(π/(2x)) e^{-x}
        var half = new Rational(1, 2);
        foreach (var x in new Rational[] { new(1, 3), 2, 7 })
        {
            var c = RationalMath.Sqrt(2 / (Pi * x), 40);
            var sin = RationalMath.Sin(x, 40);
            var cos = RationalMath.Cos(x, 40);
            Assert.True(Rational.Abs(RationalSpecialFunctions.BesselJ(half, x) - c * sin) < Eps25);
            Assert.True(Rational.Abs(RationalSpecialFunctions.BesselJ(-half, x) - c * cos) < Eps25);
            Assert.True(Rational.Abs(RationalSpecialFunctions.BesselJ(new Rational(3, 2), x) - c * (sin / x - cos)) < Eps25);
            Assert.True(Rational.Abs(RationalSpecialFunctions.BesselI(half, x) - c * RationalMath.Sinh(x, 40)) < Eps25);
            Assert.True(Rational.Abs(RationalSpecialFunctions.BesselY(half, x) + c * cos) < Eps25);
            Assert.True(Rational.Abs(RationalSpecialFunctions.BesselK(half, x) - RationalMath.Sqrt(Pi / (2 * x), 40) * RationalMath.Exp(-x, 40)) < Eps25);
        }
        // integer orders delegate: J_1 via the Rational overload equals the int overload
        Assert.Equal(RationalSpecialFunctions.BesselJ(1, new Rational(3, 2)), RationalSpecialFunctions.BesselJ(Rational.One, new Rational(3, 2)));
        // Wronskian J_ν Y'_ν - J'_ν Y_ν = 2/(πx); with J'_ν = J_{ν-1} - (ν/x) J_ν it reads J_{ν+1} Y_ν - J_ν Y_{ν+1} = 2/(πx), ν = 1/3, x = 2
        var nu = new Rational(1, 3);
        Rational two = 2;
        var w = RationalSpecialFunctions.BesselJ(nu + 1, two) * RationalSpecialFunctions.BesselY(nu, two)
              - RationalSpecialFunctions.BesselJ(nu, two) * RationalSpecialFunctions.BesselY(nu + 1, two);
        Assert.True(Rational.Abs(w - 1 / Pi) < Eps25);
        // double wrappers
        Assert.True(Math.Abs(AF.BesselJ(0.5, 2.0) - Math.Sqrt(1 / Math.PI) * Math.Sin(2)) < 1e-14);
        // J_ν(0) = 0 for ν > 0; x < 0 gives a complex value (SpecialFunctions.BesselJ(Complex, Complex)), J_{-1/2}(0) is singular
        Assert.Equal(Rational.Zero, RationalSpecialFunctions.BesselJ(half, Rational.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => RationalSpecialFunctions.BesselJ(half, -Rational.One));
        Assert.Throws<ArgumentOutOfRangeException>(() => RationalSpecialFunctions.BesselJ(-half, Rational.Zero));
    }
}
