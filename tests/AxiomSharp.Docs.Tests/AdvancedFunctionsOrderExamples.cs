using AxiomSharp.AdvancedFunctions;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/advanced-functions.md: Bessel functions of real order.</summary>
public class AdvancedFunctionsOrderExamples
{
    [Fact]
    public void FractionalBessel()
    {
        #region FractionalBessel
        var half = 1.Over(2);
        Rational x = 2;
        var j = RationalSpecialFunctions.BesselJ(half, x);   // √(2/(2π)) sin 2 = sin 2 / √π ≈ 0.5130161365
        var k = RationalSpecialFunctions.BesselK(half, x);   // √(π/4) e^{-2} ≈ 0.1199377720
        var y = SpecialFunctions.BesselY(1.0 / 3, 1.0);      // Y_{1/3}(1) from J_{±1/3}
        #endregion

        Assert.True(Math.Abs(j.ToDouble() - Math.Sin(2) / Math.Sqrt(Math.PI)) < 1e-15);
        Assert.True(Math.Abs(k.ToDouble() - Math.Sqrt(Math.PI) / 2 * Math.Exp(-2)) < 1e-15);
        // Wronskian J_{ν+1} Y_ν - J_ν Y_{ν+1} = 2/(πx) at ν = 1/3, x = 1
        var w = SpecialFunctions.BesselJ(4.0 / 3, 1.0) * y - SpecialFunctions.BesselJ(1.0 / 3, 1.0) * SpecialFunctions.BesselY(4.0 / 3, 1.0);
        Assert.True(Math.Abs(w - 2 / Math.PI) < 1e-13);
    }

    [Fact]
    public void LargeArgumentBessel()
    {
        #region LargeArgumentBessel
        // x = 1000: Hankel's expansion instead of ~1000 series terms with ~450 guard digits
        Rational x = 1000;
        var j0 = RationalSpecialFunctions.BesselJ(0, x);    // 30 digits
        var y0 = RationalSpecialFunctions.BesselY(0, x);
        var j1 = RationalSpecialFunctions.BesselJ(1, x);
        var y1 = RationalSpecialFunctions.BesselY(1, x);
        var wronskian = j1 * y0 - j0 * y1;                  // = 2/(π x)
        #endregion

        var expected = 2 / (RationalMath.Pi(40) * x);
        Assert.True(Rational.Abs(wronskian - expected) < new Rational(1, System.Numerics.BigInteger.Pow(10, 28)));
    }
}
