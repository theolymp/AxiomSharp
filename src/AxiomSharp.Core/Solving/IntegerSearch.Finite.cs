#nullable enable

using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

// integer unknowns with few possible values and conditions with "not equal": constraint propagation on sets of values
internal sealed partial class IntegerSearch
{
    private const int MaxValues = 512;

    /// <summary>Solutions found by constraint propagation; <c>IsComplete</c> tells whether these are all.</summary>
    public sealed record FiniteResult(List<BigInteger[]> Points, bool IsComplete, IReadOnlyList<VariableExpression> Unknowns)
    {
        public IEnumerable<SolutionPoint> Solutions => Points.Select(p => new SolutionPoint(Unknowns, p.Select(v => (Expression)Expression.Constant(new Rational(v)))));
    }

    /// <summary>
    /// All points, or one minimum of the objective. <c>null</c> if an unknown has more than 512 possible values, if nothing is required to be
    /// different, or if the search became too long.
    /// </summary>
    public static FiniteResult? Finite(Expression? objective, IReadOnlyList<Expression> equations, IReadOnlyList<VariableExpression> unknowns, IReadOnlyList<Condition> conditions)
    {
        if (unknowns.Count < 2 || Create(equations, unknowns, conditions) is not { } search || !search._others.Any(c => c is Condition.Relation))
        {
            return null;
        }

        return search.FiniteSearch(objective);
    }

    // sum of a_i x_i != c
    private sealed record Difference((int Index, BigInteger A)[] Terms, BigInteger C);

    private FiniteResult? FiniteSearch(Expression? objective)
    {
        var start = Free();
        if (!Propagate(start))
        {
            return new([], true, _unknowns);
        }

        if (start.Any(r => IsInfinite(r.Min) || IsInfinite(r.Max)))
        {
            return null;
        }

        var low = start.Min(r => r.Min);
        var width = start.Max(r => r.Max) - low + 1;
        if (width > MaxValues)
        {
            return null;
        }

        var ring = new MultivariatePolynomialRing(VariableList.Of([.. _unknowns]));
        var differences = new List<Difference>();
        var tests = new List<(Condition Condition, int[] Scope)>();
        foreach (var c in _others)
        {
            if (c is Condition.Relation { Kind: RelationKind.NotEqual } r && LinearForm.Read(ring, r.Left - r.Right) is var (a, shift))
            {
                var scale = new Rational(LinearForm.CommonDenominator([.. a, shift]));
                differences.Add(new([.. a.Index().Where(t => !t.Item.IsZero).Select(t => (t.Index, (t.Item * scale).Numerator))], (-shift * scale).Numerator));
            }
            else
            {
                var symbols = c.Symbols;
                tests.Add((c, [.. Enumerable.Range(0, _n).Where(i => symbols.Contains(_unknowns[i].Symbol))]));
            }
        }
        if (differences.Any(d => d.Terms.Length == 0 && d.C.IsZero))
        {
            return new([], true, _unknowns);
        }

        var groups = Groups(differences);

        int goal = -1;
        if (objective is not null)
        {
            goal = _constraints.Count;
            if (!Add(ring, objective, RelationKind.LessOrEqual))
            {
                return null;
            }

            _constraints[goal] = _constraints[goal] with { Max = Infinity };
        }

        var found = new List<BigInteger[]>();
        bool complete = true;
        var none = BigInteger.Zero;
        BigInteger[] sets = [.. start.Select(r => ((BigInteger.One << (int)(r.Max - r.Min + 1)) - 1) << (int)(r.Min - low))];
        _cases = 0;
        try { Branch(sets); }
        catch (LimitException)
        {
            if (objective is not null || found.Count == 0)
            {
                return null;
            }

            complete = false;
            found.RemoveRange(1, found.Count - 1);
        }
        if (differences.Count > 0)
        {
            Steps.Add($"{differences.Count} pairs must differ" + (groups.Count > 0 ? $"; {groups.Count} groups with {string.Join(", ", groups.Select(g => g.Length).Distinct().Order())} unknowns are different from each other" : ""), rule: "all different");
        }

        Steps.Add($"{_cases} cases checked; every choice removes impossible values of the other unknowns", rule: "constraint propagation");
        return new(found, complete, _unknowns);

        void Branch(BigInteger[] x)
        {
            if (++_cases > MaxCases)
            {
                throw new LimitException();
            }

            if (!Narrow(x))
            {
                return;
            }

            int at = -1;
            long fewest = long.MaxValue;
            for (int i = 0; i < _n; i++)
            {
                if (Count(x[i]) is > 1 and var size && size < fewest)
                {
                    (at, fewest) = (i, size);
                }
            }

            if (at < 0)
            {
                BigInteger[] point = [.. x.Select(Only)];
                if (!IsSolution(point))
                {
                    return;
                }

                if (goal >= 0)
                {
                    // the next solution must be better
                    found.Clear();
                    _constraints[goal] = _constraints[goal] with { Max = Sum(_constraints[goal], point) - 1 };
                }
                else if (found.Count >= MaxListed)
                {
                    throw new LimitException();
                }

                found.Add(point);
                return;
            }
            foreach (int v in Values(x[at]))
            {
                BigInteger[] next = [.. x];
                next[at] = BigInteger.One << v;
                Branch(next);
            }
        }

        bool Narrow(BigInteger[] x)
        {
            for (bool changed = true; changed;)
            {
                changed = false;
                if (_constraints.Count > 0)
                {
                    (BigInteger Min, BigInteger Max)[] hull = [.. x.Select(s => (low + (int)BigInteger.TrailingZeroCount(s), low + s.GetBitLength() - 1))];
                    if (!Propagate(hull))
                    {
                        return false;
                    }

                    for (int i = 0; i < _n; i++)
                    {
                        if (!Keep(x, i, ((BigInteger.One << (int)(hull[i].Max - low + 1)) - 1) & ~((BigInteger.One << (int)(hull[i].Min - low)) - 1), ref changed))
                        {
                            return false;
                        }
                    }
                }
                foreach (var d in differences)
                {
                    int open = -1;
                    BigInteger factor = 0, rest = d.C;
                    bool several = false;
                    foreach (var (i, a) in d.Terms)
                    {
                        if (x[i].IsPowerOfTwo)
                        {
                            rest -= a * Only(x[i]);
                        }
                        else if (open >= 0) { several = true; break; }
                        else
                        {
                            (open, factor) = (i, a);
                        }
                    }
                    if (several)
                    {
                        continue;
                    }

                    if (open < 0)
                    {
                        if (rest.IsZero)
                        {
                            return false;
                        }

                        continue;
                    }
                    if (!(rest % factor).IsZero)
                    {
                        continue;
                    }

                    var forbidden = rest / factor - low;
                    if (forbidden.Sign >= 0 && forbidden < width && !Keep(x, open, ~(BigInteger.One << (int)forbidden), ref changed))
                    {
                        return false;
                    }
                }
                foreach (int[] group in groups)
                {
                    BigInteger once = none, twice = none;
                    foreach (int i in group)
                    {
                        (twice, once) = (twice | (once & x[i]), once | x[i]);
                    }

                    long values = Count(once);
                    if (values < group.Length)
                    {
                        return false;
                    }

                    if (values > group.Length)
                    {
                        continue;
                    }
                    // as many values as unknowns: each value is taken, so a value with one possible place belongs there
                    var sole = once & ~twice;
                    if (sole.IsZero)
                    {
                        continue;
                    }

                    foreach (int i in group)
                    {
                        if ((x[i] & sole) is { IsZero: false } own && (!own.IsPowerOfTwo || !Keep(x, i, own, ref changed)))
                        {
                            return false;
                        }
                    }
                }
                foreach (var (condition, scope) in tests)
                {
                    int[] open = [.. scope.Where(i => !x[i].IsPowerOfTwo).Take(2)];
                    if (open.Length > 1)
                    {
                        continue;
                    }

                    var values = scope.Except(open).ToDictionary(i => _unknowns[i].Name, i => new Rational(Only(x[i])));
                    if (open.Length == 0)
                    {
                        if (!Holds(condition, values))
                        {
                            return false;
                        }

                        continue;
                    }
                    var allowed = none;
                    foreach (int v in Values(x[open[0]]))
                    {
                        values[_unknowns[open[0]].Name] = new Rational(low + v);
                        if (Holds(condition, values))
                        {
                            allowed |= BigInteger.One << v;
                        }
                    }
                    if (!Keep(x, open[0], allowed, ref changed))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        static bool Keep(BigInteger[] x, int i, BigInteger allowed, ref bool changed)
        {
            var rest = x[i] & allowed;
            if (rest == x[i])
            {
                return true;
            }

            x[i] = rest;
            changed = true;
            return !rest.IsZero;
        }

        BigInteger Only(BigInteger set) => low + (int)BigInteger.TrailingZeroCount(set);

        static long Count(BigInteger set) => (long)BigInteger.PopCount(set);

        static IEnumerable<int> Values(BigInteger set)
        {
            for (int v = 0; !(set >> v).IsZero; v++)
            {
                if (!((set >> v) & 1).IsZero)
                {
                    yield return v;
                }
            }
        }
    }

    // a condition that is not defined at the point does not hold there
    private static bool Holds(Condition condition, IReadOnlyDictionary<string, Rational> values)
    {
        try { return condition.Holds(values); }
        catch (ArithmeticException) { return false; }
    }

    private static BigInteger Sum(Constraint c, BigInteger[] point)
        => c.Terms.Aggregate(BigInteger.Zero, (s, t) => s + t.E.Index().Aggregate(t.C, (p, e) => e.Item == 0 ? p : p * BigInteger.Pow(point[e.Index], e.Item)));

    // sets of at least three unknowns that differ pairwise, until every pair x != y is in one of them
    private List<int[]> Groups(List<Difference> differences)
    {
        var edges = new HashSet<(int, int)>();
        foreach (var d in differences)
        {
            if (d.C.IsZero && d.Terms is [var (i, a), var (j, b)] && (a + b).IsZero)
            {
                edges.Add((Math.Min(i, j), Math.Max(i, j)));
            }
        }

        var groups = new List<int[]>();
        var covered = new HashSet<(int, int)>();
        foreach (var (i, j) in edges.Order())
        {
            if (covered.Contains((i, j)))
            {
                continue;
            }

            var group = new List<int> { i, j };
            for (int k = 0; k < _n; k++)
            {
                if (!group.Contains(k) && group.All(g => edges.Contains((Math.Min(g, k), Math.Max(g, k)))))
                {
                    group.Add(k);
                }
            }

            foreach (int g in group)
            {
                foreach (int h in group)
                {
                    if (g < h)
                    {
                        covered.Add((g, h));
                    }
                }
            }

            if (group.Count > 2)
            {
                groups.Add([.. group]);
            }
        }
        return groups;
    }
}

/// <summary>Integer unknowns with few possible values of which some must be different.</summary>
internal sealed class FiniteOptimizer : IProblemOptimizer
{
    public string Name => Method.Describe();

    public SolutionMethod Method => SolutionMethod.ConstraintPropagation;

    public OptimizationOutcome? TryMinimize(Expression objective, IReadOnlyList<Expression> equations, IReadOnlyList<Condition> conditions,
        IReadOnlyList<VariableExpression> unknowns)
    {
        bool anyPoint = objective is ConstantExpression;
        if (IntegerSearch.Finite(anyPoint ? null : objective, equations, unknowns, conditions) is not { } found)
        {
            return null;
        }

        if (found.Points.Count == 0)
        {
            return new(OptimumKind.Infeasible, [], null);
        }

        var points = found.Solutions.ToList();
        return new(OptimumKind.Attained, [.. points], points[0].Substitute(objective)) { HasAllPoints = anyPoint && found.IsComplete };
    }
}
