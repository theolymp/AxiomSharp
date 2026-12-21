using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.Logic;
using AxiomSharp.Sets;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/core.md: factories of the other modules on <c>Expression</c>.</summary>
public class ExpressionFactoryExamples
{
    [Fact]
    public void ExpressionFactories()
    {
        #region ExpressionFactories
        new SymbolScope().Variable(out var x);

        var set = Expression.FiniteSet(1, 2, 3);                       // using AxiomSharp.Sets;
        var matrix = Expression.Matrix([[1, 2], [3, 4]]);              // using AxiomSharp.LinearAlgebra;
        var vector = Expression.Vector(1, x, x * x);
        var p = Expression.Proposition("p");                           // using AxiomSharp.Logic;
        var law = Expression.ForAll(x, p | !p);
        var bell = Expression.Erf(x) + Expression.BesselJ(0, x);       // using AxiomSharp.Calculus;
        #endregion

        Assert.Equal(SetExpression.FiniteSet(1, 2, 3), set);
        Assert.Equal(SetExpression.FiniteSet(new Expression[] { 1, 2 }.AsEnumerable()), Expression.FiniteSet(new Expression[] { 1, 2 }.AsEnumerable()));
        Assert.Equal(SetExpression.Empty, Expression.EmptySet);
        Assert.Equal(Matrix.Identity(2), Expression.IdentityMatrix(2));
        Assert.Equal(Matrix.Diagonal(1, 2), Expression.DiagonalMatrix(1, 2));
        Assert.Equal(new Matrix(new Expression[,] { { 1, 2 }, { 3, 4 } }), matrix);
        Assert.Equal(3, vector.Dimension);
        Assert.Equal(AxiomSharp.LinearAlgebra.Vector.Unit(3, 1), Expression.UnitVector(3, 1));
        Assert.Equal(PredicateExpression.ForAll(x, p | !p), law);
        Assert.Equal(BooleanExpression.True, Expression.True);
        Assert.Equal(SpecialFunctions.ErrorFunctions.Erf(x) + SpecialFunctions.Bessel.J(0, x), bell);
    }
}
