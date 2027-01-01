using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Optimization.Tests;

/// <summary>Proven global optima of polynomials in several real unknowns.</summary>
public class PolynomialOptimumTests
{
    private static readonly VariableExpression X = Expression.Variable("x"), Y = Expression.Variable("y"), Z = Expression.Variable("z");

    private static void Best(ProblemSolution s, string value, params string[] points)
    {
        Assert.Equal((OptimumKind.Attained, SolutionStatus.Complete), (s.Optimum, s.Status));
        Assert.Equal(SolutionMethod.CriticalPointsAndBoundary, s.Method);
        Assert.Equal(value, s.Value!.ToString());
        Assert.Equal(points.Order(StringComparer.Ordinal), s.Points.Select(p => string.Join(",", p.Values)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Without_conditions()
    {
        // gradient (2x + y - 3, x + 2y) = 0: (2, -1), f = 4 - 2 + 1 - 6 = -3; the quadratic form is positive definite
        Best(Solver.Minimize(X * X + X * Y + Y * Y - 3 * X, [X, Y]), "-3", "2,-1");
        // x^3 = y, y^3 = x: (0, 0) is a saddle, (1, 1) and (-1, -1) have the value -2
        Best(Solver.Minimize(X.Power(4) + Y.Power(4) - 4 * X * Y, [X, Y]), "-2", "1,1", "-1,-1");
        Assert.Equal(OptimumKind.Unbounded, Solver.Minimize(X * X - Y * Y, [X, Y]).Optimum);
    }

    [Fact]
    public void On_curves_and_surfaces()
    {
        Best(Solver.Maximize(X * Y, [X, Y], (X * X + Y * Y).EqualTo(8)), "4", "2,2", "-2,-2");
        // the direction (1, 2, 2) has the length 3: maximum 3 * 3
        Best(Solver.Maximize(X + 2 * Y + 2 * Z, [X, Y, Z], (X * X + Y * Y + Z * Z).EqualTo(9)), "9", "1,2,2");
        Assert.Equal(Math.Sqrt(2), Solver.Maximize(X + Y, [X, Y], (X * X + Y * Y).EqualTo(1)).Value!.Evaluate().ToDouble(), 12);
    }

    [Fact]
    public void With_inequalities()
    {
        // nearest point of the triangle to (3, 2): the foot of the perpendicular on x + y = 3
        Best(Solver.Minimize((X - 3) * (X - 3) + (Y - 2) * (Y - 2), [X, Y], X + Y <= 3 & X >= 0 & Y >= 0), "2", "2,1");
        // product of three numbers with the sum 6: the objective is 0 on all three edges
        Best(Solver.Maximize(X * Y * (6 - X - Y), [X, Y], X >= 0 & Y >= 0 & X + Y <= 6), "8", "2,2");
        Best(Solver.Maximize(X * Y * (6 - X - Y), [X, Y], X > 0 & Y > 0 & X + Y < 6), "8", "2,2");
        Best(Solver.Maximize(X * Y * Z, [X, Y, Z], (X + Y + Z).EqualTo(6), X >= 0 & Y >= 0 & Z >= 0), "8", "2,2,2");
        // minimum in a corner of two active conditions
        Best(Solver.Minimize(X * X + Y * Y, [X, Y], X >= 1 & X + Y >= 3 & Y >= 2), "5", "1,2");
    }

    [Fact]
    public void Domains_count_as_conditions()
    {
        using var scope = new SymbolScope();
        scope.Variable(out var a, Domain.PositiveReals);
        scope.Variable(out var b, Domain.PositiveReals);
        // a^2 (3 - a): 6a = 3a^2
        Best(Solver.Maximize(a * a * b, [a, b], a + b <= 3), "4", "2,1");
    }

    [Fact]
    public void Strict_conditions_and_holes()
    {
        var s = Solver.Maximize(X * Y, [X, Y], X > 0 & Y > 0 & X < 1 & Y < 2);
        Assert.Equal((OptimumKind.NotAttained, "2"), (s.Optimum, s.Value!.ToString()));
        var hole = Solver.Minimize(X * X + Y * Y, [X, Y], Condition.Not(X.EqualTo(0)));
        Assert.Equal((OptimumKind.NotAttained, "0"), (hole.Optimum, hole.Value!.ToString()));
        Assert.Equal(OptimumKind.Infeasible, Solver.Minimize(X * Y, [X, Y], X * X + Y * Y <= 1 & X + Y >= 2).Optimum);
    }

    [Fact]
    public void Unbounded_regions()
    {
        // open box with the surface 12: x = y = 2z by symmetry of the Lagrange equations, 12z^2 = 12
        var box = (X * Y + 2 * X * Z + 2 * Y * Z).EqualTo(12);
        Best(Solver.Maximize(X * Y * Z, [X, Y, Z], box, X > 0 & Y > 0 & Z > 0), "4", "2,2,1");
        // the same box from the other side: least surface with the volume 4
        Best(Solver.Minimize(X * Y + 2 * X * Z + 2 * Y * Z, [X, Y, Z], (X * Y * Z).EqualTo(4), X > 0 & Y > 0 & Z > 0), "12", "2,2,1");
        Best(Solver.Minimize(X * X + Y * Y, [X, Y], (X * Y).EqualTo(4)), "8", "2,2", "-2,-2");
        Best(Solver.Minimize(X + Y, [X, Y], (X * Y).EqualTo(4), X > 0 & Y > 0), "4", "2,2");
    }

    [Fact]
    public void Quotients()
    {
        // inequality of the means: x + y + 1/(xy) >= 3
        Best(Solver.Minimize(X + Y + 1 / (X * Y), [X, Y], X > 0 & Y > 0), "3", "1,1");
        // three equal terms xy = 8/x = 1/y = 2, because their product is 8
        Best(Solver.Minimize(X * Y + 8 / X + 1 / Y, [X, Y], X > 0 & Y > 0), "6", "4,1/2");
        // Cauchy-Schwarz: (x + y)(1/x + 4/y) >= (1 + 2)^2
        Best(Solver.Minimize(1 / X + 4 / Y, [X, Y], X + Y <= 3 & X > 0 & Y > 0), "3", "1,2");
        Best(Solver.Maximize(1 / (1 + X * X + Y * Y), [X, Y]), "1", "0,0");
    }

    [Fact]
    public void Optima_on_whole_rays_and_lines()
    {
        void Check(ProblemSolution s, double value, params double[] point)
        {
            Assert.Equal(OptimumKind.Attained, s.Optimum);
            Assert.Equal(value, s.Value!.Evaluate().ToDouble());
            Assert.Equal(SolutionStatus.Complete, s.Status);         // the value is proven; the steps name the other points
            Assert.Contains(s.Steps, t => t.Description.StartsWith("Every p", StringComparison.Ordinal));
            Assert.Equal(point, s.Points[0].Values.Select(v => v.Evaluate().ToDouble()));
        }
        var positive = X > 0 & Y > 0;
        Check(Solver.Minimize(X / Y + Y / X, [X, Y], positive), 2, 1, 1);
        Check(Solver.Minimize((X + 4 * Y) * (1 / X + 1 / Y), [X, Y], positive), 9, 2, 1);                // 5 + x/y + 4y/x, x/y = 2
        Check(Solver.Maximize(X * Y / (X * X + Y * Y), [X, Y], positive), 0.5, 1, 1);
        Check(Solver.Minimize(X / Y + Y / X, [X, Y], positive, X >= 2 * Y), 2.5, 2, 1);
        Check(Solver.Minimize((X + Y - 1) * (X + Y - 1), [X, Y]), 0, 1, 0);
        Check(Solver.Minimize((X - 2 * Y) * (X - 2 * Y) + 3, [X, Y], X - 2 * Y >= 1), 4, 1, 0);
        // x/y comes arbitrarily close to 0 and grows without bound
        Assert.Equal(OptimumKind.NotAttained, Solver.Minimize(X / Y, [X, Y], positive).Optimum);
        Assert.Equal(OptimumKind.Unbounded, Solver.Maximize(X / Y, [X, Y], positive).Optimum);
        // the condition x <= 3 changes under scaling, so the rule does not apply
        Assert.Equal(SolutionStatus.Unknown, Solver.Minimize(X / Y + Y / X, [X, Y], positive, X <= 3).Status);
        // without a positive unknown there is no y = 1
        Assert.Equal(SolutionStatus.Unknown, Solver.Minimize(X / Y + Y / X, [X, Y]).Status);
    }

    // optimal points that are roots of polynomials without radicals, against a fine grid
    [Fact]
    public void Points_without_a_formula()
    {
        void Check(ProblemSolution s, IEnumerable<double> values, double step)
        {
            Assert.Equal((OptimumKind.Attained, SolutionStatus.Complete, true), (s.Optimum, s.Status, s.IsExact));
            double least = values.Min(), value = s.Value!.Evaluate().ToDouble();
            Assert.InRange(value, least - step, least + 1e-12);
        }
        var angles = Enumerable.Range(0, 20000).Select(i => i * Math.PI / 10000).ToList();
        // the point of the ellipse x^2/4 + y^2 <= 1 nearest to (2, 1) is on the boundary (2 cos t, sin t)
        var ellipse = Solver.Minimize((X - 2).Power(2) + (Y - 1).Power(2), [X, Y], X * X / 4 + Y * Y <= 1);
        Check(ellipse, angles.Select(t => Math.Pow(2 * Math.Cos(t) - 2, 2) + Math.Pow(Math.Sin(t) - 1, 2)), 1e-6);
        Assert.StartsWith("x ≈ 1.66496854723196, y ≈ 0.554048674921", ellipse.ToString());
        var line = Enumerable.Range(-1000, 2001).Select(i => i / 1000.0).ToList();
        Check(Solver.Minimize(X.Power(4) + Y.Power(4) + X * Y - X, [X, Y]),
            line.SelectMany(x => line.Select(y => x * x * x * x + y * y * y * y + x * y - x)), 1e-5);
        Check(Solver.Minimize(X.Power(3) + X * Y + Y, [X, Y], X * X + Y * Y <= 1),
            line.SelectMany(x => line.Where(y => x * x + y * y <= 1).Select(y => x * x * x + x * y + y))
                .Concat(angles.Select(t => Math.Pow(Math.Cos(t), 3) + Math.Cos(t) * Math.Sin(t) + Math.Sin(t))), 1e-5);
    }

    [Fact]
    public void Even_powers_outweigh_mixed_terms()
    {
        var line = Enumerable.Range(-600, 1201).Select(i => i / 200.0).ToList();
        void Check(Expression f, Func<double, double, double> g)
        {
            var s = Solver.Minimize(f, [X, Y]);
            Assert.Equal((OptimumKind.Attained, SolutionStatus.Complete), (s.Optimum, s.Status));
            double least = line.SelectMany(x => line.Select(y => g(x, y))).Min();
            Assert.InRange(s.Value!.Evaluate().ToDouble(), least - 1e-3, least + 1e-12);
        }
        Check(X.Power(6) + Y * Y + X * Y - X, (x, y) => Math.Pow(x, 6) + y * y + x * y - x);
        Check(X.Power(4) + Y * Y + X * X * Y - Y, (x, y) => Math.Pow(x, 4) + y * y + x * x * y - y);    // weight 1: 1/2 < 1 for both
        // x^4 + y^2 + 2 x^2 y = (x^2 + y)^2 is constant along y = -x^2, and with 3 x^2 y there is no minimum
        Assert.Equal(SolutionStatus.Unknown, Solver.Minimize(X.Power(4) + Y * Y + 2 * X * X * Y - X * Y, [X, Y]).Status);
        Assert.NotEqual(OptimumKind.Attained, Solver.Minimize(X.Power(4) + Y * Y + 3 * X * X * Y, [X, Y]).Optimum);
    }

    [Fact]
    public void Three_unknowns_on_a_ray()
    {
        var z = Expression.Variable("z");
        var s = Solver.Minimize((X + Y + z) * (1 / X + 1 / Y + 1 / z), [X, Y, z], X > 0 & Y > 0 & z > 0);    // 9 for x = y = z
        Assert.Equal(9, s.Value!.Evaluate().ToDouble());
        Assert.All(s.Points[0].Values, v => Assert.Equal(1, v.Evaluate().ToDouble()));
    }

    [Fact]
    public void Without_proof_there_is_no_answer()
    {
        // x -> 0 with y = 1/x: the infimum 0 is not attained
        Assert.NotEqual(OptimumKind.Attained, Solver.Minimize(X, [X, Y], (X * Y).EqualTo(1), X > 0 & Y > 0).Optimum);
        // (xy - 1)^2 + x^2 comes arbitrarily close to 0 for x -> 0, y = 1/x, although (0, 0) is its only critical point
        Assert.NotEqual(OptimumKind.Attained, Solver.Minimize((X * Y - 1) * (X * Y - 1) + X * X, [X, Y]).Optimum);
    }

    // random quadratic and cubic objectives on a triangle, a disk and a square against a grid
    [Fact]
    public void Agrees_with_a_grid()
    {
        var random = new Random(7);
        (Condition C, Func<double, double, bool> In)[] regions =
        [
            (X >= 0 & Y >= -1 & X + Y <= 2, (x, y) => x >= 0 && y >= -1 && x + y <= 2 + 1e-12),
            (X * X + Y * Y <= 4, (x, y) => x * x + y * y <= 4 + 1e-12),
            (X >= -1 & X <= 2 & Y >= 0 & Y <= 1, (x, y) => x is >= -1 and <= 2 && y is >= 0 and <= 1),
        ];
        int solved = 0;
        for (int run = 0; run < 30; run++)
        {
            int[] c = [.. Enumerable.Range(0, 6).Select(_ => random.Next(-4, 5))];
            bool cubic = run % 3 == 0;
            Expression f = c[0] * X * X + c[1] * X * Y + c[2] * Y * Y + c[3] * X + c[4] * Y + (cubic ? c[5] * X * X * Y : 0);
            double F(double x, double y) => c[0] * x * x + c[1] * x * y + c[2] * y * y + c[3] * x + c[4] * y + (cubic ? c[5] * x * x * y : 0);
            var (region, inside) = regions[run / 3 % 3];
            var s = Solver.Minimize(f, [X, Y], region);
            if (s.Status == SolutionStatus.Unknown)
            {
                continue;
            }

            solved++;
            double least = double.PositiveInfinity;
            for (int i = -200; i <= 200; i++)
            {
                for (int j = -200; j <= 200; j++)
                {
                    if (inside(i / 64.0, j / 64.0))
                    {
                        least = Math.Min(least, F(i / 64.0, j / 64.0));
                    }
                }
            }

            double value = s.Value!.Evaluate().ToDouble();
            Assert.True(value <= least + 1e-9, $"run {run}: {value} > {least}");
            Assert.True(value >= least - 0.5, $"run {run}: {value} is far below {least}");
            foreach (var p in s.Points)
            {
                var (x, y) = (p[X].Evaluate().ToDouble(), p[Y].Evaluate().ToDouble());
                Assert.Equal(value, F(x, y), 1e-9);
            }
        }
        Assert.True(solved >= 20, $"only {solved} solved");
    }
}
