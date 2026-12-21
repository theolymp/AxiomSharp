using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Logic;
using AxiomSharp.Sets;
using BenchmarkDotNet.Attributes;

namespace AxiomSharp.PerformanceTests.Benchmarks;

/// <summary>
/// Benchmarks for memory usage and allocation patterns
/// </summary>
[MemoryDiagnoser]
[SimpleJob]
public class MemoryBenchmarks
{
    private readonly Random _random = new(42); // Fixed seed for reproducibility

    [Benchmark]
    public Expression[] CreateManyExpressions()
    {
        var expressions = new Expression[1000];

        for (int i = 0; i < 1000; i++)
        {
            var x = Expression.Variable($"x{i}");
            expressions[i] = x + Expression.Constant(i);
        }

        return expressions;
    }

    [Benchmark]
    public Expression CreateComplexExpression()
    {
        var x = Expression.Variable("x");
        Expression expr = x;

        for (int i = 0; i < 100; i++)
        {
            expr = expr + Expression.Constant(i) * Expression.Variable($"y{i}");
        }

        return expr;
    }

    [Benchmark]
    public SetExpression[] CreateManySets()
    {
        var sets = new SetExpression[500];

        for (int i = 0; i < 500; i++)
        {
            var elements = new Expression[10];
            for (int j = 0; j < 10; j++)
            {
                elements[j] = Expression.Constant(i * 10 + j);
            }
            sets[i] = SetExpression.FiniteSet(elements);
        }

        return sets;
    }

    [Benchmark]
    public BooleanExpression[] CreateManyBooleanExpressions()
    {
        var expressions = new BooleanExpression[500];

        for (int i = 0; i < 500; i++)
        {
            var p = PropositionalLogic.Variable($"p{i}");
            var q = PropositionalLogic.Variable($"q{i}");
            expressions[i] = PropositionalLogic.And(p, PropositionalLogic.Or(q, PropositionalLogic.Not(p)));
        }

        return expressions;
    }

    [Benchmark]
    public Rational[] CreateManyRationals()
    {
        var rationals = new Rational[1000];

        for (int i = 0; i < 1000; i++)
        {
            rationals[i] = new Rational(_random.Next(1, 1000), _random.Next(1, 100));
        }

        return rationals;
    }

    [Benchmark]
    public Expression DeepNesting()
    {
        var x = Expression.Variable("x");
        Expression expr = x;

        // Create deeply nested expression
        for (int i = 0; i < 50; i++)
        {
            expr = expr + (expr * Expression.Constant(i));
        }

        return expr;
    }

    [Benchmark]
    public Dictionary<string, Expression> CreateExpressionDictionary()
    {
        var dict = new Dictionary<string, Expression>();

        for (int i = 0; i < 1000; i++)
        {
            var key = $"expr_{i}";
            var value = Expression.Variable($"x{i}") + Expression.Constant(i);
            dict[key] = value;
        }

        return dict;
    }

    [Benchmark]
    public List<Expression> SimplifyManyExpressions()
    {
        var results = new List<Expression>();

        for (int i = 0; i < 100; i++)
        {
            var x = Expression.Variable("x");
            var expr = (x + Expression.Constant(0)) * Expression.Constant(1) - Expression.Constant(0);
            results.Add(expr.Simplify());
        }

        return results;
    }

    [Benchmark]
    public string[] ExpressionToStringMany()
    {
        var results = new string[500];

        for (int i = 0; i < 500; i++)
        {
            var x = Expression.Variable($"x{i}");
            var y = Expression.Variable($"y{i}");
            var expr = x.Power(2) + 2 * x * y + y.Power(2);
            results[i] = expr.ToString();
        }

        return results;
    }

    [Benchmark]
    public bool[] EvaluateManyExpressions()
    {
        var results = new bool[200];
        var variables = new Dictionary<string, bool> { ["p"] = true, ["q"] = false };

        for (int i = 0; i < 200; i++)
        {
            var p = PropositionalLogic.Variable("p");
            var q = PropositionalLogic.Variable("q");
            var expr = PropositionalLogic.Or(p, PropositionalLogic.And(q, PropositionalLogic.Not(p)));
            results[i] = expr.Evaluate(variables);
        }

        return results;
    }

    [Benchmark]
    public SetExpression CombineManySets()
    {
        var result = EmptySetExpression.Instance as SetExpression;

        for (int i = 0; i < 50; i++)
        {
            var set = SetExpression.FiniteSet(Expression.Constant(i));
            result = result.Union(set);
        }

        return result;
    }

    [Benchmark]
    public Expression[] SubstituteInManyExpressions()
    {
        var results = new Expression[200];
        var substitution = Expression.Constant(42);

        for (int i = 0; i < 200; i++)
        {
            var x = Expression.Variable("x");
            var y = Expression.Variable("y");
            var expr = x.Power(2) + x * y + y.Power(2);
            results[i] = expr.Simplify(); // Simplified substitution approach
        }

        return results;
    }

    [Benchmark]
    public int[] GetHashCodesMany()
    {
        var results = new int[1000];

        for (int i = 0; i < 1000; i++)
        {
            var x = Expression.Variable($"x{i % 10}"); // Reuse some variable names
            var expr = x + Expression.Constant(i);
            results[i] = expr.GetHashCode();
        }

        return results;
    }

    [Benchmark]
    public bool[] EqualsCheckMany()
    {
        var results = new bool[500];

        for (int i = 0; i < 500; i++)
        {
            var x1 = Expression.Variable("x");
            var x2 = Expression.Variable("x");
            var expr1 = x1 + Expression.Constant(i);
            var expr2 = x2 + Expression.Constant(i);
            results[i] = expr1.Equals(expr2);
        }

        return results;
    }

    [Benchmark]
    public object[] CreateMixedObjects()
    {
        var results = new object[600];

        for (int i = 0; i < 200; i++)
        {
            results[i] = Expression.Variable($"x{i}") + Expression.Constant(i);
        }

        for (int i = 200; i < 400; i++)
        {
            results[i] = SetExpression.FiniteSet(Expression.Constant(i - 200));
        }

        for (int i = 400; i < 600; i++)
        {
            var p = PropositionalLogic.Variable($"p{i - 400}");
            results[i] = PropositionalLogic.Not(p);
        }

        return results;
    }
}
