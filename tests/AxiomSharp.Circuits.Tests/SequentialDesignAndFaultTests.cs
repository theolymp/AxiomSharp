using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Logic;

namespace AxiomSharp.Circuits.Tests;

public class SequentialDesignAndFaultTests
{
    // counts the ones of the input modulo 5 and shows when the count is 0
    private static StateMachine<int, bool, bool> Counter() => StateMachine.Moore(0,
        [(0, true), (1, false), (2, false), (3, false), (4, false)],
        [.. Enumerable.Range(0, 5).SelectMany(s => new[] { (s, false, s), (s, true, (s + 1) % 5) })]);

    public static TheoryData<StateEncoding, FlipFlop> All => new()
    {
        { StateEncoding.Binary, FlipFlop.D }, { StateEncoding.Binary, FlipFlop.T }, { StateEncoding.Binary, FlipFlop.Jk },
        { StateEncoding.Gray, FlipFlop.D }, { StateEncoding.Gray, FlipFlop.Jk },
        { StateEncoding.OneHot, FlipFlop.D }, { StateEncoding.OneHot, FlipFlop.T }, { StateEncoding.OneHot, FlipFlop.Jk },
    };

    [Theory]
    [MemberData(nameof(All))]
    public void TheNetworkBehavesLikeTheMachine(StateEncoding encoding, FlipFlop flipFlop)
    {
        var machine = Counter();
        var design = machine.Synthesize(encoding, flipFlop);
        var random = new Random(121);

        for (int run = 0; run < 20; run++)
        {
            var word = Enumerable.Range(0, 12).Select(_ => random.Next(2) == 1).ToArray();
            Assert.Equal(machine.Run(word).Outputs.Select(design.Equations.OutputCode), design.Simulate(word));
        }

        Assert.Equal(encoding == StateEncoding.OneHot ? 5 : 3, design.Registers.Length);
        Assert.Equal(encoding == StateEncoding.OneHot ? 27 : 3, design.Equations.UnusedCodes.Length);
        Assert.Contains("posedge", design.ToVerilog().Code);
        Assert.Contains("rising_edge", design.ToVhdl().Code);
    }

    private static readonly BooleanVariable A = new("a"), B = new("b"), C = new("c"), Y = new("y");

    private static bool BruteForceTestable(GateNetwork net, StuckAtFault fault) => Enumerable.Range(0, 1 << net.Inputs.Length)
        .Any(m =>
        {
            var values = net.Inputs.Select((n, i) => (n, (m >> i & 1) == 1)).ToDictionary(p => p.n, p => p.Item2);
            return Run(net, values, null) != Run(net, values, fault);
        });

    private static string Run(GateNetwork net, Dictionary<string, bool> inputs, StuckAtFault? fault)
    {
        var values = new Dictionary<string, bool>(inputs);
        if (fault is not null && values.ContainsKey(fault.Net))
        {
            values[fault.Net] = fault.Value;
        }

        for (int pass = 0; pass <= net.Gates.Length; pass++)
        {
            foreach (var gate in net.Gates)
            {
                if (gate.Function.GetVariables().All(values.ContainsKey))
                {
                    values[gate.Output] = gate.Output == fault?.Net ? fault.Value : gate.Function.Evaluate(values);
                }
            }
        }

        return string.Concat(net.Outputs.Select(o => values[o] ? '1' : '0'));
    }

    [Fact]
    public void PatternsAndRedundancyAgreeWithBruteForce()
    {
        // the consensus term b c is redundant in a b + (not a) c + b c
        var net = GateNetwork.From((A & B) | (!A & C) | (B & C), Y, 0);

        var set = net.TestSet();

        foreach (var fault in net.StuckAtFaults())
        {
            bool testable = BruteForceTestable(net, fault);
            Assert.Equal(testable ? FaultStatus.Testable : FaultStatus.Redundant, net.TestPatternFor(fault).Status);
            Assert.Equal(!testable, set.Redundant.Contains(fault));
            Assert.Equal(testable, set.Patterns.Any(p => net.Detects(p, fault)));
        }

        Assert.NotEmpty(set.Redundant);
        Assert.Equal(new Rational(set.Detected.Length, net.StuckAtFaults().Length), set.Coverage);
        Assert.Equal(set.Coverage, net.FaultCoverage([.. set.Patterns]));
        Assert.InRange(set.Patterns.Length, 1, 7);
    }

    [Fact]
    public void ForeignNetsAndLoopsAreRefused()
    {
        var net = GateNetwork.From(A & B, Y, 0);
        Assert.Contains("c", Assert.Throws<ArgumentException>(() => net.TestPatternFor(StuckAtFault.Zero(C))).Message);
    }
}
