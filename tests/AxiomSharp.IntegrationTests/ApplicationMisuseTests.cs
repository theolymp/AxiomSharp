using AxiomSharp.Physics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomSharp.IntegrationTests;

/// <summary>Mistakes with flows, states, gases and transistors that the compiler refuses.</summary>
public class ApplicationMisuseTests
{
    [Theory]
    // a length is no volume flow, a speed no radius
    [InlineData("PotentialFlow.Source(2.Meters())", "CS1503")]
    [InlineData("PotentialFlow.Cylinder(1.MetersPerSecond(), 1.Seconds())", "CS1503")]
    [InlineData("QuantumGas.CondensationTemperature(1.Meters(), 1)", "CS1503")]
    // an operating point belongs to a transistor, regions of the two kinds differ
    [InlineData("circuit.OperatingPoint(resistor)", "CS1503")]
    [InlineData("circuit.Check(mosfet, BipolarRegion.Active)", "CS1503")]
    // quantum numbers are no plain numbers
    [InlineData("new HydrogenState(1)", "CS1503")]
    [InlineData("circuit.OperatingPoint(mosfet).DrainCurrent", null)]
    [InlineData("PotentialFlow.Cylinder(1.MetersPerSecond(), 1.Meters())", null)]
    public void WhatCompiles(string expression, string? error)
    {
        var code = $$"""
            using AxiomSharp.Circuits;
            using AxiomSharp.Physics;
            using AxiomSharp.Quantum;
            using AxiomSharp.Units.Quantities;
            static class Sample
            {
                static object Run(Circuit circuit, MosfetPart mosfet, TwoTerminal resistor) => {{expression}};
            }
            """;
        var loaded = new[]
        {
            typeof(PotentialFlow), typeof(AxiomSharp.Core.Expressions.Expression), typeof(AxiomSharp.Units.Quantities.Mass<>),
            typeof(AxiomSharp.Circuits.Circuit), typeof(AxiomSharp.Quantum.HydrogenState),
        }.Select(t => t.Assembly.Location);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Union(loaded)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

        Assert.Equal(error is null ? [] : [error], errors.Select(d => d.Id).Distinct());
    }
}
