using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Optimization;
using AxiomSharp.Core.Simplification;
using Xunit;

namespace AxiomSharp.Tests;

public class PowerRewriteTests
{
    private static readonly VariableExpression X = Expression.Variable("x");

    private static Expression Power(Expression b, Rational e) => new PowerExpression(b, new ConstantExpression(e));


    private static Rational Evaluate(Expression e, int x)
        => e.Evaluate(new Dictionary<string, Rational> { ["x"] = x });

    [Fact]
    public void RootOfASquareIsNotTheArgument()
    {
        // sqrt((-3)^2) = 3, not -3
        var f = Power(Power(X, 2), new Rational(1, 2));
        foreach (var g in new[]
        {
            ExpressionOptimizer.OptimizeForEvaluation(f), ExpressionOptimizer.OptimizeComprehensively(f),
            ExpressionOptimizer.OptimizePowersAndExponentials(f), f.Simplify(), SimplificationEngine.CreateDefault().Simplify(f),
        })
        {
            Assert.Equal(new Rational(3), Evaluate(g, -3));
        }
    }

    [Fact]
    public void IntegerOuterExponentsStillCombine()
    {
        var f = ExpressionOptimizer.OptimizeForEvaluation(Power(Power(X, 2), 3));
        Assert.Equal(Power(X, 6), f);
        Assert.Equal(X, ExpressionOptimizer.OptimizeForEvaluation(Power(Power(X, new Rational(1, 3)), 3)));
    }

    [Fact]
    public void LogarithmsKeepTheirDomain()
    {
        var x = (Expression)X;
        var expOfLn = new FunctionExpression("exp", new FunctionExpression("ln", x));
        Assert.Equal(expOfLn, ExpressionOptimizer.OptimizeForEvaluation(expOfLn));
        var lnOfExp = new FunctionExpression("ln", new FunctionExpression("exp", x));
        Assert.Equal(x, ExpressionOptimizer.OptimizeForEvaluation(lnOfExp));
        var sum = new AddExpression(new FunctionExpression("ln", x), new FunctionExpression("ln", x + 1));
        Assert.DoesNotContain("x*", ExpressionOptimizer.OptimizePowersAndExponentials(sum).ToString());
    }

    [Fact]
    public void ZeroToAVariableOrNonPositivePowerStays()
    {
        var f = Power(Expression.Constant(Rational.Zero), 0);
        Assert.Equal(Expression.Constant(Rational.One), ExpressionOptimizer.OptimizeForEvaluation(f));
        var g = new PowerExpression(Expression.Constant(Rational.Zero), X);
        Assert.Equal(g, ExpressionOptimizer.OptimizeForEvaluation(g));
    }
}
