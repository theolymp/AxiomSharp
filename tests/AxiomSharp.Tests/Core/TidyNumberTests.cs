using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core;

/// <summary>Numbers that simplification tidies: equal quotients below functions and the printed double negation.</summary>
public class TidyNumberTests
{
    private static Expression C(long n, long d = 1) => Expression.Constant(new Rational(n, d));

    [Fact]
    public void ARootDividedByItself_IsOne_AlsoBelowArcsine()
    {
        var root = Expression.Sqrt(C(2));
        Assert.Equal(C(1), (root / root).Simplify());
        Assert.Equal(C(1), (Expression.Pi / Expression.Pi).Simplify());
        // asin(1/2 * sqrt(2)/sqrt(2)) = asin(1/2) = pi/6
        Assert.Equal(Fn.Asin(C(1, 2)).Simplify(), Fn.Asin(C(1, 2) * (root / root)).Simplify());
        Assert.Equal((C(1, 6) * Expression.Pi).ToString(), Fn.Asin(C(1, 2) * (root / root)).Simplify().ToString());
        // a letter may be 0: x/x is not touched by this rule
        Expression x = Expression.Variable("x");
        Assert.NotEqual(C(1), (Expression.Sqrt(x) / Expression.Sqrt(x)).Simplify());
    }

    [Fact]
    public void TheNegationOfANegativeNumber_PrintsParentheses()
    {
        Assert.Equal("-(-1)", (-C(-1)).ToString());
        Assert.Equal("-(-1/2)", (-C(-1, 2)).ToString());
        Assert.Equal(C(1), (-C(-1)).Simplify());
    }

    [Fact]
    public void RootOfAConstantSquare_SoThatAPoleIsDecided()
    {
        Expression x = Expression.Variable("x"), pi = Expression.Pi;
        Assert.Equal((C(1, 2) * pi).ToString(), Expression.Sqrt(C(1, 4) * Expression.Pow(pi, 2)).Simplify().ToString());
        // x (x - pi/2) + tan x - tan x: tan is not defined at pi/2, so only 0 is a solution
        var result = new EquationSolver().Solve(x * (x - pi / 2) + Fn.Tan(x) - Fn.Tan(x), "x");
        Assert.Equal(C(0), Assert.Single(result.Solutions));
        Assert.Equal((C(1, 2) * pi).ToString(), Assert.Single(result.Discarded).Solution.ToString());
    }
}
