using AxiomSharp.Statistics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomSharp.IntegrationTests;

/// <summary>Mistakes with measured values and curve fits that the compiler refuses.</summary>
public class MeasurementMisuseTests
{
    [Theory]
    // variables and parameters are objects, not names
    [InlineData("CurveFit.Of(a * x, x, [\"a\"], data)", "CS0029")]
    [InlineData("fit[\"a\"]", "CS1503")]
    // a tolerance states its distribution
    [InlineData("Measured.Within(1, 2)", "CS1501")]
    // a measured value is not silently a number
    [InlineData("x + Measured.Of(1, 2)", "CS0019")]
    [InlineData("CurveFit.Of(a * x, x, [a], data).Value(a)", null)]
    [InlineData("x.Is(Measured.Of(1, 2))", null)]
    public void WhatCompiles(string expression, string? error)
    {
        var code = $$"""
            using AxiomSharp.Core.Expressions;
            using AxiomSharp.Statistics;
            static class Sample
            {
                static object Run(VariableExpression x, VariableExpression a, FitData data, CurveFitResult fit) => {{expression}};
            }
            """;
        var loaded = new[] { typeof(Measured), typeof(AxiomSharp.Core.Expressions.Expression), typeof(AxiomSharp.Units.Core.Quantity) }
            .Select(t => t.Assembly.Location);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Union(loaded)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

        Assert.Equal(error is null ? [] : [error], errors.Select(d => d.Id).Distinct());
    }
}
