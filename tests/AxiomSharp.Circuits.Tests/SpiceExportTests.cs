using System.Collections.Immutable;
using AxiomSharp.Control;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Circuits.Tests;

public class SpiceExportTests
{
    private static Expression N(int n, int d = 1) => Expression.Constant(new Rational(n, d));

    private static string Lines(params string[] lines) => string.Join('\n', lines) + "\n";

    [Fact]
    public void ALowPassIsWrittenLineByLine()
    {
        Circuit circuit =
        [
            new VoltageSource("V1", "in", "0", 5),
            new Resistor("R1", "in", "out", 1500),
            new Capacitor("C1", "out", "0", N(1, 1000000)) { InitialVoltage = N(-5, 2) },
        ];
        Assert.Equal(Lines(
            "* circuit",
            "V1 in 0 DC 5 AC 5",
            "R1 in out 1500",
            "C1 out 0 0.000001 ic=-2.5",
            ".op",
            ".end"), circuit.ToSpice(new() { Analyses = [".op"] }).Code);
    }

    [Fact]
    public void ValuesWithoutAFiniteDecimalFormAreRoundedAndListed()
    {
        Circuit circuit = [new VoltageSource("source", "1 a", "GND", Expression.Variable("U")), new Resistor("load", "1 a", "0", N(1, 3))];
        Assert.Throws<ArgumentException>(() => circuit.ToSpice());
        var options = new SpiceOptions { Digits = 4, Values = ImmutableDictionary<string, Rational>.Empty.Add("U", new Rational(2, 3)) };
        var netlist = circuit.ToSpice(options);
        Assert.Equal("1_a", netlist.Nodes["1 a"]);
        Assert.Equal("V_source", netlist.Elements["source"]);
        Assert.Equal(Lines(
            "* circuit",
            "* rounded to 4 significant digits: V_source, R_load",
            "V_source 1_a 0 DC 0.6667 AC 0.6667",
            "R_load 1_a 0 0.3333",
            ".end"), netlist.Code);
        Assert.Throws<ArgumentOutOfRangeException>(() => circuit.ToSpice(options with { Digits = 101 }));
        Assert.Contains("R_load 1_a 0 0." + new string('3', 100) + "\n", circuit.ToSpice(options with { Digits = 100 }).Code);
    }

    [Fact]
    public void ControllingCurrentsAreReadByASourceOfZeroVolts()
    {
        Circuit circuit =
        [
            new VoltageSource("V1", "a", "0", 1),
            new Resistor("R1", "a", "0", 2),
            new CurrentControlledCurrentSource("F1", "b", "0", "R1", 3),
            new Resistor("R2", "b", "0", 4),
        ];
        var code = circuit.ToSpice().Code;
        Assert.Contains("V_sense_R1 a sense_R1 0\nR1 sense_R1 0 2\n", code);
        Assert.Contains("F1 b 0 V_sense_R1 3\n", code);
    }

    [Fact]
    public void AnOpAmpNeedsAFiniteGain()
    {
        Circuit follower = [new VoltageSource("V1", "in", "0", 1), new IdealOpAmp("A", "in", "out", "out"), new Resistor("R", "out", "0", 1)];
        Assert.Contains("OpAmpGain", Assert.Throws<NotSupportedException>(() => follower.ToSpice()).Message);
        Assert.Contains("E_A out 0 in out 1000000\n", follower.ToSpice(new() { OpAmpGain = 1000000 }).Code);
    }

    [Fact]
    public void ATransferFunctionBecomesALaplaceFilter()
    {
        // 1/(1 + s/2) = 2/(2 + s)
        var h = new TransferFunction(Polynomial.Of([new Rational(1)]), Polynomial.Of([new Rational(1), new Rational(1, 2)]));
        Assert.Contains("V(out) <+ laplace_nd(V(in), '{2.0}, '{2.0, 1.0});\n", h.ToVerilogA("lowpass"));
        Assert.Throws<NotSupportedException>(() => new TransferFunction(Polynomial.Of([new Rational(0), 1]), Polynomial.Of([new Rational(1)])).ToVerilogA());
        Assert.Throws<ArgumentException>(() => h.ToVerilogA("1x"));
    }
}
