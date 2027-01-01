using AxiomSharp.Astronomy;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Physics;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Xunit;

namespace AxiomSharp.Docs.Tests;

public class AstronomyExamples
{
    [Fact]
    public void NominalValues()
    {
        #region Nominal
        var mu = NominalConstants.SolarGravitationalParameter;                      // 132712440000000000000 m^3/s^2
        var diameter = (2 * NominalConstants.SolarRadius).ToQuantity();             // 1391400000 m
        #endregion

        Assert.Equal("132712440000000000000 m^3/s^2", mu.ToString());
        Assert.Equal("1391400000 m", diameter.ToString());
    }

    [Fact]
    public void AnOrbit()
    {
        #region Orbit
        var orbit = Orbit.FromApsides(1, 1, 3);                 // mu = 1: an ellipse with a = 2, e = 1/2
        var energy = orbit.SpecificEnergy;                      // -1/4 J/kg
        var period = orbit.Period;                              // 2 pi sqrt(8) s
        var low = Orbit.Circle(NominalConstants.TerrestrialGravitationalParameter, 6_778.Kilometers());
        var minutes = low.Period.Value.Evaluate(20).ToDouble() / 60;   // about 92.6
        var e = Var.New();
        var open = Orbit.FromPeriapsis(1, 1, e);                // Undecided, with the condition e >= 0
        #endregion

        Assert.Equal(new Rational(1, 2), ((ConstantExpression)orbit.Eccentricity).Value);
        Assert.Equal("-1/4 J/kg", energy.ToString());
        Assert.Equal(2 * Math.PI * Math.Sqrt(8), period.Value.Evaluate(20).ToDouble(), 1e-12);
        Assert.Equal(92.56, minutes, 1e-2);
        Assert.Equal(OrbitKind.Undecided, open.Kind);
    }

    [Fact]
    public void KeplerAndBarker()
    {
        #region Kepler
        var ellipse = Orbit.Ellipse(1, 2, Rational.Parse("1/2"));
        var point = ellipse.After(5, digits: 12);               // x, y, velocity, rounded
        var parabola = Orbit.Parabola(2, 1);
        var vertex = parabola.After(new Rational(4, 3));        // exact: nu = 90 degrees, x = 0, y = 2
        #endregion

        Assert.False(point.IsExact);
        var x = point.X.Value.Evaluate(12).ToDouble();
        var y = point.Y.Value.Evaluate(12).ToDouble();
        // the ellipse with the centre at (-a e, 0) = (-1, 0), a = 2, b^2 = 3
        Assert.Equal(1.0, (x + 1) * (x + 1) / 4 + y * y / 3, 1e-10);
        Assert.True(vertex.IsExact);
        Assert.Equal("2 m", vertex.Y.ToString());
    }

    [Fact]
    public void Formulas()
    {
        #region Formulas
        var mu = NominalConstants.TerrestrialGravitationalParameter;
        var geostationary = OrbitFormulas.ThirdLaw.Solve(OrbitVariables.SemiMajorAxis,
            OrbitVariables.Mu.Is(mu), OrbitVariables.Period.Is(new Rational(861_640_905, 10_000)));   // about 42164 km
        #endregion

        Assert.Equal(42_164_170, geostationary.Value.Evaluate(20).ToDouble(), 100.0);
    }

    [Fact]
    public void StateAndElements()
    {
        #region State
        var state = OrbitState.From(1, VectorQuantity.Of(PhysicalUnit.Meter, 1, 0, 0),
            VectorQuantity.Of(PhysicalUnit.MeterPerSecond, 0, 0, Rational.Parse("6/5")));
        var elements = (InclinedElements)state.ToElements();     // polar: i = 90 degrees, node on the x axis
        var i = elements.Inclination.Value;                      // pi/2
        var e = elements.Orbit.Eccentricity;                     // 11/25
        var back = elements.ToState().Evaluate(30);              // the state again, as numbers
        #endregion

        Assert.Equal((Expression.Pi / 2).Simplify(), i);
        Assert.Equal(Expression.Constant(new Rational(11, 25)), e);
        Assert.Equal(1.2, back.Velocity[2].Evaluate(30).ToDouble(), 1e-20);
    }

    [Fact]
    public void Transfers()
    {
        #region Transfer
        var plan = OrbitTransfer.Hohmann(NominalConstants.TerrestrialGravitationalParameter,
            6_678.Kilometers(), 42_164.Kilometers());
        var total = plan.TotalDeltaV.Value;                       // about 3893 m/s, exact with roots
        var which = OrbitTransfer.Compare(1, 16);                 // BiEllipticAlwaysWins
        var ratio = OrbitFormulas.Rocket.Solve(OrbitVariables.MassRatio,
            OrbitVariables.DeltaV.Is(total), OrbitVariables.ExhaustSpeed.Is(4400));
        #endregion

        Assert.Equal(3892.5, total.Evaluate(30).ToDouble(), 1.0);
        Assert.Equal(TransferComparison.BiEllipticAlwaysWins, which);
        Assert.Equal(2.42, ratio.Evaluate(30).ToDouble(), 0.01);
    }

    [Fact]
    public void LagrangePoints()
    {
        #region LagrangePoints
        var g = 6.6743e-11;                                                 // m^3/(kg s^2), measured: you give it
        var earthMoon = ThreeBodySystem.FromMasses(5.972e24.Kilograms(), 7.342e22.Kilograms(), 384_400.Kilometers(), g);
        var l1 = earthMoon.Point(LagrangePointName.L1).X.Value;             // about 3.217e8 m from the barycentre
        var unit = RestrictedThreeBody.Normalised(new Rational(243, 20000));
        var ratio = RestrictedThreeBody.FromMasses(81, 1).MassRatio;        // 1/82, no G needed
        var l4 = unit.Point(LagrangePointName.L4);                          // exact: (1/2 - mu, sqrt(3)/2)
        var stable = unit.Stability(LagrangePointName.L4);                  // LinearlyStable
        #endregion

        Assert.Equal(3.217e8, l1.Evaluate(30).ToDouble(), 1e6);
        Assert.Equal(Expression.Constant(new Rational(1, 82)), ratio);
        Assert.Equal(Expression.Constant(new Rational(9757, 20000)), l4.X);
        Assert.Equal(LinearStability.LinearlyStable, stable);
    }

    [Fact]
    public void CompiledPositions()
    {
        #region Compiled
        var orbit = Orbit.FromPeriapsis(1, 1, Expression.Constant(new Rational(1, 2)));
        var fast = orbit.Compile<double>();                 // every kind of conic, no allocation per call
        var (x, y) = fast.Position(2.5);                    // the same place as orbit.After(...)
        var field = RestrictedThreeBody.Normalised(new Rational(243, 20000)).Compile<float>();
        var height = field.ZeroVelocity(0.5f, 0.5f);        // for level curves
        #endregion

        var exact = orbit.After(Expression.Constant(new Rational(5, 2)), 20);
        Assert.Equal(exact.X.Value.Evaluate(20).ToDouble(), x, 1e-12);
        Assert.Equal(exact.Y.Value.Evaluate(20).ToDouble(), y, 1e-12);
        Assert.True(height > 3);
    }
}
