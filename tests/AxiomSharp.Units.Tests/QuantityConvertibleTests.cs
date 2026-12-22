using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Units.Tests;

/// <summary>Bridge between typed quantities (Length&lt;T&gt;, ...) and the untyped <see cref="Quantity"/>.</summary>
public class QuantityConvertibleTests
{
    [Fact]
    public void TypedToQuantity_IsExactSIValue()
    {
        // 3 ft = 3 * 0.3048 m = 0.9144 m = 1143/1250 m
        var q = new Length<Rational>(3, LengthUnit.Foot).ToQuantity();
        Assert.Equal(new Rational(1143, 1250), q.Value);
        Assert.Equal(Dimensions.LengthDimension, q.Dimensions);

        // 1.5 km = 1500 m (decimal), 72 km/h = 72 * 5/18 m/s = 20 m/s (Rational)
        Assert.Equal(new Rational(1500), new Length<decimal>(1.5m, LengthUnit.Kilometer).ToQuantity().SIValue);
        Assert.Equal(new Rational(20), new Speed<Rational>(new Rational(72), SpeedUnit.KilometerPerHour).ToQuantity().SIValue);
    }

    [Fact]
    public void DoubleGoesThroughShortestDecimal()
    {
        // 0.1 m as double is not 1/10 in binary, but its shortest round-trip decimal is "0.1".
        Assert.Equal(new Rational(1, 10), new Length<double>(0.1, LengthUnit.Meter).ToQuantity().Value);
        Assert.Equal(new Rational(-25, 2), QuantityNumbers.ToRational(-12.5));
        Assert.Equal(new Rational(7), QuantityNumbers.ToRational(7));
    }

    [Fact]
    public void FromQuantity_ChecksDimensionAndConvertsUnit()
    {
        // 1 h = 3600 s
        var d = Duration<Rational>.FromQuantity(new Quantity(1, "h"));
        Assert.Equal(new Rational(3600), d.AsBaseUnit());
        Assert.Equal(DurationUnit.Second, d.Unit);

        // 3 kJ = 3000 J
        Assert.Equal(3000.0, Energy<double>.FromQuantity(new Quantity(3, "kJ")).AsBaseUnit());

        Assert.Throws<DimensionalAnalysisException>(() => Mass<Rational>.FromQuantity(new Quantity(1, "m")));
    }

    [Fact]
    public void RoundTrip_TemperatureAndInterval()
    {
        // 25 °C = 298.15 K = 5963/20 K (absolute temperature), an interval of 9 °F is 5 K
        Assert.Equal(new Rational(5963, 20), new Temperature<Rational>(25, TemperatureUnit.Celsius).ToQuantity().Value);
        Assert.Equal(new Rational(5), new TemperatureInterval<Rational>(9, TemperatureUnit.Fahrenheit).ToQuantity().Value);
        var back = Temperature<Rational>.FromQuantity(new Quantity(new Rational(5963, 20), "K"));
        Assert.Equal(new Rational(25), back.As(TemperatureUnit.Celsius));
    }

    [Fact]
    public void FromRational_RationalKeepsEveryDigit()
    {
        // 1/3 + 10^-30 and 10^30 need more than 64 bits; Rational keeps them exactly
        var near = new Rational(1, 3) + new Rational(System.Numerics.BigInteger.One, System.Numerics.BigInteger.Pow(10, 30));
        Assert.Equal(near, QuantityNumbers.FromRational<Rational>(near));
        var big = new Rational(System.Numerics.BigInteger.Pow(10, 30));
        Assert.Equal(big, QuantityNumbers.FromRational<Rational>(big));
    }

    [Fact]
    public void IntegerAndRealNumberTypes_ConvertWithoutReflection()
    {
        // 3000 m held as long and as Real (integer values convert exactly)
        Assert.Equal(new Rational(3000), new Quantity<long>(3000L, null).ToQuantity().Value);
        Assert.Equal(new Rational(3000), new Quantity<Real>(Real.Of(new Rational(3000)), null).ToQuantity().Value);

        // 3 km as int: the factor 1000 is an integer, so 3000 m; 1 cm needs the factor 1/100, which int cannot hold
        Assert.Equal(new Rational(3000), new Length<int>(3, LengthUnit.Kilometer).ToQuantity().SIValue);
        Assert.Throws<ArgumentException>(() => new Length<int>(1, LengthUnit.Centimeter).ToQuantity());

        // 7 m as int is 7; 2.5 m is not an integer and is rejected; 300 m does not fit into a byte
        Assert.Equal(7, Quantity<int>.From(Quantity.FromSI(new Rational(7), Dimensions.LengthDimension)).Value);
        Assert.Throws<ArgumentException>(() => Quantity<int>.From(Quantity.FromSI(new Rational(5, 2), Dimensions.LengthDimension)));
        Assert.Throws<OverflowException>(() => Quantity<byte>.From(Quantity.FromSI(new Rational(300), Dimensions.LengthDimension)));
    }

    [Fact]
    public void UnknownNumberType_SaysSoInsteadOfReflecting()
    {
        var q = new Quantity<System.Numerics.Complex>(System.Numerics.Complex.One, null);
        Assert.Throws<NotSupportedException>(() => q.ToQuantity());
    }
}
