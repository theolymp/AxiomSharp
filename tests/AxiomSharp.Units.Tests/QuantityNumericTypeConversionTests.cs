using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using Xunit;

namespace AxiomSharp.Units.Tests;

public class QuantityNumericTypeConversionTests
{
    public enum SampleUnit { Base }

    public readonly record struct Sample<TNumber>(TNumber Value) : IQuantity<Sample<TNumber>, SampleUnit, TNumber>
        where TNumber : System.Numerics.INumber<TNumber>
    {
        public SampleUnit Unit => SampleUnit.Base;
        public SampleUnit BaseUnit => SampleUnit.Base;
        public Sample<TNumber> ToUnit(SampleUnit unit) => this;
        public TNumber As(SampleUnit unit) => Value;
        public TNumber AsBaseUnit() => Value;
    }

    private static TTarget Run<TSource, TTarget>(TSource value)
        where TSource : struct, INumber<TSource>, IComparable<TSource>
        where TTarget : struct, INumber<TTarget>, IComparable<TTarget>
        => QuantityConverter.ConvertNumericType<Sample<TSource>, SampleUnit, TSource, TTarget, TTarget>(
            new Sample<TSource>(value), (v, _) => v);

    [Fact]
    public void Decimal_with_28_digits_converts_to_Rational_exactly()
    {
        // 0.1234567890123456789012345678 = 1234567890123456789012345678 / 10^28; a double keeps about 16 digits
        var result = Run<decimal, Rational>(0.1234567890123456789012345678m);
        Assert.Equal(new Rational(BigInteger.Parse("1234567890123456789012345678"), BigInteger.Pow(10, 28)), result);
    }

    [Fact]
    public void Long_beyond_2_to_the_53_converts_to_Rational_exactly()
    {
        // 2^53 + 1 is not representable as a double, so the conversion through double gave 2^53
        var result = Run<long, Rational>(9007199254740993L);
        Assert.Equal(new Rational(9007199254740993L), result);
    }

    [Fact]
    public void BigInteger_beyond_double_precision_converts_to_Rational_exactly()
    {
        var big = BigInteger.Pow(10, 30) + 1;
        var result = Run<BigInteger, Rational>(big);
        Assert.Equal(new Rational(big), result);
    }

    [Fact]
    public void Long_converts_to_decimal_exactly()
    {
        // 2^53 + 1 fits into decimal's 96-bit mantissa; the double route gave 9007199254740992
        var result = Run<long, decimal>(9007199254740993L);
        Assert.Equal(9007199254740993m, result);
    }

    [Fact]
    public void Long_converts_to_BigInteger_exactly()
    {
        var result = Run<long, BigInteger>(9007199254740993L);
        Assert.Equal(new BigInteger(9007199254740993L), result);
    }

    [Fact]
    public void Decimal_with_integer_value_converts_to_BigInteger_exactly()
    {
        // 12345678901234567890123456789 has 29 digits and is exact as decimal; the double route lost the last digits
        var result = Run<decimal, BigInteger>(12345678901234567890123456789m);
        Assert.Equal(BigInteger.Parse("12345678901234567890123456789"), result);
    }

    [Fact]
    public void BigInteger_converts_to_decimal_exactly_within_range()
    {
        var result = Run<BigInteger, decimal>(BigInteger.Parse("79228162514264337593543950335"));
        Assert.Equal(79228162514264337593543950335m, result);
    }

    [Fact]
    public void Decimal_converts_to_decimal_unchanged()
    {
        var result = Run<decimal, decimal>(0.1234567890123456789012345678m);
        Assert.Equal(0.1234567890123456789012345678m, result);
    }
}
