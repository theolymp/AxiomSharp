using System.Globalization;
using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberSystems.Conversion;
using Xunit;

namespace AxiomSharp.Tests.NumberSystems;

/// <summary>Exact conversion, sign, equality and digit-order behaviour of the number-system types; fixed-point fixes.</summary>
public class PolyadicExactTests
{
    [Fact]
    public void NegativeNumbers_KeepTheirSign()
    {
        var n = PolyadicNumber.FromDecimal(-5L, 2);
        Assert.Equal("[2]-101", n.ToString());
        Assert.Equal(new Rational(-5), n.ToRational());
        Assert.Equal(PolyadicNumber.Parse("-101", 2), n);
        Assert.Equal(new Rational(-5), n.ToBase(16).ToRational());
    }

    [Fact]
    public void LargeIntegers_AreExact()
    {
        var big = (1L << 53) + 1;
        var bin = PolyadicNumber.FromDecimal(big, 2);
        Assert.Equal("[2]1" + new string('0', 52) + "1", bin.ToString());
        Assert.Equal(new Rational(big), bin.ToRational());
        Assert.Equal(long.MinValue, (long)PolyadicNumber.FromDecimal(long.MinValue, 16).ToRational().Numerator);
    }

    [Fact]
    public void Fractions_TerminatingInTheTargetBase_AreExact()
    {
        var dual = PolyadicNumber.Parse("0.011", 2);
        Assert.Equal(new Rational(3, 8), dual.ToRational());
        Assert.Equal("[10]0.375", dual.ToBase(10).ToString());
        Assert.Equal(new Rational(1, 10), PolyadicNumber.Parse("0.1", 10).ToRational());
    }

    [Fact]
    public void Fractions_NotTerminating_AreRoundedToTheSourcePrecision()
    {
        // 1/10 in base 2 is 0.0001100110011...; four bits (the precision of one decimal digit) give 0.0010 -> 0.001
        var bin = PolyadicNumber.Parse("0.1", 10).ToBase(2);
        Assert.NotEqual("[2]0.0", bin.ToString());
        Assert.True(Rational.Abs(bin.ToRational() - new Rational(1, 10)) <= new Rational(1, 16));
        // explicit precision
        var precise = PolyadicNumber.Parse("0.1", 10).ToBase(2, 20);
        Assert.True(Rational.Abs(precise.ToRational() - new Rational(1, 10)) <= new Rational(1, 1 << 21));
        Assert.Equal("[2]0.0001100110011001101", precise.ToString());
    }

    [Fact]
    public void FromDouble_UsesTheExactBinaryValue()
    {
        Assert.Equal("[2]101011.011", PolyadicNumber.FromDecimal(43.375, 2).ToString());
        Assert.Equal("[10]0.3", PolyadicNumber.FromDecimal(0.3, 10).ToString());
    }

    [Fact]
    public void Evaluate_IsExact()
    {
        Assert.Equal(new Rational(3333333333L, 10_000_000_000L),
            PolyadicNumber.Parse("0.3333333333", 10).Evaluate(new Dictionary<string, Rational>()));
    }

    [Fact]
    public void Equality_ComparesTheRepresentation()
    {
        Assert.Equal(new PolyadicNumber(2, [1, 0, 1]), new PolyadicNumber(2, [1, 0, 1]));
        Assert.Equal(new PolyadicNumber(2, [1, 0, 1]).GetHashCode(), new PolyadicNumber(2, [1, 0, 1]).GetHashCode());
        Assert.NotEqual(PolyadicNumber.Parse("1010", 2), PolyadicNumber.Parse("A", 16));
        Assert.Equal(PolyadicNumber.Parse("1010", 2).ToRational(), PolyadicNumber.Parse("A", 16).ToRational());
    }

    [Fact]
    public void BigBases_PrintDigitsInDecimal()
    {
        Assert.Equal("[40]39:10", new PolyadicNumber(40, [10, 39]).ToString());
    }

    [Fact]
    public void Bcd_BinaryBridge_HasTheSameDigitOrderAsPolyadicNumber()
    {
        var bcd = BCDNumber.FromDecimal(125);
        var bin = bcd.ToBinary();
        Assert.Equal("[2]000100100101", bin.ToString());
        Assert.Equal(new Rational(293), bin.ToRational());
        Assert.Equal(bcd, BCDNumber.FromBinary(bin));
        // Binary(6) = 110 = 0110 -> BCD digit 6
        Assert.Equal("6", BCDNumber.FromBinary(PolyadicNumber.Binary(6)).ToString());
        Assert.Equal(new BCDNumber([1, 2]).GetHashCode(), new BCDNumber([1, 2]).GetHashCode());
    }

    [Fact]
    public void FixedPoint_Default_HasAValidScaleFactor()
    {
        Assert.Equal(1, default(FixedPoint32).ScaleFactor);
        Assert.Equal(1L, default(FixedPoint64).ScaleFactor);
        Assert.Equal(0m, default(FixedPoint32).ToDecimal());
    }

    [Fact]
    public void FixedPoint_Round_IsHalfAwayFromZero()
    {
        var ci = CultureInfo.InvariantCulture;
        Assert.Equal("-1.24", FixedPoint64.FromDecimal(-1.235m, 3).Round(2).ToString(null, ci));
        Assert.Equal("1.24", FixedPoint64.FromDecimal(1.235m, 3).Round(2).ToString(null, ci));
        Assert.Equal("-1.24", FixedPoint32.FromDecimal(-1.235m, 3).Round(2).ToString(null, ci));
        Assert.Equal("-1.24", FixedPoint128.FromDecimal(-1.235m, 3).Round(2).ToString(null, ci));
    }

    [Fact]
    public void FixedPoint_PiAndE_AreCorrectToAllRequestedDigits()
    {
        Assert.Equal("3.141592653589793238462643383280", FixedPoint128.Pi(30).ToString(null, CultureInfo.InvariantCulture));
        Assert.Equal("3.14159265358979324", FixedPoint64.Pi(17).ToString(null, CultureInfo.InvariantCulture));
        Assert.Equal("2.71828182845904524", FixedPoint64.E(17).ToString(null, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void FixedPoint128_ToString_IsExactForAnyMagnitude()
    {
        var ci = CultureInfo.InvariantCulture;
        var big = new FixedPoint128(BigInteger.Parse("123456789012345678901234567890123456789"), 5);
        Assert.Equal("1234567890123456789012345678901234.56789", big.ToString(null, ci));
        Assert.Equal("-0.05", new FixedPoint128(-5, 2).ToString(null, ci));
    }

    [Fact]
    public void FixedPoint_DefaultToString_PrintsAllDecimalPlaces()
    {
        Assert.Equal("123.450", FixedPoint64.FromDecimal(123.45m, 3).ToString(null, CultureInfo.InvariantCulture));
        Assert.Equal(FixedPoint64.FromDecimal(123.45m, 3).ToString(null, CultureInfo.CurrentCulture), FixedPoint64.FromDecimal(123.45m, 3).ToString());
    }

    // 28748141^2 = 93844^3 + 297, so two digits of base 28748141 need four digits of base 93844: three carry less than
    // the source precision. The logarithm quotient 2 ln 28748141 / ln 93844 = 3 + 3e-14 looks like 3 in floating point.
    [Fact]
    public void The_digit_count_is_the_smallest_that_keeps_the_source_precision()
    {
        const int Source = 28748141, Target = 93844;
        var value = new Rational(12345L * Source + 1, (long)Source * Source);
        var source = PolyadicNumber.FromRational(value, Source, 2);
        Assert.Equal(2, source.FractionalDigits);

        var converted = source.ToBase(Target);

        Assert.Equal(4, converted.FractionalDigits);
        Assert.Equal(PolyadicNumber.FromRational(value, Target, 4), converted);
    }
}
