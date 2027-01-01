using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;
using static AxiomSharp.Optics.Tests.TestValues;

namespace AxiomSharp.Optics.Tests;

public class InterferenceTests
{
    [Fact]
    public void TwoBeams()
    {
        // amplitudes 1 and 2: between (2-1)^2 and (2+1)^2
        Close(9, Interference.TwoBeam(1, 4, 0));
        Close(1, Interference.TwoBeam(1, 4, Fn.Pi));
        Close(5, Interference.TwoBeam(1, 4, (Fn.Pi / 2).Tidy()));
        Close(7, Interference.TwoBeam(1, 4, 0, E(1, 2)));
        Close(0.8, Interference.Visibility(9, 1));
        Close(0.8, Interference.BeamVisibility(1, 4));
        Close(0.4, Interference.BeamVisibility(1, 4, E(1, 2)));
        Close(2 * Math.PI * 3, Interference.PathPhase(3, 1));
        Close(360_000, Interference.CoherenceLength(600, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Interference.TwoBeam(1, 1, 0, 2));
        Assert.Throws<ArgumentException>(() => Interference.Visibility(1, 2));
    }

    [Fact]
    public void FabryPerotIsTheAiryFormulaOfAFilm()
    {
        // a film n = 4/3 in air has faces with R = (1/7)^2; its reflectance is the Fabry-Perot reflection
        var film = new ThinFilm(1, [FilmLayer.OfPhase(E(4, 3), (Fn.Pi / 3).Tidy())], 1);
        var etalon = new FabryPerot(E(1, 49));
        Close(D(film.Reflectance()), etalon.Reflection((2 * Fn.Pi / 3).Tidy()));
    }

    [Fact]
    public void FabryPerotNumbers()
    {
        // R = 1/2: F = 8, T between 1 and 1/9, half value at sin(delta/2) = 1/sqrt 8
        var etalon = new FabryPerot(E(1, 2));
        Close(8, etalon.CoefficientOfFinesse);
        Close(1, etalon.Transmission(0));
        Close(1.0 / 9, etalon.Transmission(Fn.Pi));
        Close(0.5, etalon.Transmission((etalon.HalfWidth() / 2).Value.Tidy()));
        Close(Math.PI * Math.Sqrt(2), etalon.Finesse);
        Close(2 * Math.PI * Math.Sqrt(2), etalon.ResolvingPower(2));
        Assert.Throws<InvalidOperationException>(() => new FabryPerot(E(1, 100)).HalfWidth());
        Assert.Throws<ArgumentOutOfRangeException>(() => new FabryPerot(1));

        // c/(2 L) for L = 1 m
        var spacing = FabryPerot.FrequencySpacing(new Quantity(1, "m"), 1);
        Assert.Equal(149_896_229.0, spacing.In("Hz").ToDouble(), 1e-6);
        Close(18, FabryPerot.WavelengthSpacing(600, 1, 10_000));
        Close(4 * Math.PI, FabryPerot.Phase(1, 1, 1));
    }
}
