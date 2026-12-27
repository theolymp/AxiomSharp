using AxiomSharp.Core.NumberSystems;
using Xunit;
using RSF = AxiomSharp.AdvancedFunctions.RationalSpecialFunctions;

namespace AxiomSharp.Calculus.Tests;

/// <summary>The real incomplete elliptic integrals in arbitrary precision.</summary>
public class EllipticPrecisionTests
{
    private static void Close(Rational expected, Rational actual, int digits) =>
        Assert.True(Rational.Abs(expected - actual) < 1 / Rational.Pow(10, digits), $"off by {Rational.Abs(expected - actual).ToDouble()}");

    // a result with d digits must agree with one computed with many more
    [Fact]
    public void RealIncompleteIntegralsDeliverTheirDigits()
    {
        Rational n = new(1, 3), phi = new(3, 2), k = new(4, 5);
        Close(RSF.EllipticF(phi, k, 120), RSF.EllipticF(phi, k, 60), 60);
        Close(RSF.EllipticE(phi, k, 120), RSF.EllipticE(phi, k, 60), 60);
        Close(RSF.EllipticPi(n, phi, k, 120), RSF.EllipticPi(n, phi, k, 60), 60);
    }
}
