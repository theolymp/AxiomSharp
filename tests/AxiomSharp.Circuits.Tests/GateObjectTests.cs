using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Logic;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomSharp.Circuits.Tests;

public sealed class GateObjectTests
{
    private static Rational Ns(int n) => new(n, 1_000_000_000);

    [Fact]
    public void Multiplexer_is_built_and_read_by_objects()
    {
        GateNetwork.Nets(out var a, out var b, out var s, out var na, out var nb, out var ns, out var y);
        GateNetwork mux = [new Gate(ns, !s, 1), new Gate(na, a & ns, 2), new Gate(nb, b & s, 2), new Gate(y, na | nb, 2)];
        var run = mux.Simulate((s, Waveform.Pulse(10, 4)), (a, Waveform.Constant(true)), (b, Waveform.Constant(false)));
        var report = mux.AnalyzeTiming(arrivals: [(a, 3)]);

        Assert.Equal("y = (na OR nb) [2]", mux.Gates[3].ToString());
        // s is low at 100, so y follows a
        Assert.True(run[y].At(100));
        Assert.Equal(run["y"], run[y]);
        Assert.Contains(">y</text>", run.ToSvg(s, y));
        // the longest path a(3) na(2) y(2) = 7 is the longest delay, so y has no slack
        Assert.Equal("7", report.Arrival(y).ToString());
        Assert.Equal("0", report.Slack(y).ToString());
        Assert.Equal("1", mux.AnalyzeTiming(required: 8, arrivals: new Dictionary<string, Expression> { ["a"] = 3 }).Slack("y").ToString());
        Assert.Equal("7", mux.TrueDelay([(a, 3)]).Delay.ToString());
    }

    [Fact]
    public void Durations_are_exact_seconds()
    {
        var a = Net.New();
        var y = Net.New();
        GateNetwork inverter = [new Gate(y, !a, 4.Nanoseconds())];
        var run = inverter.Simulate((a, Waveform.Pulse(10.Nanoseconds(), 20.Nanoseconds())));

        Assert.Equal((Expression)Ns(14), run[y].Changes[0].Time);
        Assert.False(run[y].At(15.Nanoseconds()));
        Assert.True(run[y].At(13.Nanoseconds()));
        var report = inverter.AnalyzeTiming(required: 5.Nanoseconds());
        Assert.Equal(Duration<Rational>.FromSeconds(Ns(4)), report.Delay.ToDuration());
        Assert.Equal(Duration<Rational>.FromSeconds(Ns(1)), report.Slack(y).ToDuration());
        Assert.Equal(new DelayRange(2.Nanoseconds(), new Rational(4).Nanoseconds()), new DelayRange(Ns(2), Ns(4)));
        Assert.Equal((Expression)new Rational(1, 500_000_000_000), ((TimeValue)2.Picoseconds()).Seconds);
        Assert.Contains("\u00d7 10", run.ToSvg(a, y));
    }

    [Fact]
    public void Export_converts_durations_into_the_unit_of_the_options()
    {
        var a = Net.New();
        var y = Net.New();
        GateNetwork typed = [new Gate(y, !a, 4.Nanoseconds())];
        GateNetwork plain = [new Gate("y", "NOT a", 4)];
        var options = new HdlOptions { Delays = true };

        Assert.Equal(plain.ToVerilog(options).ToString(), typed.ToVerilog(options).ToString());
        Assert.Equal(
            plain.ToTestBench(HdlLanguage.Verilog, options, ("a", Waveform.Pulse(10, 20))).ToString(),
            typed.ToTestBench(HdlLanguage.Verilog, options, (a, Waveform.Pulse(10.Nanoseconds(), 20.Nanoseconds()))).ToString());

        Assert.Equal(plain.ToVerilog().ToString(), typed.ToVerilog().ToString());

        var mixed = Assert.Throws<ArgumentException>(() =>
            typed.ToTestBench(HdlLanguage.Verilog, options, (a, Waveform.Pulse(10, 20))));
        Assert.Contains("mixes durations with plain times", mixed.Message);
    }

    [Fact]
    public void Registers_take_nets_and_durations()
    {
        var q = Net.New();
        var d = Net.New();
        GateNetwork logic = [new Gate(d, !q, new DelayRange(2.Nanoseconds(), 4.Nanoseconds()))];
        var register = new Register("r", d, q) { ClockToOutput = 2.Nanoseconds() }
            .WithTiming(setup: 1.Nanoseconds(), hold: 1.Nanoseconds());

        // 2 + 4 + 1 ns
        Assert.Equal(Duration<Rational>.FromSeconds(Ns(7)), logic.AnalyzeClock(register).MinimumPeriod.ToDuration());
        var other = Net.New("d");
        var error = Assert.Throws<ArgumentException>(() => logic.AnalyzeClock(new Register("r", other, q)));
        Assert.Contains("another net named d", error.Message);
    }

    [Fact]
    public void Two_different_nets_of_one_name_are_refused()
    {
        var a = Net.New();
        var y = Net.New();
        var other = Net.New("a");

        var error = Assert.Throws<ArgumentException>(() => GateNetwork.Create([new Gate(y, a & other, 1)]));
        Assert.Contains("Two different nets are named a", error.Message);

        GateNetwork network = [new Gate(y, !a, 1)];
        Assert.Throws<ArgumentException>(() => network + new Gate("z", other, 1));
        Assert.Contains("another net named a",
            Assert.Throws<ArgumentException>(() => network.Simulate((other, Waveform.Constant(true)))).Message);
        Assert.Throws<ArgumentException>(() => network.AnalyzeTiming().Slack(other));
        Assert.Throws<ArgumentException>(() => network.Simulate((a, Waveform.Constant(true)))[other]);
        Assert.Throws<ArgumentException>(() => network.Simulate(new SimulationOptions().WithInitial((other, true)),
            (a, Waveform.Constant(true))));
        // equality stays by name, and a plain variable of that name stands for the net
        Assert.Equal(a, other);
        Assert.False(network.Simulate(("a", Waveform.Constant(true)))[y].At(1));
    }

    [Fact]
    public void Options_and_delays_of_single_inputs_take_objects()
    {
        GateNetwork.Nets(out var a, out var b, out var y);
        GateNetwork network = [new Gate(y, a | b, 1).WithInput(b, 5)];
        var run = network.Simulate(new SimulationOptions().StopAt(3).WithInitial((y, true)),
            (a, Waveform.Constant(false)), (b, Waveform.Constant(false)));

        Assert.False(run[y].At(3));
        Assert.Equal("5", network.AnalyzeTiming().Arrival(y).ToString());
        var from = GateNetwork.From(a & b, y, 2);
        Assert.Equal("2", from.AnalyzeTiming().Arrival(y).ToString());
    }

    [Fact]
    public void Missing_names_and_values_are_errors()
    {
        Assert.Throws<ArgumentException>(() => Net.New(""));
        Assert.Throws<InvalidOperationException>(() => default(TimeValue).Seconds);
        Assert.Throws<InvalidOperationException>(() => default(Si<ElectricResistance>).Value);
        Assert.Throws<InvalidOperationException>(() => default(Si<Capacitance>).Value);
        Assert.Throws<ArgumentException>(() => new DelayRange((-2).Nanoseconds()));
        var error = Assert.Throws<ArgumentException>(() => (Si<Capacitance>)new Quantity(1, PhysicalUnit.Second));
        Assert.Contains("is not a capacitance", error.Message);
    }

    [Fact]
    public void Rc_tree_takes_nodes_and_quantities()
    {
        Circuit.Nodes(out var vin, out var a, out var b);
        RcTree wire = [new(a, vin, 1.Kiloohms(), 2.Picofarads()), new(b, a, 1.Kiloohms(), 2.Picofarads())];
        RcTree plain = [new("a", "vin", 1, 1), new("b", "a", 1, 1)];

        // R1 (C1 + C2) + R2 C2 = 3 * 1000 * 2e-12
        Assert.Equal((Expression)Ns(6), wire.ElmoreDelay(b));
        Assert.Equal(plain.HalfTime("b", 12) * Ns(2), wire.HalfTime(b, 12));
        Assert.Equal(wire.HalfTime("b", 12), wire.CrossingTime(b, new Rational(1, 2), 12));
        Assert.Throws<ArgumentException>(() => new RcSection(a, CircuitNode.Ground, 1, 1));
    }

    [Theory]
    [InlineData("GateNetwork.Nets(out var a, out var b); BooleanExpression f = a & !b | a; var g = new Gate(a, f, 1);", null)]
    [InlineData("var g = new Gate(\"y\", \"a\", 1); var h = new Gate(\"y\", BooleanExpression.Variable(\"a\"), 1);", null)]
    [InlineData("Circuit.Nodes(out var v, out var w); GateNetwork.Nets(out var a); var x = v & a;", "CS0019")]
    [InlineData("Circuit.Nodes(out var v); GateNetwork.Nets(out var a); var x = new Gate(v, a, 1);", "CS1503")]
    [InlineData("GateNetwork.Nets(out var a); var x = new Gate(a, a, 1.Ohms());", "CS1503")]
    [InlineData("Circuit.Nodes(out var v, out var w); var x = new RcSection(v, w, 2.Picofarads(), 1);", "CS1503")]
    [InlineData("Circuit.Nodes(out var v, out var w); var x = new RcSection(v, w, 1.Ohms(), 2.Nanoseconds());", "CS1503")]
    [InlineData("GateNetwork.Nets(out var a); Circuit.Nodes(out var v); RcTree t = [new(v, v, 1, 1)]; var x = t.ElmoreDelay(a);", "CS1503")]
    public void Misuse_does_not_compile(string statements, string? error)
    {
        var code = $$"""
            using AxiomSharp.Circuits;
            using AxiomSharp.Logic;
            using AxiomSharp.Units.Quantities;

            public static class Sample
            {
                public static void Run() { {{statements}} }
            }
            """;
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

        Assert.Equal(error is null ? [] : [error], errors.Select(d => d.Id).Distinct());
    }
}
