using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using RSF = AxiomSharp.AdvancedFunctions.RationalSpecialFunctions;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Large-argument (Hankel) expansions of the Bessel functions. References: the power series at higher precision (which
/// stays below the switch-over point), closed forms of half-integer orders and the Wronskian $J_1Y_0 - J_0Y_1 = 2/(\pi x)$.
/// </summary>
public class BesselAsymptoticTests
{
    private static readonly Rational Eps28 = new(1, System.Numerics.BigInteger.Pow(10, 28));

    private static void Relative(Rational expected, Rational actual, int digits)
    {
        var bound = Rational.Abs(expected) / System.Numerics.BigInteger.Pow(10, digits);
        Assert.True(Rational.Abs(expected - actual) <= bound, $"Expected {expected.ToDouble()} Actual {actual.ToDouble()}");
    }

    [Fact]
    public void J_and_Y_agree_with_the_series()
    {
        // x = 60: with 30 digits the expansion is used (x >= 1.2 (30 + 10) + |nu|), with 50 digits the series
        Rational x = 60;
        foreach (var nu in new[] { Rational.Zero, Rational.One, new Rational(1, 3), new Rational(-5, 2) })
        {
            Assert.True(Rational.Abs(RSF.BesselJ(nu, x, 30) - RSF.BesselJ(nu, x, 50)) < Eps28, $"J_{nu}");
            Assert.True(Rational.Abs(RSF.BesselY(nu, x, 30) - RSF.BesselY(nu, x, 50)) < Eps28, $"Y_{nu}");
        }
        Assert.True(Rational.Abs(RSF.BesselJ(3, x, 30) - RSF.BesselJ(3, x, 50)) < Eps28);
        Assert.True(Rational.Abs(RSF.BesselY(2, x, 30) - RSF.BesselY(2, x, 50)) < Eps28);
    }

    [Fact]
    public void I_and_K_agree_with_the_series()
    {
        // K at x = 60 (expansion for 30 digits, series for 50); I at x = 100 (threshold 2.4 (30 + 10) = 96)
        Relative(RSF.BesselK(0, 60, 50), RSF.BesselK(0, 60, 30), 25);
        Relative(RSF.BesselK(new Rational(1, 3), 60, 50), RSF.BesselK(new Rational(1, 3), 60, 30), 25);
        Relative(RSF.BesselI(0, 100, 60), RSF.BesselI(0, 100, 30), 25);
        Relative(RSF.BesselI(new Rational(2, 3), 100, 60), RSF.BesselI(new Rational(2, 3), 100, 30), 25);
    }

    [Fact]
    public void Half_integer_orders_and_the_wronskian_far_out()
    {
        int d = 30;
        var pi = RationalMath.Pi(50);
        // K_{1/2}(x) = sqrt(pi/(2x)) e^{-x}, J_{1/2}(x) = sqrt(2/(pi x)) sin x (the expansions terminate after one term)
        Rational x = 200;
        Relative(RationalMath.Sqrt(pi / (2 * x), 60) * RationalMath.Exp(-x, 150), RSF.BesselK(new Rational(1, 2), x, d), 25);
        Rational far = 500;
        var j = RSF.BesselJ(new Rational(1, 2), far, d);
        Assert.True(Rational.Abs(j - RationalMath.Sqrt(2 / (pi * far), 50) * RationalMath.Sin(far, 50)) < Eps28);

        // Wronskian at x = 1000, where the series would need about 1000 terms with 450 guard digits
        Rational big = 1000;
        var w = RSF.BesselJ(1, big, d) * RSF.BesselY(0, big, d) - RSF.BesselJ(0, big, d) * RSF.BesselY(1, big, d);
        Assert.True(Rational.Abs(w - 2 / (pi * big)) < Eps28);
        // J_n(-x) = (-1)^n J_n(x)
        Assert.Equal(-RSF.BesselJ(1, big, d), RSF.BesselJ(1, -big, d));
        // the double wrappers take the same path
        Assert.True(Math.Abs(AxiomSharp.AdvancedFunctions.SpecialFunctions.BesselJ(0, 1000.0) - RSF.BesselJ(0, big, 30).ToDouble()) < 1e-15);
    }
}
