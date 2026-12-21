using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Sets;
using BenchmarkDotNet.Attributes;

namespace AxiomSharp.PerformanceTests.Benchmarks;

/// <summary>
/// Benchmarks for set theory operations
/// </summary>
[MemoryDiagnoser]
[SimpleJob]
public class SetOperationBenchmarks
{
    private readonly SetExpression _setA;
    private readonly SetExpression _setB;
    private readonly SetExpression _setC;
    private readonly SetExpression _emptySet;
    private readonly SetExpression _universalSet;
    private readonly SetExpression _finiteSet;
    private readonly SetExpression _complexSet;

    public SetOperationBenchmarks()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");

        // Create predicates for set conditions
        _setA = SetExpression.Where(x, Expression.Function("IsPositive", x));
        _setB = SetExpression.Where(x, Expression.Function("IsLessThan10", x));
        _setC = SetExpression.Where(y, Expression.Function("IsSmallSquare", y));

        _emptySet = EmptySetExpression.Instance;
        _universalSet = SetExpression.Universal(Expression.Variable("Universe"));

        _finiteSet = SetExpression.FiniteSet(
            Expression.Constant(1),
            Expression.Constant(2),
            Expression.Constant(3),
            Expression.Constant(4),
            Expression.Constant(5)
        );

        // Complex set expression: (A ∪ B) ∩ (C \ ∅)
        _complexSet = (_setA.Union(_setB)).Intersect(_setC.Difference(_emptySet));
    }

    [Benchmark]
    public SetExpression SetUnion()
    {
        return _setA.Union(_setB);
    }

    [Benchmark]
    public SetExpression SetIntersection()
    {
        return _setA.Intersect(_setB);
    }

    [Benchmark]
    public SetExpression SetDifference()
    {
        return _setA.Difference(_setB);
    }

    [Benchmark]
    public SetExpression SetComplement()
    {
        return _setA.Complement(_universalSet);
    }

    [Benchmark]
    public SetExpression SetPowerSet()
    {
        return _finiteSet.PowerSet;
    }

    [Benchmark]
    public SetExpression CartesianProduct()
    {
        return _finiteSet.CartesianProduct(_finiteSet);
    }

    [Benchmark]
    public SetExpression ComplexSetOperation()
    {
        // (A ∪ B) ∩ (C \ ∅) ∪ P(finite)
        return _complexSet.Union(_finiteSet.PowerSet);
    }

    [Benchmark]
    public SetExpression SetSimplification()
    {
        return _complexSet.Simplify() as SetExpression ?? _complexSet;
    }

    [Benchmark]
    public string SetToString()
    {
        return _complexSet.ToString();
    }

    [Benchmark]
    public bool SetEquals()
    {
        var other = _setA.Union(_setB);
        return _complexSet.Equals(other);
    }

    [Benchmark]
    public int SetGetHashCode()
    {
        return _complexSet.GetHashCode();
    }

    [Benchmark]
    public SetExpression SetNormalization()
    {
        return SetNormalizationEngine.Normalize(_complexSet);
    }

    [Benchmark]
    public IEnumerable<PatternMatch> SetPatternMatching()
    {
        return SetPatternMatcher.FindMatches(_complexSet);
    }

    [Benchmark]
    public SetExpression ChainedOperations()
    {
        var result = _setA;

        for (int i = 0; i < 10; i++)
        {
            result = result.Union(_setB).Intersect(_setC);
        }

        return result;
    }

    [Benchmark]
    public SetExpression IdentityLaws()
    {
        // A ∪ ∅ = A, A ∩ U = A
        return _setA.Union(_emptySet).Intersect(_universalSet);
    }

    [Benchmark]
    public SetExpression DeMorganLaws()
    {
        // ¬(A ∪ B) = ¬A ∩ ¬B
        var left = (_setA.Union(_setB)).Complement(_universalSet);
        var right = _setA.Complement(_universalSet).Intersect(_setB.Complement(_universalSet));

        return left.Union(right); // Just to return something meaningful
    }

    [Benchmark]
    public SetExpression CreateFiniteSet()
    {
        var elements = new Expression[100];
        for (int i = 0; i < 100; i++)
        {
            elements[i] = Expression.Constant(i);
        }

        return SetExpression.FiniteSet(elements);
    }

    [Benchmark]
    public SetExpression CreateSymbolicSet()
    {
        var x = Expression.Variable("x");
        var predicate = Expression.Variable("predicate"); // x ∈ (0, 100)

        return SetExpression.Where(x, predicate);
    }
}
