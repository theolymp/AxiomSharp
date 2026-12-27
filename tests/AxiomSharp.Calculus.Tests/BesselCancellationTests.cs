using System.Numerics;
using Xunit;
using AxiomSharp.AdvancedFunctions;
using AF = AxiomSharp.AdvancedFunctions.SpecialFunctions;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Orders so close to an integer that the quotient of the second kind loses hundreds of digits.</summary>
public class BesselCancellationTests
{
    // Y_nu and K_nu are entire in nu, so for |nu| = 1e-200 or smaller they agree with the order 0 (computed by the
    // logarithmic series, an independent path) far beyond double precision.
    [Theory]
    [InlineData(1e-30, 0)]
    [InlineData(0, 1e-200)]
    [InlineData(1e-200, 0)]
    [InlineData(1e-300, 0)]
    [InlineData(0, double.Epsilon)]
    [InlineData(double.Epsilon, 0)]
    public void SecondKindNextToOrderZeroAgreesWithOrderZero(double re, double im)
    {
        var nu = new Complex(re, im);
        var z = new Complex(3, 1);
        AssertClose(AF.BesselY(0, z), AF.BesselY(nu, z));
        AssertClose(AF.BesselK(0, z), AF.BesselK(nu, z));
        AssertClose(AF.HankelH1(0, z), AF.HankelH1(nu, z));
    }

    private static void AssertClose(Complex expected, Complex actual) =>
        Assert.True(Complex.Abs(expected - actual) <= 1e-13 * Complex.Abs(expected), $"expected {expected}, got {actual}");
}
