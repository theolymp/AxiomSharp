using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

public class TinyRootApproximationTests
{
    private static Rational TenToMinus(int n) => new(BigInteger.One, BigInteger.Pow(10, n));

    [Fact]
    public void CubicFormula_TinyRealRootBesideAComplexPair_KeepsSignificantDigits()
    {
        // x^3 + x - t, t = 10^-40: the real root is t - t^3 + ..., so it differs from t by about 10^-120
        var t = TenToMinus(40);
        var root = CubicFormula.Roots([-t, 1, 0, 1])[0].Approximation.Re;

        Assert.True(Rational.Abs(root - t) < TenToMinus(69));
    }

    [Fact]
    public void CubicFormula_TinyRootAmongThreeRealRoots_KeepsSignificantDigits()
    {
        // x^3 - x + t: the middle root is t + t^3 + ...
        var t = TenToMinus(40);
        var root = CubicFormula.Roots([t, -1, 0, 1])[1].Approximation.Re;

        Assert.True(Rational.Abs(root - t) < TenToMinus(69));
    }

    [Fact]
    public void AlgebraicNumber_Approximate_TinyMultipleOfARoot_IsNotZero()
    {
        // (t sqrt 2)^2 = 2 t^2
        var t = TenToMinus(40);
        var v = AlgebraicNumber.Make(0, t, 0, 0, 2).Approximate().Re;

        Assert.True(Rational.Abs(v * v - 2 * t * t) < 2 * t * t * TenToMinus(28));
    }

    [Fact]
    public void AlgebraicNumber_Approximate_CancellationAgainstTheRationalPart_KeepsSignificantDigits()
    {
        // sqrt(1 + t) - 1 = t/2 - t^2/8 + ..., t = 10^-40
        var t = TenToMinus(40);
        var v = AlgebraicNumber.Make(-1, 1, 0, 0, 1 + t).Approximate().Re;

        Assert.True(Rational.Abs(v - t / 2) < TenToMinus(69));
    }
}
