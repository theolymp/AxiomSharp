using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumericalAnalysis;

namespace AxiomSharp.NumericalAnalysis.Tests;

public class ExactGridSolverTests
{
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly VariableExpression Y = Expression.Variable("y");
    private static readonly VariableExpression T = Expression.Variable("t");

    [Fact]
    public void ALinearProfileStaysExactlyStationary()
    {
        // u = x solves u_t = u_xx and every difference quotient is exact
        var solution = ParabolicEquations.Solve(X, T, 0, 1, 1, X, EndCondition.Dirichlet(0), EndCondition.Dirichlet(1), cells: 4, steps: 3, digits: 20);
        Assert.Equal(new Rational(1, 2), solution.Final[2]);
        Assert.Equal(new Rational(3, 8), solution.At(new Rational(3, 8), new Rational(1, 2)));
    }

    [Fact]
    public void TheFivePointSchemeIsExactForQuadratics()
    {
        // u = x^2 + y^2 has -(u_xx + u_yy) = -4; u(1/2, 1/4) = 5/16
        var solution = EllipticEquations.Solve(X, Y, (0, 1), (0, 1), X * X + Y * Y, f: -4, cells: 4, digits: 20);
        Assert.Equal(new Rational(5, 16), solution.At(new Rational(1, 2), new Rational(1, 4)));
    }
}
