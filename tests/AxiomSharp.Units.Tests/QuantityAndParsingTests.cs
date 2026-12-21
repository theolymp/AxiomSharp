using System;
using System.Linq;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Units.Tests;

public class PhysicalUnitParsingTests
{
    private static Rational R(long n, long d = 1) => new(n, d);

    [Fact]
    public void Newton_written_in_base_units_is_equivalent_to_N()
    {
        // 1 N = 1 kg m s^-2 by definition of the newton.
        var u = PhysicalUnit.Parse("kg*m/s^2");
        Assert.True(u.IsEquivalentTo(PhysicalUnit.Newton));
        Assert.Equal(Rational.One, u.Factor);
        Assert.Equal("kg*m/s^2", u.Symbol);
    }

    [Fact]
    public void Kilometre_per_hour_has_factor_five_eighteenths()
    {
        // 1 km/h = 1000 m / 3600 s = 5/18 m/s.
        var u = PhysicalUnit.Parse("km/h");
        Assert.Equal(R(5, 18), u.Factor);
        Assert.Equal(Dimensions.SpeedDimension, u.Dimensions);
    }

    [Theory]
    [InlineData("N·m")]
    [InlineData("N*m")]
    [InlineData("N m")]
    [InlineData("N⋅m")]
    [InlineData("kg m^2 s^-2")]
    [InlineData("kg·m²·s⁻²")]
    [InlineData("kg m^2/s/s")]
    public void Separators_and_exponent_forms_give_the_joule(string text)
    {
        // all spellings denote kg m^2 s^-2 = J with factor 1
        Assert.True(PhysicalUnit.Parse(text).IsEquivalentTo(PhysicalUnit.Joule));
    }

    [Fact]
    public void Parenthesised_denominator()
    {
        // J/(mol K) = kg m^2 s^-2 mol^-1 K^-1 (unit of the molar gas constant)
        var u = PhysicalUnit.Parse("J/(mol K)");
        Assert.Equal(new Dimensions { Mass = 1, Length = 2, Time = -2, AmountOfSubstance = -1, Temperature = -1 }, u.Dimensions);
        Assert.Equal(Rational.One, u.Factor);
    }

    [Fact]
    public void Prefixes_and_exact_symbols_take_precedence()
    {
        // Pa is the pascal (not peta-annum), min the minute, cd the candela, mm the millimetre
        Assert.True(PhysicalUnit.Parse("Pa").IsEquivalentTo(PhysicalUnit.Pascal));
        Assert.Equal(R(60), PhysicalUnit.Parse("min").Factor);
        Assert.Equal(Dimensions.LuminousIntensityDimension, PhysicalUnit.Parse("cd").Dimensions);
        Assert.Equal(R(1, 1000), PhysicalUnit.Parse("mm").Factor);
        // kWh = 1000 * 3600 J = 3.6e6 J
        Assert.Equal(R(3_600_000), PhysicalUnit.Parse("kWh").Factor);
        // micro: both the micro sign and Greek mu, and 'u'
        Assert.Equal(R(1, 1_000_000), PhysicalUnit.Parse("µs").Factor);
        Assert.Equal(R(1, 1_000_000), PhysicalUnit.Parse("μs").Factor);
        Assert.Equal(R(1, 1_000_000), PhysicalUnit.Parse("us").Factor);
        // hPa = 100 Pa, dam = 10 m, mg = 1e-6 kg
        Assert.Equal(R(100), PhysicalUnit.Parse("hPa").Factor);
        Assert.Equal(R(10), PhysicalUnit.Parse("dam").Factor);
        Assert.Equal(R(1, 1_000_000), PhysicalUnit.Parse("mg").Factor);
    }

    [Fact]
    public void Cubic_millimetre_and_reciprocal_second()
    {
        // (1e-3 m)^3 = 1e-9 m^3
        Assert.Equal(R(1, 1_000_000_000), PhysicalUnit.Parse("mm^3").Factor);
        Assert.True(PhysicalUnit.Parse("1/s").IsEquivalentTo(PhysicalUnit.Hertz));
        Assert.True(PhysicalUnit.Parse("s^-1").IsEquivalentTo(PhysicalUnit.Hertz));
    }

    [Fact]
    public void Psi_is_pound_force_per_square_inch()
    {
        // 1 lbf = 0.45359237 kg * 9.80665 m/s^2, 1 in = 0.0254 m, psi = lbf / in^2
        var psi = PhysicalUnit.Parse("psi");
        Assert.Equal(R(45359237, 100000000) * R(980665, 100000), psi.Factor * R(254, 10000) * R(254, 10000));
        Assert.True(psi.IsEquivalentTo(PhysicalUnit.Parse("lbf/in^2")));
    }

    [Theory]
    [InlineData("km^(1/2)")] // factor sqrt(1000) is irrational
    [InlineData("m^(1/0)")]
    [InlineData("m^1/2")]    // a fraction needs parentheses: "/2" is not a unit
    [InlineData("foo")]
    [InlineData("m/")]
    [InlineData("(m")]
    [InlineData("m^x")]
    public void Invalid_units_throw_FormatException(string text)
    {
        Assert.Throws<FormatException>(() => PhysicalUnit.Parse(text));
        Assert.False(PhysicalUnit.TryParse(text, out _));
    }

    [Fact]
    public void Coherent_SI_unit_names()
    {
        Assert.Equal("N", PhysicalUnit.SI(Dimensions.ForceDimension).Symbol);
        Assert.Equal("kg·m/s", PhysicalUnit.SI(Dimensions.MomentumDimension).Symbol);
        Assert.Equal("kg·m^2/(s^2·K·mol)", PhysicalUnit.SI(PhysicalUnit.Parse("J/(mol K)").Dimensions).Symbol);
        Assert.Equal("1", PhysicalUnit.SI(Dimensions.Dimensionless).Symbol);
    }

    [Fact]
    public void Conversion_factor_between_incompatible_units_throws()
    {
        Assert.Throws<DimensionalAnalysisException>(() => PhysicalUnit.Meter.ConversionFactorTo(PhysicalUnit.Second));
    }
}

public class QuantityTests
{
    private static Rational R(long n, long d = 1) => new(n, d);

    [Fact]
    public void Speed_conversion_is_exact()
    {
        // 72 km/h * 5/18 = 20 m/s
        var v = Quantity.Parse("72 km/h");
        Assert.Equal(R(20), v.In("m/s"));
        Assert.Equal(R(20), v.ToSI().Value);
        Assert.Equal("m/s", v.ToSI().Unit.Symbol);
    }

    [Fact]
    public void Parse_reads_exact_decimals_and_fractions()
    {
        Assert.Equal(R(981, 100), Quantity.Parse("9.81 m/s^2").Value);
        Assert.Equal(R(1500), Quantity.ParseExactNumber("1.5e3"));
        Assert.Equal(R(-1, 4), Quantity.ParseExactNumber("-2.5e-1"));
        Assert.Equal(R(1, 3), Quantity.Parse("1/3 kg").Value);
        Assert.True(Quantity.Parse("5 /s").Unit.IsEquivalentTo(PhysicalUnit.Hertz));
        Assert.Equal(PhysicalUnit.One, Quantity.Parse("0.5").Unit);
        Assert.False(Quantity.TryParse("m/s", out _));
    }

    [Fact]
    public void Addition_converts_to_the_left_unit()
    {
        // 1 m + 50 cm = 1.5 m; 50 cm + 1 m = 150 cm
        var a = new Quantity(1, "m");
        var b = new Quantity(50, "cm");
        Assert.Equal(new Quantity(R(3, 2), PhysicalUnit.Meter), a + b);
        Assert.Equal(R(150), (b + a).Value);
        Assert.Equal(R(1, 2), (a - b).Value);
    }

    [Fact]
    public void Adding_different_dimensions_throws()
    {
        Assert.Throws<DimensionalAnalysisException>(() => new Quantity(1, "m") + new Quantity(1, "s"));
        Assert.Throws<DimensionalAnalysisException>(() => new Quantity(1, "m") < new Quantity(1, "kg"));
    }

    [Fact]
    public void Products_combine_units()
    {
        // 3 N * 2 m = 6 N m = 6 J
        var w = new Quantity(3, "N") * new Quantity(2, "m");
        Assert.Equal("N·m", w.Unit.Symbol);
        Assert.True(w.IsEquivalentTo(new Quantity(6, PhysicalUnit.Joule)));
        // 100 W for 2 h = 200 Wh = 0.2 kWh
        var e = new Quantity(100, "W") * new Quantity(2, "h");
        Assert.Equal(R(1, 5), e.In("kWh"));
        // 10 m / 4 s = 5/2 m/s
        Assert.Equal(R(5, 2), (new Quantity(10, "m") / new Quantity(4, "s")).In("m/s"));
    }

    [Fact]
    public void Composed_symbols_merge_equal_units()
    {
        PhysicalUnit U(string s) => PhysicalUnit.Parse(s);
        // equal symbols add their exponents; order of first appearance, numerator / denominator
        Assert.Equal("m·kg/s", (U("m") / U("s") * U("kg")).Symbol);
        Assert.Equal("m^2", (U("m") * U("m")).Symbol);
        Assert.Equal("m", (U("m") / U("s") * U("s")).Symbol);
        Assert.Equal("m/s^2", (U("m") / U("s") / U("s")).Symbol);
        Assert.Equal("1/s", (U("m") / U("m") / U("s")).Symbol);
        Assert.Equal("1", (U("m") / U("s") * (U("s") / U("m"))).Symbol);
        Assert.Equal("km/(h·A)", (U("km") / U("h") / U("A")).Symbol);
        Assert.Equal("m^3", ((U("m") * U("m")).Pow(3) / U("m") / U("m") / U("m")).Symbol);
        // different symbols of one dimension stay apart (N·m is not renamed J), and the factors are unchanged
        Assert.Equal("N·m", (U("N") * U("m")).Symbol);
        var u = U("km") / U("h") * U("h");
        Assert.Equal("km", u.Symbol);
        Assert.Equal(R(1000), u.Factor);
    }

    [Fact]
    public void Roots_divide_dimension_exponents()
    {
        // sqrt(16 m^2/s^2) = 4 m/s exactly
        var v = new Quantity(16, "m^2/s^2").Sqrt();
        Assert.Equal(R(4), v.Value);
        Assert.Equal(Dimensions.SpeedDimension, v.Dimensions);
        // sqrt(2 m^2): 1.41421356237... (error below 1e-20 at 30 digits)
        var d = new Quantity(2, "m^2").Sqrt();
        Assert.True(Rational.Abs(d.Value * d.Value - 2) < R(1, 10_000_000) * R(1, 10_000_000) * R(1, 1_000_000));
        // sqrt(4 m) = 2 m^(1/2): the exponent becomes the fraction 1/2
        var h = new Quantity(4, "m").Sqrt();
        Assert.Equal(R(2), h.Value);
        Assert.Equal(new Dimensions { Length = R(1, 2) }, h.Dimensions);
        Assert.Equal("m^(1/2)", h.Unit.Symbol);
    }

    [Fact]
    public void Comparison_by_SI_value()
    {
        // 1 mi = 1609.344 m > 1 km
        Assert.True(new Quantity(1, "mi") > new Quantity(1, "km"));
        Assert.True(new Quantity(1000, "m").IsEquivalentTo(new Quantity(1, "km")));
    }

    [Fact]
    public void Pound_force_in_newton()
    {
        // 1 lbf = 0.45359237 * 9.80665 N = 4.4482216152605 N (both factors exact by definition)
        Assert.Equal(R(44482216152605, 10_000_000_000_000), new Quantity(1, "lbf").In("N"));
    }

    [Fact]
    public void Dimensionless_ratio_to_number()
    {
        // 5 km / 250 m = 20; 25 % = 1/4
        Assert.Equal(R(20), (new Quantity(5, "km") / new Quantity(250, "m")).ToNumber());
        Assert.Equal(R(1, 4), new Quantity(25, "%").ToNumber());
        Assert.Throws<DimensionalAnalysisException>(() => new Quantity(1, "m").ToNumber());
    }

    [Fact]
    public void Conversion_reports_steps()
    {
        var s = Steps.Capture(() => new Quantity(72, "km/h").ConvertTo("m/s"));
        Assert.Equal(R(20), s.Value.Value);
        Assert.Equal(3, s.Steps.Count);
        Assert.Contains("multiply by the conversion factor", s.Steps.Select(x => x.Rule));
    }
}

public class BuckinghamPiTests
{
    private static readonly Dimensions Density = new() { Mass = 1, Length = -3 };
    private static readonly Dimensions Viscosity = new() { Mass = 1, Length = -1, Time = -1 };

    [Fact]
    public void Pipe_flow_gives_the_reciprocal_Reynolds_number()
    {
        // rho^a v^b D^c mu^1 dimensionless: M: a + 1 = 0, T: -b - 1 = 0, L: -3a + b + c - 1 = 0
        // => a = b = c = -1, pi = mu / (rho v D) = 1/Re
        var r = DimensionalAnalysis.BuckinghamPi(
            ("rho", Density), ("v", Dimensions.SpeedDimension), ("D", Dimensions.LengthDimension), ("mu", Viscosity));
        Assert.Equal(3, r.Rank);
        Assert.Equal(["rho", "v", "D"], r.RepeatingVariables);
        var pi = Assert.Single(r.Groups);
        Assert.Equal([-1, -1, -1, 1], pi.Exponents);
        Assert.Equal(@"\frac{mu}{rho\,v\,D}", pi.ToLatex());
    }

    [Fact]
    public void Pendulum_period_group_is_scaled_to_integers()
    {
        // L^a g^b m^c T^1: M: c = 0, T: -2b + 1 = 0 => b = 1/2, L: a + b = 0 => a = -1/2; times 2: g T^2 / L
        var vars = new DimensionalVariable[]
        {
            ("L", Dimensions.LengthDimension), ("g", Dimensions.AccelerationDimension),
            ("m", Dimensions.MassDimension), ("T", Dimensions.TimeDimension)
        };
        var r = DimensionalAnalysis.BuckinghamPi(vars);
        var pi = Assert.Single(r.Groups);
        Assert.Equal([-1, 1, 0, 2], pi.Exponents);
        Assert.True(DimensionalAnalysis.DimensionOf(pi, vars).IsDimensionless);
        // the mass cannot appear in any group: it is the only variable with dimension M
        Assert.Equal(0, pi.ExponentOf("m"));
    }

    [Fact]
    public void Drag_force_has_two_groups()
    {
        // n = 5 variables, rank 3 => 2 groups: F/(rho v^2 D^2) and mu/(rho v D)
        // F: M: a + 1 = 0, T: -b - 2 = 0, L: 3 - 2 + c + 1 = 0 => (a, b, c) = (-1, -2, -2)
        var vars = new DimensionalVariable[]
        {
            ("rho", Density), ("v", Dimensions.SpeedDimension), ("D", Dimensions.LengthDimension),
            ("F", Dimensions.ForceDimension), ("mu", Viscosity)
        };
        var s = Steps.Capture(() => DimensionalAnalysis.BuckinghamPi(vars));
        Assert.Equal(2, s.Value.Groups.Count);
        Assert.Equal([-1, -2, -2, 1, 0], s.Value.Groups[0].Exponents);
        Assert.Equal([-1, -1, -1, 0, 1], s.Value.Groups[1].Exponents);
        Assert.All(s.Value.Groups, g => Assert.True(DimensionalAnalysis.DimensionOf(g, vars).IsDimensionless));
        Assert.Contains(s.Steps, x => x.Rule == "dimension matrix");
        Assert.Equal(4, s.Steps.Count); // matrix, rank, two groups
    }

    [Fact]
    public void Dimensionless_inputs_are_their_own_groups()
    {
        // an angle (dimensionless) forms a group alone; a single length forms none
        var r = DimensionalAnalysis.BuckinghamPi(("x", Dimensions.LengthDimension), ("theta", Dimensions.Dimensionless));
        Assert.Equal(1, r.Rank);
        Assert.Equal([0, 1], Assert.Single(r.Groups).Exponents);
    }
}

public class AllQuantitiesAreDimensionalTests
{
    [Fact]
    public void Every_quantity_struct_implements_IDimensional()
    {
        var types = typeof(Length<>).Assembly.GetTypes()
            .Where(t => t.Namespace == "AxiomSharp.Units.Quantities" && t.IsValueType && t.IsGenericTypeDefinition)
            .ToList();
        Assert.True(types.Count >= 18);
        Assert.All(types, t => Assert.Contains(typeof(IDimensional), t.GetInterfaces()));
    }

    [Fact]
    public void Dimensions_of_derived_quantities()
    {
        Assert.Equal(Dimensions.ElectricChargeDimension, ElectricCharge<double>.FromCoulombs(1).GetDimensions());
        Assert.Equal(new Dimensions { Length = 3, Time = -1 }, VolumetricFlowRate<double>.FromCubicMetersPerSecond(1).GetDimensions());
        Assert.Equal(Dimensions.TimeDimension, Duration<double>.FromSeconds(1).GetDimensions());
        Assert.Equal(Dimensions.ForceDimension, Force<double>.FromNewtons(1).GetDimensions());
        Assert.Equal(Dimensions.TemperatureDimension, Temperature<double>.FromKelvin(1).GetDimensions());
        // the dimension of a typed quantity agrees with the parsed SI unit
        Assert.Equal(PhysicalUnit.Parse("V").Dimensions, ElectricPotential<double>.FromVolts(1).GetDimensions());
    }
}

public class TemperatureIntervalTests
{
    private static Rational R(long n, long d = 1) => new(n, d);

    [Fact]
    public void Difference_of_temperatures_has_no_offset()
    {
        // 30 °C - 20 °C = 10 K = 10 °C difference = 18 °F difference (10 * 9/5)
        var d = Temperature<Rational>.FromCelsius(30).DifferenceFrom(Temperature<Rational>.FromCelsius(20));
        Assert.Equal(R(10), d.Value);
        Assert.Equal(R(10), d.Kelvins);
        Assert.Equal(R(18), d.As(TemperatureUnit.Fahrenheit));
    }

    [Fact]
    public void Shifting_a_temperature_keeps_its_unit()
    {
        // 20 °C + 18 °F difference = 20 °C + 10 K = 30 °C
        var t = Temperature<Rational>.FromCelsius(20) + TemperatureInterval<Rational>.FromDegreesFahrenheit(18);
        Assert.Equal(TemperatureUnit.Celsius, t.Unit);
        Assert.Equal(R(30), t.Value);
        // 68 °F - 10 K = 68 °F - 18 °F = 50 °F
        var u = Temperature<Rational>.FromFahrenheit(68) - TemperatureInterval<Rational>.FromKelvins(10);
        Assert.Equal(R(50), u.Value);
    }
}
