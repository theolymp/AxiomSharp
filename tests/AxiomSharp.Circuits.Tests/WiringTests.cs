using AxiomSharp.Circuits;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using static AxiomSharp.Circuits.CircuitNode;

namespace AxiomSharp.Circuits.Tests;

public class WiringTests
{
    private static Circuit Divider() =>
    [
        new VoltageSource("u", "vin", "0", 12),
        new Resistor("r1", "vin", "vout", 1000),
        new Resistor("r2", "vout", "0", 2000),
    ];

    [Fact]
    public void ChainsGiveTheElementsOfTheStringForm()
    {
        Circuit.Nodes(out var vin, out var vout);
        var u = Part.VoltageSource(12, name: "u");
        var r1 = Part.Resistor(1000, name: "r1");
        var r2 = Part.Resistor(2000, name: "r2");

        Circuit divider = [vin & u & Ground, vin & r1 & vout & r2 & Ground];

        Assert.Equal(Divider(), divider);
        Assert.Equal("vin", vin.Name);
        // 12 V over 1000 + 2000 ohm
        Assert.Equal("8", divider.SolveDc().Voltage(vout).ToString());
        Assert.Equal(Expression.Constant(new Rational(1, 250)), divider.SolveDc().Current("r1"));
    }

    [Fact]
    public void StarAndPlugGiveTheSameChain()
    {
        Circuit.Nodes(out var vin, out var vout);
        var u = Part.VoltageSource(12);
        var r1 = Part.Resistor(1000);
        var r2 = Part.Resistor(2000);
        var c = Part.Capacitor(1);
        Circuit expected = [vin & u & Ground, vin & r1 & vout & (r2 | c) & Ground];

        Assert.Equal(expected, Circuit.Create([vin * u * Ground, vin * r1 & vout * (r2 | c) & Ground]));
        Assert.Equal(expected, Circuit.Create([vin.Plug(u, Ground), vin.Plug(r1, vout, r2 | c, Ground)]));
        Assert.Equal(expected, Circuit.Create([u.A.Plug(vin), u.B.Plug(Ground), r1.Plug(vout, r2 | c, Ground), vin & r1.A]));
    }

    [Fact]
    public void CompoundAssignmentAppendsToAChain()
    {
        Circuit.Nodes(out var vin, out var vout);
        var u = Part.VoltageSource(12);
        var r1 = Part.Resistor(1000);
        var r2 = Part.Resistor(2000);
        var start = vin & r1;
        var chain = start;
        chain &= vout;
        chain *= r2;
        chain &= Ground;

        Assert.Equal(Circuit.Create([vin & r1 & vout & r2 & Ground, vin & u & Ground]), Circuit.Create([chain, vin & u & Ground]));
        // the chain that was extended is unchanged: R1 is still open at its far end
        Assert.Throws<InvalidOperationException>(() => Circuit.Create([start, vin & u & Ground]).SolveDc());
    }

    [Fact]
    public void SallenKeyByPins()
    {
        Circuit.Nodes(out var input, out var mid, out var output);
        var src = Part.VoltageSource(1, name: "U");
        var ra = Part.Resistor(1);
        var rb = Part.Resistor(1);
        var c1 = Part.Capacitor(2);
        var c2 = Part.Capacitor(new Rational(1, 2));
        var op = Part.IdealOpAmp();

        Circuit filter = [input & src & Ground, input & ra & mid & rb & op.Plus & c2 & Ground, mid & c1 & output, op.Minus & op.Out & output];

        var g = filter.TransferFunction("U", output);
        Assert.Equal<Rational>([1, 1, 1], g.Denominator.Coefficients);
    }

    [Fact]
    public void UnnamedPartsAreNumberedByPlacementAndNetsNamedByTheirFirstPin()
    {
        Circuit.Nodes(out var a);
        Circuit c = [a & Part.VoltageSource(1) & Ground, a & Part.Resistor(1) & Part.Resistor(1) & Ground];

        Assert.Equal(["V1", "R1", "R2"], c.Elements.Select(e => e.Name));
        Assert.Equal("R1_b", c["R1"].Second.Name);
    }

    [Fact]
    public void JoinedNamesBothStayUsableAlsoWithPlusAssign()
    {
        Circuit.Nodes(out var vin, out var p, out var q);
        Circuit c = [vin & Part.VoltageSource(12) & Ground, vin & Part.Resistor(1) & p];
        c += q & Part.Resistor(2) & Ground;
        c += p & q;

        var dc = c.SolveDc();
        Assert.Equal("8", dc.Voltage(p).ToString());
        Assert.Equal("8", dc.Voltage(q).ToString());
    }

    [Fact]
    public void JoiningWithGroundRenamesTheNode()
    {
        Circuit.Nodes(out var vin, out var low);
        var r = Part.Resistor(1, "r");
        Circuit c = [vin & Part.VoltageSource(12) & Ground, vin & r & low, low & Ground];

        Assert.True(c["r"].Second.IsGround);
        Assert.Equal("0", c.SolveDc().Voltage(low).ToString());
    }

    [Fact]
    public void ADanglingPinNamesPartAndPin()
    {
        var r = Part.Resistor(1, "load");
        Circuit.Nodes(out var vin);
        Circuit c = [vin & Part.VoltageSource(1) & Ground, vin & r];

        var error = Assert.Throws<InvalidOperationException>(() => c.SolveDc());
        Assert.Contains("Pin B of load", error.Message);
        Assert.Throws<InvalidOperationException>(() => c.ToSpice());
    }

    [Fact]
    public void APartIsPlacedOnceAndNamesAreUnique()
    {
        var r = Part.Resistor(1, "r");
        Circuit.Nodes(out var a);

        Assert.Throws<ArgumentException>(() => Circuit.Create([a & r & Ground, a & r & Ground]));
        Assert.Throws<ArgumentException>(() => Circuit.Create([a & r & Ground, a & Part.Resistor(2, "r") & Ground]));

        Circuit one = [a & r & Ground];
        Circuit two = [a & r & Ground];    // the same part in two circuits
        Assert.Equal(one, two);
    }

    [Fact]
    public void AnOpAmpIsNotChainedAsAWhole()
    {
        Circuit.Nodes(out var a);
        Assert.Throws<ArgumentException>(() => a & Part.IdealOpAmp());
    }

    [Theory]
    [InlineData("vout & r2 | c & CircuitNode.Ground", "CS0619")]
    [InlineData("vout * r2 | c * CircuitNode.Ground", "CS0619")]
    [InlineData("r1 & r2 | c", "CS0619")]
    [InlineData("r1 | c * vout", "CS0619")]
    [InlineData("vout * r2 | c", "CS0619")]
    [InlineData("vout && vin", "CS0217")]
    [InlineData("vout && r1", "CS0217")]
    [InlineData("(vout & r1) && (vin & r2)", "CS0217")]
    [InlineData("vout + r1", "CS0019")]
    [InlineData("vout - r1 - CircuitNode.Ground", "CS0019")]
    [InlineData("vout - vin", "CS0019")]
    [InlineData("r1 - r2", "CS0019")]
    [InlineData("\"vout\" & CircuitNode.Ground", "CS0619")]
    [InlineData("CircuitNode.Ground & \"vout\"", "CS0619")]
    [InlineData("\"vout\" * CircuitNode.Ground", "CS0619")]
    [InlineData("CircuitNode.Ground * \"vout\"", "CS0619")]
    [InlineData("\"vout\" & r1", "CS0019")]
    [InlineData("vout.Plug()", "CS7036")]
    [InlineData("r1.Plug()", "CS7036")]
    [InlineData("vout.Plug(\"vin\")", "CS1503")]
    [InlineData("vout & (r2 | c) & CircuitNode.Ground", null)]
    [InlineData("vout * (r1 | r2 | c) * CircuitNode.Ground", null)]
    [InlineData("vout & vin * op.Plus & op.Out * (c | r1) & vout", null)]
    [InlineData("vout.Plug(r1, vin, r2 | c, CircuitNode.Ground)", null)]
    [InlineData("op.Plus.Plug(r1).Plug((r2 | c).Plug(vin), c.Plug(vout))", null)]
    public void WhatCompiles(string expression, string? error)
    {
        var code = $$"""
            using AxiomSharp.Circuits;
            static class Sample
            {
                static object Run(CircuitNode vin, CircuitNode vout, TwoTerminal r1, TwoTerminal r2, TwoTerminal c, OpAmp op) => {{expression}};
            }
            """;
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

        Assert.Equal(error is null ? [] : [error], errors.Select(d => d.Id).Distinct());
        if (error == "CS0619" && expression.Contains('|'))
        {
            Assert.All(errors, d => Assert.Contains("brackets", d.GetMessage()));
        }
    }
}
