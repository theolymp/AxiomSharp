using AxiomSharp.Circuits;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Logic;

namespace AxiomSharp.IntegrationTests;

// the generated Verilog and VHDL with their test benches in Icarus Verilog and GHDL
public class HdlExportToolTests
{
    // a multiplexer whose output glitches, with different rise and fall delays and a half time step
    private static readonly GateNetwork Multiplexer =
    [
        new Gate("n", "NOT s", 1),
        new Gate("u", "a AND s", new GateDelay(Expression.Constant(new Rational(3, 2)), 2)),
        new Gate("v", "b AND n", 2),
        new Gate("y", "u OR v", 1),
    ];

    private static readonly (string, Waveform)[] MultiplexerStimuli =
        [("a", Waveform.Constant(true)), ("b", Waveform.Constant(true)), ("s", Waveform.Toggle(true, 10, 20, 21))];

    // names that are reserved, not legal or only differ in case, and every operator
    private static readonly GateNetwork Operators =
    [
        new Gate("out", BooleanExpression.Variable("in.1") ^ BooleanExpression.Variable("A"), 1),
        new Gate("signal", BooleanExpression.Variable("A").Implies(BooleanExpression.Variable("a")), 2),
        new Gate("2nd", BooleanExpression.Variable("out").Iff(BooleanExpression.Variable("signal")), 1),
        new Gate("one", BooleanExpression.True & !BooleanExpression.Variable("a"), 0),
        new Gate("zero", BooleanExpression.False, 1),
    ];

    private static readonly (string, Waveform)[] OperatorStimuli =
        [("in.1", Waveform.Toggle(false, 5, 15)), ("A", Waveform.Toggle(false, 10)), ("a", Waveform.Toggle(true, 20, 30))];

    private static void Verilog(GateNetwork network, HdlOptions options, (string, Waveform)[] stimuli)
    {
        var output = ExternalTools.Run(
            [("design.v", network.ToVerilog(options).Code), ("bench.v", network.ToTestBench(HdlLanguage.Verilog, options, stimuli).Code)],
            ("iverilog", "-o sim design.v bench.v"), ("vvp", "sim"));
        Assert.True(output.TrimEnd().EndsWith("PASS", StringComparison.Ordinal), output);
    }

    private static void Vhdl(GateNetwork network, HdlOptions options, (string, Waveform)[] stimuli)
    {
        var bench = network.ToTestBench(HdlLanguage.Vhdl, options, stimuli).Code;
        var name = options.ModuleName + "_tb";
        var output = ExternalTools.Run([("design.vhdl", network.ToVhdl(options).Code), ("bench.vhdl", bench)],
            ("ghdl", "-a --std=08 design.vhdl bench.vhdl"), ("ghdl", $"-e --std=08 {name}"), ("ghdl", $"-r --std=08 {name}"));
        Assert.Contains("PASS", output);
        Assert.DoesNotContain("mismatch", output);
    }

    public static TheoryData<bool, DelayModel> Forms => new() { { false, DelayModel.Inertial }, { true, DelayModel.Inertial }, { true, DelayModel.Transport } };

    // with transport delay Verilog cannot express different rise and fall delays
    private static GateNetwork Symmetric => [.. Multiplexer.Select(g => new Gate(g.Output, g.Function, g.Delay.Rise))];

    [ToolFact("iverilog", "vvp")]
    public void VerilogBenchesPass()
    {
        Verilog(Multiplexer, new(), MultiplexerStimuli);
        Verilog(Multiplexer, new() { Delays = true }, MultiplexerStimuli);
        Verilog(Symmetric, new() { Delays = true, Model = DelayModel.Transport }, MultiplexerStimuli);
        Verilog(Operators, new(), OperatorStimuli);
        Verilog(Operators, new() { Delays = true }, OperatorStimuli);
        Verilog(Operators, new() { Delays = true, Model = DelayModel.Transport }, OperatorStimuli);
    }

    [ToolFact("ghdl")]
    public void VhdlBenchesPass()
    {
        Vhdl(Multiplexer, new(), MultiplexerStimuli);
        Vhdl(Multiplexer, new() { Delays = true }, MultiplexerStimuli);
        Vhdl(Multiplexer, new() { Delays = true, Model = DelayModel.Transport }, MultiplexerStimuli);
        Vhdl(Operators, new(), OperatorStimuli);
        Vhdl(Operators, new() { Delays = true }, OperatorStimuli);
        Vhdl(Operators, new() { Delays = true, Model = DelayModel.Transport }, OperatorStimuli);
    }

    [ToolFact("ghdl")]
    public void VhdlRingOscillatorMatchesTheSimulation()
    {
        GateNetwork ring = [new Gate("a", "NOT c", 2), new Gate("b", "NOT a", 2), new Gate("c", "NOT b", 2)];
        Vhdl(ring, new() { Delays = true, Until = 40 }, []);
    }

    // a two bit counter with enable
    private static readonly GateNetwork Counter = [new Gate("d0", "q0 XOR en", 1), new Gate("d1", "q1 XOR (q0 AND en)", 2)];

    private static HdlOptions CounterOptions(bool delays, string? reset) => new()
    {
        ModuleName = "counter",
        Delays = delays,
        Reset = reset,
        Registers = [new Register("r0", "d0", "q0") { ClockToOutput = (Expression)1 }, new Register("r1", "d1", "q1") { ClockToOutput = (Expression)1 }],
        Outputs = ["q0", "q1"],
    };

    private static readonly (string, Waveform)[] CounterStimuli = [("en", Waveform.Toggle(true, 40, 60))];

    [ToolFact("iverilog", "vvp")]
    public void VerilogRegistersPass()
    {
        foreach (var delays in new[] { false, true })
        {
            Verilog(Counter, CounterOptions(delays, null), CounterStimuli);
            Verilog(Counter, CounterOptions(delays, "rst"), CounterStimuli);
        }
    }

    [ToolFact("ghdl")]
    public void VhdlRegistersPass()
    {
        foreach (var delays in new[] { false, true })
        {
            Vhdl(Counter, CounterOptions(delays, null), CounterStimuli);
            Vhdl(Counter, CounterOptions(delays, "rst"), CounterStimuli);
        }
    }

    [ToolFact("iverilog", "vvp")]
    public void ABenchFindsAWrongDesign()
    {
        GateNetwork wrong = [.. Multiplexer.Take(3), new Gate("y", "u AND v", 1)];
        var options = new HdlOptions { Delays = true };
        var output = ExternalTools.Run(
            [("design.v", wrong.ToVerilog(options).Code), ("bench.v", Multiplexer.ToTestBench(HdlLanguage.Verilog, options, MultiplexerStimuli).Code)],
            ("iverilog", "-o sim design.v bench.v"), ("vvp", "sim"));
        Assert.Contains("FAIL", output);
    }
}
