using AxiomSharp.Quantum;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/quantum.md (hydrogen-like and oscillator states).</summary>
public class BoundStateExamples
{
    [Fact]
    public void Hydrogen()
    {
        #region Hydrogen
        var s2 = HydrogenState.Of(n: 2, l: 0);
        var r = Expression.Variable("r");                         // in Bohr radii

        var radial = s2.Radial(r);                                // (1/√2)(1 − r/2) e^(−r/2)
        Rational mean = s2.Expectation(1);                        // <r> = 6
        var nodes = s2.NodeRadii();                               // r = 2
        var likely = s2.MostLikelyRadius();                       // 3 + √5, exact
        Rational energy = s2.EnergyInRydberg;                     // −1/4

        var line = HydrogenState.Of(2, 1).TransitionTo(HydrogenState.Of(1, 0), HydrogenState.RydbergCodata2022);
        string picture = HydrogenState.Of(3, 2).SectionSvg();     // the orbital in the x-z plane
        #endregion

        Assert.NotNull(radial);
        Assert.Equal(6, mean);
        Assert.Equal(2, nodes.Single().ToDouble(), 1e-20);
        Assert.Equal(3 + Math.Sqrt(5), likely!.Evaluate(30).ToDouble(), 1e-12);
        Assert.Equal(new Rational(-1, 4), energy);
        Assert.Equal(121.5e-9, line.Wavelength!.Value.Evaluate(30).ToDouble(), 0.1e-9);
        Assert.True(line.DipoleAllowed);
        Assert.Contains("<rect", picture);
    }

    [Fact]
    public void Oscillator()
    {
        #region Oscillator
        var state = new OscillatorState(2);
        var xi = Expression.Variable("xi");                       // position in oscillator lengths

        var wave = state.WaveFunction(xi);
        Rational square = state.Expectation(2);                   // 5/2
        Rational momentum = state.SquaredMomentumExpectation;     // 5/2, the virial theorem
        var energy = state.Energy(1000);                          // ħω (2 + 1/2)
        #endregion

        Assert.NotNull(wave);
        Assert.Equal(new Rational(5, 2), square);
        Assert.Equal(square, momentum);
        Assert.Equal(1, energy.Value.Evaluate(40).ToDouble() / (1.054571817e-34 * 2500), 1e-9);
    }
}
