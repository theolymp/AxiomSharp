#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Equations with absolute values and roots of perfect squares; every expectation is derived by hand in the comment.</summary>
public class AbsoluteValueEquationTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly VariableExpression V = (VariableExpression)X;

    private static Rational[] Roots(Expression equation)
        => [.. new EquationSolver().Solve(equation, V).Solutions.Select(s => s.Evaluate(40)).OrderBy(r => r)];

    [Fact]
    public void AbsEqualsItsArgumentSide_KeepsOnlyTheRootInItsHalf()
    {
        // |x - 2| = x: x >= 2 gives x - 2 = x (no root); x < 2 gives 2 - x = x, x = 1, and 1 < 2 holds.
        Assert.Equal([new Rational(1)], Roots(Expression.Abs(X - 2) - X));
    }

    [Fact]
    public void AbsEqualsLinear_DiscardsTheExtraneousBranch()
    {
        // |x - 2| = 2x: x - 2 = 2x gives x = -2 but x - 2 = -4 < 0 (rejected);
        // 2 - x = 2x gives x = 2/3 and 2/3 - 2 < 0 holds.
        Assert.Equal([new Rational(2, 3)], Roots(Expression.Abs(X - 2) - 2 * X));
    }

    [Fact]
    public void AbsEqualsConstant_HasTwoRoots()
    {
        // |2x + 1| = 5: 2x + 1 = 5 gives x = 2, 2x + 1 = -5 gives x = -3.
        Assert.Equal([new Rational(-3), new Rational(2)], Roots(Expression.Abs(2 * X + 1) - 5));
    }

    [Fact]
    public void AbsEqualsNegativeConstant_HasNoRoot()
    {
        // |x| = -1: x = -1 needs x >= 0, -x = -1 gives x = 1 which needs x < 0.
        Assert.Empty(Roots(Expression.Abs(X) + 1));
    }

    [Fact]
    public void TwoAbsoluteValues()
    {
        // |x - 1| = |x + 3|: points at equal distance from 1 and -3 is x = -1. Branches: x - 1 = x + 3 (none), x - 1 = -x - 3 (x = -1).
        Assert.Equal([new Rational(-1)], Roots(Expression.Abs(X - 1) - Expression.Abs(X + 3)));
    }

    [Fact]
    public void RootOfAPerfectSquare_IsAnAbsoluteValue()
    {
        // sqrt(x^2 - 4x + 4) = |x - 2|, so sqrt(x^2 - 4x + 4) = x has the one root x = 1.
        Assert.Equal([new Rational(1)], Roots(Expression.Sqrt(X * X - 4 * X + 4) - X));
        // sqrt(x^2 + 2x + 1) = |x + 1| = 3 gives x = 2 or x = -4.
        Assert.Equal([new Rational(-4), new Rational(2)], Roots(Expression.Sqrt(X * X + 2 * X + 1) - 3));
    }

    [Fact]
    public void SimplifyTakesTheRootOfAPerfectSquare()
    {
        // x^2 + 2x + 1 = (x + 1)^2
        Assert.Equal(Expression.Abs(X + 1).Simplify(), Expression.Sqrt(X * X + 2 * X + 1).Simplify());
        // 4x^2 - 12x + 9 = (2x - 3)^2 and 9x^4 + 6x^2 + 1 = (3x^2 + 1)^2
        Assert.Equal(Expression.Abs(2 * X - 3).Simplify(), Expression.Sqrt(4 * X * X - 12 * X + 9).Simplify());
        Assert.Equal(Expression.Abs(3 * X * X + 1).Simplify(), Expression.Sqrt(9 * X * X * X * X + 6 * X * X + 1).Simplify());
    }

    [Fact]
    public void SimplifyLeavesRootsOfNonSquaresAlone()
    {
        // x^2 + 2x + 2 = (x + 1)^2 + 1 is no square
        var e = Expression.Sqrt(X * X + 2 * X + 2);
        Assert.IsType<PowerExpression>(e.Simplify());
    }
}
