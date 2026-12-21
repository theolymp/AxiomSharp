using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Optimization;
using BenchmarkDotNet.Attributes;

namespace AxiomSharp.Benchmarks;

[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 10)]
public class OptimizationBenchmarks
{
    private Expression? complexPolynomial;
    private Expression? nestedExpression;
    private Expression? trigonometricExpression;
    private Expression? exponentialExpression;
    private readonly Dictionary<string, Rational> evaluationContext;

    public OptimizationBenchmarks()
    {
        evaluationContext = new Dictionary<string, Rational>
        {
            ["x"] = new Rational(2, 1),
            ["y"] = new Rational(3, 1),
            ["z"] = new Rational(4, 1),
            ["w"] = new Rational(5, 1)
        };
    }

    [GlobalSetup]
    public void Setup()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var z = Expression.Variable("z");
        var w = Expression.Variable("w");

        // Complex polynomial: (x + y)^3 * (z - w)^2 + 5*x*y + 3*z*w - 7
        complexPolynomial = (x + y).Power(3) * (z - w).Power(2) +
                          Expression.Constant(new Rational(5, 1)) * x * y +
                          Expression.Constant(new Rational(3, 1)) * z * w -
                          Expression.Constant(new Rational(7, 1));

        // Nested expression with common subexpressions: (x + y) * (x + y + z) + (x + y) * w
        nestedExpression = (x + y) * (x + y + z) + (x + y) * w;

        // Trigonometric expression: sin(x) * cos(x) + sin(x)^2 + cos(x)^2
        trigonometricExpression = Expression.Sin(x) * Expression.Cos(x) +
                                Expression.Sin(x).Power(2) +
                                Expression.Cos(x).Power(2);

        // Exponential expression: exp(x + y) * exp(z) / exp(w)
        exponentialExpression = Expression.Exp(x + y) * Expression.Exp(z) / Expression.Exp(w);
    }

    [Benchmark(Baseline = true)]
    public Expression StandardSimplification_ComplexPolynomial()
    {
        return complexPolynomial!.Simplify();
    }

    [Benchmark]
    public Expression OptimizedSimplification_ComplexPolynomial()
    {
        ExpressionCache.CachingEnabled = true;
        return ExpressionOptimizer.OptimizeComprehensively(complexPolynomial!);
    }

    [Benchmark]
    public Expression StandardExpansion_ComplexPolynomial()
    {
        return complexPolynomial!.Expand();
    }

    [Benchmark]
    public Expression OptimizedExpansion_ComplexPolynomial()
    {
        ExpressionCache.CachingEnabled = true;
        return complexPolynomial!.Expand();
    }

    [Benchmark]
    public Expression CommonSubexpressionElimination_NestedExpression()
    {
        return ExpressionOptimizer.EliminateCommonSubexpressions(nestedExpression!);
    }

    [Benchmark]
    public Expression ConstantPropagation_NestedExpression()
    {
        return ExpressionOptimizer.PropagateConstants(nestedExpression!);
    }

    [Benchmark]
    public Expression PowerOptimization_ExponentialExpression()
    {
        return ExpressionOptimizer.OptimizePowersAndExponentials(exponentialExpression!);
    }

    [Benchmark]
    public Expression ComprehensiveOptimization_AllExpressions()
    {
        var optimized1 = ExpressionOptimizer.OptimizeComprehensively(complexPolynomial!);
        var optimized2 = ExpressionOptimizer.OptimizeComprehensively(nestedExpression!);
        var optimized3 = ExpressionOptimizer.OptimizeComprehensively(trigonometricExpression!);
        var optimized4 = ExpressionOptimizer.OptimizeComprehensively(exponentialExpression!);

        // Return combined result for benchmarking
        return optimized1 + optimized2 + optimized3 + optimized4;
    }

    [Benchmark]
    public Rational Evaluation_WithoutCaching()
    {
        ExpressionCache.CachingEnabled = false;
        return complexPolynomial!.Evaluate(evaluationContext);
    }

    [Benchmark]
    public Rational Evaluation_WithCaching()
    {
        ExpressionCache.CachingEnabled = true;
        return complexPolynomial!.Evaluate(evaluationContext);
    }

    [Benchmark]
    public Dictionary<Expression, Rational> ParallelEvaluation_MultipleExpressions()
    {
        var expressions = new[] { complexPolynomial!, nestedExpression!, trigonometricExpression!, exponentialExpression! };

        return ParallelExpressionProcessor.EvaluateInParallel(
            expressions,
            evaluationContext.ToDictionary(kvp => kvp.Key, kvp => (object)kvp.Value),
            (expr, vars) => expr.Evaluate(vars.ToDictionary(kvp => kvp.Key, kvp => (Rational)kvp.Value))
        );
    }

    [Benchmark]
    public Dictionary<Expression, Expression> ParallelSimplification_MultipleExpressions()
    {
        var expressions = new[] { complexPolynomial!, nestedExpression!, trigonometricExpression!, exponentialExpression! };

        return ParallelExpressionProcessor.SimplifyInParallel(expressions);
    }

    [Benchmark]
    public List<Expression> BatchOptimization_MultipleExpressions()
    {
        var expressions = new[] { complexPolynomial!, nestedExpression!, trigonometricExpression!, exponentialExpression! };

        return ParallelExpressionProcessor.ProcessBatch(
            expressions,
            expr => ExpressionOptimizer.OptimizeComprehensively(expr)
        );
    }

    [IterationCleanup]
    public void IterationCleanup()
    {
        // Clear cache between iterations for consistent benchmarks
        ExpressionCache.ClearCache();
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        ExpressionCache.ClearCache();
        ExpressionCache.CachingEnabled = true; // Reset to default
    }
}
