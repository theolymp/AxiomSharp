using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Units.Tests;

/// <summary>Conversion factors are exact SI/international definitions (reference values from the definitions).</summary>
public class ExactFactorTests
{
    private static Rational R(long n, long d = 1) => new(n, d);

    [Fact]
    public void Lengths_AreExact()
    {
        Assert.Equal(R(127, 5000), Length<Rational>.FromInches(R(1)).Meters);
        Assert.Equal(R(381, 1250), Length<Rational>.FromFeet(R(1)).Meters);          // 0.3048
        Assert.Equal(R(1609344, 1000), Length<Rational>.FromMiles(R(1)).Meters);     // 1609.344
    }

    [Fact]
    public void Mass_PoundOunceSlug()
    {
        Assert.Equal(R(45359237, 100000000), new Mass<Rational>(R(1), MassUnit.Pound).Kilograms);
        // oz = lb/16
        Assert.Equal(R(45359237, 1600000000), new Mass<Rational>(R(1), MassUnit.Ounce).Kilograms);
        // slug = lbf * s^2 / ft = 0.45359237 * 9.80665 / 0.3048 kg
        Assert.Equal(R(8896443230521, 609600000000), new Mass<Rational>(R(1), MassUnit.Slug).Kilograms);
    }

    [Fact]
    public void Force_PoundForceAndPoundal()
    {
        // lbf = lb * g_n
        Assert.Equal(R(8896443230521, 2000000000000), new Force<Rational>(R(1), ForceUnit.PoundForce).Newtons);
        // poundal = lb * ft / s^2 = 0.45359237 * 0.3048 N
        Assert.Equal(R(17281869297, 125000000000), new Force<Rational>(R(1), ForceUnit.Poundal).Newtons);
    }

    [Fact]
    public void Area_SquareFootAndAcre()
    {
        Assert.Equal(R(145161, 1562500), new Area<Rational>(R(1), AreaUnit.SquareFoot).SquareMeters);   // 0.3048^2
        // acre = 43560 ft^2
        Assert.Equal(R(43560) * R(145161, 1562500), new Area<Rational>(R(1), AreaUnit.Acre).SquareMeters);
    }

    [Fact]
    public void Speed_KnotAndKmh()
    {
        Assert.Equal(R(463, 900), new Speed<Rational>(R(1), SpeedUnit.Knot).MetersPerSecond);          // 1852/3600
        Assert.Equal(R(5, 18), new Speed<Rational>(R(1), SpeedUnit.KilometerPerHour).MetersPerSecond); // 1/3.6
    }

    [Fact]
    public void Pressure_TorrAndPsi()
    {
        Assert.Equal(R(101325, 760), new Pressure<Rational>(R(1), PressureUnit.TorrMillimeterHg).Pascals);
        // psi = lbf / in^2
        var lbf = R(8896443230521, 2000000000000);
        var inSq = R(127, 5000) * R(127, 5000);
        Assert.Equal(lbf / inSq, new Pressure<Rational>(R(1), PressureUnit.PoundsPerSquareInch).Pascals);
    }

    [Fact]
    public void Energy_BtuIsInternationalTable()
    {
        Assert.Equal(R(105505585262, 100000000), new Energy<Rational>(R(1), EnergyUnit.BritishThermalUnit).Joules);
        Assert.Equal(R(4184), new Energy<Rational>(R(1), EnergyUnit.Kilocalorie).Joules);
    }

    [Fact]
    public void Power_MechanicalHorsepower()
    {
        // 550 ft lbf/s
        var hp = R(550) * R(381, 1250) * R(8896443230521, 2000000000000);
        Assert.Equal(hp, new Power<Rational>(R(1), PowerUnit.Horsepower).Watts);
    }

    [Fact]
    public void ConvertBatch_AgreesWithToUnit()
    {
        Assert.Equal(Length<double>.FromMeters(1).As(LengthUnit.NauticalMile),
            PerformanceOptimization.GetConversionFactor(LengthUnit.Meter, LengthUnit.NauticalMile), 15);
        Assert.Equal(new Speed<double>(1, SpeedUnit.Knot).MetersPerSecond,
            PerformanceOptimization.GetConversionFactor(SpeedUnit.Knot, SpeedUnit.MeterPerSecond), 15);
        Assert.Equal(new Power<double>(1, PowerUnit.Horsepower).Watts,
            PerformanceOptimization.GetConversionFactor(PowerUnit.Horsepower, PowerUnit.Watt), 12);
        Assert.Equal(new Area<double>(1, AreaUnit.Acre).SquareMeters,
            PerformanceOptimization.GetConversionFactor(AreaUnit.Acre, AreaUnit.SquareMeter), 9);
        Assert.Throws<NotSupportedException>(() =>
            PerformanceOptimization.GetConversionFactor(TemperatureUnit.Celsius, TemperatureUnit.Kelvin));
    }

    [Fact]
    public void FromShortestDecimal_IsExactForDecimals()
    {
        Assert.Equal(R(127, 5000), Rational.FromShortestDecimal(0.0254));
        Assert.Equal(R(1, 1000000000), Rational.FromShortestDecimal(1e-9));
        Assert.Equal(R(-7, 8), Rational.FromShortestDecimal(-0.875));
        Assert.Equal(R(1, 10), (Rational)0.1);
        // the elementary charge is exact as well: 1602176634 / 10^28
        Assert.Equal(new Rational(1602176634, System.Numerics.BigInteger.Pow(10, 28)), Rational.FromShortestDecimal(1.602176634e-19));
        Assert.Equal(R(15000), Rational.FromShortestDecimal(1.5e4));
    }

    [Fact]
    public void Rational_ArithmeticDoesNotOverflow()
    {
        var a = R(3037000499, 1);        // ~2^31.5; product of such would overflow naive long math in cross-multiplication
        var b = R(1, 3037000499);
        Assert.Equal(R(1), a * b);
        Assert.True(R(1, 4000000007) < R(1, 4000000003));
        // arbitrary precision: no overflow beyond 64 bits
        Assert.Equal(new Rational(2 * (System.Numerics.BigInteger)long.MaxValue), R(long.MaxValue) * R(2));
    }

    [Fact]
    public void PressureTimesVolume_IsEnergy()
    {
        Energy<double> w = Pressure<double>.FromPascals(100000) * Volume<double>.FromCubicMeters(0.002);
        Assert.Equal(200.0, w.Joules, 9);
    }

    [Fact]
    public void LengthTimesDuration_IsNotSpeed()
    {
        Assert.Null(DimensionalAnalysis.GetMultiplicationResultType(typeof(Length<double>), typeof(Duration<double>)));
    }

    [Fact]
    public void ToUnit_ReportsFactorChain()
    {
        var sol = Steps.Capture(() => Length<double>.FromFeet(100).ToUnit(LengthUnit.Meter));
        Assert.Equal(3, sol.Steps.Count);
        Assert.Equal(30.48, sol.Value.Value, 12);
        var t = Steps.Capture(() => Temperature<double>.FromCelsius(100).ToUnit(TemperatureUnit.Fahrenheit));
        Assert.Equal(2, t.Steps.Count);
    }

    [Fact]
    public void ToString_honours_format_and_provider()
    {
        var de = new System.Globalization.CultureInfo("de-DE");
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        // 1234.5678 m with two decimals: German decimal comma, invariant decimal point
        Assert.Equal("1234,57 m", Length<double>.FromMeters(1234.5678).ToString("F2", de));
        Assert.Equal("1234.57 m", Length<double>.FromMeters(1234.5678).ToString("F2", inv));
        Assert.Equal("1.5E+001 s", Duration<double>.FromSeconds(15).ToString("0.0E+000", inv));
        Assert.Equal("72.0 km/h", Speed<double>.FromKilometersPerHour(72).ToString("F1", inv));
        // Rational: "G" keeps the exact fraction, other formats use the decimal value 7/8 = 0.875
        Assert.Equal("7/8 m", Length<Rational>.FromMeters(R(7, 8)).ToString("G", inv));
        Assert.Equal("0.88 m", Length<Rational>.FromMeters(R(7, 8)).ToString("F2", inv));
        Assert.Equal("0,875", R(7, 8).ToString("F3", de));
        Assert.Equal("x = 0.375", string.Create(inv, $"x = {R(3, 8):F3}"));
        // every typed quantity is IFormattable, so format strings work in interpolation
        Assert.Equal("m = 2.50 kg", string.Create(inv, $"m = {Mass<double>.FromKilograms(2.5):F2}"));
        Assert.Equal("2,5 kg", Mass<double>.FromKilograms(2.5).ToString("F1", de));
    }
}
