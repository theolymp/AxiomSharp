using AxiomSharp.Circuits;
using AxiomSharp.Core.NumberSystems;
using static AxiomSharp.Circuits.CircuitNode;

namespace AxiomSharp.Circuits.Tests;

public class WiringBlockTests
{
    private static (Circuit Circuit, CircuitNode In, CircuitNode Mid, CircuitNode Out) SallenKey()
    {
        Circuit.Nodes(out var input, out var mid, out var output);
        var ra = Part.Resistor(1);
        var rb = Part.Resistor(1);
        var c1 = Part.Capacitor(2);
        var c2 = Part.Capacitor(new Rational(1, 2));
        var op = Part.IdealOpAmp();
        return ([input & ra & mid & rb & op.Plus & c2 & Ground, mid & c1 & output, op.Minus & op.Out & output], input, mid, output);
    }

    [Fact]
    public void ABlockUsedTwice()
    {
        var (stage, input, mid, output) = SallenKey();
        Circuit.Nodes(out var vin, out var vout);
        var src = Part.VoltageSource(1);
        var s1 = Part.Block(stage, input, output);
        var s2 = Part.Block(stage, input, output);

        Circuit filter = [vin & src & Ground, vin & s1 & s2 & vout];

        Assert.Equal(["src", "s1_ra", "s1_rb", "s1_op", "s1_c2", "s1_c1", "s2_ra", "s2_rb", "s2_op", "s2_c2", "s2_c1"],
            filter.Elements.Select(e => e.Name));
        // the op amp of the first stage decouples them: the square of 1/(s^2 + s + 1)
        Assert.Equal<Rational>([1, 2, 3, 2, 1], filter.TransferFunction(src, vout).Denominator.Coefficients);
        Assert.Equal(filter.TransferFunction(src, s1.B), filter.TransferFunction("src", "s1_output"));
        Assert.Equal(filter.TransferFunction(src, s2[mid]), filter.TransferFunction("src", "s2_mid"));
        Assert.Equal(filter.TransferFunction(src, s1[mid]), filter.TransferFunction(src, filter["s1_c1"].First));
    }

    [Fact]
    public void BlocksInBlocksAndSeveralPorts()
    {
        Circuit.Nodes(out var x, out var y, out var z);
        Circuit pair = [x & Part.Resistor(1, "r") & y, y & Part.Resistor(2, "q") & z];
        var inner = Part.Block(pair, [x, y, z]);
        Circuit.Nodes(out var p, out var q);
        Circuit wrapped = [inner[x] & p, inner[z] & q, inner[y] & Part.Resistor(4, "load") & Ground];
        var outer = Part.Block(wrapped, p, q);
        Circuit.Nodes(out var a, out var b);

        Circuit circuit = [a & Part.VoltageSource(14, "u") & Ground, a & outer & b, b & Part.Resistor(1, "rb") & Ground];
        var dc = circuit.SolveDc();

        // divider 1 ohm over 4 || (2 + 1) = 12/7: 14 * (12/7) / (19/7) = 168/19
        Assert.Equal("168/19", dc.Voltage(outer[inner[y]]).ToString());
        Assert.Contains(circuit.Elements, e => e.Name == "outer_inner_q");
        Assert.Throws<ArgumentException>(() => Circuit.Create([inner & b]));
    }

    [Fact]
    public void AnOpenPortAndWrongPorts()
    {
        var (stage, input, _, output) = SallenKey();
        Circuit.Nodes(out var vin);
        var s = Part.Block(stage, input, output);
        Circuit open = [vin & Part.VoltageSource(3, "u") & Ground, vin & s.A];

        Assert.Equal("3", open.SolveDc().Voltage(s.B).ToString());
        Assert.Throws<ArgumentException>(() => Part.Block(stage, input, Ground));
        Assert.Throws<ArgumentException>(() => Part.Block(stage, input, input));
        Assert.Throws<ArgumentException>(() => Part.Block(stage, input, new CircuitNode("nowhere")));
        Assert.Throws<ArgumentException>(() => s[new CircuitNode("nowhere")]);
    }

    [Fact]
    public void NamesInsideBlocksDoNotBreakTheLatex()
    {
        var (stage, input, _, output) = SallenKey();
        Circuit.Nodes(out var vin);
        Circuit filter = [vin & Part.VoltageSource(1, "u") & Ground, vin & Part.Block(stage, input, output, "s1")];

        var latex = filter.SolveDc().ToLatex();

        Assert.Contains(@"I_{\mathrm{u}}", latex);
        Assert.Contains(@"I_{\mathrm{s1_ra}}", latex);
        Assert.Contains(@"V_{\mathrm{s1\_rb\_b}}", latex);
    }

    [Fact]
    public void PartsInsideABlockByObject()
    {
        Circuit.Nodes(out var x, out var y);
        var r = Part.Resistor(1);
        var ground = Part.Resistor(3);
        Circuit half = [x & r & y & ground & Ground];
        var inner = Part.Block(half, x, y);
        Circuit.Nodes(out var p, out var q);
        Circuit wrapped = [p & inner & q];
        var outer = Part.Block(wrapped, p, q);
        Circuit.Nodes(out var a, out var b);
        var u = Part.VoltageSource(8);
        var tap = Part.Resistor(1_000_000);

        Circuit circuit = [a & u & Ground, a & outer & b];
        var dc = circuit.SolveDc();

        // 8 V over 1 + 3 ohm
        Assert.Equal("2", dc.Voltage(outer[inner][r]).ToString());
        Assert.Equal("2", dc.Current(outer[inner][ground]).ToString());
        Assert.Equal("6", dc.Voltage(outer[inner][r].B).ToString());
        Assert.Equal("6", dc.Voltage(outer[inner[ground].A]).ToString());
        Assert.Equal("6", dc.Voltage(outer[inner][y]).ToString());
        Assert.Equal("0", dc.Voltage(outer[inner][ground].B).ToString());
        Assert.Equal(circuit["outer_inner_r"], circuit[outer[inner][r]]);
        Circuit tapped = circuit + (outer[inner][r].B & tap & outer[inner][ground].B);
        // 1 MOhm beside 3 ohm
        Assert.Equal("24000000/4000003", tapped.SolveDc().Voltage(tap).ToString());
        Assert.Throws<InvalidOperationException>(() => a & outer[inner][r] & b);
        Assert.Throws<InvalidOperationException>(() => a & (outer[inner][r] | tap) & b);
        Assert.Throws<InvalidOperationException>(() => a & outer[inner] & b);
        Assert.Throws<ArgumentException>(() => outer[tap]);
        Assert.Throws<ArgumentException>(() => dc.Voltage(r));
    }
}
