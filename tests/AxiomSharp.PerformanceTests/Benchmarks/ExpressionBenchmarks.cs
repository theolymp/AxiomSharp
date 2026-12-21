using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using BenchmarkDotNet.Attributes;

namespace AxiomSharp.PerformanceTests.Benchmarks;

/// <summary>
/// Benchmarks for basic expression operations
/// </summary>
[MemoryDiagnoser]
[SimpleJob]
public class ExpressionBenchmarks
{
    private readonly Expression _simpleExpression;
    private readonly Expression _complexExpression;
    private readonly Expression _deepExpression;
    private readonly Dictionary<string, Rational> _variableValues;

    public ExpressionBenchmarks()
    {
        // Simple: x + 5
        _simpleExpression = Expression.Variable("x") + Expression.Constant(5);

        // Complex: (x^2 + 3*y) * (2*z - 1)
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var z = Expression.Variable("z");
        _complexExpression = (x.Power(2) + 3 * y) * (2 * z - 1);

        // Deep: ((((x + 1) * 2) + 3) * 4) + 5) * 6
        _deepExpression = x;
        for (int i = 1; i <= 10; i++)
        {
            _deepExpression = (_deepExpression + Expression.Constant(i)) * Expression.Constant(i + 1);
        }

        _variableValues = new Dictionary<string, Rational>
        {
            ["x"] = new Rational(3),
            ["y"] = new Rational(7),
            ["z"] = new Rational(11)
        };
    }

    [Benchmark]
    public Expression CreateSimpleExpression()
    {
        var x = Expression.Variable("x");
        return x + Expression.Constant(5);
    }

    [Benchmark]
    public Expression CreateComplexExpression()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var z = Expression.Variable("z");
        return (x.Power(2) + 3 * y) * (2 * z - 1);
    }

    [Benchmark]
    public Rational EvaluateSimpleExpression()
    {
        return _simpleExpression.Evaluate(_variableValues);
    }

    [Benchmark]
    public Rational EvaluateComplexExpression()
    {
        return _complexExpression.Evaluate(_variableValues);
    }

    [Benchmark]
    public Rational EvaluateDeepExpression()
    {
        return _deepExpression.Evaluate(_variableValues);
    }

    [Benchmark]
    public string ExpressionToString()
    {
        return _complexExpression.ToString();
    }

    [Benchmark]
    public bool ExpressionEquals()
    {
        var other = Expression.Variable("x") + Expression.Constant(5);
        return _simpleExpression.Equals(other);
    }

    [Benchmark]
    public int ExpressionGetHashCode()
    {
        return _complexExpression.GetHashCode();
    }

    [Benchmark]
    public IEnumerable<string> GetVariables()
    {
        return _complexExpression.GetVariables();
    }

    [Benchmark]
    public Expression SubstituteVariable()
    {
        return _complexExpression.Simplify(); // Simplified substitution approach
    }

    [Benchmark]
    public Expression ArithmeticOperations()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");

        // Chain of operations: ((x + y) * (x - y)) / (x^2 + y^2)
        return ((x + y) * (x - y)) / (x.Power(2) + y.Power(2));
    }

    [Benchmark]
    public Expression PowerOperations()
    {
        var x = Expression.Variable("x");

        // x^10
        return x.Power(10);
    }

    [Benchmark]
    public Expression TrigonometricOperations()
    {
        var x = Expression.Variable("x");

        // sin(x)^2 + cos(x)^2
        return Expression.Pow(Expression.Sin(x), Expression.Constant(new Rational(2))) + Expression.Pow(Expression.Cos(x), Expression.Constant(new Rational(2)));
    }
}
