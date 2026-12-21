using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.NumericalAnalysis;
using AxiomSharp.Statistics;
using Xunit;
using CalculusOps = AxiomSharp.Calculus.DifferentialCalculus;

namespace AxiomSharp.IntegrationTests;

/// <summary>Workflows that combine several modules through the shared expression and evaluation API.</summary>
public class CrossModuleTests
{
    private static readonly Rational Tolerance = new(1, BigInteger.Pow(10, 20));

    [Fact]
    public void SymbolicDerivativeFeedsNewtonsMethod()
    {
        // f(x) = x² - 2 has the positive root √2; Newton uses the symbolic derivative 2x.
        var x = (VariableExpression)Expression.Variable("x");
        var f = Expression.Pow(x, Expression.Constant(2)) - Expression.Constant(2);
        var df = CalculusOps.Differentiate(f, x);

        Assert.Equal(new Rational(6), df.Evaluate(x.Is(3)));

        var result = RootFinding.NewtonRaphson(f, x, 1, EvaluationContext.Empty.WithDigits(40), Tolerance);
        Assert.True(result.Converged);
        var sqrt2 = Expression.Sqrt(Expression.Constant(2)).Evaluate(40);
        Assert.True(Rational.Abs(result.Root - sqrt2) < Tolerance);
    }

    [Fact]
    public void ExactSolverAgreesWithNumericalRoot()
    {
        // x² - 5x + 6 = 0 has the exact roots 2 and 3.
        var x = Expression.Variable("x");
        var f = Expression.Pow(x, Expression.Constant(2)) - Expression.Constant(5) * x + Expression.Constant(6);

        var exact = new EquationSolver().Solve(f, "x");
        Assert.True(exact.IsExact);
        var roots = exact.Solutions.Select(s => s.Evaluate()).OrderBy(r => r).ToArray();
        Assert.Equal(new Rational[] { 2, 3 }, roots);

        var numeric = RootFinding.Bisection(f, x, new Rational(5, 2), 4);
        Assert.True(Rational.Abs(numeric.Root - 3) < new Rational(1, 1000));
    }

    [Fact]
    public void StatisticsOnValuesOfACompiledExpression()
    {
        // Values of f(k) = 2k + 1 for k = 1..5 are 3, 5, 7, 9, 11: mean 7, sample variance 10.
        var k = Expression.Variable("k");
        var f = (Expression.Constant(2) * k + Expression.Constant(1)).Compile(k).ToFunc1();
        var values = Enumerable.Range(1, 5).Select(i => f(i)).ToList();

        Assert.Equal(new Rational(7), DescriptiveStatistics.Mean(values));
        Assert.Equal(new Rational(10), DescriptiveStatistics.Variance(values));
        var sd = DescriptiveStatistics.StandardDeviation(values);
        Assert.True(Rational.Abs(sd * sd - 10) < new Rational(1, BigInteger.Pow(10, 25)));
    }

    [Fact]
    public void StepsAreRecordedAcrossModules()
    {
        var x = (VariableExpression)Expression.Variable("x");
        var f = Expression.Pow(x, Expression.Constant(3)) - Expression.Constant(8);

        var solution = Steps.Capture(() =>
        {
            var derivative = CalculusOps.Differentiate(f, x);
            return RootFinding.NewtonRaphson(f, x, 3, null, new Rational(1, 1_000_000)).Root + derivative.Evaluate(x.Is(0));
        });

        Assert.True(Rational.Abs(solution.Value - 2) < new Rational(1, 1000));
        Assert.NotEmpty(solution.Steps);
    }
}
