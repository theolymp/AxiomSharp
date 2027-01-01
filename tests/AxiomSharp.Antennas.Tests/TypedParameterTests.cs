using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Antennas.Tests;

/// <summary>Parameters that carry their unit give exactly the values of the numbers in SI units.</summary>
public class TypedParameterTests
{
    private static readonly Rational Half = new(1, 2);
    private static Expression Q(long n, long d = 1) => Expression.Constant(new Rational(n, d));

    [Fact]
    public void LengthsAreCountedInWavelengths()
    {
        // 0.75 m / 1.5 m = 1/2; c / 149896229 Hz = 2 m, so 1 m is half a wavelength
        Assert.Equal(Q(1, 2), Antenna.Dipole(75.Centimeters(), wavelength: 1.5.Meters()).Size);
        Assert.Equal(Q(1, 2), Antenna.Dipole(1.Meters(), frequency: 149896229.Hertz()).Size);
        Assert.Equal(Antenna.Hertzian(Q(1, 100)), Antenna.Hertzian(2.Centimeters(), wavelength: 2.Meters()));
        Assert.Equal(Antenna.ShortDipole(Q(1, 20)), Antenna.ShortDipole(10.Centimeters(), wavelength: 2.Meters()));
        Assert.Equal(Antenna.SmallLoop(Q(1, 10)), Antenna.SmallLoop(20.Centimeters(), wavelength: 2.Meters()));
        Assert.Equal(Antenna.Monopole(Q(1, 4)), Antenna.Monopole(50.Centimeters(), wavelength: 2.Meters()));
        Assert.Equal(Antenna.Monopole(Q(1, 4)), Antenna.Monopole(50.Centimeters(), frequency: 149896229.Hertz()));
    }

    [Fact]
    public void AnglesAndImpedancesCarryUnits()
    {
        var dipole = Antenna.HalfWaveDipole;
        Assert.Equal(dipole.Pattern((Expression.Pi / 2).Simplify()), dipole.Pattern(90.Degrees()));
        Assert.Equal(dipole.InputResistance(), dipole.InMedium(Antenna.VacuumImpedance.Value).InputResistance());
        Assert.Throws<ArgumentOutOfRangeException>(() => dipole.InMedium(0.Ohms()));
        var fromFrequency = Antenna.Dipole(1.Meters(), frequency: 149896229.Hertz());
        var error = Assert.Throws<InvalidOperationException>(() => fromFrequency.InMedium(188.Ohms()));
        Assert.Contains("wavelength in the medium", error.Message);
    }

    [Fact]
    public void ArraysTakeSpacingsWithUnits()
    {
        var a = LinearArray.Uniform(4, Q(1, 2));
        var b = LinearArray.Uniform(4, 1.Meters(), wavelength: 2.Meters());
        var c = LinearArray.Uniform(4, 1.Meters(), frequency: 149896229.Hertz());
        Assert.Equal(a.Factor((Expression.Pi / 3).Simplify()), b.Factor(60.Degrees()));
        Assert.Equal(b.Factor(60.Degrees()), c.Factor(60.Degrees()));
        Assert.Equal(LinearArray.Binomial(3, Q(1, 2)).Factor(1.Radians()), LinearArray.Binomial(3, 1.Meters(), 2.Meters()).Factor(1.Radians()));
        Assert.Equal(LinearArray.Chebyshev(4, Q(1, 2), 10).Factor(1.Radians()),
            LinearArray.Chebyshev(4, 1.Meters(), wavelength: 2.Meters(), 10).Factor(1.Radians()));
        Assert.Equal(a.WithPhases(Q(0), Q(1, 4), Q(1, 2), Q(3, 4)).Factor(1.Radians()),
            a.WithPhases(0.Degrees(), 90.Degrees(), 180.Degrees(), 270.Degrees()).Factor(1.Radians()));
    }

    [Fact]
    public void WireModelTakesMetresAndVolts()
    {
        var plain = new ParallelWire(Half, new Rational(1, 1000)) { Voltage = 2 };
        var typed = ParallelWire.Of(1.Meters(), 2.Millimeters(), wavelength: 2.Meters()).Driven(2.Volts());
        Assert.Equal(plain, typed);
        Assert.Equal(plain with { X = Half }, typed.At(1.Meters(), 0.Meters(), 0.Meters(), wavelength: 2.Meters()));
    }

    [Fact]
    public void RadioLinkRefusesAnAngularFrequency()
    {
        Assert.Throws<ArgumentException>(() => RadioLink.WavelengthOf(new Quantity(5, PhysicalUnit.Parse("rad/s"))));
        Assert.Equal(RadioLink.WavelengthOf(1.Gigahertz()), RadioLink.WavelengthOf(1000.Megahertz()));
    }

    [Theory]
    [InlineData("Antenna.Dipole(75)", null)]
    [InlineData("Antenna.Dipole(new AxiomSharp.Core.NumberSystems.Rational(1, 2))", null)]
    [InlineData("Antenna.Dipole(75.Centimeters(), 1.5.Meters())", null)]
    [InlineData("Antenna.Dipole(75.Centimeters(), frequency: 100.Megahertz())", null)]
    [InlineData("Antenna.Dipole(75.Centimeters())", "CS1503")]
    [InlineData("Antenna.Dipole(75, 1.5.Meters())", "CS1503")]
    [InlineData("Antenna.Dipole(75.Centimeters(), 2.Seconds())", "CS1503")]
    [InlineData("Antenna.HalfWaveDipole.InMedium(2.Volts())", "CS1503")]
    [InlineData("Antenna.HalfWaveDipole.Pattern(2.Meters())", "CS1503")]
    public void WhatCompiles(string expression, string? error) => Compiles(expression, error);

    private static void Compiles(string expression, string? error)
    {
        var code = $$"""
            using AxiomSharp.Antennas;
            using AxiomSharp.Units.Quantities;
            static class Sample
            {
                static object Run() => {{expression}};
            }
            """;
        var loaded = new[] { typeof(Antenna), typeof(AxiomSharp.Core.Expressions.Expression), typeof(AxiomSharp.Units.Quantities.Si<>) }.Select(t => t.Assembly.Location);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Union(loaded)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

        Assert.True(error is null ? errors.Count == 0 : errors.Any(d => d.Id == error), string.Join(" | ", errors));
    }
}
