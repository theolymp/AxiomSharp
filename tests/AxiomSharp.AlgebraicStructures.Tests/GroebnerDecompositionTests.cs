using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.AlgebraicStructures.Tests;

/// <summary>Solution sets of positive dimension; membership is compared with the equations on a grid of integer points.</summary>
public class GroebnerDecompositionTests
{
    private static readonly int[] Grid = [-2, -1, 0, 1, 2];

    private static void AssertSameSolutions(PolynomialSolutionSet set, Func<Rational, Rational, Rational, bool> solves, string[] names)
    {
        foreach (var a in Grid)
        {
            foreach (var b in Grid)
            {
                foreach (var c in Grid)
                {
                    Assert.Equal(solves(a, b, c), set.Contains((names[0], a), (names[1], b), (names[2], c)));
                }
            }
        }
    }

    [Fact]
    public void LinearEquationWithParameters()
    {
        // a x = b: generically x = b / a (a != 0); for a = 0 it needs b = 0 and leaves x free
        var ring = new MultivariatePolynomialRing("x", "a", "b");
        var (x, a, b) = (ring.Variable("x"), ring.Variable("a"), ring.Variable("b"));
        var set = new PolynomialIdeal(a * x - b).Decompose();
        Assert.Equal(2, set.Dimension);
        Assert.Equal(2, set.Cells.Count);
        Assert.Equal(["a", "b"], set.Cells[0].FreeVariables);
        Assert.Equal("a", Assert.Single(set.Cells[0].NonZero).ToString());
        Assert.Equal(new Rational(3, 2), set.Cells[0].Parametrisation!["x"].Evaluate(("a", 2), ("b", 3)));
        Assert.Equal(["x"], set.Cells[1].FreeVariables);
        AssertSameSolutions(set, (u, v, w) => v * u == w, ["x", "a", "b"]);
    }

    [Fact]
    public void PlaneAndLine()
    {
        // x y = x z = 0: the plane x = 0 together with the line y = z = 0
        var ring = new MultivariatePolynomialRing("x", "y", "z");
        var (x, y, z) = (ring.Variable("x"), ring.Variable("y"), ring.Variable("z"));
        var set = new PolynomialIdeal(x * y, x * z).Decompose();
        Assert.Equal(2, set.Dimension);
        AssertSameSolutions(set, (u, v, w) => u * v == 0 && u * w == 0, ["x", "y", "z"]);
    }

    [Fact]
    public void Line_IsParametrisedByTheLastVariable()
    {
        // y = 2x + 1, z = 3x is a line. Over grevlex x > y > z every leading monomial is x, so z is the free variable:
        // x = z / 3 and y = 2x + 1 = 2z / 3 + 1
        var ring = new MultivariatePolynomialRing("x", "y", "z");
        var (x, y, z) = (ring.Variable("x"), ring.Variable("y"), ring.Variable("z"));
        var cell = Assert.Single(new PolynomialIdeal(y - 2 * x - 1, z - 3 * x).Decompose().Cells);
        Assert.Equal(["z"], cell.FreeVariables);
        Assert.Empty(cell.NonZero);
        Assert.Equal(new Rational(2), cell.Parametrisation!["x"].Evaluate(("z", 6)));
        Assert.Equal(new Rational(5), cell.Parametrisation["y"].Evaluate(("z", 6)));
    }

    [Fact]
    public void TwistedCubic_IsACurve()
    {
        // y = x^2, z = x^3: the leading monomials x^2 and x^3 contain only x, so x is algebraic over y (and over z) and the
        // curve has dimension 1 with a single free variable; the point (2, 4, 8) lies on it, (2, 4, 9) does not
        var ring = new MultivariatePolynomialRing("x", "y", "z");
        var (x, y, z) = (ring.Variable("x"), ring.Variable("y"), ring.Variable("z"));
        var set = new PolynomialIdeal(y - x * x, z - x * x * x).Decompose();
        Assert.Equal(1, set.Dimension);
        Assert.True(set.Contains(("x", 2), ("y", 4), ("z", 8)));
        Assert.False(set.Contains(("x", 2), ("y", 4), ("z", 9)));
    }

    [Fact]
    public void FiniteAndEmptySets()
    {
        var ring = new MultivariatePolynomialRing("x", "y");
        var (x, y) = (ring.Variable("x"), ring.Variable("y"));
        // x^2 = 2, y = x: two points, one cell without free variables; x is not linear, so there is no parametrisation
        var cell = Assert.Single(new PolynomialIdeal(x * x - 2, y - x).Decompose().Cells);
        Assert.Equal(0, cell.Dimension);
        Assert.Empty(cell.NonZero);
        Assert.Null(cell.Parametrisation);
        var none = new PolynomialIdeal(x * y - 1, x).Decompose();
        Assert.Empty(none.Cells);
        Assert.Equal(-1, none.Dimension);
        // no equation: the whole plane
        Assert.Equal(2, new PolynomialIdeal(ring, []).Decompose().Dimension);
    }
}
