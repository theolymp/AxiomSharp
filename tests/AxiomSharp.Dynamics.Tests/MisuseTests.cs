using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomSharp.Dynamics.Tests;

public class MisuseTests
{
    [Theory]
    [InlineData("new DynamicalSystem((x, -x))", null)]
    [InlineData("new DynamicalSystem((\"x\", -x))", "CS1503")]
    [InlineData("new DynamicalSystem((2 * x, -x))", "CS1503")]
    [InlineData("new DynamicalSystem((x, -x))[\"x\"]", "CS1503")]
    [InlineData("new DynamicalSystem((x, -x)).FixedPoints().Points[0] with { }", "CS8858")]
    public void WhatCompiles(string expression, string? error)
    {
        var code = $$"""
            using AxiomSharp.Core.Expressions;
            using AxiomSharp.Dynamics;
            static class Sample
            {
                static object Run(VariableExpression x) => {{expression}};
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
    public void SineFamiliesDoNotTakeTheNameOfAParameter()
    {
        var x = Var.New();
        var k = Var.New(Domain.PositiveReals);
        var family = Assert.Single(new DynamicalSystem((x, k * Fn.Sin(x))).FixedPoints().Families);

        Assert.Equal("k_2", Assert.Single(family.Parameters).Name);

        // k cos(j pi) = (-1)^j k
        Assert.Equal(FixedPointStability.Unstable, family.At(0).Stability);
        Assert.Equal(FixedPointStability.AsymptoticallyStable, family.At(1).Stability);
    }
}
