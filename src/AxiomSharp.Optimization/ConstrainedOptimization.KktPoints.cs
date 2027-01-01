using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;
using static AxiomSharp.Optimization.OptimizationHelpers;

namespace AxiomSharp.Optimization;

/// <summary>What the second-order conditions say about a KKT point.</summary>
public enum SecondOrderVerdict
{
    /// <summary>A strict local minimum (the second-order sufficient condition holds).</summary>
    Minimum,
    /// <summary>A strict local maximum (negative definite on the tangent space; no active inequality).</summary>
    Maximum,
    /// <summary>Feasible points near it have smaller and larger values.</summary>
    Saddle,
    /// <summary>The second-order conditions do not decide.</summary>
    Undecided,
}

/// <summary>One point of <see cref="ConstrainedOptimization.KktPoints"/>.</summary>
/// <param name="Point">The exact coordinates: rational, with radicals, or polynomials in a root of a polynomial.</param>
/// <param name="Multipliers">One exact multiplier per constraint, $0$ for a constraint that is not used.</param>
/// <param name="Value">The exact objective value.</param>
/// <param name="Verdict">The second-order verdict.</param>
public sealed partial record KktCandidate(Vector Point, IReadOnlyList<Expression> Multipliers, Expression Value, SecondOrderVerdict Verdict);

public static partial class ConstrainedOptimization
{
    /// <summary>
    /// All points that satisfy the Karush-Kuhn-Tucker conditions of minimising a polynomial under polynomial constraints
    /// $h_i = 0$, $g_j \le 0$, ordered by the objective value, or <c>null</c> if the list cannot be proved complete.
    /// </summary>
    /// <remarks>
    /// <para>$\nabla f + \sum_i \lambda_i \nabla h_i + \sum_j \mu_j \nabla g_j = 0$ with $\mu_j \ge 0$ and $\mu_j g_j = 0$. Every set of
    /// active inequalities is solved exactly. The result is <c>null</c> for non-polynomial problems, degree above $4$, more than
    /// $4$ variables, and if one of the systems has infinitely many solutions or cannot be solved completely (roots without
    /// radicals need <c>AxiomSharp.AlgebraicStructures</c>), also for a variable whose declared domain is smaller than
    /// $\mathbb{R}$: state its range as an inequality. An empty list proves that there is no KKT point. A minimum at a
    /// point where the constraint gradients are dependent need not be a KKT point.</para>
    /// <para>The verdict uses the Hessian of the Lagrangian on the tangent space of the active constraints, exactly at rational
    /// points and with $60$ digits otherwise, where a pivot below $10^{-30}$ counts as zero.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">More than 10 inequality constraints.</exception>
    public static IReadOnlyList<KktCandidate>? KktPoints(Expression objective, IReadOnlyList<Constraint> constraints, params Expression[] variables)
    {
        if (Homonyms(variables))
        {
            // unknowns with the same name get stand-ins; points and multipliers are numbers and need no mapping back
            return SymbolIsolation.Distinct([objective, .. constraints.Select(c => c.Function)], [.. variables.Cast<VariableExpression>()],
                (e, v) => KktPoints(e[0], [.. constraints.Select((c, i) => c with { Function = e[i + 1] })], v));
        }

        var (redundant, inconsistent) = DependentEqualities(constraints, variables);
        if (inconsistent)
        {
            return [];
        }

        if (!variables.OfType<VariableExpression>().All(IsWholeLine))
        {
            return null;
        }

        if (redundant.Count > 0)
        {
            var kept = Enumerable.Range(0, constraints.Count).Where(i => !redundant.Contains(i)).ToArray();
            var reduced = KktPoints(objective, [.. kept.Select(i => constraints[i])], variables);
            return reduced is null ? null : [.. reduced.Select(p =>
            {
                var all = Enumerable.Repeat((Expression)Expression.Constant(Rational.Zero), constraints.Count).ToArray();
                for (int k = 0; k < kept.Length; k++)
                {
                    all[kept[k]] = p.Multipliers[k];
                }

                return p with { Multipliers = all };
            })];
        }

        var inequalities = Enumerable.Range(0, constraints.Count).Where(i => constraints[i].Type == ConstraintType.Inequality).ToArray();
        if (inequalities.Length > 10)
        {
            throw new ArgumentException("The active-set enumeration handles at most 10 inequality constraints.", nameof(constraints));
        }

        var found = new List<KktPoint>();
        for (int set = 0; set < 1 << inequalities.Length; set++)
        {
            var used = Enumerable.Range(0, constraints.Count)
                .Where(i => constraints[i].Type == ConstraintType.Equality || (set & 1 << Array.IndexOf(inequalities, i)) != 0)
                .ToArray();
            var (points, complete) = ExactPoints(objective, constraints, used, variables);
            if (!complete)
            {
                return null;
            }

            // a point with a vanishing multiplier belongs to several sets
            found.AddRange(points.Where(p => !found.Any(q => p.Point.Zip(q.Point).All(z => RealOrder.Compare(z.First, z.Second) == 0))));
        }

        found.Sort((a, b) => RealOrder.Compare(a.Value, b.Value));
        var result = found.Select(p => new KktCandidate(new Vector(p.Point), p.Multipliers, p.Value,
            Classify(objective, constraints, variables, p))).ToList();
        if (Steps.IsRecording)
        {
            foreach (var p in result)
            {
                Steps.Add($"KKT point with f = {p.Value}: {p.Verdict}", p.Value, "KKT conditions");
            }
        }

        return result;
    }

    private static SecondOrderVerdict Classify(Expression objective, IReadOnlyList<Constraint> constraints, Expression[] variables, KktPoint p)
    {
        const int digits = 60;
        var context = EvaluationContext.Empty.WithDigits(digits);
        bool rational = p.Point.Concat(p.Multipliers).All(e => e is ConstantExpression);
        var tolerance = rational ? Rational.Zero : Rational.Pow(10, -30);
        var x = p.Point.Select(e => e.Evaluate(context)).ToArray();
        var lambda = p.Multipliers.Select(e => e.Evaluate(context)).ToArray();
        var f = Smooth.FromExpression(objective, variables, context, true);
        var cs = ConSet.Build(constraints, variables, context, true);
        int n = variables.Length;

        var values = cs.Values(x);
        var active = Enumerable.Range(0, constraints.Count)
            .Where(i => constraints[i].Type == ConstraintType.Equality || Rational.Abs(values[i]) <= tolerance)
            .ToArray();
        var strong = active.Where(i => constraints[i].Type == ConstraintType.Equality || lambda[i] > tolerance).ToArray();

        var h = f.H!(x);
        foreach (int i in active)
        {
            var hi = cs.C[i].H!(x);
            for (int j = 0; j < n; j++)
            {
                for (int l = 0; l < n; l++)
                {
                    h[j, l] += lambda[i] * hi[j, l];
                }
            }
        }

        // sufficient condition: positive definite on the tangent space of the constraints with a non-zero multiplier
        var (positive, _, dimension, _) = Inertia(h, [.. strong.Select(i => cs.C[i].G(x))], n, tolerance);
        if (positive == dimension)
        {
            return SecondOrderVerdict.Minimum;
        }

        var (up, down, size, rank) = Inertia(h, [.. active.Select(i => cs.C[i].G(x))], n, tolerance);
        if (rank < active.Length || down == 0)
        {
            return SecondOrderVerdict.Undecided;
        }

        bool anyInequality = active.Any(i => constraints[i].Type == ConstraintType.Inequality);
        if (up > 0 || strong.Any(i => constraints[i].Type == ConstraintType.Inequality))
        {
            return SecondOrderVerdict.Saddle;
        }

        return !anyInequality && down == size ? SecondOrderVerdict.Maximum : SecondOrderVerdict.Undecided;
    }

    // numbers of positive and negative squares of h on the null space of the gradients, its dimension and the rank of the gradients
    private static (int Positive, int Negative, int Dimension, int Rank) Inertia(Rational[,] h, Rational[][] gradients, int n, Rational tolerance)
    {
        var rows = gradients.Select(g => (Rational[])g.Clone()).ToList();
        var pivots = new List<int>();
        for (int column = 0; column < n && pivots.Count < rows.Count; column++)
        {
            int r = pivots.Count;
            int best = Enumerable.Range(r, rows.Count - r).MaxBy(i => Rational.Abs(rows[i][column]));
            if (Rational.Abs(rows[best][column]) <= tolerance)
            {
                continue;
            }

            (rows[r], rows[best]) = (rows[best], rows[r]);
            var lead = rows[r][column];
            rows[r] = [.. rows[r].Select(v => v / lead)];
            for (int i = 0; i < rows.Count; i++)
            {
                if (i != r && !rows[i][column].IsZero)
                {
                    var factor = rows[i][column];
                    rows[i] = [.. rows[i].Select((v, j) => v - factor * rows[r][j])];
                }
            }

            pivots.Add(column);
        }

        var basis = new List<Rational[]>();
        for (int free = 0; free < n; free++)
        {
            if (pivots.Contains(free))
            {
                continue;
            }

            var z = Zeros(n);
            z[free] = Rational.One;
            for (int i = 0; i < pivots.Count; i++)
            {
                z[pivots[i]] = -rows[i][free];
            }

            basis.Add(z);
        }

        int k = basis.Count;
        var a = Zeros(k, k);
        for (int i = 0; i < k; i++)
        {
            for (int j = 0; j < k; j++)
            {
                for (int s = 0; s < n; s++)
                {
                    for (int t = 0; t < n; t++)
                    {
                        a[i, j] += basis[i][s] * h[s, t] * basis[j][t];
                    }
                }
            }
        }

        // symmetric elimination; a zero diagonal with a non-zero entry a_ij is repaired by adding row and column j to i
        int positive = 0, negative = 0;
        var open = Enumerable.Range(0, k).ToList();
        while (open.Count > 0)
        {
            int pivot = open.MaxBy(i => Rational.Abs(a[i, i]));
            if (Rational.Abs(a[pivot, pivot]) <= tolerance)
            {
                var pair = open.SelectMany(i => open.Select(j => (Row: i, Column: j))).FirstOrDefault(z => z.Row != z.Column && Rational.Abs(a[z.Row, z.Column]) > tolerance, (Row: -1, Column: -1));
                if (pair.Row < 0)
                {
                    break;
                }

                var (i, j) = (pair.Row, pair.Column);
                foreach (int t in open)
                {
                    a[i, t] += a[j, t];
                }

                foreach (int t in open)
                {
                    a[t, i] += a[t, j];
                }

                continue;
            }

            var d = a[pivot, pivot];
            if (d > 0)
            {
                positive++;
            }
            else
            {
                negative++;
            }

            open.Remove(pivot);
            foreach (int i in open)
            {
                foreach (int j in open)
                {
                    a[i, j] -= a[i, pivot] * a[pivot, j] / d;
                }
            }
        }

        return (positive, negative, k, pivots.Count);
    }
}
