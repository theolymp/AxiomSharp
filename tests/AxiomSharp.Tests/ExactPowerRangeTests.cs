using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests;

public class ExactPowerRangeTests
{
    private static Rational Ten(int exponent) => new(BigInteger.Pow(10, exponent));

    [Fact]
    public void PowOfABaseBeyondTheRangeOfDouble()
    {
        // the result has about 120 integer digits; 20 and 200 requested places must agree to the first 19
        var (x, e) = (Ten(400), new Rational(30_001, 100_000));
        Assert.True(Rational.Abs(RationalMath.Pow(x, e, 20) - RationalMath.Pow(x, e, 200)) < 1 / Ten(19));
        Assert.True(Rational.Abs(RationalMath.Pow(1 / x, -e, 20) - RationalMath.Pow(x, e, 200)) < 1 / Ten(19));
    }

    [Fact]
    public void RealLogRecognisesPowersBeyondTheRangeOfDouble()
    {
        Assert.Equal("400", Real.Log(Real.Of(Ten(400)), Real.Of(new Rational(10))).ToString());
        // the base 1 + 10^-20 is the double 1
        var b = 1 + 1 / Ten(20);
        Assert.Equal("3", Real.Log(Real.Of(b * b * b), Real.Of(b)).ToString());
    }

    [Fact]
    public void RationalLogToABaseNextToOne()
    {
        var b = 1 + 1 / Ten(20);
        Assert.Equal(new Rational(3), RationalMath.Log(b * b * b, b, 10));
        // ln 2 / ln(1 + e) = ln 2 (1/e + 1/2 - ...)
        var expected = RationalMath.Ln(new Rational(2), 60) * (Ten(20) + new Rational(1, 2));
        Assert.True(Rational.Abs(RationalMath.Log(new Rational(2), b, 10) - expected) < 1 / Ten(9));
    }
}
