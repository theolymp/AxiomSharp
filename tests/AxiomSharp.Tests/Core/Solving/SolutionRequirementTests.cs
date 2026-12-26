#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Which solution needs which condition, and no condition that is repeated, implied or always true.</summary>
public class SolutionRequirementTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression A = Expression.Variable("a");
    private static readonly Rational Tol = new(1, 1_000_000_000_000_000_000L);

    private static bool Holds(Requirement requirement, EvaluationContext at)
    {
        try { return requirement.Condition.Holds(at); }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException) { return false; }
    }

    [Fact]
    public void EachFamilyCarriesItsOwnCondition()
    {
        // sin x^2 = a: x = +-sqrt(arcsin a + 2k pi) and +-sqrt(pi - arcsin a + 2k pi). For a = -1/2 and k = 0 only the
        // second pair is real, since arcsin(-1/2) = -pi/6 < 0 and pi + pi/6 > 0.
        var f = Fn.Sin(X * X) - A;
        var result = new EquationSolver().Solve(f, "x");
        var at = EvaluationContext.Empty.WithDigits(40).With("a", new Rational(-1, 2)).With("k", Rational.Zero);
        var real = result.Solutions.Where(s => result.RequirementsOf(s).All(r => Holds(r, at))).ToList();
        Assert.Equal(2, real.Count);
        foreach (var s in real)
        {
            Assert.True(Rational.Abs(f.Evaluate(at.With("x", s.Evaluate(at)))) < Tol, $"{s}");
        }

        // every condition of a solution is also in the common list, and no list repeats a condition
        foreach (var s in result.Solutions)
        {
            var own = result.RequirementsOf(s);
            Assert.NotEmpty(own);
            Assert.All(own, r => Assert.Contains(result.Requirements, q => q.Condition.Equals(r.Condition)));
            Assert.Equal(own.Length, own.Select(r => r.Condition.ToString()).Distinct().Count());
        }
    }

    [Fact]
    public void OnlyRestrictedFamiliesNeedANonNegativeIndex()
    {
        // sin x^2 = 1/2: x^2 >= 0 numbers both pairs of families with k >= 0
        var result = new EquationSolver().Solve(Fn.Sin(X * X) - new Rational(1, 2), "x");
        Assert.All(result.Solutions, s => Assert.Equal("k ≥ 0", Assert.Single(result.RequirementsOf(s)).Condition.ToString()));
    }

    [Fact]
    public void AStrongerConditionReplacesTheWeakerOne()
    {
        // x = a + b with x > 0 and x != 0 needs only a + b > 0
        var scope = new SymbolScope();
        scope.Positive(out var x);
        x.Guard(v => v.NotEqualTo(0), "not zero");
        scope.Variables(out var a, out var b);
        var result = Solver.Solve(x - (a + b), x);
        var only = Assert.Single(result.Requirements);
        var at = EvaluationContext.Empty.With("a", Rational.Zero);
        Assert.True(only.Condition.Holds(at.With("b", Rational.One)));
        Assert.False(only.Condition.Holds(at.With("b", Rational.Zero)));
        Assert.False(only.Condition.Holds(at.With("b", -Rational.One)));
        Assert.Equal(only, Assert.Single(result.RequirementsOf(Assert.Single(result.Solutions))));
    }

    [Fact]
    public void AlwaysTrueConditionsAreDropped()
    {
        // x = 1 / e^a needs e^a != 0, which every a satisfies
        var result = new EquationSolver().Solve(X * Fn.Exp(A) - 1, "x");
        Assert.Single(result.Solutions);
        Assert.Empty(result.Requirements);

        // for a real a also x = e^a > 0 is certain
        var scope = new SymbolScope();
        scope.Positive(out var p);
        scope.Real(out var c);
        Assert.Empty(Solver.Solve(p - Fn.Exp(c), p).Requirements);
    }
}
