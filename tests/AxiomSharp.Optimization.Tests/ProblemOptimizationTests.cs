using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Optimization.Tests;

/// <summary><c>Problem.Minimize/Maximize</c>: one remaining variable, linear programs, integer unknowns, feasibility.</summary>
public class ProblemOptimizationTests
{
    private readonly VariableExpression x, y, z;

    public ProblemOptimizationTests()
    {
        var scope = new SymbolScope();
        scope.Variables(out x, out y, out z);
    }

    [Fact]
    public void Largest_rectangle_with_given_perimeter()
    {
        // x + y = 20: xy = x(20 - x) has its vertex at x = 10 with the value 100
        var s = Solver.Maximize(x * y, [x, y], (x + y).EqualTo(20));
        Assert.Equal("x = 10, y = 10 with the value 100", s.ToString());
        Assert.Equal(OptimumKind.Attained, s.Optimum);
        Assert.Equal(SolutionStatus.Complete, s.Status);
    }

    [Fact]
    public void End_points_count_as_well()
    {
        // x^3 - 3x on [-3, 3]: f(-3) = -18, f(-1) = 2, f(1) = -2, f(3) = 18
        var f = x * x * x - 3 * x;
        Assert.Equal("x = -3 with the value -18", Solver.Minimize(f, [x], x >= -3, x <= 3).ToString());
        Assert.Equal("x = 3 with the value 18", Solver.Maximize(f, [x], x >= -3, x <= 3).ToString());
        // x^4 - 2x^2 = (x^2 - 1)^2 - 1: both minimisers
        Assert.Equal(["-1", "1"], Solver.Minimize(Expression.Pow(x, 4) - 2 * x * x, [x]).Solutions.Select(v => v.ToString()).Order());
    }

    [Fact]
    public void Quotients_poles_and_bounds()
    {
        // x + 1/x >= 2 for x > 0 (arithmetic and geometric mean); unbounded below if negative x are allowed
        Assert.Equal("x = 1 with the value 2", Solver.Minimize(x + 1 / x, [x], x > 0).ToString());
        Assert.Equal(OptimumKind.Unbounded, Solver.Minimize(x + 1 / x, [x]).Optimum);
        // 1/x -> 0 for x -> oo, x -> 0 for x > 0: bounds that are not attained
        var s = Solver.Minimize(1 / x, [x], x > 0);
        Assert.Equal((OptimumKind.NotAttained, "0"), (s.Optimum, s.Value!.ToString()));
        Assert.Empty(s.Points);
        Assert.False(s.HasNoSolution);
        Assert.Equal(OptimumKind.NotAttained, Solver.Minimize(x * x, [x], x > 0).Optimum);
        // 1/x on -1 <= x <= 1 jumps from -oo to oo at the pole; x^2/x = x has a hole at 0
        Assert.Equal(OptimumKind.Unbounded, Solver.Maximize(1 / x, [x], x >= -1, x <= 1).Optimum);
        Assert.Equal(OptimumKind.NotAttained, Solver.Minimize(x * x / x, [x], x >= 0, x <= 1).Optimum);
    }

    [Fact]
    public void Domains_restrict_the_remaining_variable()
    {
        var scope = new SymbolScope();
        scope.Length(out var a);
        scope.Length(out var b);
        // a + b = 4: a^2 + b^2 is largest at the ends, (4, 0) and (0, 4), with 16
        var s = new Problem().Equation(a + b, 4).Maximize(a * a + b * b).Find(a, b).Solve();
        Assert.Equal(2, s.Points.Length);
        Assert.Equal("16", s.Value!.ToString());
    }

    [Fact]
    public void Linear_program()
    {
        // textbook example: max 3x + 5y, x <= 4, 2y <= 12, 3x + 2y <= 18, x, y >= 0: (2, 6) with 36
        var s = Solver.Maximize(3 * x + 5 * y, [x, y], x <= 4, 2 * y <= 12, 3 * x + 2 * y <= 18, x >= 0, y >= 0);
        Assert.Equal("x = 2, y = 6 with the value 36", s.ToString());
        Assert.Equal(SolutionMethod.SimplexMethod, s.Method);
        Assert.Equal(OptimumKind.Unbounded, Solver.Maximize(x + y, [x, y], x >= 0, y >= 0).Optimum);
        Assert.True(Solver.Maximize(x + y, [x, y], x >= 1, y >= 1, x + y <= 1).HasNoSolution);
        // negative values are allowed: min x + y with x >= -3, y >= -4 is -7
        Assert.Equal("-7", Solver.Minimize(x + y, [x, y], x >= -3, y >= -4).Value!.ToString());
        Assert.Equal(OptimumKind.NotAttained, Solver.Minimize(x + y, [x, y], x > 1, y >= 1).Optimum);
    }

    [Fact]
    public void Integer_unknowns()
    {
        var scope = new SymbolScope();
        scope.Integer(out var m);
        scope.Integer(out var n);
        // knapsack: max 5m + 4n, 6m + 4n <= 24, m + 2n <= 6: the real optimum is (3, 3/2) with 21.
        // Integers: (4, 0) gives 20, (3, 1) 19, (2, 2) 18
        var s = Solver.Maximize(5 * m + 4 * n, [m, n], 6 * m + 4 * n <= 24, m + 2 * n <= 6, m >= 0, n >= 0);
        Assert.Equal("m = 4, n = 0 with the value 20", s.ToString());
        // strict bounds between integers: m < 5/2 means m <= 2
        Assert.Equal("2", Solver.Maximize(m + 0 * n, [m, n], 2 * m < 5, n >= 0, n <= 1).Value!.ToString());
        // 2m = 2n + 1 is impossible for integers: gcd(2, 2) does not divide 1
        Assert.True(Solver.Minimize(m, [m, n], (2 * m).EqualTo(2 * n + 1), m >= 0).HasNoSolution);
        // coins: 17 from 5s and 3s with as few coins as possible: 1*5 + 4*3 (5 coins), not 2*5 + 7
        Assert.Equal("m = 1, n = 4 with the value 5", Solver.Minimize(m + n, [m, n], (5 * m + 3 * n).EqualTo(17), m >= 0, n >= 0).ToString());
    }

    [Fact]
    public void Inequalities_in_several_unknowns()
    {
        var some = Solver.Solve(x + y < 1 & x > 0 & y > 0, x, y);
        var (a, b) = some.Point;
        Assert.True(a.Evaluate() > 0 && b.Evaluate() > 0 && a.Evaluate() + b.Evaluate() < 1);
        Assert.Equal(SolutionStatus.Partial, some.Status);
        // x < y < z < x is a contradiction
        Assert.True(Solver.Solve(x < y & y < z & z < x, x, y, z).HasNoSolution);
    }

    [Fact]
    public void Unsupported_objectives_say_so()
    {
        var s = Solver.Minimize(Expression.Sin(x) * y, [x, y], y >= 0);
        Assert.Equal(SolutionStatus.Unknown, s.Status);
        Assert.Null(s.Optimum);
        Assert.False(s.HasNoSolution);
    }
}
