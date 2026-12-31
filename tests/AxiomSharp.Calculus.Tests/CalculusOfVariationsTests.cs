using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Calculus of variations: expected values come from classical solutions derived in the comments.</summary>
public class CalculusOfVariationsTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    private static Rational Value(Expression e, params (string Name, Rational Value)[] at)
        => e.Evaluate(at.ToDictionary(v => v.Name, v => v.Value));

    private static VariationalProblem ArcLength() => Variational.Functional((x, y, dy) => Fn.Sqrt(1 + dy * dy));

    private static VariationalProblem Catenary() => Variational.Functional((x, y, dy) => y * Fn.Sqrt(1 + dy * dy));

    [Fact]
    public void ArcLengthHasStraightLinesAsExtremals()
    {
        var arc = ArcLength();
        Assert.True(arc.IsExtremal(3 * X + 1));
        Assert.False(arc.IsExtremal(X * X));

        // no y: y'/s is constant; no x: y'^2/s - s = -1/s is constant; at y' = 3/4, s = 5/4
        var integrals = arc.FirstIntegrals();
        Assert.Equal(2, integrals.Length);
        Assert.Equal(new Rational(3, 5), Value(integrals[0].Value, ("dy", new(3, 4))));
        Assert.Equal(new Rational(-4, 5), Value(integrals[1].Value, ("dy", new(3, 4))));

        // Legendre: d2L/dy'2 = 1/s^3, so 64/125 at s = 5/4
        Assert.Equal(new Rational(64, 125), Value(arc.Legendre()[0, 0], ("dy", new(3, 4))));
    }

    [Fact]
    public void TransversalityOfTheShortestPathIsPerpendicularity()
    {
        // L + (g' - y') dL/dy' = (1 + g' y')/s; for g = 1 - x it vanishes at y' = 1 and is 1 at y' = 0
        var condition = ArcLength().Transversality(x => 1 - x);
        Assert.Equal(Rational.Zero, Value(condition.Substitute("dy", Expression.Constant(new Rational(3, 4))), ("x", 0)) - new Rational(1, 5));
        Assert.Equal(Rational.One, Value(condition, ("x", 0), ("dy", 0)));
        // sqrt(2) is approximated, so the zero at y' = 1 is checked with a tolerance
        Assert.True(Rational.Abs(Value(condition, ("x", 0), ("dy", 1))) < new Rational(1, 1_000_000));
    }

    [Fact]
    public void CatenaryIsAnExtremalOfTheSurfaceOfRevolution()
    {
        // y = c cosh((x - a)/c) for every c > 0 and a
        var catenary = Catenary();
        Assert.True(catenary.IsExtremal(Fn.Cosh(X)));
        Assert.True(catenary.IsExtremal(2 * Fn.Cosh((X - 1) / 2)));
        Assert.False(catenary.IsExtremal(2 * Fn.Cosh(X)));
    }

    [Fact]
    public void HangingChainOfGivenLengthIsAShiftedCatenary()
    {
        // L + lambda G = (y + lambda) sqrt(1 + y'^2), so y + lambda is a catenary
        var chain = Catenary().Subject((x, y, dy) => Fn.Sqrt(1 + dy * dy));
        Assert.Equal("lambda", Assert.Single(chain.Multipliers).Name);
        Assert.True(chain.IsExtremal(Fn.Cosh(X) - Expression.Variable("lambda")));
    }

    [Fact]
    public void BrachistochroneBeltramiIntegralIsTheCycloidEquation()
    {
        var problem = Variational.Functional((x, y, dy) => Fn.Sqrt((1 + dy * dy) / y));
        var beltrami = Assert.Single(problem.FirstIntegrals());

        // H = -1/sqrt(y (1 + y'^2)): equal at two states with y (1 + y'^2) = 25/16, namely -4/5
        Assert.Equal(new Rational(-4, 5), Value(beltrami.Value, ("y", 1), ("dy", new(3, 4))));
        Assert.Equal(new Rational(-4, 5), Value(beltrami.Value, ("y", new(25, 16)), ("dy", 0)));
    }

    [Fact]
    public void BeamEquationAndNaturalConditions()
    {
        var q = Expression.Variable("q");
        var stiffness = Expression.Variable("EI");
        var beam = Variational.Functional((x, y, dy, d2y) => stiffness * d2y * d2y / 2 - q * y);

        // EI y'''' = q; with y, y', y'', y''' zero at 0 the solution is q x^4 / (24 EI)
        Assert.True(beam.IsExtremal(q * X * X * X * X / (24 * stiffness)));
        Assert.False(beam.IsExtremal(q * X * X * X * X / (12 * stiffness)));
        var at = beam.Solve().At(0, [0, 0, 0, 0]);
        Assert.Equal(new Rational(1, 8), Value(at.Function, ("x", 1), ("q", 6), ("EI", 2)));

        // free end: shear -(EI y''')' = 0 and moment EI y'' = 0
        var natural = beam.NaturalConditions();
        Assert.Equal(2, natural.Length);
        Assert.Equal(new Rational(-6), Value(natural[0], ("EI", 2), ("d3y", 3)));
        Assert.Equal(new Rational(10), Value(natural[1], ("EI", 2), ("d2y", 5)));
    }

    [Fact]
    public void OscillatorIsSolved()
    {
        // L = (y'^2 - y^2)/2 gives y'' + y = 0, with y(0) = 0, y'(0) = 1 the sine
        var problem = Variational.Functional((x, y, dy) => (dy * dy - y * y) / 2);
        var sine = problem.Solve().At(0, [0, 1]);
        Assert.True(problem.IsExtremal(sine.Function));
        Assert.Equal(Rational.Zero, Value(sine.Function, ("x", 0)));
    }

    [Fact]
    public void VariationsOfTheOscillator()
    {
        var problem = Variational.Functional((x, y, dy) => dy * dy - y * y);

        // second variation integrand 2 eta'^2 - 2 eta^2 for eta = x (1 - x): 2 (1 - 2x)^2 - 2 x^2 (1-x)^2 = -1/8 at x = 1/2
        var second = problem.SecondVariation(X * (1 - X));
        Assert.Equal(new Rational(-1, 8), Value(second, ("x", new(1, 2)), ("y", 0), ("dy", 0)));

        // first variation integrand L_y eta + L_y' eta' = -2 y eta + 2 y' eta'
        var first = problem.FirstVariation(X * (1 - X));
        Assert.Equal(new Rational(-3, 2), Value(first, ("x", new(1, 2)), ("y", 3), ("dy", 7)));
    }

    [Fact]
    public void GreatCirclesAreGeodesicsAndCirclesOfLatitudeAreNot()
    {
        var sphere = Variational.Functional(["theta", "phi"], (t, u, du) => du[0] * du[0] + Fn.Sin(u[0]) * Fn.Sin(u[0]) * du[1] * du[1]);
        Assert.Equal(2, sphere.EulerLagrange().Equations.Length);
        Assert.True(sphere.IsExtremal(Fn.Pi / 2, 3 * X));
        Assert.True(sphere.IsExtremal(X, Fn.Pi / 3));
        Assert.False(sphere.IsExtremal(Fn.Pi / 3, X));
        Assert.Throws<InvalidOperationException>(() => sphere.Solve());
    }

    [Fact]
    public void GeodesicsOfTheCylinderAreHelices()
    {
        // L = R^2 theta'^2 + z'^2 with R = 2: theta and z are linear; theta(0) = 1, z(0) = 2, theta' = 3, z' = 4
        var cylinder = Variational.Functional(2, (t, u, du) => 4 * du[0] * du[0] + du[1] * du[1]);
        var helix = cylinder.SolveSystem().At(0, [1, 2, 3, 4]);
        var state = helix.ValueAt(5);
        Assert.Equal(new Rational(16), state[0]);
        Assert.Equal(new Rational(22), state[1]);
    }

    [Fact]
    public void LagrangianThatIsNotRegularIsRejected()
    {
        // y y' is a total derivative: the Euler-Lagrange equation is 0 = 0
        var degenerate = Variational.Functional((x, y, dy) => y * dy);
        var error = Assert.Throws<InvalidOperationException>(() => degenerate.Solve());
        Assert.Contains("not regular", error.Message);
        Assert.Throws<ArgumentException>(() => degenerate.IsExtremal(X, X));
    }
}
