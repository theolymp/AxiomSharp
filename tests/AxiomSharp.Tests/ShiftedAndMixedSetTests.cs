using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests;

/// <summary>
/// Trigonometric equations and inequalities with letters in the shift, and nested mixtures of periodic and finite sets.
/// The sets are checked point by point against the condition itself.
/// </summary>
public class ShiftedAndMixedSetTests
{
    private static readonly VariableExpression X = (VariableExpression)Expression.Variable("x");
    private static readonly VariableExpression K = (VariableExpression)Expression.Variable("k");

    [Fact]
    public void SineAndCosineOfTheSameShiftAreSolved()
    {
        var result = new EquationSolver().Solve(Fn.Sin(X - K) + Fn.Cos(X - K), X);
        var family = Assert.Single(result.Solutions);
        // sin t + cos t = 0 at t = -pi/4 + n pi; inserted with k = 2 and n = 3
        var n = Assert.Single(family.GetVariables(), v => v is not "k");
        var root = family.Substitute("k", Expression.Constant(2)).Substitute(n, Expression.Constant(3)).Evaluate(20);
        Assert.Equal(2 - Math.PI / 4 + 3 * Math.PI, root.ToDouble(), 1e-12);
    }

    [Fact]
    public void AnAmplitudeBelowTheRightSideHasNoSolutionByProof()
    {
        var result = new EquationSolver().Solve(Fn.Sin(X - K) + Fn.Cos(X - K) - 2, X);
        Assert.Empty(result.Solutions);
        Assert.True(result.HasNoSolution);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(-7)]
    public void AShiftedInequalityHoldsExactlyOnItsSet(int shift)
    {
        var condition = Fn.Sin(X - K) > 0;
        var set = Assert.IsType<ShiftedPeriodicSet>(condition.Solve(X).Shifted).At(K.Is(shift));
        for (int i = -100; i <= 100; i++)
        {
            var at = new Rational(i * 7 + 1, 37);
            Assert.Equal(condition.Holds(X.Is(at), K.Is(shift)), set.Contains(at));
        }
    }

    [Fact]
    public void UnionsOfTheSameShiftAreCombined()
    {
        var condition = Fn.Sin(X - K) > 0 | Fn.Cos(X - K) > 0;
        var set = condition.Solve(X).Shifted!.At(K.Is(1));
        for (int i = -100; i <= 100; i++)
        {
            var at = new Rational(i * 7 + 1, 37);
            Assert.Equal(condition.Holds(X.Is(at), K.Is(1)), set.Contains(at));
        }
    }

    [Fact]
    public void WhatCannotBeWrittenWithALetterIsRefusedByName()
    {
        var other = Assert.Throws<NotSupportedException>(() => (Fn.Sin(X - K) > 0 | Fn.Sin(X + K) > 0).Solve(X));
        Assert.Contains("k", other.Message);
        Assert.Throws<NotSupportedException>(() => (Fn.Sin(X - K) > 0 & X > 0).Solve(X));
        var result = (Fn.Sin(X - K) > 0).Solve(X);
        Assert.Throws<InvalidOperationException>(() => result.Solution);
        Assert.Contains("k", Assert.Throws<ArgumentException>(() => result.Shifted!.At()).Message);
        Assert.Throws<ArgumentException>(() => result.Shifted!.At(K.Is(1), X.Is(2)));
    }

    public static TheoryData<int> Mixtures => new(Enumerable.Range(0, 5));

    [Theory]
    [MemberData(nameof(Mixtures))]
    public void NestedMixturesFollowTheLawsOfSets(int which)
    {
        var condition = which switch
        {
            0 => (Fn.Sin(X) > 0 | X > 5) & X < 20,
            1 => ((Fn.Sin(X) > 0 & X < 0) | X > 5) & X < 20,
            2 => (Fn.Sin(X) > 0 | X > 5) & (Fn.Sin(X) > 0 | X < -5),
            3 => (Fn.Sin(X) > 0 | X > 5) & (X < 20 | X > 30),
            _ => ((Fn.Sin(X) > 0 | X > 5) & X < 20) | X > 100,
        };
        var result = condition.Solve(X);
        for (int i = -300; i <= 1100; i++)
        {
            var at = new Rational(i * 7 + 1, 61);
            Assert.Equal(condition.Holds(X.Is(at)), result.Contains(at));
        }
    }
}
