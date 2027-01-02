using AxiomSharp.Logic;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples on state machines and decision diagrams (docs/modules/logic.md).</summary>
public class StateMachineExamples
{
    private enum Lamp { Off, Dim, Bright }

    private enum Button { None, Press }

    [Fact]
    public void StateMachines()
    {
        #region StateMachines
        // Moore machine: the output belongs to the state
        var lamp = StateMachine.Moore(Lamp.Off,
            [(Lamp.Off, 0), (Lamp.Dim, 1), (Lamp.Bright, 2)],
            (Lamp.Off, Button.None, Lamp.Off), (Lamp.Off, Button.Press, Lamp.Dim),
            (Lamp.Dim, Button.None, Lamp.Dim), (Lamp.Dim, Button.Press, Lamp.Bright),
            (Lamp.Bright, Button.None, Lamp.Bright), (Lamp.Bright, Button.Press, Lamp.Off));

        var run = lamp.Run(Button.Press, Button.None, Button.Press);   // Off, Dim, Dim, Bright
        var word = lamp.DistinguishingWord(Lamp.Off, Lamp.Dim);        // empty: the outputs differ at once
        var minimal = lamp.Minimize();                                 // already minimal: 3 states
        var equations = lamp.Equations(StateEncoding.Gray);            // q1, q0 and one unused code
        var svg = lamp.ToSvg();
        #endregion

        Assert.Equal(Lamp.Bright, run.Final);
        Assert.Empty(word!.Value);
        Assert.Equal(3, minimal.Machine.States.Length);
        Assert.Single(equations.UnusedCodes);
        Assert.StartsWith("<svg", svg);
    }

    [Fact]
    public void DecisionDiagrams()
    {
        #region DecisionDiagrams
        var a = new BooleanVariable("a");
        var b = new BooleanVariable("b");
        var c = new BooleanVariable("c");

        var f = Bdd.Of((a & b) | c);
        var count = f.CountModels();                           // 5 of 8
        bool same = f.Equals(Bdd.Of((c | a) & (c | b)));       // true
        var best = f.Sifted();                                 // a variable order with few nodes
        var picture = f.ToSvg();
        #endregion

        Assert.Equal(5, count);
        Assert.True(same);
        Assert.Equal(5, best.NodeCount);
        Assert.StartsWith("<svg", picture);
    }
}
