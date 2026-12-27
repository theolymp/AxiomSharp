using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Comparison helpers for results with many digits.</summary>
internal static class Close
{
    public static Rational Tolerance(int digits) => new(1, System.Numerics.BigInteger.Pow(10, digits));

    public static void Equal(CQ expected, CQ actual, int digits)
    {
        var bound = Tolerance(digits);
        Assert.True((actual - expected).NormSquared <= bound * bound, $"expected {expected}, got {actual} (to {digits} decimals)");
    }

    // e^{a+ib} = e^a (cos b + i sin b) to 80 digits
    public static CQ Exp(CQ z)
    {
        var e = RationalMath.Exp(z.Re, 80);
        return new CQ(e * RationalMath.Cos(z.Im, 80), e * RationalMath.Sin(z.Im, 80));
    }

    public static CQ Z(int re, int reDen, int im, int imDen) => new(new Rational(re, reDen), new Rational(im, imDen));
}

public class ComplexArgumentBesselTests
{
    private static readonly CQ Z = Close.Z(3, 2, 7, 5);

    public static TheoryData<int, int, int, int> Orders => new()
    {
        // order (re, denominator) and argument (re, im) in tenths
        { 0, 1, 15, 14 }, { 3, 1, -40, 25 }, { -3, 1, -40, -25 }, { 7, 3, 5, -80 }, { -7, 3, 250, 30 }, { 1, 2, -300, 0 },
    };

    // Wronskian J_{v+1}(z) Y_v(z) - J_v(z) Y_{v+1}(z) = 2/(pi z): follows from the differential equation and the
    // behaviour at z = 0; no function of the pair is computed from the other one by this relation.
    [Theory]
    [MemberData(nameof(Orders))]
    public void WronskianOfJAndY(int n, int d, int re, int im)
    {
        var nu = (CQ)new Rational(n, d);
        CQ z = Close.Z(re, 10, im, 10);
        var left = RationalSpecialFunctions.BesselJ(nu + 1, z, 45) * RationalSpecialFunctions.BesselY(nu, z, 45)
                   - RationalSpecialFunctions.BesselJ(nu, z, 45) * RationalSpecialFunctions.BesselY(nu + 1, z, 45);
        var right = (CQ)2 / ((CQ)RationalMath.Pi(60) * z);
        // the factors may be as large as e^|Im z|, hence fewer digits than requested for the product
        Close.Equal(right, left, 35);
    }

    // Wronskian I_v(z) K_{v+1}(z) + I_{v+1}(z) K_v(z) = 1/z (same reason as above).
    [Theory]
    [MemberData(nameof(Orders))]
    public void WronskianOfIAndK(int n, int d, int re, int im)
    {
        var nu = (CQ)new Rational(n, d);
        CQ z = Close.Z(im, 10, re, 10);
        var left = RationalSpecialFunctions.BesselI(nu, z, 45) * RationalSpecialFunctions.BesselK(nu + 1, z, 45)
                   + RationalSpecialFunctions.BesselI(nu + 1, z, 45) * RationalSpecialFunctions.BesselK(nu, z, 45);
        Close.Equal((CQ)1 / z, left, 30);
    }

    // J_{1/2}(z) = sqrt(2/(pi z)) sin z, hence J_{1/2}(z)^2 = 2 sin^2 z/(pi z) = (1 - cos 2z)/(pi z),
    // with cos w = (e^{iw} + e^{-iw})/2; likewise K_{1/2}(z)^2 = pi e^{-2z}/(2z).
    [Fact]
    public void HalfIntegerOrderIsElementary()
    {
        var half = (CQ)new Rational(1, 2);
        var pi = (CQ)RationalMath.Pi(60);
        var j = RationalSpecialFunctions.BesselJ(half, Z, 40);
        var w = CQ.I * 2 * Z;
        var cos2z = (Close.Exp(w) + Close.Exp(-w)) / 2;
        Close.Equal((1 - cos2z) / (pi * Z), j * j, 36);

        var k = RationalSpecialFunctions.BesselK(half, Z, 40);
        Close.Equal(pi * Close.Exp(-2 * Z) / (2 * Z), k * k, 36);
    }

    // f(conj z) = conj f(z) for real order away from the cut.
    [Fact]
    public void ConjugateSymmetry()
    {
        var nu = (CQ)new Rational(2, 7);
        var z = Close.Z(-9, 4, 1, 3);
        Close.Equal(RationalSpecialFunctions.BesselJ(nu, z, 30).Conjugate(), RationalSpecialFunctions.BesselJ(nu, z.Conjugate(), 30), 29);
        Close.Equal(RationalSpecialFunctions.BesselK(nu, z, 30).Conjugate(), RationalSpecialFunctions.BesselK(nu, z.Conjugate(), 30), 29);
    }

    // Continuation across the negative real axis: J_v(x e^{+-i pi}) = e^{+-i pi v} J_v(x); with v = 1/2 the factor is +-i
    // and J_{1/2}(x) = sqrt(2/(pi x)) sin x is real. The value on the cut belongs to the upper side.
    [Fact]
    public void ValueOnTheCutComesFromAbove()
    {
        var half = (CQ)new Rational(1, 2);
        CQ x = 2, onCut = RationalSpecialFunctions.BesselJ(half, -x, 30);
        var positive = RationalSpecialFunctions.BesselJ(half, x, 30);
        Close.Equal(CQ.I * positive, onCut, 28);
        var tiny = new CQ(Rational.Zero, Close.Tolerance(40));
        Close.Equal(onCut, RationalSpecialFunctions.BesselJ(half, -x + tiny, 30), 28);
        Close.Equal(-onCut, RationalSpecialFunctions.BesselJ(half, -x - tiny, 30), 28);
    }

    [Fact]
    public void MoreDigitsAgree()
    {
        var nu = Close.Z(5, 3, -11, 4);
        var z = Close.Z(-12, 1, 33, 2);
        Close.Equal(RationalSpecialFunctions.BesselY(nu, z, 60), RationalSpecialFunctions.BesselY(nu, z, 30), 30);
        Close.Equal(RationalSpecialFunctions.BesselI(nu, z, 60), RationalSpecialFunctions.BesselI(nu, z, 30), 30);
    }

    // J_{-3+e}(z) -> J_{-3}(z) = -J_3(z) with an error of the order of e: orders very close to a negative integer
    // must not lose the accuracy.
    [Fact]
    public void OrderNextToANegativeInteger()
    {
        var nu = (CQ)(-3 + Close.Tolerance(400));
        var near = RationalSpecialFunctions.BesselJ(nu, Z, 30);
        Close.Equal(-RationalSpecialFunctions.BesselJ((CQ)3, Z, 30), near, 29);
    }

    // Y_v and K_v are continuous in v: next to an integer order they tend to the integer order values, although the
    // defining quotient by sin(pi v) loses all digits there.
    [Theory]
    [InlineData(0, 60)]
    [InlineData(2, 100)]
    [InlineData(-3, 400)]
    public void SecondKindNextToAnIntegerOrder(int n, int closeness)
    {
        var nu = (CQ)(n + Close.Tolerance(closeness));
        Close.Equal(RationalSpecialFunctions.BesselY((CQ)n, Z, 30), RationalSpecialFunctions.BesselY(nu, Z, 30), 29);
        Close.Equal(RationalSpecialFunctions.BesselK((CQ)n, Z, 30), RationalSpecialFunctions.BesselK(nu, Z, 30), 29);
    }

    [Fact]
    public void LimitsAndSingularities()
    {
        Assert.Throws<ArgumentException>(() => RationalSpecialFunctions.BesselY((CQ)1, CQ.Zero, 20));
        Assert.Equal((CQ)1, RationalSpecialFunctions.BesselJ(CQ.Zero, CQ.Zero, 20));
        Assert.Throws<NotSupportedException>(() => RationalSpecialFunctions.BesselJ((CQ)600, Z, 20));
        Assert.Throws<NotSupportedException>(() => RationalSpecialFunctions.BesselJ(CQ.Zero, (CQ)6000, 20));
        Assert.Throws<NotSupportedException>(() => RationalSpecialFunctions.BesselJ((CQ)200, (CQ)2000, 20));
        Assert.Throws<ArgumentOutOfRangeException>(() => RationalSpecialFunctions.BesselJ(CQ.Zero, Z, 1001));
    }
}
