using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Tests;

public class SimplifyCorrectionTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    // one call must reach the form that a second call would give
    [Fact]
    public void SimplifyIsIdempotent()
    {
        Expression[] samples =
        [
            Expression.Pow(2 * Expression.Sqrt(-1 / X), 2),
            Fn.Ln(2) / (X / (-X / 9)),
            -X / X,
        ];

        foreach (var sample in samples)
        {
            var once = sample.Simplify();
            Assert.Equal(once, once.Simplify());
        }
    }

    // 1/(2/ln 2) = ln 2 / 2, ln(exp(-2)) = -2
    [Fact]
    public void NestedFractionsAndLogarithmsOfPowersAreReduced()
    {
        Assert.Equal("1/2 * ln(2)", (1 / (2 / Fn.Ln(2))).Simplify().ToString());
        Assert.Equal("-2 / pi", (Fn.Ln(Fn.Exp(-2)) / Expression.Pi).Simplify().ToString());
    }

    // log_x(2) = ln 2 / ln x is real for real x, so its square is never -1
    [Fact]
    public void ASquaredLogarithmIsNeverMinusOne()
    {
        var equation = Expression.Pow(Fn.Log(2, X), 2) + 1;

        var solution = Steps.Capture(() => new EquationSolver().Solve(equation, X));

        Assert.Empty(solution.Value.Solutions);
        Assert.DoesNotContain(solution.Steps, step => step.Description.Contains("denominator of the equation vanishes", StringComparison.Ordinal));
    }
}
