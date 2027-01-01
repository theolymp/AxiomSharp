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
        // two equations: the union of the solutions is the list of both families
        if (union && HasFamilies(a) && HasFamilies(b) && a.Requirements.IsEmpty && b.Requirements.IsEmpty)
        {
            return Result(IntervalSet.Empty, exact) with { Families = [.. a.Families.Concat(b.Families).Distinct()] };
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
