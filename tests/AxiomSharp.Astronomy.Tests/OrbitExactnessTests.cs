using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Physics;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Astronomy.Tests;

public class OrbitExactnessTests
{
    // a letter eccentricity may be 0, and a circle has no periapsis: elements measured from the periapsis need e > 0
    [Fact]
    public void Elements_from_the_periapsis_require_a_positive_eccentricity()
    {
        var e = Expression.Variable("e");
        var orbit = Orbit.FromPeriapsis(1, 1.Meters(), e);
        var condition = new Condition.Relation(e, RelationKind.Greater, 0);

        var inclined = InclinedElements.Of(orbit, 1, 0, 0, 0);
        Assert.Contains(condition, inclined.Orbit.Conditions);
        Assert.Contains(condition, EquatorialElements.Of(orbit, OrbitSense.Prograde, 0, 0).Orbit.Conditions);
        Assert.DoesNotContain(condition, orbit.Conditions);
    }

    // E - e sin E = M holds for the returned E also when e = sqrt(2)/2 is irrational
    [Fact]
    public void Kepler_accepts_an_irrational_eccentricity()
    {
        var e = (Expression.Sqrt(2) / 2).Simplify();
        var orbit = Assert.IsType<EllipticOrbit>(Orbit.FromPeriapsis(Expression.Pi, 1.Meters(), e));

        var x = orbit.SolveKepler(1, 30).Value;

        Assert.Equal(0.0, (x - e * Expression.Sin(x) - 1).Simplify().Evaluate(40).ToDouble(), 1e-28);
    }

    // r = (1, 0, 0), v = (0, 6/5, 0), mu = sqrt(2): energy = 18/25 - sqrt(2) < 0 (ellipse),
    // h = 6/5, p = h^2/mu = 18 sqrt(2)/25 = 1.018..., e = p/|r| - 1 = 18 sqrt(2)/25 - 1
    [Fact]
    public void Elements_accept_an_irrational_gravitational_parameter()
    {
        var state = OrbitState.From(Expression.Sqrt(2), VectorQuantity.Of("m", 1, 0, 0), VectorQuantity.Of("m/s", 0, new Rational(6, 5), 0));

        var elements = Assert.IsType<EquatorialElements>(state.ToElements());

        var ellipse = Assert.IsType<EllipticOrbit>(elements.Orbit);
        var expected = (18 * Expression.Sqrt(2) / 25 - 1).Simplify();
        Assert.Equal(0.0, (ellipse.Eccentricity - expected).Simplify().Evaluate(50).ToDouble(), 1e-30);
    }
}
