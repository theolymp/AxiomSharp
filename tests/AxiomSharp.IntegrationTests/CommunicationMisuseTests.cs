using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Statistics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomSharp.IntegrationTests;

/// <summary>Mistakes with codes, ratios and units that the compiler refuses.</summary>
public class CommunicationMisuseTests
{
    [Theory]
    // a plain number does not say whether a ratio is per bit or per symbol, linear or in decibels
    [InlineData("qam.BitErrorRate(10)", "CS1503")]
    // generators are polynomials or delays, not text
    [InlineData("ConvolutionalCode.Of(\"1+D\")", "CS1503")]
    // power, bandwidth and temperature cannot be exchanged
    [InlineData("LinkBudget.Of(290.Kelvin(), 1.Megahertz(), 1.Watts())", "CS1503")]
    [InlineData("new RaisedCosine(1.Megahertz(), 0)", "CS1503")]
    [InlineData("LinkBudget.Of(1.Watts(), 1.Megahertz(), 290.Kelvin())", null)]
    [InlineData("qam.BitErrorRate(SignalToNoise.PerBit(10))", null)]
    public void WhatCompiles(string expression, string? error)
    {
        var code = $$"""
            using AxiomSharp.AlgebraicStructures;
            using AxiomSharp.Statistics;
            using AxiomSharp.Units.Quantities;
            static class Sample
            {
                static object Run(ConvolutionalCode code, Constellation qam) => {{expression}};
            }
            """;
        var loaded = new[] { typeof(Constellation), typeof(ConvolutionalCode), typeof(AxiomSharp.Core.Expressions.Expression), typeof(AxiomSharp.Units.Quantities.Mass<>), typeof(AxiomSharp.Physics.PhysicalConstants) }
            .Select(t => t.Assembly.Location);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Union(loaded)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

        Assert.Equal(error is null ? [] : [error], errors.Select(d => d.Id).Distinct());
    }
}
