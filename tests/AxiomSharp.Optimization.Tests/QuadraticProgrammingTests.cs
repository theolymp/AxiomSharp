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
        Assert.Equal("Infeasible", QuadraticProgramming.Minimize(q, V(0, 0), M([[1, 0], [-1, 0]]), V(0, -1)).Status);
        Assert.Equal("Infeasible", QuadraticProgramming.Minimize(q, V(0, 1), E: M([[1, 1], [1, 1]]), d: V(0, 1)).Status);

        // x^2 + y falls along -y; with y >= -3 the minimum is -3
        Assert.Equal("Unbounded", QuadraticProgramming.Minimize(q, V(0, 1)).Status);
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
                Assert.Equal(feasible ? "Unbounded" : "Infeasible", r.Status);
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
}
