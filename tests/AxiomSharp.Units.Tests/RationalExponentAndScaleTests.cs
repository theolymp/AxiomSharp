using System;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using Xunit;

namespace AxiomSharp.Units.Tests;

public class RationalExponentAndScaleTests
{
    private static Rational R(long n, long d = 1) => new(n, d);
    private static readonly Rational Tol = new(BigInteger.One, BigInteger.Pow(10, 25));

    [Fact]
    public void Dimensions_have_exact_rational_exponents()
    {
        var sqrtL = Dimensions.LengthDimension.Root(2);
        Assert.Equal(R(1, 2), sqrtL.Length);
        Assert.False(sqrtL.HasIntegerExponents);
        // L^(1/2) * L^(1/2) = L, and the unset exponents are exact zeros
        Assert.Equal(Dimensions.LengthDimension, sqrtL * sqrtL);
        Assert.Equal(Rational.Zero, sqrtL.Mass);
        Assert.Equal("L^(1/2) T⁻¹", (sqrtL / Dimensions.TimeDimension).ToString());
        // integer exponents are printed as before
        Assert.Equal("L M T⁻²", Dimensions.ForceDimension.ToString());
        Assert.Equal(new Dimensions { Length = 1 }, Dimensions.FromArray([R(1), R(0), R(0), R(0), R(0), R(0), R(0)]));
    }

    [Theory]
    [InlineData("Hz^(-1/2)")]
    [InlineData("Hz^-0.5")]
    [InlineData("s^(1/2)")]
    [InlineData("s^0.5")]
    [InlineData("(s^3)^(1/6)")]
    public void Parser_accepts_rational_exponents(string text)
    {
        // all forms denote the coherent unit s^(1/2): Hz^(-1/2) = (1/s)^(-1/2) = s^(1/2)
        var u = PhysicalUnit.Parse(text);
        Assert.Equal(new Dimensions { Time = R(1, 2) }, u.Dimensions);
        Assert.Equal(Rational.One, u.Factor);
    }

    [Fact]
    public void Rational_powers_of_prefixed_units_keep_exact_factors()
    {
        // km^(2/3): 1000^(2/3) = 10^2 = 100 m^(2/3)
        var u = PhysicalUnit.Parse("km^(2/3)");
        Assert.Equal(R(100), u.Factor);
        Assert.Equal(R(2, 3), u.Dimensions.Length);
        // (km^2)^(1/2) is the kilometre again
        Assert.True(PhysicalUnit.Parse("(km^2)^(1/2)").IsEquivalentTo(PhysicalUnit.Parse("km")));
        // m^(1/2) * m^(1/2) combines to m
        var h = PhysicalUnit.Parse("m^(1/2)");
        Assert.Equal("m", (h * h).Symbol);
        // noise density V/Hz^(1/2): dimension of V times T^(1/2)
        Assert.Equal(Dimensions.ElectricPotentialDimension * new Dimensions { Time = R(1, 2) }, PhysicalUnit.Parse("V/Hz^(1/2)").Dimensions);
        // sqrt(1000) is irrational: rejected with a clear message
        Assert.Throws<DimensionalAnalysisException>(() => PhysicalUnit.Parse("km").Pow(R(1, 2)));
    }

    [Fact]
    public void Quantity_rational_powers_and_roots()
    {
        // (4 m)^(3/2) = 8 m^(3/2)
        var q = new Quantity(4, "m").Pow(R(3, 2));
        Assert.Equal(R(8), q.Value);
        Assert.Equal("m^(3/2)", q.Unit.Symbol);
        // cube root of 27 m: 3 m^(1/3)
        var c = new Quantity(27, "m").Root(3);
        Assert.Equal(R(3), c.Value);
        Assert.Equal(R(1, 3), c.Dimensions.Length);
        // sqrt(0.5 km) = sqrt(500) m^(1/2) = 22.3606797749979... (squares back to 500)
        var s = new Quantity(R(1, 2), "km").Sqrt();
        Assert.True(Rational.Abs(s.Value * s.Value - 500) < Tol);
        // squaring m^(1/2) gives m again
        Assert.Equal(Dimensions.LengthDimension, (s * s).Dimensions);
    }

    [Fact]
    public void Angle_units_carry_an_exact_power_of_pi()
    {
        var deg = PhysicalUnit.Parse("°");
        Assert.Equal(1, deg.PiPower);
        Assert.Equal(R(1, 180), deg.Factor);
        // between angle units the conversion stays exact: 90° = 5400′ = 100 gon = 1/4 rev
        var right = new Quantity(90, "deg");
        Assert.Equal(R(5400), right.In("arcmin"));
        Assert.Equal(R(100), right.In("gon"));
        Assert.Equal(R(1, 4), right.In("rev"));
        Assert.Equal(R(324000), right.In("″"));
        Assert.True(deg.HasExactConversionTo(PhysicalUnit.Parse("gon")));
        // to the radian the factor is pi/180: exact as an expression, 30 digits as a number
        Assert.False(deg.HasExactConversionTo(PhysicalUnit.Parse("rad")));
        var exact = deg.ConversionFactorExpression(PhysicalUnit.Parse("rad"));
        Assert.True(Rational.Abs(exact.Evaluate(EvaluationContext.Empty) - RationalMath.Pi(40) / 180) < Tol);
        Assert.True(Rational.Abs(right.In("rad") - RationalMath.Pi(40) / 2) < Tol);
        // a dimensionless angle as a number is its value in radian: 180° -> pi
        Assert.True(Rational.Abs(new Quantity(180, "°").ToNumber() - RationalMath.Pi(40)) < Tol);
        // angular speed: 360 °/s = 2 pi rad/s
        Assert.True(Rational.Abs(new Quantity(360, "°/s").In("rad/s") - 2 * RationalMath.Pi(40)) < Tol);
    }

    [Fact]
    public void Affine_temperature_scales_convert_exactly()
    {
        // T/K = theta/°C + 273.15
        Assert.Equal(R(29315, 100), new Quantity(20, "°C").In("K"));
        Assert.Equal(R(0), new Quantity(R(27315, 100), "K").In("°C"));
        // body temperature: 98.6 °F = (98.6 + 459.67) 5/9 K = 310.15 K = 37 °C
        Assert.Equal(R(37), new Quantity(R(986, 10), "°F").In("°C"));
        Assert.Equal(R(31015, 100), new Quantity(R(986, 10), "degF").In("K"));
        // the scales cross at -40
        Assert.Equal(R(-40), new Quantity(-40, "℃").In("℉"));
        Assert.True(new Quantity(0, "°C").IsEquivalentTo(new Quantity(R(27315, 100), "K")));
        // in a compound unit °C is a temperature difference: J/(kg·°C) = J/(kg·K)
        Assert.True(PhysicalUnit.Parse("J/(kg·°C)").IsEquivalentTo(PhysicalUnit.Parse("J/(kg·K)")));
        Assert.False(PhysicalUnit.Parse("J/(kg·°C)").IsAffine);
        // arithmetic with an absolute affine temperature is ambiguous and rejected
        Assert.Throws<DimensionalAnalysisException>(() => new Quantity(20, "°C") * new Quantity(1, "kg"));
        Assert.Throws<DimensionalAnalysisException>(() => new Quantity(20, "°C") + new Quantity(1, "K"));
        Assert.Throws<DimensionalAnalysisException>(() => new Quantity(20, "°C").Pow(2));
    }
}
