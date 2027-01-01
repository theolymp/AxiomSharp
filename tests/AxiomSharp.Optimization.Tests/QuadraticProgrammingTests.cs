using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.Optimization;
using Vector = AxiomSharp.LinearAlgebra.Vector;
using Constraint = AxiomSharp.Optimization.ConstrainedOptimization.Constraint;
using static AxiomSharp.Optimization.ConstrainedOptimization.ConstraintType;

namespace AxiomSharp.Optimization.Tests;

public class QuadraticProgrammingTests
{
    private static Vector V(params Rational[] v) => new([.. v.Select(r => (Expression)Expression.Constant(r))]);
    private static Matrix M(Rational[][] rows) => new([.. rows.Select(r => r.Select(v => (Expression)Expression.Constant(v)).ToArray())]);

    [Fact]
    public void Projection_onto_a_half_plane()
    {
        // the point of x + y <= 1 closest to (1, 2): (0, 1) at squared distance 2, multiplier 2 (gradient (-2, -2))
        var (x, y) = (Expression.Variable("x"), Expression.Variable("y"));
        var r = QuadraticProgramming.Minimize((x - 1) * (x - 1) + (y - 2) * (y - 2), [new(x + y - 1, Inequality)], [x, y]);
        Assert.True(r.Optimal);
        Assert.Equal([0, 1], r.Point);
        Assert.Equal(2, r.ObjectiveValue);
        Assert.Equal([2], r.Multipliers);
    }

    [Fact]
    public void Equation_and_inactive_inequality()
    {
        // x^2 + 2y^2 + 3z^2 on x + y + z = 1: x : y : z = 1 : 1/2 : 1/3, value 1/(1 + 1/2 + 1/3) = 6/11, mu = -2 * 6/11
        var r = QuadraticProgramming.Minimize(M([[2, 0, 0], [0, 4, 0], [0, 0, 6]]), V(0, 0, 0), M([[1, 0, 0]]), V(5), M([[1, 1, 1]]), V(1));
        Assert.Equal([new Rational(6, 11), new Rational(3, 11), new Rational(2, 11)], r.Point);
        Assert.Equal(new Rational(6, 11), r.ObjectiveValue);
        Assert.Equal([0], r.Multipliers);
        Assert.Equal([new Rational(-12, 11)], r.EqualityMultipliers);
    }

    [Fact]
    public void Infeasible_and_unbounded()
    {
        var q = M([[2, 0], [0, 0]]);
        Assert.Equal(ProgramStatus.Infeasible, QuadraticProgramming.Minimize(q, V(0, 0), M([[1, 0], [-1, 0]]), V(0, -1)).Status);
        Assert.Equal(ProgramStatus.Infeasible, QuadraticProgramming.Minimize(q, V(0, 1), E: M([[1, 1], [1, 1]]), d: V(0, 1)).Status);

        // x^2 + y falls along -y; with y >= -3 the minimum is -3
        Assert.Equal(ProgramStatus.Unbounded, QuadraticProgramming.Minimize(q, V(0, 1)).Status);
        var bounded = QuadraticProgramming.Minimize(q, V(0, 1), M([[0, -1]]), V(3));
        Assert.Equal([0, -3], bounded.Point);
        Assert.Equal(-3, bounded.ObjectiveValue);
    }

    [Fact]
    public void Arguments_are_checked()
    {
        var x = Expression.Variable("x");
        Assert.Throws<ArgumentException>(() => QuadraticProgramming.Minimize(M([[1, 2], [2, 1]]), V(0, 0)));
        Assert.Throws<ArgumentException>(() => QuadraticProgramming.Minimize(M([[0, 1], [1, 1]]), V(0, 0)));
        Assert.Throws<ArgumentException>(() => QuadraticProgramming.Minimize(M([[1]]), V(0, 0)));
        Assert.Throws<ArgumentException>(() => QuadraticProgramming.Minimize(M([[1]]), V(0), M([[1]])));
        Assert.Throws<ArgumentException>(() => QuadraticProgramming.Minimize(x * x * x, [], [x]));
        Assert.Throws<ArgumentException>(() => QuadraticProgramming.Minimize(x * x, [new(x * x - 1, Inequality)], [x]));
    }

    [Fact]
    public void Random_problems_satisfy_the_optimality_conditions()
    {
        // for convex problems the conditions are sufficient, so checking them proves the minimum; small integers give many degenerate cases
        var random = new Random(7);
        int optimal = 0, infeasible = 0, unbounded = 0;
        for (int run = 0; run < 300; run++)
        {
            int n = random.Next(1, 5), m = random.Next(0, 6), k = random.Next(0, 2), rank = random.Next(0, n + 1);
            var g = Table(rank, n);
            var q = new Rational[n][];
            for (int i = 0; i < n; i++)
            {
                q[i] = [.. Enumerable.Range(0, n).Select(j => Enumerable.Range(0, rank).Aggregate(Rational.Zero, (s, l) => s + g[l][i] * g[l][j]))];
            }

            var (c, a, b, e, d) = (Table(1, n)[0], Table(m, n), Table(1, m)[0], Table(k, n), Table(1, k)[0]);
            var r = QuadraticProgramming.Minimize(M(q), V(c), m == 0 ? null : M(a), m == 0 ? null : V(b), k == 0 ? null : M(e), k == 0 ? null : V(d));
            if (!r.Optimal)
            {
                // the linear program without the quadratic part decides whether there is a feasible point (x = u - v, equations as two inequalities)
                Rational[][] rows = [.. a, .. e, .. e.Select(v => v.Select(t => -t).ToArray())];
                bool feasible = rows.Length == 0 || LinearProgramming.SolveInequalityForm(V(new Rational[2 * n]),
                    M([.. rows.Select(v => v.Concat(v.Select(t => -t)).ToArray())]), V([.. b, .. d, .. d.Select(t => -t)])).Optimal;
                Assert.Equal(feasible ? ProgramStatus.Unbounded : ProgramStatus.Infeasible, r.Status);
                _ = feasible ? unbounded++ : infeasible++;
                continue;
            }

            optimal++;
            var x = r.Point;
            for (int i = 0; i < n; i++)
            {
                var gradient = Dot(q[i], x) + c[i];
                for (int j = 0; j < m; j++)
                {
                    gradient += a[j][i] * r.Multipliers[j];
                }

                for (int j = 0; j < k; j++)
                {
                    gradient += e[j][i] * r.EqualityMultipliers[j];
                }

                Assert.Equal(Rational.Zero, gradient);
            }

            for (int j = 0; j < m; j++)
            {
                var slack = b[j] - Dot(a[j], x);
                Assert.True(slack >= 0 && r.Multipliers[j] >= 0 && (slack * r.Multipliers[j]).IsZero);
            }

            for (int j = 0; j < k; j++)
            {
                Assert.Equal(d[j], Dot(e[j], x));
            }
        }

        Assert.True(optimal > 50 && infeasible > 10 && unbounded > 10, $"{optimal} {infeasible} {unbounded}");

        Rational[][] Table(int rows, int columns) =>
            [.. Enumerable.Range(0, rows).Select(_ => Enumerable.Range(0, columns).Select(_ => new Rational(random.Next(-3, 4))).ToArray())];

        static Rational Dot(Rational[] u, Rational[] v) => u.Zip(v).Aggregate(Rational.Zero, (s, p) => s + p.First * p.Second);
    }

    [Fact]
    public void Global_minimum_by_hand()
    {
        // -x^2 - y^2 + x on the square [-1, 2] x [-1, 1]: concave, so the minimum is at a corner. x = -1 gives -1 - 1 - 1 = -3, x = 2 gives -4 - 1 + 2 = -3
        var (x, y) = (Expression.Variable("x"), Expression.Variable("y"));
        Constraint[] box = [new(x - 2, Inequality), new(-x - 1, Inequality), new(y - 1, Inequality), new(-y - 1, Inequality)];
        Assert.Throws<ArgumentException>(() => QuadraticProgramming.Minimize(-x * x - y * y + x, box, [x, y]));
        Assert.Equal(-3, QuadraticProgramming.MinimizeGlobally(-x * x - y * y + x, box, [x, y]).ObjectiveValue);

        // xy + 5 on x + y = 1 in the same box: x(1 - x) is least at x = 2 (value -2); x = -1 needs y = 2
        var line = QuadraticProgramming.MinimizeGlobally(x * y + 5, [.. box, new(x + y - 1, Equality)], [x, y]);
        Assert.Equal([2, -1], line.Point);
        Assert.Equal(3, line.ObjectiveValue);

        Assert.Equal(ProgramStatus.Infeasible, QuadraticProgramming.MinimizeGlobally(x * y, [.. box, new(x - 3, Equality)], [x, y]).Status);
        Assert.Throws<ArgumentException>(() => QuadraticProgramming.MinimizeGlobally(x * y, [new(x, Inequality)], [x, y]));

        // convex problems may have an unbounded feasible set
        Assert.Equal(1, QuadraticProgramming.MinimizeGlobally(x * x + 1, [], [x, y]).ObjectiveValue);
    }

    [Fact]
    public void Largest_clique_from_a_quadratic_program()
    {
        // Motzkin and Straus: the maximum of x'Ax over the simplex is 1 - 1/w for the adjacency matrix A and the clique number w.
        // The wheel with a rim of 5 vertices has w = 3, so the minimum of -x'Ax is -2/3
        int n = 6;
        var q = Enumerable.Range(0, n).Select(i => Enumerable.Range(0, n)
            .Select(j => i != j && (i == 5 || j == 5 || (i - j + 5) % 5 is 1 or 4) ? new Rational(-2) : 0).ToArray()).ToArray();
        var minus = Enumerable.Range(0, n).Select(i => Enumerable.Range(0, n).Select(j => new Rational(i == j ? -1 : 0)).ToArray()).ToArray();
        var r = QuadraticProgramming.MinimizeGlobally(M(q), V(new Rational[n]), M(minus), V(new Rational[n]), M([[1, 1, 1, 1, 1, 1]]), V(1));
        Assert.Equal(new Rational(-2, 3), r.ObjectiveValue);
    }

    [Fact]
    public void Global_minima_match_the_enumeration_of_the_faces()
    {
        // on a box every minimum is a stationary point of the objective on some face: each variable is at its lower bound 0, at its upper bound or free.
        // A free block whose equations are singular is skipped: its minimum is also attained on a smaller face
        var random = new Random(3);
        for (int run = 0; run < 25; run++)
        {
            int n = 1 + run % 4;
            var q = new Rational[n][];
            for (int i = 0; i < n; i++)
            {
                q[i] = new Rational[n];
                for (int j = 0; j <= i; j++)
                {
                    q[i][j] = q[j][i] = random.Next(-5, 6);
                }
            }

            Rational[] c = [.. Enumerable.Range(0, n).Select(_ => new Rational(random.Next(-6, 7), 2))];
            Rational[] top = [.. Enumerable.Range(0, n).Select(_ => new Rational(random.Next(1, 5)))];
            Rational[][] rows = [.. Enumerable.Range(0, 2 * n).Select(i => Enumerable.Range(0, n).Select(j => new Rational(i % n != j ? 0 : i < n ? 1 : -1)).ToArray())];
            var r = QuadraticProgramming.MinimizeGlobally(M(q), V(c), M(rows), V([.. top, .. new Rational[n]]));

            Rational? least = null;
            for (int code = 0; code < (int)Math.Pow(3, n); code++)
            {
                int[] kind = [.. Enumerable.Range(0, n).Select(i => code / (int)Math.Pow(3, i) % 3)];
                var x = kind.Select((t, i) => t == 1 ? top[i] : Rational.Zero).ToArray();
                int[] free = [.. Enumerable.Range(0, n).Where(i => kind[i] == 2)];
                if (free.Length > 0)
                {
                    var block = free.Select(i => free.Select(j => q[i][j]).ToArray()).ToArray();
                    if (Solve(block, [.. free.Select(i => -c[i] - Enumerable.Range(0, n).Aggregate(Rational.Zero, (s, j) => s + q[i][j] * x[j]))]) is not { } inner)
                    {
                        continue;
                    }

                    for (int i = 0; i < free.Length; i++)
                    {
                        x[free[i]] = inner[i];
                    }
                }

                if (x.Zip(top).All(p => p.First >= 0 && p.First <= p.Second))
                {
                    var value = Value(x);
                    least = least is { } old && old <= value ? old : value;
                }
            }

            Assert.Equal(least, r.ObjectiveValue);
            Assert.Equal(least, Value(r.Point));
            for (int i = 0; i < n; i++)
            {
                var slope = c[i] + Enumerable.Range(0, n).Aggregate(Rational.Zero, (s, j) => s + q[i][j] * r.Point[j]);
                Assert.Equal(Rational.Zero, slope + r.Multipliers[i] - r.Multipliers[n + i]);
            }

            Rational Value(Rational[] x) => Enumerable.Range(0, n).Aggregate(Rational.Zero, (s, i) =>
                s + x[i] * (c[i] + Enumerable.Range(0, n).Aggregate(Rational.Zero, (t, j) => t + q[i][j] * x[j]) / 2));
        }

        static Rational[]? Solve(Rational[][] a, Rational[] b)
        {
            int n = b.Length;
            for (int k = 0; k < n; k++)
            {
                int p = Array.FindIndex(a, k, r => !r[k].IsZero);
                if (p < 0)
                {
                    return null;
                }

                (a[k], a[p], b[k], b[p]) = (a[p], a[k], b[p], b[k]);
                for (int i = 0; i < n; i++)
                {
                    var f = a[i][k] / a[k][k];
                    if (i != k)
                    {
                        a[i] = [.. a[i].Zip(a[k], (u, v) => u - f * v)];
                        b[i] -= f * b[k];
                    }
                }
            }

            return [.. b.Select((v, i) => v / a[i][i])];
        }
    }
}
