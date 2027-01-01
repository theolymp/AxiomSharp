using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Optimization;

/// <summary>
/// Linear objective, equations and inequalities with rational numbers as a method of <see cref="Problem"/>: the exact simplex
/// method, with branch and bound for integer unknowns. One optimal point is returned.
/// </summary>
public sealed class LinearProblemOptimizer : IProblemOptimizer
{
    private const int MaxNodes = 2000;

    /// <inheritdoc/>
    public string Name => "Simplex method";

    /// <inheritdoc/>
    public SolutionMethod Method => SolutionMethod.SimplexMethod;

    [ModuleInitializer]
    [SuppressMessage("Usage", "CA2255:The 'ModuleInitializer' attribute should not be used in libraries",
        Justification = "Announces the method to SystemSolvers once per process.")]
    internal static void Initialize() => Register();

    private static void Register()
    {
        SystemSolvers.Register(new LinearProblemOptimizer());
        SystemSolvers.Register(new DisjunctiveLinearOptimizer());
    }

    // sum a_i x_i <= b (or < b, or = b)
    internal sealed record Row(Rational[] A, Rational B, bool IsStrict = false, bool IsEquation = false);

    private enum Kind { Optimal, Infeasible, Unbounded, GaveUp }

    /// <inheritdoc/>
    public OptimizationOutcome? TryMinimize(Expression objective, IReadOnlyList<Expression> equations, IReadOnlyList<Condition> conditions,
        IReadOnlyList<VariableExpression> unknowns)
    {
        int n = unknowns.Count;
        var ring = new MultivariatePolynomialRing(VariableList.Of([.. unknowns]));
        var integer = unknowns.Select(x => Assumptions.DomainOf(x).IsInteger).ToArray();
        if (LinearForm.Read(ring, objective) is not var (cost, shift))
        {
            return null;
        }

        var rows = new List<Row>();
        foreach (var f in equations)
        {
            if (LinearForm.Read(ring, f) is not var (a, c))
            {
                return null;
            }

            rows.Add(new Row(a, -c, IsEquation: true));
        }
        foreach (var c in conditions.Concat(unknowns.Where(x => !x.Domain.Range.IsAll).Select(x => x.Domain.ToCondition(x))))
        {
            if (!AddRows(ring, c, integer, rows))
            {
                return null;
            }
        }

        if (Minimize(rows, cost, integer) is not var (kind, x, value))
        {
            return null;
        }

        return new(kind, kind == OptimumKind.Attained ? [Point(unknowns, x)] : [],
            kind is OptimumKind.Attained or OptimumKind.NotAttained ? Expression.Constant(value + shift) : null);
    }

    internal static SolutionPoint Point(IReadOnlyList<VariableExpression> unknowns, Rational[] x)
        => new(unknowns, x.Select(v => (Expression)Expression.Constant(v)));

    /// <summary>The minimum of cost · x under the rows, or <c>null</c> if the search was given up.</summary>
    internal static (OptimumKind Kind, Rational[] X, Rational Value)? Minimize(List<Row> rows, Rational[] cost, bool[] integer)
    {
        if (rows.Any(r => r.IsEquation && HasNoIntegerSolution(r, integer)))
        {
            Steps.Add("An equation has no integer solution: the gcd of its coefficients does not divide the constant", rule: "divisibility");
            return (OptimumKind.Infeasible, [], default);
        }
        var (kind, x) = Best(rows, cost, integer);
        if (kind == Kind.GaveUp)
        {
            return null;
        }

        if (kind == Kind.Infeasible)
        {
            return (OptimumKind.Infeasible, [], default);
        }

        var value = kind == Kind.Optimal ? Dot(cost, x) : default;
        if (rows.Any(r => r.IsStrict))
        {
            // a < b holds somewhere iff the largest common slack is positive
            var (inside, p) = Slack(rows, integer);
            if (inside == Kind.GaveUp)
            {
                return null;
            }

            if (inside == Kind.Infeasible)
            {
                return (OptimumKind.Infeasible, [], default);
            }

            if (kind == Kind.Optimal)
            {
                if (cost.All(v => v.IsZero))
                {
                    return (OptimumKind.Attained, p, value);
                }

                (inside, p) = Slack([.. rows, new Row(cost, value, IsEquation: true)], integer);
                if (inside == Kind.Optimal)
                {
                    return (OptimumKind.Attained, p, value);
                }
                // with integer unknowns the bound may belong to integer values that the strict inequalities exclude
                return inside == Kind.GaveUp || integer.Any(i => i) ? null : (OptimumKind.NotAttained, [], value);
            }
        }
        return (kind == Kind.Unbounded ? OptimumKind.Unbounded : OptimumKind.Attained, x, value);
    }

    private static (Kind, Rational[]) Best(List<Row> rows, Rational[] cost, bool[] integer)
        => integer.Any(i => i) ? BranchAndBound(rows, cost, integer) : Simplex(rows, cost);

    // integer unknowns only: a x <= b with coprime integers a means a x <= floor(b), and a x < b means a x <= ceil(b) - 1
    internal static Row Tighten(Row row, bool[] integer)
    {
        if (row.IsEquation || row.A.All(v => v.IsZero) || Enumerable.Range(0, integer.Length).Any(i => !integer[i] && !row.A[i].IsZero))
        {
            return row;
        }

        var scale = new Rational(LinearForm.CommonDenominator(row.A));
        scale /= new Rational(row.A.Aggregate(BigInteger.Zero, (g, v) => BigInteger.GreatestCommonDivisor(g, (v * scale).Numerator)));
        var b = row.B * scale;
        return new Row([.. row.A.Select(v => v * scale)], row.IsStrict ? Rational.Ceiling(b) - 1 : Rational.Floor(b));
    }

    private static bool AddRows(MultivariatePolynomialRing ring, Condition condition, bool[] integer, List<Row> rows)
    {
        switch (condition)
        {
            case Condition.Constant { Value: true }: return true;
            case Condition.Constant:
                rows.Add(new Row(Enumerable.Repeat(Rational.Zero, integer.Length).ToArray(), -1));   // 0 <= -1
                return true;
            case Condition.Conjunction both: return AddRows(ring, both.Left, integer, rows) && AddRows(ring, both.Right, integer, rows);
            case Condition.Relation { Kind: not RelationKind.NotEqual } r when LinearForm.Read(ring, r.Left - r.Right) is var (a, c):
                if (r.Kind is RelationKind.Greater or RelationKind.GreaterOrEqual)
                {
                    (a, c) = ([.. a.Select(v => -v)], -c);
                }

                rows.Add(Tighten(new Row(a, -c, r.Kind is RelationKind.Less or RelationKind.Greater, r.Kind == RelationKind.Equal), integer));
                return true;
            default: return false;
        }
    }

    private static bool HasNoIntegerSolution(Row row, bool[] integer)
    {
        if (Enumerable.Range(0, integer.Length).Any(i => !integer[i] && !row.A[i].IsZero))
        {
            return false;
        }

        var scale = new Rational(LinearForm.CommonDenominator(row.A));
        var gcd = row.A.Aggregate(BigInteger.Zero, (g, v) => BigInteger.GreatestCommonDivisor(g, (v * scale).Numerator));
        return !gcd.IsZero && !(row.B * scale / new Rational(gcd)).IsInteger;
    }

    // a point with positive slack in all strict rows
    private static (Kind, Rational[]) Slack(List<Row> rows, bool[] integer)
    {
        int n = rows[0].A.Length;
        var extended = rows.Select(r => r with { A = [.. r.A, r.IsStrict ? Rational.One : Rational.Zero] }).ToList();
        Rational[] last = [.. Enumerable.Repeat(Rational.Zero, n), Rational.One];
        extended.Add(new Row(last, Rational.One));
        using (Steps.Suppress())
        {
            var (kind, x) = Best(extended, [.. last.Select(v => -v)], [.. integer, false]);
            return kind != Kind.Optimal ? (kind, []) : x[n] > Rational.Zero ? (kind, x[..n]) : (Kind.Infeasible, []);
        }
    }

    // x = u - v with u, v >= 0 and one slack variable per inequality
    private static (Kind, Rational[]) Simplex(List<Row> rows, Rational[] cost)
    {
        int n = cost.Length, m = rows.Count, slacks = rows.Count(r => !r.IsEquation);
        if (m == 0)
        {
            return cost.All(c => c.IsZero) ? (Kind.Optimal, Enumerable.Repeat(Rational.Zero, n).ToArray()) : (Kind.Unbounded, []);
        }

        var a = new Expression[m, 2 * n + slacks];
        for (int i = 0, s = 2 * n; i < m; i++)
        {
            for (int j = 0; j < a.GetLength(1); j++)
            {
                a[i, j] = Expression.Constant(Rational.Zero);
            }

            for (int j = 0; j < n; j++)
            {
                (a[i, j], a[i, n + j]) = (Expression.Constant(rows[i].A[j]), Expression.Constant(-rows[i].A[j]));
            }

            if (!rows[i].IsEquation)
            {
                a[i, s++] = Expression.Constant(Rational.One);
            }
        }
        var c = cost.Concat(cost.Select(v => -v)).Concat(Enumerable.Repeat(Rational.Zero, slacks));
        var r = LinearProgramming.SimplexMethod(OptimizationHelpers.ToVector([.. c]), new Matrix(a), OptimizationHelpers.ToVector([.. rows.Select(row => row.B)]), 20000);
        if (!r.Optimal)
        {
            return (r.Status switch { ProgramStatus.Infeasible => Kind.Infeasible, ProgramStatus.Unbounded => Kind.Unbounded, _ => Kind.GaveUp }, []);
        }

        var p = r.Point;
        return (Kind.Optimal, [.. Enumerable.Range(0, n).Select(j => p[j] - p[n + j])]);
    }

    private static (Kind, Rational[]) BranchAndBound(List<Row> rows, Rational[] cost, bool[] integer)
    {
        var (root, _) = Simplex(rows, cost);
        if (root is Kind.Infeasible or Kind.GaveUp)
        {
            return (root, []);
        }

        if (root == Kind.Unbounded)
        {
            // rational data: the integer problem is unbounded too if it has any point
            var any = BranchAndBound(rows, [.. cost.Select(_ => Rational.Zero)], integer);
            return any.Item1 == Kind.Optimal ? (Kind.Unbounded, []) : any;
        }
        Rational[]? best = null;
        var value = Rational.Zero;
        int nodes = 0;
        var open = new Stack<List<Row>>([rows]);
        using (Steps.Suppress())
        {
            while (open.Count > 0)
            {
                if (++nodes > MaxNodes)
                {
                    return (Kind.GaveUp, []);
                }

                var node = open.Pop();
                var (kind, x) = Simplex(node, cost);
                if (kind == Kind.GaveUp)
                {
                    return (kind, []);
                }

                if (kind != Kind.Optimal || (best is not null && Dot(cost, x) >= value))
                {
                    continue;
                }

                int at = Array.FindIndex([.. Enumerable.Range(0, x.Length)], i => integer[i] && !x[i].IsInteger);
                if (at < 0) { (best, value) = (x, Dot(cost, x)); continue; }
                var unit = Enumerable.Range(0, x.Length).Select(i => i == at ? Rational.One : Rational.Zero).ToArray();
                open.Push([.. node, new Row([.. unit.Select(v => -v)], -Rational.Ceiling(x[at]))]);
                open.Push([.. node, new Row(unit, Rational.Floor(x[at]))]);
            }
        }

        Steps.Add($"Branch and bound: {nodes} linear programs", rule: "integer unknowns");
        return best is null ? (Kind.Infeasible, []) : (Kind.Optimal, best);
    }

    private static Rational Dot(Rational[] a, Rational[] b)
    {
        var sum = Rational.Zero;
        for (int i = 0; i < a.Length; i++)
        {
            sum += a[i] * b[i];
        }

        return sum;
    }
}
