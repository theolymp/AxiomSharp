using AxiomSharp.AdvancedFunctions;
using Complex = System.Numerics.Complex;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/advanced-functions.md: complex Bessel functions, arbitrary-precision hypergeometric functions.</summary>
public class AdvancedFunctionsComplexExamples
{
    [Fact]
    public void ComplexBessel()
    {
        #region ComplexBessel
        var nu = new Complex(0.5, 0);
        var z = new Complex(-2, 1);                               // left half-plane: reflection formula
        var j = SpecialFunctions.BesselJ(nu, z);                  // = √(2/π) z^{-1/2} sin z
        var k = SpecialFunctions.BesselK(new Complex(1, 0), z);   // integer order: logarithmic series
        var h = SpecialFunctions.HankelH1(new Complex(0, 0), new Complex(0, 20)); // ≈ -1.8e-10 i, no cancellation
        // complex order: Wronskian J_{ν+1} Y_ν - J_ν Y_{ν+1} = 2/(πz)
        var mu = new Complex(0.3, 0.7);
        var w = new Complex(1.5, -0.5);
        var wronskian = SpecialFunctions.BesselJ(mu + 1, w) * SpecialFunctions.BesselY(mu, w)
                      - SpecialFunctions.BesselJ(mu, w) * SpecialFunctions.BesselY(mu + 1, w);
        #endregion

        var expected = Math.Sqrt(2 / Math.PI) * Complex.Pow(z, -0.5) * Complex.Sin(z);
        Assert.True((j - expected).Magnitude < 1e-14);
        // K_1 from I_1 K_0 + I_0 K_1 = 1/z: check with the other order
        var check = SpecialFunctions.BesselI(new Complex(0, 0), z) * k + SpecialFunctions.BesselI(new Complex(1, 0), z) * SpecialFunctions.BesselK(new Complex(0, 0), z);
        Assert.True((check - 1 / z).Magnitude < 1e-13);
        Assert.True((h - new Complex(0, -2 * SpecialFunctions.BesselK(0, 20.0) / Math.PI)).Magnitude < 1e-21);
        Assert.True((wronskian - 2 / (Math.PI * w)).Magnitude < 1e-13);
    }

    [Fact]
    public void RationalHypergeometric()
    {
        #region RationalHypergeometric
        var x = 99.Over(100);
        // 2F1(1,1;2;x) = -ln(1-x)/x near the singular point x = 1, 50 digits
        var f = RationalSpecialFunctions.GaussHypergeometric2F1(1, 1, 2, x, 50);
        // Pfaff's transformation for x < -1/2: 2F1(1/2, 1; 3/2; -9) = arctan(3)/3
        var g = RationalSpecialFunctions.GaussHypergeometric2F1(1.Over(2), 1, 3.Over(2), -9, 30);
        // Kummer's transformation for x < 0: 1F1(1; 2; -30) = (1 - e^{-30})/30
        var m = RationalSpecialFunctions.ConfluentHypergeometric1F1(1, 2, -30, 30);
        #endregion

        var eps50 = new Rational(1, System.Numerics.BigInteger.Pow(10, 49));
        var eps30 = new Rational(1, System.Numerics.BigInteger.Pow(10, 29));
        Assert.True(Rational.Abs(f + RationalMath.Ln(new Rational(1, 100), 60) / x) < eps50);
        Assert.True(Rational.Abs(g - RationalMath.Atan(3, 40) / 3) < eps30);
        Assert.True(Rational.Abs(m - (1 - RationalMath.Exp(-30, 40)) / 30) < eps30);
    }

    [Fact]
    public void PreciseHankelHurwitz()
    {
        #region PreciseHankelHurwitz
        var h = RationalSpecialFunctions.HankelH1(1.Over(2), 3, 50);        // -i √(2/(3π)) e^{3i}, 50 digits
        var z = RationalSpecialFunctions.HurwitzZeta(2, 1.Over(2), 50);     // π²/2
        var c = RationalSpecialFunctions.HurwitzZeta(new ComplexOf<Rational>(1.Over(2), 14), 1, 30);   // on the critical line
        #endregion

        var eps = new Rational(1, System.Numerics.BigInteger.Pow(10, 49));
        var amplitude = RationalMath.Sqrt(2 / (3 * RationalMath.Pi(60)), 60);
        Assert.True(Rational.Abs(h.Re - amplitude * RationalMath.Sin(3, 60)) < eps);
        Assert.True(Rational.Abs(z - RationalMath.Pi(60) * RationalMath.Pi(60) / 2) < eps);
        Assert.InRange(c.Re.ToDouble(), 0.02, 0.03);     // zeta(1/2 + 14i) = 0.0222... - 0.1032...i, next to a zero
    }
}
