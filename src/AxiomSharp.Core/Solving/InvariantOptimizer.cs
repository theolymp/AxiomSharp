#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// Optima on whole rays and lines. If the problem does not change when all unknowns are multiplied by the same $t \gt 0$, such as
/// $x/y + y/x$, a positive unknown can be set to 1. If it does not change along a direction $d$, such as $(x + y - 1)^2$ along
/// $(1, -1)$, an unknown with $d_i \ne 0$ can be set to 0. The problem with one unknown less goes to the other methods, and every
/// value of the original problem occurs there, so a proof for it is a proof for the original one.
/// </summary>
internal sealed class InvariantOptimizer : IProblemOptimizer
{
    public string Name => Method.Describe();

    public SolutionMethod Method => SolutionMethod.ReductionBySymmetry;

    public OptimizationOutcome? TryMinimize(Expression objective, IReadOnlyList<Expression> equations, IReadOnlyList<Condition> conditions,
        IReadOnlyList<VariableExpression> unknowns)
    {
        if (unknowns.Count < 2 || objective.IsConstant || unknowns.Any(x => Assumptions.DomainOf(x).IsInteger))
        {
            return null;
        }

        var all = new List<Condition.Relation>();
        foreach (var c in conditions.Concat(unknowns.Where(x => !x.Domain.Range.IsAll).Select(x => x.Domain.ToCondition(x))))
        {
            if (!Relations(c, all))
            {
                return null;
            }
        }

        var ring = new MultivariatePolynomialRing(VariableList.Of([.. unknowns]));
        var sides = new List<MultivariatePolynomial<Rational>>();
        foreach (var e in equations.Concat(all.Select(r => r.Left - r.Right)))
        {
            if (ring.TryFromExpression(e) is not { } p)
            {
                return null;
            }

            sides.Add(p);
        }

        var names = unknowns.Select(x => x.Name).ToHashSet();
        if (Degree(objective, names) is { IsZero: true } && sides.All(p => p.Terms.Select(t => t.Monomial.TotalDegree).Distinct().Count() <= 1)
            && unknowns.LastOrDefault(x => all.Any(r => IsPositive(r, x))) is { } scale)
        {
            return Reduce(scale, Rational.One, $"The problem does not change if all unknowns are multiplied by the same positive number, so {scale} = 1 can be chosen",
                "Every positive multiple of a solution is a solution, too");
        }

        if (ring.TryFromExpression(objective) is { } f && Direction([f, .. sides], unknowns, ring) is { } d)
        {
            return Reduce(unknowns[Array.FindLastIndex(d, v => !v.IsZero)], Rational.Zero,
                $"The problem does not change along the direction ({string.Join(", ", d)}), so {unknowns[Array.FindLastIndex(d, v => !v.IsZero)]} = 0 can be chosen",
                $"Every point that follows by adding a multiple of ({string.Join(", ", d)}) is a solution, too");
        }

        return null;

        OptimizationOutcome? Reduce(VariableExpression fixedUnknown, Rational value, string reason, string others)
        {
            var number = Expression.Constant(value);
            var rest = unknowns.Where(x => x.Name != fixedUnknown.Name).ToArray();
            Expression Put(Expression e) => e.Substitute(fixedUnknown.Name, number).Simplify();
            OptimizationOutcome? found = null;
            var steps = Steps.Capture(() =>
            {
                var goal = Put(objective);
                var left = equations.Select(Put).Where(e => !e.IsZero).ToList();
                var kept = all.Select(r => (Condition)new Condition.Relation(Put(r.Left), r.Kind, Put(r.Right))).Select(c => c.Simplify())
                    .Where(c => c is not Condition.Constant { Value: true }).ToList();
                if (goal.IsConstant || left.Any(e => e.IsConstant) || kept.Any(c => c is Condition.Constant))
                {
                    return false;
                }

                foreach (var method in SystemSolvers.Optimizers)
                {
                    if (SystemDispatch.Attempt(() => method.TryMinimize(goal, left, kept, rest)) is { } outcome)
                    {
                        found = outcome;
                        return true;
                    }
                }

                return false;
            });
            if (found is null)
            {
                return null;
            }

            Steps.Add(reason, Put(objective), "symmetry");
            foreach (var s in steps.Steps)
            {
                Steps.Add(s);
            }

            if (!found.Points.IsEmpty)
            {
                Steps.Add(others, rule: "symmetry");
            }

            var list = VariableList.Of([.. unknowns]);
            return found with
            {
                HasAllPoints = false,
                Points = [.. found.Points.Select(p => new SolutionPoint(list,
                    [.. unknowns.Select(x => x.Name == fixedUnknown.Name ? number : p.Values[Array.FindIndex(rest, r => r.Name == x.Name)])]))],
            };
        }
    }

    private static bool Relations(Condition c, List<Condition.Relation> into)
    {
        switch (c)
        {
            case Condition.Constant { Value: true }: return true;
            case Condition.Conjunction both: return Relations(both.Left, into) && Relations(both.Right, into);
            case Condition.Relation r: into.Add(r); return true;
            default: return false;
        }
    }

    private static bool IsPositive(Condition.Relation r, VariableExpression x)
        => r.Kind == RelationKind.Greater && Is(r.Left, x) && r.Right.IsZero || r.Kind == RelationKind.Less && Is(r.Right, x) && r.Left.IsZero;

    private static bool Is(Expression e, VariableExpression x) => e is VariableExpression v && v.Name == x.Name;

    // k with f(t x) = t^k f(x) for all t > 0, if the form of the expression shows it
    private static Rational? Degree(Expression e, HashSet<string> unknowns)
    {
        Rational? Of(Expression x) => Degree(x, unknowns);
        switch (e)
        {
            case VariableExpression v: return unknowns.Contains(v.Name) ? Rational.One : Rational.Zero;
            case ConstantExpression: return Rational.Zero;
            case AddExpression a: return Of(a.Left) is { } p && Of(a.Right) is { } q && p == q ? p : null;
            case SubtractExpression s: return Of(s.Left) is { } p1 && Of(s.Right) is { } q1 && p1 == q1 ? p1 : null;
            case NegateExpression n: return Of(n.Operand);
            case MultiplyExpression m: return Of(m.Left) is { } p2 && Of(m.Right) is { } q2 ? p2 + q2 : null;
            case DivideExpression d: return Of(d.Left) is { } p3 && Of(d.Right) is { } q3 ? p3 - q3 : null;
            case PowerExpression { Exponent: ConstantExpression k } w: return Of(w.Base) is { } b ? b * k.Value : null;
        }
        return e.GetVariables().Overlaps(unknowns) && !(e.GetChildren() is { Count: > 0 } parts && parts.All(c => Of(c) is { IsZero: true })) ? null : Rational.Zero;
    }

    // d != 0 with d · grad p = 0 for all p: the kernel of the matrix of all coefficients of the partial derivatives
    private static Rational[]? Direction(IEnumerable<MultivariatePolynomial<Rational>> polynomials, IReadOnlyList<VariableExpression> unknowns, MultivariatePolynomialRing ring)
    {
        int n = unknowns.Count;
        var rows = new List<Rational[]>();
        foreach (var p in polynomials)
        {
            var gradient = PolynomialOptimizer.Gradient(p, unknowns, ring).Select(q => q.Terms.ToDictionary(t => t.Monomial, t => t.Coefficient)).ToArray();
            rows.AddRange(gradient.SelectMany(g => g.Keys).Distinct().Select(m => gradient.Select(g => g.GetValueOrDefault(m, Rational.Zero)).ToArray()));
        }
        var pivots = new List<int>();
        for (int column = 0; column < n; column++)
        {
            int r = rows.FindIndex(pivots.Count, row => !row[column].IsZero);
            if (r < 0)
            {
                // free column: d = 1 there, the pivot columns follow
                var d = new Rational[n];
                d[column] = Rational.One;
                for (int i = 0; i < pivots.Count; i++)
                {
                    d[pivots[i]] = -rows[i][column];
                }

                return d;
            }
            (rows[pivots.Count], rows[r]) = (rows[r], rows[pivots.Count]);
            var pivot = rows[pivots.Count];
            var lead = pivot[column];
            for (int k = 0; k < n; k++)
            {
                pivot[k] /= lead;
            }

            foreach (var row in rows)
            {
                if (!ReferenceEquals(row, pivot) && row[column] is var factor && !factor.IsZero)
                {
                    for (int k = 0; k < n; k++)
                    {
                        row[k] -= factor * pivot[k];
                    }
                }
            }

            pivots.Add(column);
        }
        return null;
    }
}
