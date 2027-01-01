using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Physics;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Astronomy.Tests;

public class OrbitStateTests
{
    private static Expression C(long numerator, long denominator = 1) => Expression.Constant(new Rational(numerator, denominator));

    private static Expression Pi(long numerator, long denominator = 1) => (C(numerator, denominator) * Expression.Pi).Simplify();

    private static void Close(Expression expected, Expression actual, double tolerance = 1e-20)
        => Assert.Equal(0.0, (expected - actual).Simplify().Evaluate(50).ToDouble(), tolerance);

    // mu = 1
    private static OrbitState State(Rational x, Rational y, Rational z, Rational vx, Rational vy, Rational vz)
        => OrbitState.From(1, VectorQuantity.Of("m", x, y, z), VectorQuantity.Of("m/s", vx, vy, vz));

    public static TheoryData<int, int> Quadrants()
    {
        var data = new TheoryData<int, int>();
        foreach (var node in new[] { 30, 120, 210, 300 })
        {
            foreach (var argument in new[] { 40, 130, 220, 310 })
            {
                data.Add(node, argument);
            }
        }

        return data;
    }

    // elements -> state (rounded to 40 places) -> elements gives the angles back
    [Theory]
    [MemberData(nameof(Quadrants))]
    public void ElementsStateElements(int node, int argument)
    {
        var shape = Orbit.FromPeriapsis(1, 1, C(1, 2));
        var state = InclinedElements.Of(shape, 50.Degrees(), ((Rational)node).Degrees(), ((Rational)argument).Degrees(), 250.Degrees())
            .ToState().Evaluate(40);
        var back = Assert.IsType<InclinedElements>(state.ToElements());
        Close(Pi(50, 180), back.Inclination.Value);
        Close(Pi(node, 180), back.Node.Value);
        Close(Pi(argument, 180), back.ArgumentOfPeriapsis.Value);
        Close(Pi(250, 180), back.TrueAnomaly.Value);
        Close(C(1, 2), back.Orbit.Eccentricity);
        Close(C(1), back.Orbit.PeriapsisDistance.Value);
    }

    // r = (1, 0, 0), v = (0, 6/5, 0): periapsis, e = h^2/mu - 1 = 11/25. Running clockwise the point (0, 1, 0) is at 270 degrees.
    [Fact]
    public void AnEquatorialOrbitHasNoNode()
    {
        var prograde = Assert.IsType<EquatorialElements>(State(1, 0, 0, 0, new(6, 5), 0).ToElements());
        Assert.Equal(OrbitSense.Prograde, prograde.Sense);
        Assert.Equal(C(11, 25), prograde.Orbit.Eccentricity);
        Assert.Equal(C(0), prograde.Inclination.Value);
        Assert.Equal(C(0), prograde.PeriapsisLongitude.Value);
        Assert.Equal(C(0), prograde.TrueAnomaly.Value);

        var retrograde = Assert.IsType<EquatorialElements>(State(0, 1, 0, new(6, 5), 0, 0).ToElements());
        Assert.Equal(OrbitSense.Retrograde, retrograde.Sense);
        Assert.Equal(Expression.Pi, retrograde.Inclination.Value);
        Assert.Equal(Pi(3, 2), retrograde.PeriapsisLongitude.Value);
        var again = retrograde.ToState().Evaluate(30);
        Close(C(1), again.Position[1]);
        Close(C(6, 5), again.Velocity[0]);
        Close(C(0), again.Position[0]);
        Close(C(0), again.Velocity[1]);
    }

    [Fact]
    public void ACircleHasNoPeriapsis()
    {
        var flat = Assert.IsType<CircularEquatorialElements>(State(0, 1, 0, -1, 0, 0).ToElements());
        Assert.Equal(Pi(1, 2), flat.TrueLongitude.Value);
        var back = Assert.IsType<CircularEquatorialElements>(State(0, 1, 0, 1, 0, 0).ToElements());
        Assert.Equal(OrbitSense.Retrograde, back.Sense);
        Assert.Equal(Pi(3, 2), back.TrueLongitude.Value);

        // a polar circle through (1, 0, 0) going up: node on the x axis, argument of latitude 0
        var polar = Assert.IsType<CircularInclinedElements>(State(1, 0, 0, 0, 0, 1).ToElements());
        Assert.Equal(Pi(1, 2), polar.Inclination.Value);
        Assert.Equal(C(0), polar.Node.Value);
        Assert.Equal(C(0), polar.ArgumentOfLatitude.Value);
        Assert.True(polar.Orbit.Eccentricity.IsZero);
    }

    // only an exact zero is degenerate
    [Fact]
    public void NearlyDegenerateIsNotDegenerate()
    {
        var tiny = Rational.One / Rational.Pow(10, 30);
        Assert.IsType<EquatorialElements>(State(1, 0, 0, 0, 1 + tiny, 0).ToElements());
        Assert.IsType<InclinedElements>(State(1, 0, 0, 0, 1, tiny).ToElements());
    }

    // mu = 1, r = 2: the energy v^2/2 - 1/2 is negative, zero and positive for v = 0, 1, 2
    [Theory]
    [InlineData(0, RadialMotion.Bound)]
    [InlineData(1, RadialMotion.Marginal)]
    [InlineData(2, RadialMotion.Escaping)]
    public void RadialMotionIsACaseOfItsOwn(int speed, RadialMotion motion)
    {
        var radial = Assert.IsType<RadialElements>(State(0, 2, 0, 0, -speed, 0).ToElements());
        Assert.Equal(motion, radial.Motion);
        Assert.Equal(((C(speed * speed) - 1) / 2).Simplify(), radial.SpecificEnergy.Value);
        Assert.Equal(C(-speed), radial.RadialVelocity.Value);
        Assert.Equal(motion == RadialMotion.Bound ? C(2) : null, radial.LargestDistance?.Value);
        Assert.Equal(C(-speed), radial.ToState().Velocity[1]);
    }

    [Fact]
    public void TheEnergyDecidesTheConic()
    {
        // energy 1/2 - 1/2 = 0
        var parabola = Assert.IsType<EquatorialElements>(State(2, 0, 0, 0, 1, 0).ToElements());
        Assert.Equal(OrbitKind.Parabola, parabola.Orbit.Kind);
        Assert.Equal(OrbitKind.Hyperbola, ((EquatorialElements)State(2, 0, 0, 0, 2, 0).ToElements()).Orbit.Kind);
    }

    // |r| = sqrt 2 is irrational: energy and angular momentum of the elements must be those of the state
    [Fact]
    public void EnergyAndAngularMomentumAreKept()
    {
        var elements = Assert.IsType<InclinedElements>(State(1, 1, 0, new(-1, 2), 0, new(1, 2)).ToElements());
        Close((C(1, 4) - 1 / Expression.Sqrt(2)).Simplify(), elements.Orbit.SpecificEnergy.Value);
        // r x v = (1/2, -1/2, 1/2)
        Close(C(3, 4), Expression.Pow(elements.Orbit.SpecificAngularMomentum.Value, 2));
        var state = elements.ToState().Evaluate(30);
        Close(C(1), state.Position[0]);
        Close(C(1), state.Position[1]);
        Close(C(-1, 2), state.Velocity[0]);
        Close(C(1, 2), state.Velocity[2]);
    }

    [Fact]
    public void WrongInputsAreRefused()
    {
        var circle = Orbit.Circle(1, 1);
        var ellipse = Orbit.FromPeriapsis(1, 1, C(1, 2));
        Assert.Throws<ArgumentException>(() => State(0, 0, 0, 1, 0, 0));
        Assert.Throws<ArgumentException>(() => InclinedElements.Of(circle, 1, 0, 0, 0));
        Assert.Throws<ArgumentException>(() => InclinedElements.Of(ellipse, 180.Degrees(), 0, 0, 0));
        Assert.Throws<ArgumentException>(() => EquatorialElements.Of(circle, OrbitSense.Prograde, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => InclinedElements.Of(ellipse, 4, 0, 0, 0));
        Assert.Throws<DimensionalAnalysisException>(() => OrbitState.From(1, VectorQuantity.Of("s", 1, 0, 0), VectorQuantity.Of("m/s", 1, 0, 0)));
    }
}
