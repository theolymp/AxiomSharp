using AxiomSharp.Circuits;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Logic;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples on synthesis and stuck-at faults (docs/modules/circuits.md).</summary>
public class SynthesisAndFaultExamples
{
    private enum Lamp { Off, Dim, Bright }

    private enum Button { None, Press }

    [Fact]
    public void Synthesis()
    {
        var lamp = StateMachine.Moore(Lamp.Off,
            [(Lamp.Off, 0), (Lamp.Dim, 1), (Lamp.Bright, 2)],
            (Lamp.Off, Button.None, Lamp.Off), (Lamp.Off, Button.Press, Lamp.Dim),
            (Lamp.Dim, Button.None, Lamp.Dim), (Lamp.Dim, Button.Press, Lamp.Bright),
            (Lamp.Bright, Button.None, Lamp.Bright), (Lamp.Bright, Button.Press, Lamp.Off));

        #region Synthesis
        var design = lamp.Synthesize(StateEncoding.OneHot, FlipFlop.T);

        var codes = design.Simulate(Button.Press, Button.Press);   // output codes 00, 01, 10
        var verilog = design.ToVerilog();                          // module with clock, reset and registers
        int registers = design.Registers.Length;                   // 3
        int unused = design.Equations.UnusedCodes.Length;          // 2^3 - 3 = 5
        #endregion

        Assert.Equal(["00", "01", "10"], codes.ToArray());
        Assert.Contains("module", verilog.Code);
        Assert.Contains("rst", verilog.Code);
        Assert.Equal(3, registers);
        Assert.Equal(5, unused);
    }

    [Fact]
    public void StuckAt()
    {
        #region StuckAtFaults
        var a = new BooleanVariable("a");
        var b = new BooleanVariable("b");
        var c = new BooleanVariable("c");
        var y = new BooleanVariable("y");

        // b & c is the consensus of the other two terms and therefore redundant
        var net = GateNetwork.From((a & b) | (!a & c) | (b & c), y, 0);

        var test = net.TestPatternFor(StuckAtFault.Zero(a));   // Testable, with a pattern
        var set = net.TestSet();                               // patterns for all testable faults
        Rational coverage = set.Coverage;                      // below 1: some faults are redundant
        #endregion

        Assert.Equal(FaultStatus.Testable, test.Status);
        Assert.NotEmpty(set.Redundant);
        Assert.True(coverage < 1);
    }
}
