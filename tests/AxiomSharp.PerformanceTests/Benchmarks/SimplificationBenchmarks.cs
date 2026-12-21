using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Simplification;
using BenchmarkDotNet.Attributes;

namespace AxiomSharp.PerformanceTests.Benchmarks;

/// <summary>
/// Benchmarks for expression simplification
/// </summary>
[MemoryDiagnoser]
[SimpleJob]
public class SimplificationBenchmarks
{
    private readonly Expression _identityExpression;
    private readonly Expression _distributiveExpression;
    private readonly Expression _trigIdentityExpression;
    private readonly Expression _polynomialExpression;
    private readonly Expression _rationalExpression;
    private readonly Expression _complexExpression;

    public SimplificationBenchmarks()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");

        // Identity: x + 0
        _identityExpression = x + Expression.Constant(0);

        // Distributive: a * (b + c)
        var a = Expression.Variable("a");
        var b = Expression.Variable("b");
        var c = Expression.Variable("c");
        _distributiveExpression = a * (b + c);

        // Trigonometric identity: sin^2(x) + cos^2(x)
        _trigIdentityExpression = Expression.Sin(x).Power(2) + Expression.Cos(x).Power(2);

        // Polynomial: (x + 1) * (x - 1)
        _polynomialExpression = (x + 1) * (x - 1);

        // Rational: (x^2 - 1) / (x - 1)
        _rationalExpression = (x.Power(2) - 1) / (x - 1);

        // Complex nested: ((x + y) * (x - y)) + (y * 0) + (1 * z)
        var z = Expression.Variable("z");
        _complexExpression = ((x + y) * (x - y)) + (y * Expression.Constant(0)) + (Expression.Constant(1) * z);
    }

    [Benchmark]
    public Expression SimplifyIdentity()
    {
        return _identityExpression.Simplify();
    }

    [Benchmark]
    public Expression SimplifyDistributive()
    {
        return _distributiveExpression.Simplify();
    }

    [Benchmark]
    public Expression SimplifyTrigIdentity()
    {
        return _trigIdentityExpression.Simplify();
    }

    [Benchmark]
    public Expression SimplifyPolynomial()
    {
        return _polynomialExpression.Simplify();
    }

    [Benchmark]
    public Expression SimplifyRational()
    {
        return _rationalExpression.Simplify();
    }

    [Benchmark]
    public Expression SimplifyComplex()
    {
        return _complexExpression.Simplify();
    }

    [Benchmark]
    public Expression SimplifyWithContext()
    {
        var context = new SimplificationContext();
        var engine = new SimplificationEngine();
        return engine.Simplify(_complexExpression, context);
    }

    [Benchmark]
    public Expression IterativeSimplification()
    {
        var expr = _complexExpression;

        // Apply simplification multiple times
        for (int i = 0; i < 5; i++)
        {
            expr = expr.Simplify();
        }

        return expr;
    }

    [Benchmark]
    public Expression CreateAndSimplifyChain()
    {
        var x = Expression.Variable("x");

        // Create a chain of operations that should simplify
        var expr = x + Expression.Constant(0);
        expr = expr * Expression.Constant(1);
        expr = expr - Expression.Constant(0);
        expr = expr / Expression.Constant(1);

        return expr.Simplify();
    }

    [Benchmark]
    public Expression DeepNestedSimplification()
    {
        var x = Expression.Variable("x");
        Expression expr = x;

        // Create deeply nested expression with simplifiable parts
        for (int i = 0; i < 10; i++)
        {
            expr = (expr + Expression.Constant(0)) * Expression.Constant(1);
        }

        return expr.Simplify();
    }

    [Benchmark]
    public Expression AlgebraicSimplification()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");

        // (x + y)^2 - x^2 - 2*x*y - y^2 should simplify to 0
        var expr = (x + y).Power(2) - x.Power(2) - 2 * x * y - y.Power(2);

        return expr.Simplify();
    }

    [Benchmark]
    public Expression TrigonometricSimplification()
    {
        var x = Expression.Variable("x");

        // sin(x)/cos(x) should simplify to tan(x)
        var expr = Expression.Sin(x) / Expression.Cos(x);

        return expr.Simplify();
    }
}
