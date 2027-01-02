using AxiomSharp.Core.Expressions;
using AxiomSharp.Visualization;

namespace AxiomSharp.Docs.Tests;

/// <summary>Exact sampling stays bounded where the values grow without bound.</summary>
public class ExactSamplingBoundTests
{
    // next to multiples of pi, 1 / tan x exceeds every bound from one side: a gap there, true values elsewhere
    [Theory]
    [InlineData(CurveEvaluation.Exact)]
    [InlineData(CurveEvaluation.Compiled)]
    public void HugeExponentialsLeaveAGap(CurveEvaluation evaluation)
    {
        var x = Var.New();

        var curve = CurveSampler.SampleFunction(Fn.Exp(1 / Fn.Tan(x)), x, -4, 4,
            SamplingOptions.Default with { Evaluation = evaluation, Points = 201 });

        var points = curve.Unclipped.SelectMany(b => b.Points).Where(p => double.IsFinite(p.Y)).ToList();
        Assert.True(points.Count > 150);
        foreach (var p in points.Where(p => Math.Abs(Math.IEEERemainder(p.X, Math.PI)) > 0.1))
        {
            var expected = Math.Exp(1 / Math.Tan(p.X));
            Assert.Equal(expected, p.Y, Math.Max(1e-9, expected * 1e-9));
        }
    }
}
