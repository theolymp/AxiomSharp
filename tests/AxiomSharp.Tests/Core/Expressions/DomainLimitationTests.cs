using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;
using Domain = AxiomSharp.Core.Expressions.Domain;

namespace AxiomSharp.Tests.Core.Expressions;

/// <summary>
/// Pinning tests for the documented limitations of domains, guards and assumptions (Core page, "Limitations").
/// When one of these is fixed, flip the test and remove the limitation.
/// </summary>
public class DomainLimitationTests
{
    [Fact]
    public void Bindings_by_name_are_not_checked_against_the_domain()
    {
        var scope = new SymbolScope();
        scope.Variable(out var n, Domain.Naturals);
        // n.Is(-1) throws, but the name-based short form does not know the symbol
        Assert.Equal(1, (n * n).Evaluate(("n", -1)));
    }

    [Fact]
    public void Integrality_is_not_part_of_symbolic_requirements()
    {
        var scope = new SymbolScope();
        scope.Natural(out var n);
        scope.Variable(out var a);
        // 2n = a gives n = a/2; the bound a >= 0 is stated, "a/2 is an integer" is not
        var r = new EquationSolver().Solve(2 * n - a, n);
        Assert.Equal("a ≥ 0", Assert.Single(r.Requirements).Condition.ToString());
    }

    [Fact]
    public void Inequality_solutions_ignore_integer_domains()
    {
        var scope = new SymbolScope();
        scope.Integer(out var k);
        var s = InequalitySolver.Solve(k, InequalityKind.Greater, 0, k).Solution;
        Assert.True(s.Contains(new Rational(1, 2)));   // a real interval set: 1/2 is not an integer
    }

    [Fact]
    public void Range_analysis_ignores_dependencies_between_occurrences()
    {
        var scope = new SymbolScope();
        scope.Real(out var x);
        Assert.False(Assumptions.IsNonNegative(x - x));   // the true range is {0}
        Assert.False(Assumptions.IsNonNegative(x * x - x * x + 0 * x));
    }

    [Fact]
    public void Guards_over_several_symbols_do_not_feed_the_range_analysis()
    {
        var scope = new SymbolScope();
        scope.Real(out var x);
        scope.Real(out var y);
        x.Guard(x < y, "x below y");
        Assert.False(Assumptions.IsPositive(y - x));
    }

    [Fact]
    public void Domain_predicates_must_reduce_to_intervals()
    {
        Assert.Throws<NotSupportedException>(() => Domain.Reals.Where(v => Expression.Function("sin", v) > 0));
    }
}
