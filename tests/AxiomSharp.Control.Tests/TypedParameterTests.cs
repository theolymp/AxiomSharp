using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomSharp.Control.Tests;

/// <summary>Times and frequencies that carry their unit give exactly the values of the numbers in s and rad/s.</summary>
public class TypedParameterTests
{
    private static readonly Rational Tenth = new(1, 10);
    private static readonly TransferFunction G = TransferFunction.Of([1], [1, 1]);

    [Fact]
    public void SampleAndDeadTimesTakeUnits()
    {
        Assert.Equal(G.Tustin(Tenth), G.Tustin(100.Milliseconds()));
        Assert.Equal(G.ZeroOrderHold(Tenth, 20), G.ZeroOrderHold(100.Milliseconds(), 20));
        Assert.Equal(TransferFunction.PadeDelay(2, 1), TransferFunction.PadeDelay(2.Seconds(), 1));
        Assert.Equal(G.WithDelay(Tenth).Delay, G.WithDelay(100.Milliseconds()).Delay);
        Assert.Equal(DiscreteTransferFunction.Of([1], [2, -2], new Rational(1, 2)), DiscreteTransferFunction.Of([1], [2, -2], 500.Milliseconds()));
        var t = AxiomSharp.Core.Expressions.Expression.Variable("t");
        Assert.Equal(G.WithDelay(1).ClosedLoopStepResponse(t, 3), G.WithDelay(1.Seconds()).ClosedLoopStepResponse(t, 3.Seconds()));
    }

    [Fact]
    public void FrequenciesAreAngularOnlyWithTheirUnit()
    {
        Assert.Equal(G.MagnitudeAt(10.0), G.MagnitudeAt(10.RadiansPerSecond()));
        Assert.Equal(G.MagnitudeAt(2 * Math.PI * 5), G.MagnitudeAt(5.Hertz()));
        Assert.Equal(G.PhaseRadiansAt(2 * Math.PI * 5), G.PhaseRadiansAt(5.Hertz()));
        Assert.Equal(G.MagnitudeDbAt(10.0), G.MagnitudeDbAt(10.RadiansPerSecond()));
        Assert.Equal(G.MagnitudeAt((Rational)10, 20), G.MagnitudeAt(10.RadiansPerSecond(), 20));
        Assert.Equal(G.FrequencyResponseAt((Rational)10), G.FrequencyResponseAt(10.RadiansPerSecond()));
        var h = G.Tustin(Tenth);
        Assert.Equal(h.FrequencyResponseAt(10.0), h.FrequencyResponseAt(10.RadiansPerSecond()));
        Assert.Equal(h.FrequencyResponseAt(2 * Math.PI), h.FrequencyResponseAt(1.Hertz()));
    }

    [Theory]
    [InlineData("g.Tustin(1)", null)]
    [InlineData("g.Tustin(100.Milliseconds())", null)]
    [InlineData("g.MagnitudeAt(1)", null)]
    [InlineData("g.MagnitudeAt(1, 20)", null)]
    [InlineData("g.FrequencyResponseAt(1)", null)]
    [InlineData("g.MagnitudeAt(5.Hertz())", null)]
    [InlineData("g.MagnitudeAt(5.Hertz(), 20)", "CS1503")]
    [InlineData("g.Tustin(10.Hertz())", "CS1503")]
    [InlineData("g.MagnitudeAt(1.Seconds())", "CS1503")]
    public void WhatCompiles(string expression, string? error)
    {
        var code = $$"""
            using AxiomSharp.Control;
            using AxiomSharp.Units.Quantities;
            static class Sample
            {
                static object Run(TransferFunction g) => {{expression}};
            }
            """;
        var loaded = new[] { typeof(TransferFunction), typeof(Rational), typeof(DurationValue) }.Select(t => t.Assembly.Location);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Union(loaded)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

        Assert.True(error is null ? errors.Count == 0 : errors.Any(d => d.Id == error), string.Join(" | ", errors));
    }
}
