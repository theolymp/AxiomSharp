using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Earth;
using AxiomSharp.Optics;
using AxiomSharp.Physics;
using AxiomSharp.Units;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Docs.Tests;

public class DoublePathExamples
{
    [Fact]
    public void FastDoublePaths()
    {
        SpecialFunctionRegistration.EnsureRegistered();
        #region double-paths
        var x = Var.New();
        var bessel = Fn.BesselJ(0, x).Compile<double>(x);
        double value = bessel.Invoke(2.404825557695773);                 // near the first zero of J0

        var film = new ThinFilm(1, [FilmLayer.OfThickness(new Rational(23, 10), 60)], new Rational(38, 25));
        var reflectance = new double[3];
        film.Reflectance([450, 550, 650], reflectance);

        var home = GeographicSystem.Wgs84.At(50.Degrees(), 8.Degrees());
        var metres = new double[2];
        home.DistancesTo([0.9, 0.5], [0.2, -1.2], metres);               // radians

        var pendulum = Mechanics.Lagrangian(x, v => v * v / 2 + Fn.Cos(x));
        var first = pendulum.Simulate(0.01).Start((x, 1.0));
        var second = first.Fork().Start((x, 2.0));                       // no new compilation
        #endregion
        Assert.Equal(0, value, 1e-14);
        Assert.Equal(film.AtWavelength(550).Reflectance(12).ToDouble(), reflectance[1], 1e-11);
        Assert.True(metres[0] > 0 && metres[1] > metres[0]);
        Assert.NotEqual(first[x], second[x]);
    }
}
