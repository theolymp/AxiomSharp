using System.Numerics;
using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class ExactSingularArgumentTests
{
    private static Rational Ten(int exponent) => new(BigInteger.Pow(10, exponent));

    [Fact]
    public void HypergeometricNextToTheSingularPointOne()
    {
        // Euler: 2F1(2, 2; 1; x) = (1 - x)^-3 2F1(-1, -1; 1; x) = (1 + x)/(1 - x)^3; x = 1 - 10^-20 is the double 1
        var x = 1 - 1 / Ten(20);
        var value = RationalSpecialFunctions.GaussHypergeometric2F1(2, 2, 1, x, 10);
        Assert.True(Rational.Abs(value - (1 + x) * Ten(60)) < 1 / Ten(9), value.ToString());
    }

    [Fact]
    public void ZetaNextToThePole()
    {
        // zeta(1 + e) = 1/e + gamma + O(e) with gamma = 0.5772156649...
        var value = RationalSpecialFunctions.Zeta(1 + 1 / Ten(400), 10);
        Assert.True(Rational.Abs(value - Ten(400) - new Rational(5772156649, 10_000_000_000)) < 1 / Ten(9));
    }
}
