using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Optimization.Tests;

/// <summary>Linear conditions with "or", "not" and ≠: satisfiability modulo linear arithmetic.</summary>
public class DisjunctiveLinearTests
{
    private static readonly SymbolScope Scope = new();

    [Fact]
    public void One_point_or_a_proof_that_there_is_none()
    {
        Scope.Variables(out var x, out var y);
        var condition = (x + y > 3 | x < 0) & x - y > 5 & y > -1;        // x < 0 needs y < -5, so x + y > 3
        var s = Solver.Solve(condition, x, y);
        Assert.Equal("SAT solver with simplex method", s.Method);
        var p = s.Point;
        Assert.True(condition.Substitute(x, p.Values[0]).Substitute(y, p.Values[1]).Decide());
        Assert.Equal(SolutionStatus.Partial, s.Status);

        Assert.True(Solver.Solve((x > y | x + 1 > y + 1) & y > x, x, y).HasNoSolution);
        Assert.True(Solver.Solve((x < 1 | x > 2) & (y < 1 | y > 2) & x >= 1 & x <= 2 & y > 0, x, y).HasNoSolution);
    }

    [Fact]
    public void Not_equal()
    {
        Scope.Variables(out var x, out var y);
        // the triangle x, y >= 0, x + y <= 0 is the origin only
        var corner = x >= 0 & y >= 0 & x + y <= 0;
        Assert.True(Solver.Solve(corner & !x.EqualTo(y), x, y).HasNoSolution);
        Assert.Equal(["0", "0"], Solver.Solve(corner & (x.EqualTo(y) | x > 1), x, y).Point.Values.Select(v => v.ToString()));
    }

    [Fact]
    public void Integers()
    {
        var scope = new SymbolScope();
        scope.Integer(out var a);
        scope.Integer(out var b);
        scope.Real(out var r);
        // 2a - 2b = 1 has no integer solution, neither as one branch nor with strict bounds around it
        Assert.True(Solver.Solve(((2 * a - 2 * b).EqualTo(1) | a > a + b * 0 + 1) & a < 9, a, b).HasNoSolution);
        // strict inequalities with an integer and a real unknown: a < r < a + 1 and (r > 2 or r < -2) and 0 < a < 3 gives a = 2
        var s = Solver.Solve(r > a & r < a + 1 & (r > 2 | r < -2) & a > 0 & a < 3, a, r);
        Assert.Equal("2", s.Point.Values[0].ToString());
        Assert.InRange(s.Point.Values[1].Evaluate().ToDouble(), 2.0000001, 2.9999999);
    }

    [Fact]
    public void Optimum_over_a_union()
    {
        Scope.Variables(out var x, out var y);
        // two boxes: [0,1]^2 and [3,4] x [0,2]; x - 2y is smallest at (0,1): -2, at (3,2): -1; x + y is largest at (4,2)
        var boxes = (x >= 0 & x <= 1 & y >= 0 & y <= 1) | (x >= 3 & x <= 4 & y >= 0 & y <= 2);
        Assert.Equal("-2", Solver.Minimize(x - 2 * y, [x, y], boxes).Value!.ToString());
        Assert.Equal("6", Solver.Maximize(x + y, [x, y], boxes).Value!.ToString());
        Assert.Equal(OptimumKind.Unbounded, Solver.Maximize(x + y, [x, y], boxes | x > 10).Optimum);
        // the same bound is attained in one part only
        var open = Solver.Minimize(x, [x, y], (x > 1 & y < 0) | (x >= 1 & y > 5));
        Assert.Equal(OptimumKind.Attained, open.Optimum);
        Assert.Equal(OptimumKind.NotAttained, Solver.Minimize(x, [x, y], (x > 1 & y < 0) | (x > 2 & y > 5)).Optimum);
    }

    [Fact]
    public void Schedule_on_one_machine()
    {
        // durations 3, 2, 4; b is ready at 1, c at 5 ... checked against all 6 orders
        var scope = new SymbolScope();
        scope.Variables(out var a, out var b, out var c, out var end);
        int[] duration = [3, 2, 4], ready = [2, 0, 1];
        VariableExpression[] start = [a, b, c];
        var condition = Condition.True;
        for (int i = 0; i < 3; i++)
        {
            condition &= start[i] >= ready[i] & start[i] + duration[i] <= end;
            for (int j = 0; j < i; j++)
            {
                condition &= start[i] + duration[i] <= start[j] | start[j] + duration[j] <= start[i];
            }
        }
        int[][] orders = [[0, 1, 2], [0, 2, 1], [1, 0, 2], [1, 2, 0], [2, 0, 1], [2, 1, 0]];
        int expected = orders.Min(o => o.Aggregate(0, (t, i) => Math.Max(t, ready[i]) + duration[i]));
        Assert.Equal(expected.ToString(), Solver.Minimize(end, [a, b, c, end], condition).Value!.ToString());
    }

    [Fact]
    public void Random_integer_problems_agree_with_enumeration()
    {
        var scope = new SymbolScope();
        scope.Integer(out var x);
        scope.Integer(out var y);
        var random = new Random(3);
        int feasible = 0;
        for (int round = 0; round < 60; round++)
        {
            var rows = Enumerable.Range(0, 6).Select(_ => (A: random.Next(-3, 4), B: random.Next(-3, 4), C: random.Next(-6, 5), Kind: random.Next(4))).ToArray();
            Condition Atom(int i)
            {
                var f = rows[i].A * x + rows[i].B * y;
                return rows[i].Kind switch { 0 => f < rows[i].C, 1 => f >= rows[i].C, 2 => f.EqualTo(rows[i].C), _ => !f.EqualTo(rows[i].C) };
            }
            bool Holds(int i, int u, int v)
            {
                int f = rows[i].A * u + rows[i].B * v;
                return rows[i].Kind switch { 0 => f < rows[i].C, 1 => f >= rows[i].C, 2 => f == rows[i].C, _ => f != rows[i].C };
            }
            var points = (from u in Enumerable.Range(-4, 9)
                          from v in Enumerable.Range(-4, 9)
                          where (Holds(0, u, v) || Holds(1, u, v)) && (Holds(2, u, v) || Holds(3, u, v)) && !(Holds(4, u, v) && Holds(5, u, v))
                          select 2 * u - 3 * v).ToList();
            var condition = (Atom(0) | Atom(1)) & (Atom(2) | Atom(3)) & !(Atom(4) & Atom(5)) & x >= -4 & x <= 4 & y >= -4 & y <= 4;
            var s = Solver.Minimize(2 * x - 3 * y, [x, y], condition);
            if (points.Count == 0)
            {
                Assert.Equal(OptimumKind.Infeasible, s.Optimum);
            }
            else
            {
                Assert.Equal(new Rational(points.Min()), s.Value!.Evaluate());
            }

            if (points.Count > 0)
            {
                feasible++;
            }
        }
        Assert.InRange(feasible, 10, 59);
    }
}
