using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Logic;

namespace AxiomSharp.Circuits.Tests;

public sealed class GateNetworkTests
{
    private static readonly Expression d = Expression.Variable("d");

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 2)]
    [InlineData(5, 7)]
    public void RingOscillatorHasThePeriodTwoNTimesT(int n, int t)
    {
        GateNetwork ring = [.. Enumerable.Range(0, n).Select(i => new Gate($"n{i}", !BooleanExpression.Variable($"n{(i + n - 1) % n}"), t))];
        var run = ring.Simulate();

        // one edge runs round the ring; it passes every gate twice per period
        Assert.Equal((Expression)(2 * n * t), run.Period);
        Assert.False(run.IsSettled);
    }

    [Fact]
    public void RingOscillatorWithALetter()
    {
        GateNetwork ring = [new Gate("a", !BooleanExpression.Variable("c"), d), new Gate("b", !BooleanExpression.Variable("a"), d),
            new Gate("c", !BooleanExpression.Variable("b"), d)];
        var run = ring.Simulate();

        Assert.Equal(6 * d, run.Period!.Simplify(), (a, b) => (a - b!).Simplify().ToString() == "0");
    }


    [Fact]
    public void SrLatchSetsAndKeepsItsState()
    {
        GateNetwork latch = [new Gate("q", "NOT (r OR p)", 1), new Gate("p", "NOT (s OR q)", 1)];
        var run = latch.Simulate(("s", Waveform.Pulse(10, 4)), ("r", Waveform.Constant(false)));

        // set at 10: p falls at 11, q rises at 12 and keeps p low after s is gone
        Assert.True(run["q"].At(100));
        Assert.False(run["p"].At(100));
        Assert.True(run.IsSettled);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void InertialDelaySwallowsShortPulses(int width, bool passes)
    {
        GateNetwork buffer = [new Gate("y", "a", 2)];
        var wave = Waveform.Pulse(1, width);

        Assert.Equal(passes ? Waveform.Pulse(3, width) : Waveform.Constant(false), buffer.Simulate(("a", wave))["y"]);
        Assert.Equal(Waveform.Pulse(3, width),
            buffer.Simulate(new SimulationOptions { Model = DelayModel.Transport }, ("a", wave))["y"]);
    }

    [Fact]
    public void RiseFallCornersAndPerInputDelays()
    {
        var gate = new Gate("y", "a AND b", new GateDelay(new DelayRange(2, 3), 5)).WithInput("b", 7);
        GateNetwork net = [gate];
        var b = Waveform.Toggle(true);
        Assert.Equal(Waveform.Toggle(false, 4, 16), net.Simulate(("a", Waveform.Pulse(1, 10)), ("b", b))["y"]);
        Assert.Equal(Waveform.Toggle(false, 3, 16),
            net.Simulate(new SimulationOptions { Corner = DelayCorner.Min }, ("a", Waveform.Pulse(1, 10)), ("b", b))["y"]);
        Assert.Equal(Waveform.Toggle(false, 8), net.Simulate(("a", Waveform.Toggle(true)), ("b", Waveform.Toggle(false, 1)))["y"]);
    }

    [Fact]
    public void ZeroDelayLoopIsReported()
    {
        GateNetwork loop = [new Gate("q", "NOT q", 0)];
        var error = Assert.Throws<InvalidOperationException>(() => loop.Simulate());
        Assert.Contains("keeps switching", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LettersThatCannotBeOrderedThrow()
    {
        GateNetwork net = [new Gate("x", "a", d), new Gate("y", "a", 2)];
        Assert.Throws<InvalidOperationException>(() => net.Simulate(("a", Waveform.Toggle(false, 1))));
    }

    [Fact]
    public void NetworkFromAnExpression()
    {
        var net = GateNetwork.From("a AND NOT s OR b AND s", "y", 1);

        Assert.Equal(["a", "b", "s"], net.Inputs.AsEnumerable());
        Assert.Equal(["y"], net.Outputs.AsEnumerable());
        Assert.Equal(4, net.Gates.Length);
        var diagram = net.Simulate(("a", Waveform.Constant(true)), ("b", Waveform.Constant(true)), ("s", Waveform.Toggle(true, 5)));

        // s falls at 5: the AND with s falls at 6, the one with NOT s rises only at 7, so y drops from 7 to 8
        Assert.Equal(Waveform.Toggle(true, 7, 8), diagram["y"]);
        Assert.Contains("<svg", diagram.ToSvg(), StringComparison.Ordinal);
        // one lane and one curve per chosen net
        var chosen = diagram.ToSvg("s", "y");
        Assert.Equal(2, chosen.Split("<path ").Length - 1);
        Assert.Contains(">y</text>", chosen, StringComparison.Ordinal);
        Assert.DoesNotContain(">a</text>", chosen, StringComparison.Ordinal);
    }

    [Fact]
    public void MultiplexerHazardAndItsConsensusTerm()
    {
        BooleanExpression mux = "a AND NOT s OR b AND s";
        var hazard = Assert.Single(mux.FindHazards());

        Assert.Equal("s", hazard.Input);
        Assert.Equal(HazardKind.Static1, hazard.Kind);
        Assert.True(hazard.Others["a"] && hazard.Others["b"]);
        Assert.True(Same(hazard.Fix!, "a AND b"));
        var fixedMux = mux.RemoveStaticHazards();
        Assert.True(Same(fixedMux, mux));
        Assert.Empty(fixedMux.FindHazards());
    }

    [Fact]
    public void StaticZeroAndDynamicHazards()
    {
        BooleanExpression product = "(a OR s) AND (b OR NOT s)";
        var hazard = Assert.Single(product.FindHazards());
        Assert.Equal(HazardKind.Static0, hazard.Kind);
        Assert.True(Same(hazard.Fix!, "a OR b"));

        // x AND NOT x OR x: the output goes from 0 to 1 but the first term can give a pulse first
        BooleanExpression dynamic = "x AND NOT x OR x";
        Assert.Equal(HazardKind.Dynamic, Assert.Single(dynamic.FindHazards()).Kind);
        Assert.Empty(((BooleanExpression)"a AND b OR c").FindHazards());
    }

    private static bool Same(BooleanExpression left, BooleanExpression right)
    {
        var names = left.GetVariables().Union(right.GetVariables()).ToArray();
        return Enumerable.Range(0, 1 << names.Length).All(row =>
        {
            var values = names.Select((n, i) => (n, v: (row >> i & 1) != 0)).ToDictionary(p => p.n, p => p.v);
            return left.Evaluate(values) == right.Evaluate(values);
        });
    }

    [Fact]
    public void NanosecondsAreReadableInTheDiagram()
    {
        // a delay of 2 ns: the axis counts in units of 10^-9 instead of printing 0 at every line
        GateNetwork buffer = [new Gate("y", "a", new Rational(2, 1_000_000_000))];
        var svg = buffer.Simulate(("a", Waveform.Pulse(new Rational(1, 1_000_000_000), new Rational(5, 1_000_000_000)))).ToSvg();
        Assert.Contains(">-9</tspan>", svg, StringComparison.Ordinal);
        Assert.Contains(">5</text>", svg, StringComparison.Ordinal);
    }
}
