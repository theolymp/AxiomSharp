using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomSharp.Earth.Tests;

public class MisuseTests
{
    [Theory]
    [InlineData("new GeodeticPoint(48.Degrees(), 11.Degrees(), 500.Meters())", null)]
    [InlineData("new GeodeticPoint(48.Meters(), 11.Degrees())", "CS1503")]
    [InlineData("new GeodeticPoint(48.Degrees(), 11.Degrees(), 5.Degrees())", "CS1503")]
    [InlineData("new GeodeticPoint(\"48\", \"11\")", "CS1503")]
    [InlineData("new AtmosphereLayer(1, 1, 5.Meters(), 1)", "CS1503")]
    [InlineData("WaterWave.FromLength(5.Degrees(), 1)", "CS1503")]
    [InlineData("Ellipsoid.Sphere(5.Degrees())", "CS1503")]
    [InlineData("Ellipsoid.Wgs84.Destination(new(0, 0), 90.Degrees(), 5.Degrees())", "CS1503")]
    [InlineData("SeismicLayer.Of(30.Seconds(), 3000, 1800)", "CS1503")]
    [InlineData("Epicentre.DistanceFromDelay(5.Meters(), 6000, 3500)", "CS1503")]
    [InlineData("GeographicSystem.Wgs84.At(48.Degrees(), 11.Degrees()).To(ProjectedSystem.WebMercator)", null)]
    [InlineData("GeographicSystem.Wgs84.At(48.Meters(), 11.Degrees())", "CS1503")]
    [InlineData("GeographicSystem.Wgs84.At(0, 0).To(\"EPSG:3857\")", "CS1503")]
    [InlineData("GeographicSystem.Wgs84.At(0, 0).To(ProjectedSystem.WebMercator, default(TimeDependentHelmert)!)", "CS1503")]
    [InlineData("new LocalFrame(new GeodeticPoint(0, 0))", "CS1503")]
    [InlineData("MgrsSquare.At(GeographicSystem.Wgs84.At(0, 0), 5)", "CS1503")]
    [InlineData("SexagesimalAngle.Format(5.Meters(), AngleNotation.DecimalDegrees, AngleAxis.Latitude, 2)", "CS1503")]
    [InlineData("GeohashCell.At(new(0, 0), \"9\")", "CS1503")]
    public void WhatCompiles(string expression, string? error)
    {
        var code = $$"""
            using AxiomSharp.Earth;
            using AxiomSharp.Units.Quantities;
            static class Sample
            {
                static object Run() => {{expression}};
            }
            """;
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.Id).Distinct();

        Assert.Equal(error is null ? [] : [error], errors);
    }

    [Fact]
    public void RightAnglesInDegreesAreThePoles()
    {
        var north = new GeodeticPoint(90.Degrees(), 180.Degrees());
        var south = new GeodeticPoint(-90.Degrees(), -180.Degrees());
        var path = Ellipsoid.Wgs84.Geodesic(south, north, 12);

        // every meridian joins the poles; the length is twice the meridian quadrant
        Assert.Equal(GeodesicStatus.Several, path.Status);
        Assert.Equal(2 * Ellipsoid.Wgs84.MeridianArc(north.Latitude, 12).Evaluate(20).ToDouble(),
            path.Distance!.Evaluate(20).ToDouble(), 1e-8);
    }
}
