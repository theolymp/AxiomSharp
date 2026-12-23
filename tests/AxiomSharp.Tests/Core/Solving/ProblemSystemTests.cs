using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Problems with several unknowns: choice of the method, completeness, guards and the numerical fallback.</summary>
public class ProblemSystemTests
{
    private readonly VariableExpression x, y, z, a;

    public ProblemSystemTests()
    {
        var scope = new SymbolScope();
        scope.Variables(out x, out y);
        scope.Variables(out z, out a);
    }

    [Fact]
    public void Linear_system_with_three_unknowns()
    {
        // x = 1, y = 2, z = 3: sums 6, 3*1 - 2 = 1, 2*2 + 3 = 7
        var s = Solver.Solve([(x + y + z, 6), (3 * x - y, 1), (2 * y + z, 7)], [x, y, z]);
        var (p, q, r) = s.Point;
        Assert.Equal(("1", "2", "3"), (p.ToString(), q.ToString(), r.ToString()));
        Assert.Equal(SolutionStatus.Complete, s.Status);
        Assert.True(s.IsExact);
    }

    [Fact]
    public void Redundant_and_contradicting_equations()
    {
        var redundant = Solver.Solve([(x + y, 3), (2 * x + 2 * y, 6), (x - y, 1)], [x, y]);
        Assert.Equal("x = 2, y = 1", redundant.ToString());
        var none = Solver.Solve([(x + y, 3), (2 * x + 2 * y, 7)], [x, y]);
        Assert.True(none.HasNoSolution);
        Assert.Equal("no solution", none.ToString());
    }

    [Fact]
    public void Irrational_points_stay_exact()
    {
        // y = x^2 and x^2 + y^2 = 1: y^2 + y - 1 = 0, y = (sqrt(5) - 1)/2 (the other root is negative), x = +-sqrt(y)
        var s = Solver.Solve([(y, x * x), (x + y, 1)], [x, y]);      // x^2 + x - 1 = 0: x = (-1 +- sqrt(5))/2
        Assert.True(s.IsExact);
        Assert.Equal(SolutionStatus.Complete, s.Status);
        Assert.Equal([(-1 - Math.Sqrt(5)) / 2, (-1 + Math.Sqrt(5)) / 2], s.Points.Select(p => p[x].Evaluate(30).ToDouble()).Order(), (u, v) => Math.Abs(u - v) < 1e-12);
        Assert.All(s.Points, p => Assert.Equal(1, (p[x] + p[y]).Evaluate(30).ToDouble(), 1e-12));
    }

    [Fact]
    public void No_real_solution_is_proven()
    {
        // the circle of radius 1 does not meet the line x + y = 3 (distance 3/sqrt(2) > 1)
        Assert.True(Solver.Solve([(x * x + y * y, 1), (x + y, 3)], [x, y]).HasNoSolution);
    }

    [Fact]
    public void Unsolved_is_not_the_same_as_no_solution()
    {
        // e^x = -1 - y^2 has no real solution, but no method proves it here
        var s = Solver.Solve([(Expression.Exp(x) + y * y, -1), (Expression.Sin(x * y) + x, y)], [x, y]);
        Assert.Empty(s.Points);
        Assert.Equal(SolutionStatus.Unknown, s.Status);
        Assert.False(s.HasNoSolution);
        // e^-x -> 0 for large x is not a zero
        Assert.Empty(Solver.Solve([(Expression.Exp(-x) + y * y, 0), (x * y, 0)], [x, y]).Points);
    }

    [Fact]
    public void Parameters_stay_symbolic()
    {
        // x + y = a, x - y = 2: x = (a + 2)/2, y = (a - 2)/2; at a = 10: 6 and 4
        var s = Solver.Solve([(x + y, a), (x - y, 2)], [x, y]);
        Assert.Equal(6, s.Point[x].Evaluate(a.Is(10)));
        Assert.Equal(4, s.Point[y].Evaluate(a.Is(10)));
    }

    [Fact]
    public void Undecided_condition_becomes_a_requirement()
    {
        // x = 10 - y, y free: x > 0 means y < 10
        var s = Solver.Solve([(x + y, 10)], [x, y], x > 0);
        var r = Assert.Single(s.Requirements);
        Assert.True(r.Condition.Holds(y.Is(9)));
        Assert.False(r.Condition.Holds(y.Is(11)));
    }

    [Fact]
    public void Domains_of_all_unknowns_are_checked()
    {
        var scope = new SymbolScope();
        scope.Integer(out var n);
        scope.Real(out var t);
        // n = 2t, n^2 = 9/4... : n + t = 3/2 and n = 2t give n = 1, t = 1/2; n = t and n + t = 1 give n = 1/2, not an integer
        Assert.Single(Solver.Solve([(2 * (n + t), 3), (n, 2 * t)], [n, t]).Points);
        var none = Solver.Solve([(n, t), (n + t, 1)], [n, t]);
        Assert.True(none.HasNoSolution);
        Assert.Contains("n ∈", Assert.Single(none.DiscardedPoints).Reason);
        // a free real unknown next to an integer one: the condition cannot be written as an inequality
        var line = Solver.Solve([(n, 2 * t)], [n, t]);
        Assert.Empty(line.Requirements);
        Assert.Contains("must be an integer", Assert.Single(line.Warnings));
    }

    [Fact]
    public void Linear_Diophantine_equation()
    {
        var scope = new SymbolScope();
        scope.Integer(out var m);
        scope.Integer(out var n);
        // 3*2 + 5*(-1) = 1, and (5, -3) solves 3m + 5n = 0
        var all = Solver.Solve([(3 * m + 5 * n, 1)], [m, n]);
        var t = Assert.Single(all.Point[m].GetSymbols());
        Assert.True(t.Domain.IsInteger);
        for (int k = -3; k <= 3; k++)
        {
            var at = new VariableExpression(t).Is(k);
            Assert.Equal(2 + 5 * k, all.Point[m].Evaluate(at));
            Assert.Equal(-1 - 3 * k, all.Point[n].Evaluate(at));
        }
        Assert.Equal(SolutionStatus.Complete, all.Status);

        // gcd(6, 4) = 2 does not divide 1
        Assert.True(Solver.Solve([(6 * m + 4 * n, 1)], [m, n]).HasNoSolution);
        // 5m + 3n = 17 with m, n >= 0: m = 1, n = 4 is the only one (m = 0: 17/3, m = 2: 7/3, m = 3: 2/3)
        Assert.Equal("m = 1, n = 4", Solver.Solve([(5 * m + 3 * n, 17)], [m, n], m >= 0, n >= 0).ToString());
        // no solution in the allowed range: 5m + 3n = 7 with m, n >= 0 (7, 2 are no multiples of 3)
        Assert.True(Solver.Solve([(5 * m + 3 * n, 7)], [m, n], m >= 0, n >= 0).HasNoSolution);
        // one-sided bound: infinitely many, stated as a requirement on the parameter
        Assert.Single(Solver.Solve([(3 * m + 5 * n, 1)], [m, n], m >= 0).Requirements);
    }

    [Fact]
    public void Linear_Diophantine_systems()
    {
        var scope = new SymbolScope();
        scope.Integer(out var i);
        scope.Integer(out var j);
        scope.Integer(out var k);
        // 100 fowls puzzle: i + j + k = 100, 5i + 3j + k/3 = 100 gives 7i + 4j = 100:
        // (0, 25, 75), (4, 18, 78), (8, 11, 81), (12, 4, 84)
        var s = Solver.Solve([(i + j + k, 100), (5 * i + 3 * j + k / 3, 100)], [i, j, k], i >= 0, j >= 0, k >= 0);
        Assert.Equal(["i = 0, j = 25, k = 75", "i = 12, j = 4, k = 84", "i = 4, j = 18, k = 78", "i = 8, j = 11, k = 81"], s.Points.Select(p => p.ToString()).Order(StringComparer.Ordinal));
        // the unique rational solution 1/2, 1/2 is not an integer
        Assert.True(Solver.Solve([(i + j, 1), (i - j, 0)], [i, j]).HasNoSolution);
        // two parameters: every choice solves 2i + 3j + 5k = 4
        var plane = Solver.Solve([(2 * i + 3 * j + 5 * k, 4)], [i, j, k]);
        var free = plane.Point.Values.SelectMany(v => v.GetSymbols()).Distinct().Select(v => new VariableExpression(v)).ToArray();
        Assert.Equal(2, free.Length);
        var sum = plane.Point.Substitute(2 * i + 3 * j + 5 * k);
        for (int u = -2; u <= 2; u++)
        {
            for (int v = -2; v <= 2; v++)
            {
                Assert.Equal(4, sum.Evaluate(free[0].Is(u), free[1].Is(v)));
            }
        }
        // redundant and contradicting equations
        Assert.Single(Solver.Solve([(i + j, 3), (2 * i + 2 * j, 6), (i - j, 1)], [i, j]).Points);
        Assert.True(Solver.Solve([(i + j, 3), (2 * i + 2 * j, 8)], [i, j]).HasNoSolution);
    }

    [Fact]
    public void Transcendental_system_is_solved_numerically()
    {
        // x = cos y, y = sin x, checked by the residuals
        var s = Solver.Solve([(x, Expression.Cos(y)), (y, Expression.Sin(x))], [x, y]);
        Assert.False(s.IsExact);
        Assert.Equal(SolutionStatus.Partial, s.Status);
        var (p, q) = s.Point;
        Assert.Equal(p.Evaluate(30).ToDouble(), Math.Cos(q.Evaluate(30).ToDouble()), 1e-14);
        Assert.Equal(q.Evaluate(30).ToDouble(), Math.Sin(p.Evaluate(30).ToDouble()), 1e-14);
        Assert.StartsWith("x ≈ 0.768169156736", s.ToString());     // decimal digits, not a fraction
    }

    [Fact]
    public void Single_unknown_reports_completeness()
    {
        Assert.Equal(SolutionStatus.Complete, Solver.Solve(x * x - 2, x).Status);
        Assert.Equal(2, Solver.Solve(x * x - 2, x).Solutions.Length);
        Assert.Equal(SolutionStatus.Partial, Solver.Solve(Expression.Sin(x), x).Status);       // k*pi
        Assert.Equal("1", Solver.Solve((x * x).EqualTo(1) & x > 0, x).Single.ToString());
        Assert.Equal("x free", Solver.Solve(x - x + 0 * x, x).ToString());
    }

    [Fact]
    public void Several_unknowns_have_no_single_solution_list()
    {
        var s = Solver.Solve([(x + y, 3), (x - y, 1)], [x, y]);
        Assert.Throws<InvalidOperationException>(() => s.Solutions);
        Assert.Throws<InvalidOperationException>(() => { var (_, _, _) = s.Point; });
        Assert.Throws<KeyNotFoundException>(() => s.Point[z]);
    }

    [Fact]
    public void Complex_solutions_of_one_unknown()
    {
        // x^2 + 1 = 0: no real solution; i and -i if the unknown is declared complex
        var real = Solver.Solve(x * x + 1, x);
        Assert.True(real.HasNoSolution);
        Assert.All(real.Discarded, d => Assert.Equal("not real", d.Reason));
        var w = new SymbolScope().Variable("w", Domain.Complexes);
        Assert.Equal(2, Solver.Solve(w * w + 1, w).Solutions.Length);
    }

    [Fact]
    public void Polynomials_of_higher_degree_are_complete()
    {
        // x^5 - x - 1 has exactly one real root 1.1673039782614187 ; it is kept exactly as RootOf
        var s = Solver.Solve(Expression.Pow(x, 5) - x - 1, x);
        Assert.Equal(1.1673039782614187, s.Single.Evaluate(20).ToDouble(), 1e-14);
        Assert.True(s.IsExact);
        Assert.Equal(SolutionStatus.Complete, s.Status);
    }

    [Fact]
    public void Methods_can_be_registered()
    {
        int before = SystemSolvers.All.Length;
        SystemSolvers.Register(new NeverApplies());
        SystemSolvers.Register(new NeverApplies());
        Assert.Equal(before + 1, SystemSolvers.All.Length);
        Assert.Equal("x = 2, y = 1", Solver.Solve([(x + y, 3), (x - y, 1)], [x, y]).ToString());
    }

    private sealed class NeverApplies : ISystemSolver
    {
        public string Name => "never applies";
        public SystemOutcome? TrySolve(IReadOnlyList<Expression> equations, IReadOnlyList<VariableExpression> unknowns) => null;
    }
}
