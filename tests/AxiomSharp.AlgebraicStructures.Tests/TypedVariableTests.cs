using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.AlgebraicStructures.Tests;

/// <summary>Members that take variables as objects: same result as by name, the caller's object, two variables of one name.</summary>
public class TypedVariableTests
{
    private static readonly FiniteField F2 = new(2);

    [Fact]
    public void WeightEnumeratorInOwnVariables()
    {
        var code = LinearCode<int>.FromGenerator(F2, new[] { new[] { 1, 1 } });   // words 00 and 11
        var x = Var.New();
        var y = Var.New();

        var typed = code.WeightEnumerator(x, y);

        Assert.Equal("0", (typed - (x * x + y * y)).Simplify().ToString());
        Assert.Equal(code.WeightEnumerator("x", "y").ToString(), typed.ToString());
    }

    [Fact]
    public void WeightEnumeratorInTwoVariablesOfOneName()
    {
        var code = LinearCode<int>.FromGenerator(F2, new[] { new[] { 1, 1 } });
        VariableExpression a = new SymbolScope().Variable("z"), b = new SymbolScope().Variable("z");

        // a^2 + b^2 at a = 2, b = 3
        Assert.Equal((AxiomSharp.Core.NumberSystems.Rational)13, code.WeightEnumerator(a, b).Evaluate(a.Is(2), b.Is(3)));
    }

    [Fact]
    public void EliminationWithVariablesWithoutAName()
    {
        var (t, x, y) = (Var.New(), Var.New(), Var.New());   // a deconstruction gives no names
        var ring = new MultivariatePolynomialRing(t, x, y);

        // x = t, y = t^2: the image is the parabola x^2 = y
        var image = new PolynomialIdeal(ring.FromExpression(x - t), ring.FromExpression(y - t * t)).Eliminate(t);

        var basis = Assert.Single(image.GroebnerBasis);
        Assert.Equal(2, basis.TotalDegree);
    }

    [Fact]
    public void ContentAndPrimitivePartByVariable()
    {
        var x = Var.New();
        var y = Var.New();
        var ring = new MultivariatePolynomialRing(x, y);
        var f = ring.FromExpression((y + 1) * x * x + (y + 1) * x);

        Assert.Equal(MultivariatePolynomials.Content(f, "x"), MultivariatePolynomials.Content(f, x));
        Assert.Equal(MultivariatePolynomials.PrimitivePart(f, "x"), MultivariatePolynomials.PrimitivePart(f, x));
        var other = new SymbolScope().Variable("x");
        var error = Assert.Throws<ArgumentException>(() => MultivariatePolynomials.Content(f, other));
        Assert.Contains("not a variable of", error.Message);
    }
}
