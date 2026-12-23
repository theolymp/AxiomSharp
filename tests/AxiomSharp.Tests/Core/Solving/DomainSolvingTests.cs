#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;
using Domain = AxiomSharp.Core.Expressions.Domain;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Consequences of domains, guards and assumptions for solving, simplification and problems (stage B2).</summary>
public class DomainSolvingTests
{
    private static readonly EquationSolver Solver = new();

    private static string[] Texts(EquationSolver.SolutionResult r) => [.. r.Solutions.Select(s => s.ToString()).OrderBy(s => s, StringComparer.Ordinal)];

    // The square root must stay; whether its radicand reads x*x or x^2 depends on the simplifier's normal form,
    // which is not what these tests are about.
    private static void StaysSqrt(Expression simplified)
        => Assert.Equal("sqrt", Assert.IsType<FunctionExpression>(simplified).FunctionName);

    [Fact]
    public void Dynamic_and_real_variables_keep_both_roots()
    {
        // x^2 = 4 has the roots -2 and 2 for a dynamic and for a real x
        var scope = new SymbolScope();
        scope.Variable(out var d);
        scope.Real(out var r);
        Assert.Equal(["-2", "2"], Texts(Solver.Solve(d * d - 4, d)));
        Assert.Equal(["-2", "2"], Texts(Solver.Solve(r * r - 4, r)));
    }

    [Fact]
    public void Positive_variable_discards_the_negative_root_with_the_reason()
    {
        var scope = new SymbolScope();
        scope.Positive(out var x);
        var result = Solver.Solve(x * x - 4, x);
        Assert.Equal(["2"], Texts(result));
        var gone = Assert.Single(result.Discarded);
        Assert.Equal("-2", gone.Solution.ToString());
        Assert.Contains("ℝ⁺", gone.Reason);
        // the by-name overload finds the unique symbol of that name in the equation
        Assert.Equal(["2"], Texts(Solver.Solve(x * x - 4, "x")));
    }

    [Fact]
    public void Natural_variable_keeps_only_natural_solutions()
    {
        var scope = new SymbolScope();
        scope.Natural(out var n);
        Assert.Equal(["2"], Texts(Solver.Solve(n * n - 4, n)));
        // 2n = 3 has the rational solution 3/2, which is not a natural number
        var r = Solver.Solve(2 * n - 3, n);
        Assert.Empty(r.Solutions);
        Assert.Equal("3/2", Assert.Single(r.Discarded).Solution.ToString());
    }

    [Fact]
    public void Predicate_domain_filters_solutions()
    {
        var scope = new SymbolScope();
        scope.Variable(out var z, Domain.Integers, v => v > 100 & v < 200);
        // (z - 150)(z - 300) = 0: 150 is in {101, ..., 199}, 300 is not
        var r = Solver.Solve((z - 150) * (z - 300), z);
        Assert.Equal(["150"], Texts(r));
    }

    [Fact]
    public void Legacy_by_name_solving_is_unchanged()
    {
        var x = Expression.Variable("x");
        var r = Solver.Solve(x * x - 4, "x");
        Assert.Equal(["-2", "2"], Texts(r));
        Assert.Empty(r.Requirements);
        Assert.Empty(r.Discarded);
    }

    [Fact]
    public void Solving_for_x_in_y_equals_one_over_x_reports_y_nonzero()
    {
        var scope = new SymbolScope();
        scope.Variables(out var x, out var y);
        // y = 1/x  <=>  x*y - 1 = 0
        var r = Solver.Solve(x * y - 1, x);
        Assert.Equal(["1 / y"], Texts(r).Select(s => s.Replace("(", "").Replace(")", "")).ToArray());
        Assert.Equal("y ≠ 0", Assert.Single(r.Requirements).Condition.ToString());
    }

    [Fact]
    public void Positive_x_turns_the_condition_into_y_positive()
    {
        var scope = new SymbolScope();
        scope.Positive(out var x);
        scope.Variable(out var y);
        var r = Solver.Solve(x * y - 1, x);
        Assert.Single(r.Solutions);
        // x = 1/y must be positive, which is y > 0 (and implies y != 0)
        Assert.Equal("y > 0", Assert.Single(r.Requirements).Condition.ToString());
    }

    [Fact]
    public void Real_unknown_with_a_parameter_of_unknown_sign_gets_a_condition()
    {
        var scope = new SymbolScope();
        scope.Real(out var x);
        scope.Variable(out var a);
        scope.Positive(out var p);
        // x^2 = a over the reals needs a >= 0 ...
        var r = Solver.Solve(x * x - a, x);
        Assert.Equal(2, r.Solutions.Length);
        Assert.Equal("a ≥ 0", Assert.Single(r.Requirements.Select(q => q.Condition.ToString()).Distinct()));
        // ... which is known for a positive parameter, so no condition remains
        Assert.Empty(Solver.Solve(x * x - p, x).Requirements);
        // a dynamic unknown (complex roots allowed) needs nothing
        scope.Variable(out var d);
        Assert.Empty(Solver.Solve(d * d - a, d).Requirements);
    }

    [Fact]
    public void Sqrt_of_a_square_simplifies_only_where_it_is_sound()
    {
        var scope = new SymbolScope();
        scope.Variable(out var dyn);
        scope.NonNegative(out var nn);
        scope.Real(out var real);
        scope.Variable(out var neg, v => v < 0);
        Expression Sq(Expression e) => Expression.Function("sqrt", e * e);

        StaysSqrt(Sq(dyn).Simplify());                                     // unknown carrier: stays
        Assert.Equal(nn, Sq(nn).Simplify());                               // sqrt(x^2) = x for x >= 0
        Assert.Equal("abs(real)", Sq(real).Simplify().ToString());          // |x| for real x
        Assert.Equal((-neg).ToString(), Sq(neg).Simplify().ToString());          // -x for x < 0
        Assert.Equal(nn, Expression.Function("abs", nn).Simplify());
        // ln(exp(x)) = x for real x; exp(ln(x)) = x for x > 0
        Assert.Equal(real, Expression.Function("ln", Expression.Function("exp", real)).Simplify());
        scope.Positive(out var p);
        Assert.Equal(p, Expression.Function("exp", Expression.Function("ln", p)).Simplify());
        Assert.NotEqual(dyn, Expression.Function("ln", Expression.Function("exp", dyn)).Simplify());
    }

    [Fact]
    public void Ambient_assumption_changes_simplification_inside_the_block_only()
    {
        var scope = new SymbolScope();
        scope.Variable(out var x);
        var f = Expression.Function("sqrt", x * x);
        StaysSqrt(f.Simplify());
        using (Assumptions.That(x >= 0, "given"))
        {
            Assert.Equal(x, f.Simplify());
        }

        StaysSqrt(f.Simplify());        // the cache did not keep the assumption-dependent result
    }

    [Fact]
    public void Simplification_steps_report_the_assumption_used()
    {
        var scope = new SymbolScope();
        scope.NonNegative(out var x);
        var s = Steps.Capture(() => Expression.Function("sqrt", x * x).Simplify());
        Assert.Contains("assumption", s.Steps.ToString());
        Assert.Contains("x ≥ 0", s.Steps.ToString());
    }

    [Fact]
    public void Inequality_for_a_guarded_variable_does_not_recurse_into_its_own_guard()
    {
        // regression: the guard l >= 0 is turned into intervals by the inequality solver, which used to restrict that
        // result to the domain of l again, computed from the same guard (stack overflow while its cache was empty)
        var scope = new SymbolScope();
        scope.Length(out var l);
        var s = InequalitySolver.Solve(l * l, InequalityKind.Greater, 4, l).Solution;   // l > 2 for a length
        Assert.False(s.Contains(-3));
        Assert.True(s.Contains(3));
        Assert.False(s.Contains(1));
    }

    [Fact]
    public void Inequality_solution_is_restricted_to_the_domain_of_the_variable()
    {
        var scope = new SymbolScope();
        scope.Positive(out var x);
        scope.Real(out var r);
        // x^2 > 4: (-oo, -2) u (2, oo) for real x, (2, oo) for positive x
        var all = InequalitySolver.Solve(r * r, InequalityKind.Greater, 4, r).Solution;
        var pos = InequalitySolver.Solve(x * x, InequalityKind.Greater, 4, x).Solution;
        Assert.True(all.Contains(-3) && all.Contains(3));
        Assert.False(pos.Contains(-3));
        Assert.True(pos.Contains(3));
    }

    [Fact]
    public void Problem_discards_the_negative_length_and_explains_why()
    {
        var scope = new SymbolScope();
        scope.Length(out var side);
        var solution = new Problem("Square of area 9").Equation(side * side, 9).Solve();
        Assert.Equal("3", solution.Single.ToString());
        var gone = Assert.Single(solution.Discarded);
        Assert.Equal("-3", gone.Solution.ToString());
        Assert.Contains("lengths are non-negative", gone.Reason);
        Assert.Contains("lengths are non-negative", solution.Steps.ToString());
    }

    [Fact]
    public void Problem_guards_apply_to_that_problem_only()
    {
        var scope = new SymbolScope();
        scope.Variable(out var n);
        n.Require(v => v >= 0, "no negative count");
        var p = new Problem().Equation(n * n, 25).Require(n <= 4, "box holds at most 4");
        // 5 satisfies the equation but not the problem guard
        var r = p.Find(n).Solve();
        Assert.Empty(r.Solutions);
        Assert.Equal(2, r.Discarded.Length);
        var without = new Problem().Equation(n * n, 25).Solve();
        Assert.Equal("5", without.Single.ToString());
    }

    [Fact]
    public void Expect_guard_warns_but_keeps_the_solution()
    {
        var scope = new SymbolScope();
        scope.Real(out var speed);
        var r = new Problem().Equation(speed - 400_000).Expect(speed < 299_792, "faster than light?").Solve();
        Assert.Equal("400000", r.Single.ToString());
        Assert.Contains("faster than light?", Assert.Single(r.Warnings));
    }

    [Fact]
    public void Problem_with_a_second_equation_filters_the_solutions()
    {
        var scope = new SymbolScope();
        scope.Real(out var x);
        // x^2 = 4 and x + 2 = 4: only 2 satisfies both
        var r = new Problem().Equation(x * x, 4).Equation(x + 2, 4).Solve();
        Assert.Equal("2", r.Single.ToString());
        Assert.Equal("-2", Assert.Single(r.Discarded).Solution.ToString());
    }

    [Fact]
    public void Problem_with_several_symbols_needs_the_unknown()
    {
        var scope = new SymbolScope();
        scope.Variables(out var x, out var y);
        Assert.Throws<InvalidOperationException>(() => new Problem().Equation(x + y, 3).Solve());
        // x = 3 - y: at y = 1 it is 2
        Assert.Equal(2, new Problem().Equation(x + y, 3).Find(x).Solve().Single.Evaluate(y.Is(1)));
    }
}
