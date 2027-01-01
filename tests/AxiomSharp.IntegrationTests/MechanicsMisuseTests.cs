using AxiomSharp.Physics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomSharp.IntegrationTests;

/// <summary>Mistakes with units and coordinate objects that the compiler refuses.</summary>
public class MechanicsMisuseTests
{
    [Theory]
    // a length is no mass, and no duration
    [InlineData("new PointMass(2.Meters(), a)", "CS1503")]
    [InlineData("system.Simulate(2.Meters())", "CS0315")]
    // results and start values are read by object, not by name
    [InlineData("run[\"a\"]", "CS1503")]
    [InlineData("run.Start((\"a\", 1.0))", "CS1503")]
    [InlineData("system.Momentum(\"a\")", "CS1503")]
    [InlineData("new PointMass(2.Kilograms(), a)", null)]
    [InlineData("system.Simulate(2.Milliseconds()).Start((a, 1.0))[a]", null)]
    public void WhatCompiles(string expression, string? error)
    {
        var code = $$"""
            using AxiomSharp.Core.Expressions;
            using AxiomSharp.Physics;
            using AxiomSharp.Units.Quantities;
            static class Sample
            {
                static object Run(VariableExpression a, MechanicalSystem system, MechanicalSimulator<double> run) => {{expression}};
            }
            """;
        var loaded = new[] { typeof(PointMass), typeof(AxiomSharp.Core.Expressions.Expression), typeof(AxiomSharp.Units.Quantities.Mass<>) }
            .Select(t => t.Assembly.Location);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Union(loaded)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

        Assert.Equal(error is null ? [] : [error], errors.Select(d => d.Id).Distinct());
    }
}
