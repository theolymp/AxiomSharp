using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Optics.Tests;

public class RangeTests
{
    private static Expression E(long n, long d = 1) => Expression.Constant(new Rational(n, d));

    [Fact]
    public void GrazingOrdersSurviveAnArcsineOfIncidence()
    {
        // d = 3, lambda = 2, sin(theta_i) = 1/3: sin(theta_m) = (1 + 2m)/3 lies in [-1, 1] for m = -2..1
        Assert.Equal([-2, -1, 0, 1], new Grating(3).Orders(2, Fn.Asin(E(1, 3))));
    }

    [Fact]
    public void PrincipalMaximumAtAnAngleOfTheGratingItself()
    {
        // first order of d = 3 at lambda = 1 is a principal maximum of 5 ideal slits
        var angle = new Grating(3).Angle(1, (Expression)1);
        Assert.Equal(E(1), Diffraction.Slits(5, 0, 3, 1, angle));
    }

    [Fact]
    public void CriticalAngleIsRefusedByTheStackToo()
    {
        var film = new ThinFilm(E(3, 2), [], 1) { Incidence = Refraction.CriticalAngle(E(3, 2), 1) };
        Assert.Throws<InvalidOperationException>(() => film.Reflectance());
    }

    [Fact]
    public void DetuningReachesThicknessLayers()
    {
        // n d = 4/3 * 300 = 400: at lambda = 800 the layer is half a wave (R = 0), at 1600 a quarter wave
        var film = new ThinFilm(1, [FilmLayer.OfThickness(E(4, 3), E(300))], 1).AtWavelength(800);
        Assert.Equal(0, film.Reflectance(8).ToDouble(), 1e-8);
        // R = ((1 - 16/9)/(1 + 16/9))^2 = (7/25)^2
        Assert.Equal(0.0784, film.Detuned(E(1, 2)).Reflectance(8).ToDouble(), 1e-8);
        Assert.Throws<InvalidOperationException>(() => new ThinFilm(1, [FilmLayer.OfThickness(E(4, 3), E(300))], 1).Detuned(2));
    }

    [Fact]
    public void PhaseLayersAndBadWavelengthsAreRefused()
    {
        var coated = new ThinFilm(1, [FilmLayer.QuarterWave(E(7, 5))], E(3, 2));
        Assert.Throws<InvalidOperationException>(() => coated.AtWavelength(700));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ThinFilm(1, [], 1) { Wavelength = -600 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ThinFilm(1, [], 1) { Wavelength = 0 });
    }

    [Fact]
    public void ImpossibleAnglesAreRefused()
    {
        var third = Fn.Pi / 3;
        Assert.Throws<ArgumentOutOfRangeException>(() => Refraction.Angle(1, E(3, 2), 2 * third));
        Assert.Throws<ArgumentOutOfRangeException>(() => Diffraction.SingleSlit((Expression)1, 1, Fn.Pi));
        Assert.Throws<ArgumentOutOfRangeException>(() => Diffraction.Slits(2, 3, 1, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Grating(3).Sine(1, 1, Fn.Pi));
        Assert.Throws<ArgumentOutOfRangeException>(() => FabryPerot.WavelengthSpacing(600, 1, 10000, Fn.Pi / 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => FabryPerot.WavelengthSpacing(600, 1, 10000, 2 * third));
        Assert.Throws<InvalidOperationException>(() => Prism.Deviation(E(1, 2), third, third));
        Assert.Throws<ArgumentOutOfRangeException>(() => Prism.MinimumDeviation(E(3, 2), 2 * Fn.Pi));
        Assert.Throws<ArgumentOutOfRangeException>(() => Prism.Index(2 * Fn.Pi, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Prism.Index(third, 5 * Fn.Pi / 6));
    }

    [Fact]
    public void LettersListWhatTheyHaveToSatisfy()
    {
        var theta = Expression.Variable("theta");
        var film = new ThinFilm(E(3, 2), [], 1) { Incidence = theta };
        // theta in [0, pi/2) and 1 - (3/2 sin theta)^2 > 0 in the substrate
        Assert.Equal(3, film.Conditions.Length);
        Assert.Equal(3, FresnelCoefficients.At(E(3, 2), 1, theta).Conditions.Length);
    }
}
