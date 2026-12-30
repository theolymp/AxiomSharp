using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Logic;

namespace AxiomSharp.Circuits.Tests;

public sealed class TimingTests
{
    private static readonly Expression d = Expression.Variable("d"), e = Expression.Variable("e");

    private static Expression N(int n) => Expression.Constant(new Rational(n));

    private static void Same(Expression expected, Expression actual) =>
        Assert.Equal("0", (expected - actual).Simplify().ToString());

    [Fact]
    public void LongestShortestRequiredAndSlack()
    {
        GateNetwork net = [new Gate("n", "a AND b", 2), new Gate("m", "NOT n", 3), new Gate("y", "m OR c", 1)];
        var report = net.AnalyzeTiming(required: N(10));

        Same(N(6), report.Delay.Value);
        Same(N(1), report.ShortestDelay.Value);
        Assert.Equal(["a", "n", "m", "y"], report.CriticalPaths[0].Nets.AsEnumerable());
        Assert.Equal(["c", "y"], report.ShortestPaths[0].Nets.AsEnumerable());
        Same(N(5), report.Arrival("m").Value);
        Same(N(9), report.Required("m").Value);
        Same(N(4), report.Slack("a").Value);
        Same(N(9), report.Slack("c").Value);

        // without a required time the critical path has slack zero
        Same(N(0), net.AnalyzeTiming().Slack("n").Value);
    }

    [Fact]
    public void RiseAndFallFollowTheDirectionOfTheGates()
    {
        // two inverters: a rising output has been falling in between, so rise 3 and fall 1 alternate
        GateNetwork net = [new Gate("n", "NOT a", new GateDelay(3, 1)), new Gate("y", "NOT n", new GateDelay(3, 1))];

        Same(N(4), net.AnalyzeTiming().Delay.Value);
    }

    [Fact]
    public void LettersGiveMaximaNeverAGuess()
    {
        GateNetwork net = [new Gate("u", "a", d), new Gate("v", "b", e), new Gate("y", "u AND v", 1)];
        var report = net.AnalyzeTiming();

        Assert.False(report.Delay.IsSingle);
        Assert.Equal(2, report.CriticalPaths.Length);
        Assert.Equal(new Rational(6), report.Delay.For(("d", 2), ("e", 5)));
        Assert.Equal(new Rational(3), report.ShortestDelay.For(("d", 2), ("e", 5)));
        Assert.StartsWith("max(", report.Delay.ToString(), StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => report.Delay.Value);
        Assert.Throws<InvalidOperationException>(() => report.Slack("u"));
        Assert.Equal(new Rational(4), net.AnalyzeTiming(required: N(10)).Slack("v").For(("d", 2), ("e", 5)));
    }

    [Fact]
    public void FalsePathThroughTwoMultiplexersWithOneSelect()
    {
        // the long way goes through b1..b3 and needs s = 1 at the first and s = 0 at the second multiplexer
        GateNetwork net =
        [
            new Gate("b1", "a", 2), new Gate("b2", "b1", 2), new Gate("b3", "b2", 2),
            new Gate("m", "b3 AND s OR a AND NOT s", 1),
            new Gate("c1", "m", 2), new Gate("c2", "c1", 2), new Gate("c3", "c2", 2),
            new Gate("y", "m AND s OR c3 AND NOT s", 1),
        ];
        var result = net.TrueDelay();

        Same(N(14), result.TopologicalDelay);
        Same(N(8), result.Delay);
        Assert.True(result.HasFalsePath);
        Same(N(8), result.Path.Delay);

        // no pair of input vectors is slower in the event simulation
        var slowest = Rational.Zero;
        foreach (bool s in new[] { false, true })
        {
            foreach (bool a in new[] { false, true })
            {
                var run = net.Simulate(("s", Waveform.Constant(s)), ("a", Waveform.Toggle(a, 0)));
                var changes = run["y"].Changes;
                if (changes.Length > 0)
                {
                    var time = ((ConstantExpression)changes[^1].Time).Value;
                    slowest = time > slowest ? time : slowest;
                }
            }
        }

        Assert.True(slowest <= new Rational(8));
    }

    [Fact]
    public void WithoutAFalsePathTheTrueDelayIsTheLongestPath()
    {
        GateNetwork net = [new Gate("n", "a AND b", 2), new Gate("y", "n XOR c", 3)];
        var result = net.TrueDelay();

        Same(N(5), result.Delay);
        Assert.False(result.HasFalsePath);
        Assert.Equal("y", result.Path.Nets[^1]);
    }

    [Fact]
    public void ClockPeriodSkewAndHold()
    {
        GateNetwork logic = [new Gate("n", "NOT q1", new DelayRange(2, 4)), new Gate("d2", "n", new DelayRange(1, 3))];
        Register first = new("r1", "d2", "q1") { Setup = N(1), Hold = N(1), ClockToOutput = 2 };
        var report = logic.AnalyzeClock(first);

        // 2 + 4 + 3 + 1 = 10; earliest change 2 + 2 + 1 = 5, hold 1
        Same(N(10), report.MinimumPeriod.Value);
        Same(Expression.Constant(new Rational(1, 10)), report.MaximumFrequency!);
        Same(N(4), report.Paths[0].HoldSlack.Value);
        Assert.True(report.Paths[0].MeetsHold);

        // a shift register with a late clock at the receiver: less period, but the new value arrives before the hold time ends
        GateNetwork wire = [new Gate("unused", "x", 1)];
        var shift = wire.AnalyzeClock(
            new Register("a", "x", "qa") { ClockToOutput = 1 },
            new Register("b", "qa", "qb") { Setup = N(1), Hold = N(1), ClockToOutput = 1, ClockArrival = N(3) });
        var hop = Assert.Single(shift.Paths);
        Same(N(-3), hop.HoldSlack.Value);
        Assert.False(hop.MeetsHold);
        Assert.Single(shift.HoldViolations);
        Same(N(0), shift.MinimumPeriod.Value);
        Assert.Null(shift.MaximumFrequency);
    }

    [Fact]
    public void ClockWithLetters()
    {
        GateNetwork logic = [new Gate("x", "q", d)];
        var report = logic.AnalyzeClock(new Register("r", "x", "q") { Setup = e, ClockToOutput = 1 });

        Assert.Equal(new Rational(6), report.MinimumPeriod.For(("d", 2), ("e", 3)));
        Assert.True(report.Paths[0].MeetsHold);
    }

    [Fact]
    public void TrueDelayBoundsEveryInputChangeOfRandomNetworks()
    {
        var random = new Random(44);
        string[] operators = ["AND", "OR", "XOR", "AND NOT"];
        string[] inputs = ["a", "b", "c"];
        for (int trial = 0; trial < 40; trial++)
        {
            var nets = inputs.ToList();
            GateNetwork net = [];
            for (int i = 0; i < 6; i++)
            {
                // every second gate reads the newest net, so that the networks are deep
                var left = i % 2 == 0 ? nets[^1] : nets[random.Next(nets.Count)];
                var right = nets[random.Next(nets.Count)];
                net += new Gate($"g{i}", $"{left} {operators[random.Next(operators.Length)]} {right}", 1 + random.Next(4));
                nets.Add($"g{i}");
            }

            var result = net.TrueDelay();
            var bound = ((ConstantExpression)result.Delay).Value;
            Assert.True(bound <= ((ConstantExpression)result.TopologicalDelay).Value);
            for (int change = 0; change < 1 << (2 * net.Inputs.Length); change++)
            {
                var stimuli = net.Inputs.Select((n, i) =>
                {
                    bool before = (change & (1 << (2 * i))) != 0, after = (change & (1 << ((2 * i) + 1))) != 0;
                    return (n, before == after ? Waveform.Constant(before) : Waveform.Toggle(before, 0));
                }).ToArray();
                var run = net.Simulate(new SimulationOptions { Model = DelayModel.Transport }, stimuli);
                foreach (var output in net.Outputs)
                {
                    var changes = run[output].Changes;
                    Assert.True(changes.Length == 0 || ((ConstantExpression)changes[^1].Time).Value <= bound, $"trial {trial}: {net}");
                }
            }
        }
    }
}
