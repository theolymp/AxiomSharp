using AxiomSharp.Circuits;
using AxiomSharp.Core.Expressions;
using static AxiomSharp.Circuits.CircuitNode;

namespace AxiomSharp.Circuits.Tests;

public class WiringPartTests
{
    [Fact]
    public void SourcePolarityFollowsTheDirectionOfTheChain()
    {
        Circuit.Nodes(out var a);
        var u = Part.VoltageSource(6, "u");
        var i = Part.CurrentSource(2, "i");

        Circuit forward = [a & u & Ground, a & Part.Resistor(1) & Ground];
        Circuit backward = [Ground & u & a, a & Part.Resistor(1) & Ground];
        Circuit drawing = [a & i & Ground, a & Part.Resistor(1) & Ground];
        Circuit feeding = [Ground & i & a, a & Part.Resistor(1) & Ground];

        Assert.Equal("6", forward.SolveDc().Voltage(a).ToString());
        Assert.Equal("-6", backward.SolveDc().Voltage(a).ToString());
        // a current source drives its current from the left end through itself to the right end
        Assert.Equal("-2", drawing.SolveDc().Voltage(a).ToString());
        Assert.Equal("2", feeding.SolveDc().Voltage(a).ToString());
    }

    [Fact]
    public void InductorInitialValuesAndSinusoidalSources()
    {
        Circuit.Nodes(out var a, out var b);
        var u = Part.VoltageSource(10, 1, 3, "u");
        var r = Part.Resistor(3, "r");
        var l = Part.Inductor(4, 5, "l");
        var c = Part.Capacitor(2, 7, "c");

        Circuit objects = [a & u & Ground, a & r & b & (l | c) & Ground];
        Circuit strings =
        [
            new VoltageSource("u", "a", "0", 10) { Phase = 1, AngularFrequency = 3 },
            new Resistor("r", "a", "b", 3),
            new Inductor("l", "b", "0", 4) { InitialCurrent = 5 },
            new Capacitor("c", "b", "0", 2) { InitialVoltage = 7 },
        ];

        Assert.Equal(strings, objects);
    }

    [Fact]
    public void ControlledSourcesTakeTheControllingPart()
    {
        Circuit.Nodes(out var a, out var b, out var c, out var d, out var e);
        var u = Part.VoltageSource(1, "u");
        var r = Part.Resistor(2, "r");
        var load = Part.Resistor(1);

        Circuit objects =
        [
            a & u & Ground, a & r & Ground,
            b & Part.VoltageControlledVoltageSource(3, r, "e") & Ground, b & load & Ground,
            Ground & Part.VoltageControlledCurrentSource(4, a, Ground, "g") & c, c & Part.Resistor(1) & Ground,
            d & Part.CurrentControlledVoltageSource(5, r, "h") & Ground, d & Part.Resistor(1) & Ground,
            Ground & Part.CurrentControlledCurrentSource(6, r, "f") & e, e & Part.Resistor(1) & Ground,
        ];
        var dc = objects.SolveDc();

        // 1 V across r, so 1/2 A through it
        Assert.Equal(["3", "4", "5/2", "3"], new[] { b, c, d, e }.Select(n => dc.Voltage(n).ToString()));
    }

    [Fact]
    public void AControlOutsideTheCircuitIsAnError()
    {
        Circuit.Nodes(out var a);
        var h = Part.CurrentControlledVoltageSource(5, Part.Resistor(1, "elsewhere"));

        var error = Assert.Throws<ArgumentException>(() => Circuit.Create([a & h & Ground]));
        Assert.Contains("elsewhere", error.Message);
    }

    [Fact]
    public void TransformerByWindings()
    {
        Circuit.Nodes(out var a, out var b);
        var t = Part.IdealTransformer(2, "t");

        Circuit objects =
        [
            a & Part.VoltageSource(8, "u") & Ground, a & t.Primary & Ground,
            b & t.Secondary & Ground, b & Part.Resistor(2, "r") & Ground,
        ];

        // v1 = n v2
        Assert.Equal("4", objects.SolveDc().Voltage(b).ToString());
        Assert.IsType<IdealTransformer>(objects["t"]);
        Assert.Throws<InvalidOperationException>(() => Circuit.Create([a & t.Primary & Ground]).SolveDc());
    }

    [Fact]
    public void CouplingListedOnItsOwn()
    {
        Circuit.Nodes(out var a, out var b);
        var l1 = Part.Inductor(4, name: "l1");
        var l2 = Part.Inductor(1, name: "l2");

        Circuit objects =
        [
            a & Part.VoltageSource(1, "u") & Ground, a & l1 & Ground,
            b & l2 & Ground, b & Part.Resistor(1, "r") & Ground,
            Part.Coupling(l1, l2, 1, "k"),
        ];
        Circuit strings =
        [
            new VoltageSource("u", "a", "0", 1), new Inductor("l1", "a", "0", 4), new Inductor("l2", "b", "0", 1),
            new Resistor("r", "b", "0", 1), new MutualInductance("k", "l1", "l2", 1),
        ];

        Assert.Equal(strings.TransferFunction("u", "b"), objects.TransferFunction("u", b));
    }
}
