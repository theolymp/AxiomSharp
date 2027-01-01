using AxiomSharp.Circuits;
using AxiomSharp.Core.Expressions;
using static AxiomSharp.Circuits.CircuitNode;

namespace AxiomSharp.Circuits.Tests;

public class WiringNameTests
{
    private TwoTerminal? _field;

    [Fact]
    public void PartsTakeTheNameOfTheirVariable()
    {
        var u = Part.VoltageSource(12);
        var load = Part.Resistor(1000);
        var c = Part.Capacitor(2, 7);
        var i = Part.CurrentSource(1);
        var op = Part.IdealOpAmp();
        var t = Part.IdealTransformer(2);
        var k = Part.Coupling(Part.Inductor(1), Part.Inductor(1), 1);
        _field = Part.Resistor(1);

        Assert.Equal(["u", "load", "c", "i", "op", "t", "k", "_field"], new Part[] { u, load, c, i, op, t, k, _field }.Select(p => p.Name));
    }

    [Fact]
    public void AGivenNameWinsAndACallThatIsNotAssignedStaysUnnamed()
    {
        var r = Part.Resistor(1, "r7");
        var s = Part.Resistor(1, name: "r8");
        var parts = new[] { Part.Resistor(1) };

        Assert.Equal(["r7", "r8", null], new[] { r, s, parts[0] }.Select(p => p.Name));
    }

    [Fact]
    public void OneCallSiteOneName()
    {
        TwoTerminal One()
        {
            var r = Part.Resistor(1);
            return r;
        }

        Circuit.Nodes(out var a);
        var error = Assert.Throws<ArgumentException>(() => Circuit.Create([a & One() & Ground, a & One() & Ground]));
        Assert.Contains("named r", error.Message);
    }

    [Fact]
    public void CapturedVariablesOfTheCoreStayAsBefore()
    {
        var scope = new SymbolScope();
        var x = scope.Variable();
        var y = Var.New(Domain.Reals);

        Assert.Equal(("x", "y"), (x.Name, y.Name));
    }
}
