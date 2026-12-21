using AxiomSharp.Logic;
using BenchmarkDotNet.Attributes;

namespace AxiomSharp.PerformanceTests.Benchmarks;

/// <summary>
/// Benchmarks for boolean logic operations
/// </summary>
[MemoryDiagnoser]
[SimpleJob]
public class LogicBenchmarks
{
    private readonly BooleanExpression _simpleAnd;
    private readonly BooleanExpression _simpleOr;
    private readonly BooleanExpression _complexExpression;
    private readonly BooleanExpression _tautology;
    private readonly BooleanExpression _contradiction;
    private readonly Dictionary<string, bool> _variableValues;

    public LogicBenchmarks()
    {
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        _simpleAnd = PropositionalLogic.And(p, q);
        _simpleOr = PropositionalLogic.Or(p, q);

        // Complex: (p ∧ q) ∨ (¬p ∧ r) ∨ (q → r)
        _complexExpression = PropositionalLogic.Or(
            PropositionalLogic.Or(
                PropositionalLogic.And(p, q),
                PropositionalLogic.And(PropositionalLogic.Not(p), r)
            ),
            PropositionalLogic.Implies(q, r)
        );

        // Tautology: p ∨ ¬p
        _tautology = PropositionalLogic.Or(p, PropositionalLogic.Not(p));

        // Contradiction: p ∧ ¬p
        _contradiction = PropositionalLogic.And(p, PropositionalLogic.Not(p));

        _variableValues = new Dictionary<string, bool>
        {
            ["p"] = true,
            ["q"] = false,
            ["r"] = true
        };
    }

    [Benchmark]
    public BooleanExpression CreateSimpleAnd()
    {
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        return PropositionalLogic.And(p, q);
    }

    [Benchmark]
    public BooleanExpression CreateComplexExpression()
    {
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        return PropositionalLogic.Or(
            PropositionalLogic.And(p, q),
            PropositionalLogic.Implies(
                PropositionalLogic.Not(r),
                PropositionalLogic.Xor(p, q)
            )
        );
    }

    [Benchmark]
    public bool EvaluateSimpleExpression()
    {
        return _simpleAnd.Evaluate(_variableValues);
    }

    [Benchmark]
    public bool EvaluateComplexExpression()
    {
        return _complexExpression.Evaluate(_variableValues);
    }

    [Benchmark]
    public bool IsTautology()
    {
        return PropositionalLogic.IsTautology(_tautology);
    }

    [Benchmark]
    public bool IsContradiction()
    {
        return PropositionalLogic.IsContradiction(_contradiction);
    }

    [Benchmark]
    public bool IsSatisfiable()
    {
        return PropositionalLogic.IsSatisfiable(_complexExpression);
    }

    [Benchmark]
    public IEnumerable<Dictionary<string, bool>> FindSatisfyingAssignments()
    {
        return PropositionalLogic.FindSatisfyingAssignments(_complexExpression).Select(assignment => assignment.ToDictionary(kv => kv.Key, kv => kv.Value));
    }

    [Benchmark]
    public bool AreEquivalent()
    {
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");

        // p → q ≡ ¬p ∨ q
        var left = PropositionalLogic.Implies(p, q);
        var right = PropositionalLogic.Or(PropositionalLogic.Not(p), q);

        return PropositionalLogic.AreEquivalent(left, right);
    }

    [Benchmark]
    public IEnumerable<PropositionalLogic.TruthTableRow> GenerateTruthTable()
    {
        return PropositionalLogic.GenerateTruthTable(_complexExpression);
    }

    [Benchmark]
    public BooleanExpression ToDNF()
    {
        return PropositionalLogic.ToDNF(_complexExpression);
    }

    [Benchmark]
    public string BooleanToString()
    {
        return _complexExpression.ToString();
    }

    [Benchmark]
    public bool BooleanEquals()
    {
        var other = PropositionalLogic.And(
            PropositionalLogic.Variable("p"),
            PropositionalLogic.Variable("q")
        );
        return _simpleAnd.Equals(other);
    }

    [Benchmark]
    public int BooleanGetHashCode()
    {
        return _complexExpression.GetHashCode();
    }

    [Benchmark]
    public IEnumerable<string> GetVariables()
    {
        return _complexExpression.GetVariables();
    }

    [Benchmark]
    public BooleanExpression DeMorganLaw()
    {
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");

        // ¬(p ∧ q) ≡ ¬p ∨ ¬q
        var expr = PropositionalLogic.Not(PropositionalLogic.And(p, q));

        // Apply De Morgan's law transformation
        return PropositionalLogic.Or(
            PropositionalLogic.Not(p),
            PropositionalLogic.Not(q)
        );
    }

    [Benchmark]
    public BooleanExpression ChainedOperations()
    {
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        BooleanExpression result = p;

        for (int i = 0; i < 10; i++)
        {
            result = PropositionalLogic.And(result, q);
            result = PropositionalLogic.Or(result, r);
            result = PropositionalLogic.Not(result);
        }

        return result;
    }

    [Benchmark]
    public BooleanExpression NestedImplications()
    {
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        // ((p → q) → r) → ((p → r) ∨ (q → r))
        var premise = PropositionalLogic.Implies(
            PropositionalLogic.Implies(p, q),
            r
        );

        var conclusion = PropositionalLogic.Or(
            PropositionalLogic.Implies(p, r),
            PropositionalLogic.Implies(q, r)
        );

        return PropositionalLogic.Implies(premise, conclusion);
    }
}
