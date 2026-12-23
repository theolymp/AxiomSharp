using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.Core;

public class StepsHandlerTests
{
    private static int _evaluated;

    private static string Hole() { _evaluated++; return "hole"; }

    [Fact]
    public void Interpolated_holes_are_not_evaluated_when_nothing_records()
    {
        _evaluated = 0;
        Steps.Add($"a {Hole()}");
        Steps.AddFormula($"b {Hole()}", $"c {Hole()}");
        Steps.AddValue($"d {Hole()}", "x", new Rational(1, 2));
        Assert.Equal(0, _evaluated);
    }

    [Fact]
    public void Interpolated_holes_are_evaluated_and_recorded_when_recording()
    {
        _evaluated = 0;
        var s = Steps.Capture(() =>
        {
            Steps.Add($"a {Hole()} {1.5:0.0}");
            Steps.AddFormula($"b {Hole()}", $"c {Hole()}", approximate: true);
            Steps.AddValue($"d {Hole()}", "x", new Rational(1, 2));
            Steps.Add("plain", rule: "r");
            return 0;
        });
        Assert.Equal(4, _evaluated);
        Assert.Equal(4, s.Steps.Count);
        Assert.Equal("a hole 1.5", s.Steps[0].Description);
        Assert.Equal("b hole", s.Steps[1].Description);
        Assert.Equal("c hole", s.Steps[1].Latex);
        Assert.True(s.Steps[1].IsApproximate);
        Assert.Equal("d hole", s.Steps[2].Description);
        Assert.Equal("r", s.Steps[3].Rule);
    }

    [Fact]
    public void Suppressed_recording_does_not_evaluate_holes()
    {
        _evaluated = 0;
        Steps.Capture(() => { using (Steps.Suppress()) { Steps.Add($"a {Hole()}"); } return 0; });
        Assert.Equal(0, _evaluated);
    }
}
