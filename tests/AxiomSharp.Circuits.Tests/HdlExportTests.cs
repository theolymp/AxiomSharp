using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Logic;

namespace AxiomSharp.Circuits.Tests;

public class HdlExportTests
{
    private static string Lines(params string[] lines) => string.Join('\n', lines) + "\n";

    [Fact]
    public void AnExpressionBecomesACombinationalModule()
    {
        BooleanExpression f = "a AND NOT b";
        Assert.Equal(Lines(
            "// synthesizable, without delays",
            "module circuit (",
            "    input a,",
            "    input b,",
            "    output wire y",
            ");",
            "    assign y = a & (~b);",
            "endmodule"), f.ToVerilog().Code);
        Assert.Equal(Lines(
            "-- synthesizable, without delays",
            "library ieee;",
            "use ieee.std_logic_1164.all;",
            "",
            "entity circuit is",
            "    port (",
            "        a : in std_logic;",
            "        b : in std_logic;",
            "        y : out std_logic",
            "    );",
            "end entity circuit;",
            "",
            "architecture rtl of circuit is",
            "begin",
            "    y <= a and (not b);",
            "end architecture rtl;"), f.ToVhdl().Code);
    }

    [Fact]
    public void DelaysAreWrittenInTheTimeUnit()
    {
        // 3/2 ns is 1500 ps
        GateNetwork net = [new Gate("y", "NOT a", new GateDelay(Expression.Constant(new Rational(3, 2)), 2))];
        var options = new HdlOptions { Delays = true };
        var verilog = net.ToVerilog(options).Code;
        Assert.Contains("`timescale 1ns/1ps\n", verilog);
        Assert.Contains("assign #(1.5, 2) y = ~a;", verilog);
        Assert.Contains("y <= '1' after 1500 ps when (not a) = '1' else '0' after 2000 ps;", net.ToVhdl(options).Code);
        // transport delay cancels overtaken changes: VHDL can say that for two different delays, Verilog cannot
        var transport = options with { Model = DelayModel.Transport };
        Assert.Contains("y <= transport '1' after 1500 ps", net.ToVhdl(transport).Code);
        Assert.Contains("Transport", Assert.Throws<NotSupportedException>(() => net.ToVerilog(transport)).Message);
    }

    [Fact]
    public void ADelayThatCannotBeWrittenIsAnError()
    {
        GateNetwork third = [new Gate("y", "a", Expression.Constant(new Rational(1, 3)))];
        Assert.Contains("multiple", Assert.Throws<NotSupportedException>(() => third.ToVerilog(new() { Delays = true })).Message);
        GateNetwork letters = [new Gate("y", "a", Expression.Variable("t"))];
        Assert.Contains("letters", Assert.Throws<NotSupportedException>(() => letters.ToVhdl(new() { Delays = true })).Message);
        // without delays both can be written
        Assert.Contains("assign y = a;", letters.ToVerilog().Code);
        var fine = new HdlOptions { Delays = true, Precision = HdlTimeUnit.Femtoseconds };
        Assert.Throws<NotSupportedException>(() => third.ToVerilog(fine));
        GateNetwork perInput = [new Gate("y", "a AND b", 2).WithInput("b", 3)];
        Assert.Contains("different delays", Assert.Throws<NotSupportedException>(() => perInput.ToVerilog(new() { Delays = true })).Message);
    }

    [Fact]
    public void NamesAreMadeLegalAndTheMappingIsReturned()
    {
        GateNetwork net =
        [
            new Gate("module", BooleanExpression.Variable("a.b") & BooleanExpression.Variable("a_b"), 0),
            new Gate("Module", !BooleanExpression.Variable("module"), 0),
        ];
        var verilog = net.ToVerilog();
        Assert.Equal("a_b", verilog.Names["a_b"]);
        Assert.Equal("a_b_2", verilog.Names["a.b"]);
        Assert.Equal("module_x", verilog.Names["module"]);
        Assert.Equal("Module", verilog.Names["Module"]);
        Assert.Contains("// name a.b is written a_b_2\n", verilog.Code);
        // VHDL does not distinguish Module from module, and module is no reserved word there
        var vhdl = net.ToVhdl();
        Assert.Equal(2, new[] { vhdl.Names["module"], vhdl.Names["Module"] }.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Theory]
    [InlineData("signal", "signal_x")]
    [InlineData("_x", "x")]
    [InlineData("_1", "n_1")]
    [InlineData("1a", "n_1a")]
    [InlineData("a__b_", "a_b")]
    [InlineData("ä", "n")]
    public void VhdlIdentifiers(string name, string written)
    {
        var names = new HdlNames(HdlLanguage.Vhdl);
        names.Declare(name);
        Assert.Equal(written, names[name]);
    }

    [Fact]
    public void RegistersAreClockedProcesses()
    {
        GateNetwork net = [new Gate("d", "NOT q", 1)];
        var options = new HdlOptions { Registers = [new Register("r", "d", "q")], Reset = "rst" };
        var verilog = net.ToVerilog(options).Code;
        Assert.Contains("input clk,", verilog);
        Assert.Contains("always @(posedge clk)\n        if (rst) q <= 1'b0;\n        else q <= d;", verilog);
        Assert.Contains("if rising_edge(clk) then", net.ToVhdl(options).Code);
        Assert.Throws<ArgumentException>(() => net.ToVerilog(options with { Clock = "d" }));
        Assert.Throws<ArgumentException>(() => net.ToVerilog(options with { Registers = [new Register("r", "nothing", "q")] }));
        var skewed = options with { Delays = true, Registers = [new Register("r", "d", "q") { ClockArrival = (Expression)1 }] };
        Assert.Throws<NotSupportedException>(() => net.ToVerilog(skewed));
    }

    [Fact]
    public void TheTestBenchExpectsWhatTheSimulationComputes()
    {
        // the output of the inverter falls 2 ns after its input rises at 10 ns; the bench checks one tick of 100 fs before and after
        GateNetwork net = [new Gate("y", "NOT a", 2)];
        var bench = net.ToTestBench(HdlLanguage.Vhdl, new() { Delays = true }, ("a", Waveform.Toggle(false, 10))).Code;
        Assert.Contains("a <= '1';", bench);
        Assert.Contains("if count_y /= 1 then", bench);
        Assert.Contains("wait for 1999900 fs;", bench);    // 10 ns to 12 ns less one tick on each side
        Assert.Throws<ArgumentException>(() => net.ToTestBench(HdlLanguage.Vhdl, new()));
    }

    [Fact]
    public void AnUnendingRunNeedsAnEnd()
    {
        GateNetwork ring = [new Gate("a", "NOT c", 1), new Gate("b", "NOT a", 1), new Gate("c", "NOT b", 1)];
        Assert.Throws<InvalidOperationException>(() => ring.ToTestBench(HdlLanguage.Vhdl, new() { Delays = true }));
        Assert.Throws<NotSupportedException>(() => ring.ToTestBench(HdlLanguage.Verilog, new() { Delays = true, Until = 20 }));
        Assert.Throws<NotSupportedException>(() => ring.ToTestBench(HdlLanguage.Vhdl, new()));
    }
}
