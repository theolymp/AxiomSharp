using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

// "or" and "and" of conditions with infinitely many solutions
internal static class PeriodicConditions
{
    public static InequalityResult? Combine(Condition condition, VariableExpression x)
    {
        var (left, right, union) = condition switch
        {
            Condition.Disjunction or => (or.Left, or.Right, true),
            Condition.Conjunction and => (and.Left, and.Right, false),
            _ => (null, null, false),
        };
        if (left is null || right is null)
        {
            return null;
        }

        var (a, b) = (left.Solve(x), right.Solve(x));
        var exact = a.IsExact && b.IsExact;
        // equations: the union of the solutions is the list of both families and of the single points
        if (union && (HasFamilies(a) || HasFamilies(b)) && Members(a) is { } some && Members(b) is { } others)
        {
            return Union(some, others, x.Name) is var (members, requirements)
                ? Result(IntervalSet.Empty, exact) with { Families = members, Requirements = requirements }
                : null;
        }

        // a side that holds everywhere or nowhere decides the result or leaves it to the other side
        foreach (var (one, other) in new[] { (a, b), (b, a) })
        {
            if (one.Periodic is null && !HasFamilies(one) && one.Requirements.IsEmpty && (one.Solution.IsEmpty || one.Solution.IsAll))
            {
                return (one.Solution.IsAll == union ? one : other) with { IsExact = exact, Method = InequalityMethod.ConditionCombination };
            }
        }

        if (AsPeriodic(a) is not { } first || AsPeriodic(b) is not { } second)
        {
            return null;
        }

        PeriodicIntervalSet combined;
        try { combined = union ? first.Union(second) : first.Intersect(second); }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or InvalidOperationException) { return null; }

        return combined.IsEmpty ? Result(IntervalSet.Empty, exact)
            : combined.IsAll ? Result(IntervalSet.All, exact)
            : Result(IntervalSet.Empty, exact) with { Periodic = combined };
    }

    private static InequalityResult Result(IntervalSet set, bool exact)
        => new(set, exact, InequalityMethod.ConditionCombination, []);

    private static bool HasFamilies(InequalityResult r) => !r.Families.IsDefaultOrEmpty;

    // the families with their requirements, or finitely many points as families without a parameter
    private static (ImmutableArray<Expression> Families, ImmutableArray<Requirement> Requirements)? Members(InequalityResult r)
    {
        if (HasFamilies(r))
        {
            return (r.Families, r.Requirements);
        }

        return r.Periodic is null && r.Requirements.IsEmpty && r.Solution.Intervals.All(i => i.IsPoint)
            ? ([.. r.Solution.Intervals.Select(i => i.Lower!)], [])
            : null;
    }

    // A requirement belongs to the families of one side only, so that side needs a parameter of its own. Requirements
    // on other letters would restrict the other side as well: null.
    private static (ImmutableArray<Expression>, ImmutableArray<Requirement>)? Union(
        (ImmutableArray<Expression> Families, ImmutableArray<Requirement> Requirements) a,
        (ImmutableArray<Expression> Families, ImmutableArray<Requirement> Requirements) b, string variable)
    {
        if (a.Requirements.IsEmpty && b.Requirements.IsEmpty)
        {
            return ([.. a.Families.Concat(b.Families).Distinct()], []);
        }

        var used = Letters(a.Families);
        var taken = Letters(b.Families).Intersect(used).ToList();
        var free = new Queue<string>(new[] { "m", "n", "j", "l" }.Where(l => l != variable && !used.Contains(l) && !Letters(b.Families).Contains(l)));
        foreach (var letter in taken)
        {
            if (!free.TryDequeue(out var other) || Renamed(b, letter, other) is not { } renamed)
            {
                return null;
            }

            b = renamed;
        }

        var all = a.Requirements.AddRange(b.Requirements);
        var parameters = Letters(a.Families).Union(Letters(b.Families));
        return all.All(q => q.Condition is Condition.Relation r && r.Left.GetVariables().Union(r.Right.GetVariables()).All(parameters.Contains)
                && (r.Left.GetVariables().Count > 0 || r.Right.GetVariables().Count > 0))
            ? ([.. a.Families.Concat(b.Families).Distinct()], all)
            : null;

        static ImmutableHashSet<string> Letters(ImmutableArray<Expression> families)
            => [.. families.SelectMany(f => f.GetVariables())];

        static (ImmutableArray<Expression>, ImmutableArray<Requirement>)? Renamed(
            (ImmutableArray<Expression> Families, ImmutableArray<Requirement> Requirements) side, string letter, string other)
        {
            var to = Expression.Variable(other);
            var requirements = ImmutableArray.CreateBuilder<Requirement>();
            foreach (var q in side.Requirements)
            {
                if (q.Condition is not Condition.Relation r)
                {
                    return null;
                }

                requirements.Add(q with { Condition = r with { Left = r.Left.Substitute(letter, to), Right = r.Right.Substitute(letter, to) } });
            }

            return ([.. side.Families.Select(f => f.Substitute(letter, to))], requirements.ToImmutable());
        }
    }

    // a periodic set as it is; families a + k p as the points a with period p
    private static PeriodicIntervalSet? AsPeriodic(InequalityResult r)
    {
        if (r.Periodic is { } periodic)
        {
            return periodic;
        }

        if (!HasFamilies(r) || !r.Requirements.IsEmpty)
        {
            return null;
        }

        PeriodicIntervalSet? all = null;
        foreach (var family in r.Families)
        {
            var k = FunctionInversion.PeriodParameter;
            var start = At(Rational.Zero);
            var period = (At(Rational.One) - start).Simplify();
            if (!(family - start - period * Expression.Variable(k)).Expand().Simplify().IsZero)
            {
                return null;
            }

            try
            {
                if (RealOrder.Compare(period, Expression.Constant(Rational.Zero)) < 0)
                {
                    period = (-period).Simplify();
                }

                var points = PeriodicIntervalSet.Of(period, new RealInterval(start, true, start, true));
                all = all is null ? points : all.Union(points);
            }
            catch (Exception e) when (e is ArgumentException or NotSupportedException or InvalidOperationException)
            {
                return null;
            }

            Expression At(Rational value) => family.Substitute(k, Expression.Constant(value)).Simplify();
        }

        return all;
    }
}
