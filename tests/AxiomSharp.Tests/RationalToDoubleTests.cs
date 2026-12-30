using System.Globalization;
using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests;

public class RationalToDoubleTests
{
    private static readonly BigInteger Two53 = BigInteger.One << 53;

    private static Rational Pow2(int e) => e >= 0 ? new Rational(BigInteger.One << e) : new Rational(1, BigInteger.One << -e);

    [Fact]
    public void TiesGoToEven()
    {
        // 2^53 + 1 lies halfway between 2^53 and 2^53 + 2 (even mantissa: 2^53); 2^53 + 3 goes up to 2^53 + 4
        Assert.Equal(9007199254740992.0, new Rational(Two53 + 1).ToDouble());
        Assert.Equal(9007199254740996.0, new Rational(Two53 + 3).ToDouble());
        Assert.Equal(-9007199254740992.0, new Rational(-Two53 - 1).ToDouble());
        // anything above the halfway point goes up
        Assert.Equal(9007199254740994.0, (new Rational(Two53 + 1) + Pow2(-200)).ToDouble());
    }

    [Fact]
    public void SubnormalsAndUnderflow()
    {
        Assert.Equal(double.Epsilon, Pow2(-1074).ToDouble());
        Assert.Equal(0.0, Pow2(-1075).ToDouble());                                  // tie with 0, which is even
        Assert.Equal(double.Epsilon, (Pow2(-1075) + Pow2(-1200)).ToDouble());
        Assert.Equal(2 * double.Epsilon, (3 * Pow2(-1075)).ToDouble());             // tie between 1 and 2 units
        Assert.Equal(0.0, Pow2(-5000).ToDouble());
    }

    [Fact]
    public void Overflow()
    {
        var limit = Pow2(1024) - Pow2(970); // halfway between MaxValue and 2^1024
        Assert.Equal(double.MaxValue, (limit - 1).ToDouble());
        Assert.Equal(double.PositiveInfinity, limit.ToDouble());
        Assert.Equal(double.NegativeInfinity, (-limit).ToDouble());
        Assert.Equal(double.PositiveInfinity, Pow2(5000).ToDouble());
    }

    [Theory]
    [InlineData("0.1")]
    [InlineData("123456789.123456789123456789")]
    [InlineData("1.00000000000000011102230246251565404236316680908203125")]
    [InlineData("2.2250738585072011e-308")]
    [InlineData("4.9406564584124654e-324")]
    [InlineData("1.7976931348623157e308")]
    [InlineData("9007199254740993.00000000000000000001")]
    public void AgreesWithDecimalParsing(string text)
    {
        // double.Parse is correctly rounded; the rational holds the same decimal exactly
        var e = text.IndexOf('e');
        var mantissa = e < 0 ? text : text[..e];
        int exponent = e < 0 ? 0 : int.Parse(text[(e + 1)..], CultureInfo.InvariantCulture);
        int dot = mantissa.IndexOf('.');
        if (dot >= 0)
        {
            exponent -= mantissa.Length - dot - 1;
        }

        var digits = BigInteger.Parse(mantissa.Replace(".", ""), CultureInfo.InvariantCulture);
        var value = exponent >= 0
            ? new Rational(digits * BigInteger.Pow(10, exponent))
            : new Rational(digits, BigInteger.Pow(10, -exponent));
        Assert.Equal(double.Parse(text, CultureInfo.InvariantCulture), value.ToDouble());
    }

    [Fact]
    public void RandomDoublesRoundTripThroughTheirExactValue()
    {
        var random = new Random(20260101);
        for (int i = 0; i < 20_000; i++)
        {
            var d = BitConverter.Int64BitsToDouble(random.NextInt64(long.MinValue, long.MaxValue));
            if (!double.IsFinite(d))
            {
                continue;
            }

            Assert.Equal(d, Rational.FromDouble(d, 0).ToDouble());
            Assert.Equal(d, Rational.FromShortestDecimal(d).ToDouble());
        }
    }

    [Fact]
    public void FromDoubleKeepsEveryShortDecimal()
    {
        // any decimal with at most 14 significant digits survives a double, so FromDouble must give it back
        var random = new Random(20260102);
        for (int i = 0; i < 20_000; i++)
        {
            long digits = random.NextInt64(1, 100_000_000_000_000);
            digits /= (long)Math.Pow(10, random.Next(0, 13));
            digits = Math.Max(digits, 1);
            int exponent = random.Next(-300, 290);
            var expected = exponent >= 0
                ? new Rational(digits * BigInteger.Pow(10, exponent))
                : new Rational(digits, BigInteger.Pow(10, -exponent));
            var d = double.Parse(string.Create(CultureInfo.InvariantCulture, $"{digits}E{exponent}"), CultureInfo.InvariantCulture);
            Assert.Equal(expected, Rational.FromDouble(d));
        }
    }

    [Fact]
    public void FromDoubleOfALongDoubleMayDifferInTheLastPlaces()
    {
        // by design: 0.1 + 0.2 = 0.30000000000000004 is read as 3/10, which is a neighbouring double
        double d = 0.1 + 0.2;
        Assert.Equal(new Rational(3, 10), Rational.FromDouble(d));
        Assert.Equal(d, Rational.FromShortestDecimal(d).ToDouble());
        Assert.Equal(d, Rational.FromDouble(d, 0).ToDouble());
    }

    [Fact]
    public void SingleAndHalfAreRoundedOnce()
    {
        // 1 + 2^-24 is halfway between 1 and 1 + 2^-23; the extra 2^-80 is lost in the nearest double, so rounding twice
        // would give the tie and go down to 1
        var above = 1 + Pow2(-24) + Pow2(-80);
        Assert.Equal(1f + MathF.ScaleB(1, -23), float.CreateChecked(above));
        Assert.Equal(-(1f + MathF.ScaleB(1, -23)), float.CreateChecked(-above));
        Assert.Equal(1f, float.CreateChecked(1 + Pow2(-24)));                       // tie, even mantissa
        Assert.Equal(1f + MathF.ScaleB(1, -22), float.CreateChecked(1 + Pow2(-23) + Pow2(-24)));
        Assert.Equal(1f, float.CreateChecked(1 + Pow2(-24) - Pow2(-80)));

        // the same for Half with 11 significand bits
        Assert.Equal(BitConverter.Int16BitsToHalf(0x3C01), Half.CreateChecked(1 + Pow2(-11) + Pow2(-80)));
        Assert.Equal((Half)1, Half.CreateChecked(1 + Pow2(-11)));
    }

    [Fact]
    public void SingleAndHalfSubnormalsAndOverflow()
    {
        Assert.Equal(float.Epsilon, float.CreateChecked(Pow2(-149)));
        Assert.Equal(0f, float.CreateChecked(Pow2(-150)));                          // tie with 0, which is even
        Assert.Equal(float.Epsilon, float.CreateChecked(Pow2(-150) + Pow2(-300)));
        Assert.Equal(2 * float.Epsilon, float.CreateChecked(3 * Pow2(-150)));
        var limit = Pow2(128) - Pow2(103); // halfway between float.MaxValue and 2^128
        Assert.Equal(float.MaxValue, float.CreateChecked(limit - 1));
        Assert.Equal(float.PositiveInfinity, float.CreateChecked(limit));
        Assert.Equal(float.NegativeInfinity, float.CreateChecked(-Pow2(5000)));

        Assert.Equal(Half.Epsilon, Half.CreateChecked(Pow2(-24)));
        Assert.Equal((Half)0, Half.CreateChecked(Pow2(-25)));
        Assert.Equal(Half.Epsilon, Half.CreateChecked(Pow2(-25) + Pow2(-200)));
        Assert.Equal(Half.MaxValue, Half.CreateChecked(new Rational(65519)));
        Assert.Equal(Half.PositiveInfinity, Half.CreateChecked(new Rational(65520)));
    }

    [Fact]
    public void SingleAgreesWithDecimalParsing()
    {
        // float.Parse is correctly rounded; a fraction with a large numerator and denominator takes the general path
        var random = new Random(42);
        for (int i = 0; i < 2000; i++)
        {
            long mantissa = random.NextInt64(1, 1_000_000_000_000_000_000);
            int exponent = random.Next(-60, 30);
            var exact = new Rational(mantissa) * (exponent >= 0 ? new Rational(BigInteger.Pow(10, exponent)) : new Rational(1, BigInteger.Pow(10, -exponent)));
            var text = string.Create(CultureInfo.InvariantCulture, $"{mantissa}e{exponent}");
            Assert.Equal(float.Parse(text, CultureInfo.InvariantCulture), float.CreateChecked(exact));
        }
    }

    [Fact]
    public void RealRoundsSingleOnce()
    {
        Real value = 1 + Pow2(-24) + Pow2(-80);
        Assert.Equal(1f + MathF.ScaleB(1, -23), float.CreateChecked(value));
    }
}
