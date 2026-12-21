using AxiomSharp.AdvancedFunctions;
using Complex = System.Numerics.Complex;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/advanced-functions.md.</summary>
public class AdvancedFunctionsExamples
{
    [Fact]
    public void GammaAndBeta()
    {
        #region GammaAndBeta
        // Gamma(n) = (n-1)!  and  Gamma(1/2) = sqrt(pi)
        double g5 = SpecialFunctions.Gamma(5.0);                        // 24
        double gHalf = SpecialFunctions.Gamma(0.5);                     // 1.7724538509...

        // analytic continuation to negative non-integers via the reflection formula
        Complex gNeg = SpecialFunctions.Gamma(new Complex(-1.5, 0));    // 4/3 * sqrt(pi) = 2.3632718...

        // B(2, 3) = Gamma(2) Gamma(3) / Gamma(5) = 1/12
        Complex beta = SpecialFunctions.Beta(2, 3);
        #endregion

        Assert.Equal(24.0, g5, 1e-12);
        Assert.Equal(Math.Sqrt(Math.PI), gHalf, 1e-12);
        Assert.Equal(4.0 / 3.0 * Math.Sqrt(Math.PI), gNeg.Real, 1e-12);
        Assert.Equal(1.0 / 12.0, beta.Real, 1e-12);
    }

    [Fact]
    public void OrthogonalPolynomials()
    {
        #region OrthogonalPolynomials
        // three-term recurrences, evaluated in double precision
        double p2 = SpecialFunctions.LegendreP(2, 0.5);      // (3x^2 - 1)/2 = -1/8
        double h3 = SpecialFunctions.HermiteH(3, 1.0);       // 8x^3 - 12x   = -4
        double l2 = SpecialFunctions.LaguerreL(2, 1.0);      // (x^2 - 4x + 2)/2 = -1/2
        double t3 = SpecialFunctions.ChebyshevT(3, 0.5);     // cos(3 arccos x) = -1
        double u2 = SpecialFunctions.ChebyshevU(2, 0.5);     // 4x^2 - 1 = 0
        #endregion

        Assert.Equal(-0.125, p2, 1e-12);
        Assert.Equal(-4.0, h3, 1e-12);
        Assert.Equal(-0.5, l2, 1e-12);
        Assert.Equal(-1.0, t3, 1e-12);
        Assert.Equal(0.0, u2, 1e-12);
    }

    [Fact]
    public void HypergeometricSeries()
    {
        #region HypergeometricSeries
        // 1F1(1; 1; z) = e^z
        Complex e = SpecialFunctions.ConfluentHypergeometric1F1(1, 1, 1);

        // 2F1(1, 1; 2; z) = -ln(1 - z) / z, so the value at z = 1/2 is 2 ln 2
        Complex ln2 = SpecialFunctions.GaussHypergeometric2F1(1, 1, 2, 0.5);

        // outside the unit disc by analytic continuation: (1 - z)^(-1/3) at z = -7 is 8^(-1/3) = 1/2,
        // and on the cut z > 1 the limit from below: -ln(1 - 2)/2 = -i pi/2
        Complex half = SpecialFunctions.GaussHypergeometric2F1(1.0 / 3, 0.4, 0.4, -7);
        Complex cut = SpecialFunctions.GaussHypergeometric2F1(1, 1, 2, 2);

        // at z = e^{i pi/3} every transformation has |w| = 1: continuation along the differential equation,
        // -ln(1 - z)/z = (i pi/3) e^{-i pi/3} since 1 - z = e^{-i pi/3}
        Complex sixth = Complex.FromPolarCoordinates(1, Math.PI / 3);
        Complex atSixth = SpecialFunctions.GaussHypergeometric2F1(1, 1, 2, sixth);
        #endregion

        Assert.Equal(Math.E, e.Real, 1e-12);
        Assert.Equal(2 * Math.Log(2), ln2.Real, 1e-12);
        Assert.Equal(0.5, half.Real, 1e-12);
        Assert.Equal(-Math.PI / 2, cut.Imaginary, 1e-12);
        Assert.Equal(0, cut.Real, 1e-12);
        Complex expected = new Complex(0, Math.PI / 3) * Complex.FromPolarCoordinates(1, -Math.PI / 3);
        Assert.True((atSixth - expected).Magnitude < 1e-13);
    }

    [Fact]
    public void EllipticAndBesselValues()
    {
        #region EllipticAndBesselValues
        // complete elliptic integral of the first kind; the argument is the modulus k, not k^2
        double k0 = SpecialFunctions.EllipticK(0);          // pi / 2
        double kHalf = SpecialFunctions.EllipticK(0.5);     // 1.68575035481...

        // Bessel functions J_0 and J_1 (power series for |x| < 10)
        double j0 = SpecialFunctions.BesselJ(0, 1.0);       // 0.76519768655...
        double j1 = SpecialFunctions.BesselJ(1, 1.0);       // 0.44005058574...
        #endregion

        Assert.Equal(Math.PI / 2, k0, 1e-12);
        Assert.Equal(1.6857503548125963, kHalf, 1e-12);
        Assert.Equal(0.7651976865579666, j0, 1e-9);
        Assert.Equal(0.44005058574493355, j1, 1e-9);
    }

    [Fact]
    public void ArbitraryPrecisionAndExpressions()
    {
        #region ArbitraryPrecisionAndExpressions
        // exact rational arithmetic with a chosen number of digits
        Rational gammaHalf = RationalSpecialFunctions.Gamma(1.Over(2), digits: 40);   // sqrt(pi)
        Rational zeta2 = RationalSpecialFunctions.Zeta(2, digits: 40);                        // pi^2 / 6
        Rational bernoulli = RationalSpecialFunctions.Bernoulli(1);                           // -1/2 (exact)
        Rational j2 = RationalSpecialFunctions.BesselJ(2, 3, digits: 40);

        // the same functions inside expressions: they are registered with Core's FunctionRegistry
        // (done automatically when AxiomSharp.Calculus is loaded; EnsureRegistered is idempotent)
        SpecialFunctionRegistration.EnsureRegistered();
        var x = Expression.Variable("x");
        Expression f = Expression.Function("erf", x) + Expression.Function("besselj0", x);
        Rational atOne = f.Evaluate(EvaluationContext.Of(("x", 1)).WithDigits(30));
        #endregion

        var eps = new Rational(1, System.Numerics.BigInteger.Pow(10, 35));
        var pi = RationalMath.Pi(50);
        Assert.True(Rational.Abs(gammaHalf * gammaHalf - pi) < eps);
        Assert.True(Rational.Abs(zeta2 - pi * pi / 6) < eps);
        Assert.Equal(new Rational(-1, 2), bernoulli);
        // recurrence J2(x) = (2/x) J1(x) - J0(x)
        var j1 = RationalSpecialFunctions.BesselJ(1, 3, 40);
        var j0 = RationalSpecialFunctions.BesselJ(0, 3, 40);
        Assert.True(Rational.Abs(j2 - (new Rational(2, 3) * j1 - j0)) < eps);
        Assert.True(Rational.Abs(atOne - RationalSpecialFunctions.Erf(1, 30) - RationalSpecialFunctions.BesselJ(0, 1, 30)) < new Rational(1, System.Numerics.BigInteger.Pow(10, 25)));
    }
}
