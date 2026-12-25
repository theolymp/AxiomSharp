using System.Numerics;
using AxiomSharp.Core.Domains;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests;

public class ExactnessAuditTests
{
    private static Rational Power10(int k) => new(BigInteger.Pow(10, k));

    [Fact]
    public void FromDoubleKeepsSmallValues()
    {
        // 1e-20 is far below the former absolute tolerance 1e-15, which turned it into 0
        Assert.Equal(Power10(20).Reciprocal(), Rational.FromDouble(1e-20));
        Assert.Equal(Power10(400 - 100).Reciprocal(), Rational.FromDouble(1e-300));
        Assert.Equal(new Rational(3, BigInteger.Pow(10, 10) * 2), (Rational)1.5e-10);
    }

    [Fact]
    public void FromDoubleKeepsLargeValues()
    {
        // (long)1e20 saturates at 2^63-1
        Assert.Equal(Power10(20), Rational.FromDouble(1e20));
        Assert.Equal(-Power10(20), (Rational)(-1e20));
        Assert.Equal(new Rational(BigInteger.One << 70), Rational.FromDouble(Math.ScaleB(1, 70)));
    }

    [Fact]
    public void FromDoubleKeepsUsualFractions()
    {
        Assert.Equal(new Rational(1, 10), Rational.FromDouble(0.1));
        Assert.Equal(new Rational(1, 3), Rational.FromDouble(1.0 / 3.0));
        Assert.Equal(new Rational(10000001, 10), Rational.FromDouble(1000000.1));
        // tolerance 0 means the binary value itself: 0.1 = 3602879701896397 / 2^55
        Assert.Equal(new Rational(3602879701896397, BigInteger.One << 55), Rational.FromDouble(0.1, 0));
    }

    [Fact]
    public void ToDecimalKeepsAllDigitsOfLargeFractions()
    {
        // 1 + 10^-27 as a fraction whose numerator and denominator exceed decimal.MaxValue
        var big = BigInteger.Pow(10, 30);
        var value = new Rational(big + BigInteger.Pow(10, 3), big);
        Assert.Equal(1.000000000000000000000000001m, value.ToDecimal());
        Assert.Equal(0m, Power10(400).Reciprocal().ToDecimal());
        Assert.Throws<OverflowException>(() => Power10(400).ToDecimal());
    }

    [Fact]
    public void FixedPointFromDoubleUsesTheShownDecimal()
    {
        // 0.29 * 100 = 28.999999999999996 in binary, which truncated to 28
        Assert.Equal(29, FixedPoint32.FromDouble(0.29, 2).RawValue);
        Assert.Equal(29, FixedPoint64.FromDouble(0.29, 2).RawValue);
        Assert.Equal(BigInteger.Pow(10, 38), FixedPoint128.FromDouble(1, 38).RawValue);
    }

    [Fact]
    public void UnitCircleAndDiskAreDecidedExactly()
    {
        var domain = new ComplexDomain();
        var inside = 1 - Power10(30).Reciprocal();
        var z = new ComplexOf<Rational>(inside, 0);
        Assert.False(domain.OnUnitCircle(z));
        Assert.True(domain.InUnitDisk(z));
        Assert.True(domain.OnUnitCircle(new ComplexOf<Rational>(new Rational(3, 5), new Rational(4, 5))));
    }

    [Fact]
    public void StereographicProjectionIsExact()
    {
        // z = 1 - 10^-30 is not the north pole; x/(1-z) = 10^-30 / 10^-30 = 1
        var t = Power10(30).Reciprocal();
        // the north pole is the point at infinity, which has no coordinates
        Assert.Null(RiemannSphereDomain.Infinity);
        Assert.Null(RiemannSphereDomain.Instance.StereographicProjection(0, 0, 1));
        var w = RiemannSphereDomain.Instance.StereographicProjection(t, 0, 1 - t)!.Value;
        Assert.Equal(Rational.One, w.Re);
        Assert.Equal(Rational.Zero, w.Im);
    }

    [Fact]
    public void RealToDecimalKeepsAllDigits()
        => Assert.Equal(3.1415926535897932384626433833m, decimal.CreateChecked(AxiomSharp.Core.NumberSystems.Real.Pi));
}
