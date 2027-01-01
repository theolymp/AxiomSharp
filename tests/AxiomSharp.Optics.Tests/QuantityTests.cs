using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using static AxiomSharp.Optics.Tests.TestValues;

namespace AxiomSharp.Optics.Tests;

public class QuantityTests
{
    private static void Same(Expression expected, Expression actual) =>
        Assert.Equal(expected.Simplify().ToString(), actual.Simplify().ToString());

    [Fact]
    public void Millimetres_AreExact()
    {
        // 1/b = 1/f - 1/g = 1/0.1 - 1/0.3 = 20/3 per metre, so b = 3/20 m = 150 mm; magnification -b/g = -1/2
        var image = Lens.Image(100.Millimeters(), 300.Millimeters());

        Assert.Equal("3/20 m", image.Distance.ToString());
        Assert.Equal("-1/2", image.Magnification.ToString());
        Assert.Equal(R(3, 20), image.Distance.ToQuantity().Value);
    }

    [Fact]
    public void PlainNumbers_GiveWhatTheyGaveBefore()
    {
        // 1/10 - 1/30 = 1/15
        Expression f = 10, g = 30;
        var image = Lens.Image(f, g);

        Assert.Equal("15 m", image.Distance.ToString());
        Same(15, image.Distance);
        Same(image.Distance, Lens.Image(10, 30).Distance);
        Same(image.Distance, Lens.Image(10.0, 30.0m).Distance);
        Same(image.Distance, Lens.Image(10.Meters(), 30.Meters()).Distance);
        Same(E(1, 4), new Grating(E(2, 1_000_000)).Sine(1, E(5, 10_000_000)));
    }

    [Fact]
    public void Nanometres_AndMicrometres_AreExact()
    {
        // m λ / d = 500 nm / 2 µm = 1/4
        var grating = new Grating(2.Micrometers());
        Same(E(1, 4), grating.Sine(1, 500.Nanometers()));
        Same(E(1, 4), grating.Sine(1, new Rational(500).Nanometers()));
        Same(E(1, 4), grating.Sine(1, 500m.Nanometers()));
        Same(E(1, 4), grating.Sine(1, 500.0.Nanometers()));

        // first minimum of a 1 µm slit at 500 nm: sin θ = 1/2
        var minimum = Diffraction.SingleSlitMinimum(1, 1.Micrometers(), 500.Nanometers());
        Same(Fn.Pi / 6, minimum);
        Assert.Equal(R(30), minimum.ToQuantity().Value);
        Assert.EndsWith(" rad", minimum.ToString(), StringComparison.Ordinal);

        // λ²/(2 n d) = (5·10⁻⁷)² / 10⁻² = 1/40 000 000 000 m
        Same(E(1, 40_000_000_000), FabryPerot.WavelengthSpacing(500.Nanometers(), 1, 5.Millimeters()));

        // c/(2 n d) = 299 792 458 / 0.01 Hz
        Assert.Equal(R(29_979_245_800), FabryPerot.FrequencySpacing(5.Millimeters(), R(1)).Value);

        // Rayleigh range π w₀²/λ = π · 10⁻⁶ / (5·10⁻⁷) = 2π m
        Same(2 * Fn.Pi, GaussianBeam.FromWaist(1.Millimeters(), 500.Nanometers()).RayleighRange);
    }

    [Fact]
    public void Degrees_AreExact()
    {
        Assert.Equal(JonesVector.Linear((Expression)(Fn.Pi / 4)).X.ToString(), JonesVector.Linear(45.Degrees()).X.ToString());

        // n₁ sin 45° = √2 sin θ₂ gives sin θ₂ = 1/2
        Close(Math.PI / 6, Refraction.Angle(1, Expression.Sqrt(2), 45.Degrees()));
        Assert.Equal(R(30), Refraction.Angle(1, 2, 90.Degrees()).ToQuantity().Value);

        // equilateral prism of n = √2: minimum deviation 2 asin(n sin 30°) - 60° = 30°
        var deviation = Prism.MinimumDeviation(Expression.Sqrt(2), 60.Degrees());
        Same(Fn.Pi / 6, deviation);
        Same(Expression.Sqrt(2), Prism.Index(60.Degrees(), deviation));
    }

    [Fact]
    public void DispersionIndex_ConvertsIntoTheUnitOfTheCoefficients()
    {
        var glass = Dispersion.Cauchy(E(3, 2), E(1, 250));

        // 3/2 + (1/250)/(1/2)² = 1.516
        Same(E(379, 250), glass.Index(500.Nanometers(), PhysicalUnit.Parse("um")));
    }

    [Fact]
    public void Results_WorkWithLettersAndOperators()
    {
        var x = Var.New();
        var path = Lens.Combined(10, 10, x);

        // thin lenses: f = f₁ f₂ / (f₁ + f₂ - d), d = 5 gives 100/15 = 20/3
        Assert.Equal(R(20, 3), path.Evaluate(x.Is(5)));
        Assert.Throws<InvalidOperationException>(() => path.ToQuantity());

        var distance = Lens.Image(10, 30).Distance;
        Same(5, distance - 10);
        Same(25, 10 + distance);
        Same(30, distance * 2);
        Same(2, 30 / distance);
        Same(1, distance / distance);
        Assert.Equal(@"15\,\mathrm{m}", distance.ToLatex());

        // a result is a parameter again: a lens of focal length 15 m
        Same(30, Lens.Image(distance, 30).Distance);
    }

    [Fact]
    public void WrongAndMissingValues_AreRefused()
    {
        var time = new Quantity(2, PhysicalUnit.Parse("s"));
        Assert.Throws<ArgumentException>(() => RayMatrix.Free(time));
        Assert.Throws<ArgumentException>(() => Lens.Image(time, time));
        Assert.Throws<ArgumentException>(() => Lens.Image(new Quantity(10, PhysicalUnit.Meter), time));

        Assert.Equal("distance", Assert.Throws<ArgumentNullException>(() => RayMatrix.Free(default)).ParamName);
        Assert.Equal("angle", Assert.Throws<ArgumentNullException>(() => JonesVector.Linear((Expression)null!)).ParamName);
        Assert.Equal("wavelength", Assert.Throws<ArgumentNullException>(() => new Grating(1).Sine(1, default)).ParamName);
        Assert.Throws<ArgumentNullException>(() => new SiResult<Length>(null!));
    }

    [Theory]
    [InlineData("Lens.Image(10.Meters(), 30.Millimeters())", null)]
    [InlineData("Lens.Image(x, 3)", null)]
    [InlineData("Lens.FocalLength(2, 100.Millimeters(), null)", null)]
    [InlineData("new Resonator(1, null, 2.Meters())", null)]
    [InlineData("new Grating(2.Micrometers()).Angle(1, 500.Nanometers(), 30.Degrees())", null)]
    [InlineData("RayMatrix.Free(Lens.Combined(1, 2, 3))", null)]
    [InlineData("RayMatrix.Free(2.Seconds())", "CS1503")]
    [InlineData("JonesVector.Linear(2.Meters())", "CS1503")]
    [InlineData("RayMatrix.Free(Refraction.BrewsterAngle(1, 2))", "CS1503")]
    [InlineData("RayMatrix.Free(\"5 cm\")", "CS1503")]
    public void WhatCompiles(string expression, string? error)
    {
        var code = $$"""
            using AxiomSharp.Core.Expressions;
            using AxiomSharp.Optics;
            using AxiomSharp.Units.Quantities;
            static class Sample
            {
                static object Run(VariableExpression x) => {{expression}};
            }
            """;
        var loaded = new[] { typeof(Lens), typeof(Expression), typeof(Si<>) }.Select(t => t.Assembly.Location);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Union(loaded)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

        Assert.Equal(error is null ? [] : [error], errors.Select(d => d.Id).Distinct());
    }

    [Fact]
    public void ResultsAddQuantitiesNumbersAndLetters()
    {
        var distance = Lens.Image(100.Millimeters(), 300.Millimeters()).Distance;   // 1/(10 - 10/3) = 3/20 m

        Assert.Equal(new Rational(31, 200), (distance + 5.Millimeters()).Evaluate());
        Assert.Equal(new Rational(31, 200), (5.Millimeters() + distance).Evaluate());
        Assert.Equal(new Rational(29, 200), (distance - 5.Millimeters()).Evaluate());
        Assert.Equal(new Rational(-29, 200), (5.Millimeters() - distance).Evaluate());
        Assert.Equal(new Rational(23, 20), (distance + 1).Evaluate());
        Assert.Equal(new Rational(17, 20), (1 - distance).Evaluate());
        Assert.Equal(new Rational(3, 10), (distance + distance).Evaluate());
        Assert.Equal(Rational.One, (distance / distance).Evaluate());
        Expression x = Expression.Variable("x");
        Assert.Equal(new Rational(43, 20), (distance + x).Evaluate(("x", 2)));
    }

    [Fact]
    public void AResultPerLengthConvertsToAQuantity()
    {
        // the sine is λ/d = 3/5, so the cosine is 4/5 and m/(d cos) = 5/4 rad/m
        var dispersion = new Grating(1.Meters()).AngularDispersion(1, new Rational(3, 5));

        Assert.Equal(new Rational(5, 4), dispersion.ToQuantity().Value);
    }
}
