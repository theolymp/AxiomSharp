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
}
