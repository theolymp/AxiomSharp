using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

// "or" and "and" of conditions with infinitely many solutions
internal static class PeriodicConditions
{
    public static InequalityResult? Combine(Condition condition, VariableExpression x, bool mixed = false)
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
            // a single point that one family of the other side contains is listed already
            (some, others) = (Unlisted(some, others, right, x.Name), Unlisted(others, some, left, x.Name));
            return Union(some, others, x.Name) is var (members, requirements)
                ? Result(IntervalSet.Empty, exact) with
                {
                    Families = members,
                    Requirements = requirements,
                    Parameters = [.. members.SelectMany(f => f.GetVariables()).Where(v => !PeriodIndex.Taken(v)).Distinct().Order(StringComparer.Ordinal).Select(Expression.Variable)],
                }
                : null;
        }

        // a side that holds everywhere or nowhere decides the result or leaves it to the other side
        foreach (var (one, other) in new[] { (a, b), (b, a) })
        {
            if (Finite(one) && (one.Solution.IsEmpty || one.Solution.IsAll))
            {
                return (one.Solution.IsAll == union ? one : other) with { IsExact = exact, Method = InequalityMethod.ConditionCombination };
            }
        }

        // sets that repeat from the same shift with letters: combined before the shift
        if (a.Shifted is not null || b.Shifted is not null)
        {
            return a.Shifted is { } s && b.Shifted is { } t && (s.Shift - t.Shift).Expand().Simplify().IsZero
                ? Moved(s, t.Unshifted, union, exact, [.. a.Requirements.Union(b.Requirements)])
                : null;
        }

        var (first, second) = (AsPeriodic(a), AsPeriodic(b));
        if (first is null || second is null)
        {
            // only after the finite methods failed: one side repeats, the other does not
            return mixed && AsSum(a, first) is { } one && AsSum(b, second) is { } two ? Mix(one, two, union, exact, trim: false) ?? Mix(one, two, union, exact, trim: true) : null;
        }

        PeriodicIntervalSet combined;
        try { combined = union ? first.Union(second) : first.Intersect(second); }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or InvalidOperationException) { return null; }

        return combined.IsEmpty ? Result(IntervalSet.Empty, exact)
            : combined.IsAll ? Result(IntervalSet.All, exact)
            : Result(IntervalSet.Empty, exact) with { Periodic = combined };
    }

    private static bool Finite(InequalityResult r)
        => r.Periodic is null && r.Mixture is null && r.Shifted is null && r.Parametric is null && !HasFamilies(r) && r.Requirements.IsEmpty;

    private static InequalityResult? Moved(ShiftedPeriodicSet set, PeriodicIntervalSet other, bool union, bool exact,
        ImmutableArray<Requirement> requirements)
    {
        PeriodicIntervalSet combined;
        try { combined = union ? set.Unshifted.Union(other) : set.Unshifted.Intersect(other); }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or InvalidOperationException) { return null; }

        return combined.IsEmpty || combined.IsAll
            ? requirements.IsEmpty ? Result(combined.IsAll ? IntervalSet.All : IntervalSet.Empty, exact) : null
            : Result(IntervalSet.Empty, exact) with { Shifted = new ShiftedPeriodicSet(combined, set.Shift), Requirements = requirements };
    }

    // (P ∩ Window) ∪ Rest with a periodic set P, which is null for finitely many intervals
    private sealed record Sum(PeriodicIntervalSet? Repeating, IntervalSet Window, IntervalSet Rest);

    private static Sum? AsSum(InequalityResult r, PeriodicIntervalSet? periodic)
        => periodic is not null ? new(periodic, IntervalSet.All, IntervalSet.Empty)
            : Finite(r) ? new(null, IntervalSet.Empty, r.Solution)
            : r.Mixture is not { } m ? null
            : m.IsUnion ? new(m.Repeating, m.Window, m.Rest)
            : new(m.Repeating, m.Rest, IntervalSet.Empty);

    // the laws of sets: (P∩V ∪ I) ∪ (Q∩W ∪ J) and (P∩V ∪ I) ∩ (Q∩W ∪ J) = (P∩Q∩V∩W) ∪ (P∩V∩J) ∪ (Q∩W∩I) ∪ (I∩J).
    // null: the parts that repeat cannot be written as one periodic set with one window. With trim, the windows lose what
    // the intervals cover anyway, which leaves (P ∪ I) ∩ (Q ∪ I) with the one periodic set P ∩ Q
    private static InequalityResult? Mix(Sum a, Sum b, bool union, bool exact, bool trim)
    {
        try
        {
            var rest = union ? a.Rest.Union(b.Rest) : a.Rest.Intersect(b.Rest);
            var terms = new List<(PeriodicIntervalSet Set, IntervalSet Window)>();
            void Add(PeriodicIntervalSet? set, IntervalSet window)
            {
                if (set is null)
                {
                    return;
                }

                if (trim)
                {
                    window = window.Except(rest);
                }

                // within a bounded interval the periodic set has finitely many parts
                (window, var parts) = Cut(set, window);
                rest = rest.Union(parts);
                if (!window.IsEmpty)
                {
                    terms.Add((set, window));
                }
            }

            if (union)
            {
                Add(a.Repeating, a.Window);
                Add(b.Repeating, b.Window);
            }
            else
            {
                if (a.Repeating is { } p && b.Repeating is { } q)
                {
                    Add(p.Equals(q) ? p : p.Intersect(q), a.Window.Intersect(b.Window));
                }

                Add(a.Repeating, a.Window.Intersect(b.Rest));
                Add(b.Repeating, b.Window.Intersect(a.Rest));
            }

            if (terms.Count == 0)
            {
                return Result(rest, exact);
            }

            var (repeating, over) = terms[0];
            foreach (var (set, window) in terms.Skip(1))
            {
                if (set.Equals(repeating))
                {
                    over = over.Union(window);
                }
                else if (window.Equals(over))
                {
                    repeating = repeating.Union(set);
                }
                else
                {
                    return null;
                }
            }

            if (repeating.IsEmpty || repeating.IsAll)
            {
                return Result(repeating.IsEmpty ? rest : over.Union(rest), exact);
            }

            // where the intervals hold anyway, the periodic set does not have to be named
            if (!over.IsAll)
            {
                (over, var parts) = Cut(repeating, over.Except(rest));
                rest = rest.Union(parts);
            }

            return over.IsEmpty ? Result(rest, exact)
                : over.IsAll && rest.IsEmpty ? Result(IntervalSet.Empty, exact) with { Periodic = repeating }
                : Result(IntervalSet.Empty, exact) with
                {
                    Mixture = over.IsAll ? new PeriodicMixture(repeating, rest, true)
                        : rest.IsEmpty ? new PeriodicMixture(repeating, over, false)
                        : new PeriodicMixture(repeating, rest, true) { Window = over },
                };
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or InvalidOperationException) { return null; }

        // the unbounded intervals of the window stay, the part of the periodic set in the bounded ones is listed
        static (IntervalSet Window, IntervalSet Parts) Cut(PeriodicIntervalSet set, IntervalSet window)
        {
            var open = new List<RealInterval>();
            var parts = IntervalSet.Empty;
            foreach (var i in window.Intervals)
            {
                if (i.Lower is null || i.Upper is null)
                {
                    open.Add(i);
                }
                else
                {
                    parts = parts.Union(set.Intersect(i));
                }
            }

            return (IntervalSet.Of(open), parts);
        }
    }

    private static InequalityResult Result(IntervalSet set, bool exact)
        => new(set, exact, InequalityMethod.ConditionCombination, []);

    private static bool HasFamilies(InequalityResult r) => !r.Families.IsDefaultOrEmpty;

    // the families with their requirements, or finitely many points as families without a parameter
    private static (ImmutableArray<Expression> Families, ImmutableArray<Requirement> Requirements)? Members(InequalityResult r)
    {
        if (r.Mixture is not null)
        {
            return null;
        }

        if (HasFamilies(r))
        {
            return (r.Families, r.Requirements);
        }

        return r.Periodic is null && r.Shifted is null && r.Requirements.IsEmpty && r.Solution.Intervals.All(i => i.IsPoint)
            ? ([.. r.Solution.Intervals.Select(i => i.Lower!)], [])
            : null;
    }

    // Drops the single points of 'side' that the families of 'other' contain: the point fulfils their condition (the
    // families are all of its solutions), or it is s + n q for a family s + k q with an integer n that meets the
    // requirements. Only a proof drops a point; an undecided one stays listed.
    private static (ImmutableArray<Expression> Families, ImmutableArray<Requirement> Requirements) Unlisted(
        (ImmutableArray<Expression> Families, ImmutableArray<Requirement> Requirements) side,
        (ImmutableArray<Expression> Families, ImmutableArray<Requirement> Requirements) other, Condition condition, string variable)
    {
        string k = FunctionInversion.PeriodParameter;
        var families = other.Families.Where(f => f.GetVariables().Contains(k)).ToList();
        if (families.Count == 0 || !side.Requirements.IsEmpty)
        {
            return side;
        }

        return ([.. side.Families.Where(p => p.GetVariables().Contains(k) || !Proved(p))], []);

        bool Proved(Expression point)
        {
            try
            {
                using (Steps.Record())
                {
                    return Holds(condition, point) || families.Any(f => Contains(f, point, other.Requirements));
                }
            }
            catch (Exception e) when (e is ArithmeticException or ArgumentException or InvalidOperationException
                or NotSupportedException or KeyNotFoundException)
            {
                return false;
            }
        }

        bool Holds(Condition c, Expression point) => c switch
        {
            Condition.Relation r => (r with { Left = r.Left.Substitute(variable, point), Right = r.Right.Substitute(variable, point) }).Decide() == true,
            Condition.Disjunction or => Holds(or.Left, point) || Holds(or.Right, point),
            Condition.Conjunction and => Holds(and.Left, point) && Holds(and.Right, point),
            _ => false,
        };
    }

    // f(k) = s + k q contains p when n = (p - s)/q is an integer: guessed numerically, proved by s + n q - p = 0
    private static bool Contains(Expression family, Expression point, ImmutableArray<Requirement> requirements)
    {
        string k = FunctionInversion.PeriodParameter;
        var start = At(family, Rational.Zero);
        var period = (At(family, Rational.One) - start).Expand().Simplify();
        if (period.IsZero || !(family - start - period * Expression.Variable(k)).Expand().Simplify().IsZero)
        {
            return false;
        }

        var target = LongNames(point);
        start = LongNames(start);
        var quotient = (target - start) / period;
        if (!quotient.GetVariables().IsEmpty)
        {
            quotient = quotient.Expand().Simplify();
        }

        if (!quotient.GetVariables().IsEmpty)
        {
            return false;
        }

        var estimate = RealOrder.Value(quotient) + new Rational(1, 2);
        var floor = BigInteger.Divide(estimate.Numerator, estimate.Denominator);
        var n = new Rational(estimate.IsNegative && floor * estimate.Denominator != estimate.Numerator ? floor - 1 : floor);
        return (start + Expression.Constant(n) * period - target).Expand().Simplify().IsZero
            && requirements.All(q => q.Condition is Condition.Relation r
                && (!r.Left.GetVariables().Contains(k) && !r.Right.GetVariables().Contains(k)
                    || (r with { Left = At(r.Left, n), Right = At(r.Right, n) }).Decide() == true));

        Expression At(Expression e, Rational value) => e.Substitute(k, Expression.Constant(value)).Simplify();

        // asin and arcsin are one function
        static Expression LongNames(Expression e) => e switch
        {
            FunctionExpression f => Expression.Function(f.FunctionName switch
            {
                "asin" => "arcsin",
                "acos" => "arccos",
                "atan" => "arctan",
                var name => name,
            }, LongNames(f.Argument)),
            AddExpression s => LongNames(s.Left) + LongNames(s.Right),
            SubtractExpression s => LongNames(s.Left) - LongNames(s.Right),
            MultiplyExpression m => LongNames(m.Left) * LongNames(m.Right),
            DivideExpression d => LongNames(d.Left) / LongNames(d.Right),
            NegateExpression m => -LongNames(m.Operand),
            _ => e,
        };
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
        var free = new Queue<string>(new[] { "m", "n", "j", "l" }.Where(l => l != variable && !PeriodIndex.Taken(l) && l != PeriodIndex.Name && !used.Contains(l) && !Letters(b.Families).Contains(l)));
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
