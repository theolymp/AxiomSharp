using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests;

/// <summary>
/// Periodic inequalities whose description depends on letters: the described set is compared point by point with the
/// condition itself, for values of the letters that include 0, negative ones and fractions.
/// </summary>
public class ParametricPeriodicSetTests
{
    private static readonly VariableExpression X = (VariableExpression)Expression.Variable("x");
    private static readonly VariableExpression K = (VariableExpression)Expression.Variable("k");
    private static readonly VariableExpression M = (VariableExpression)Expression.Variable("m");

    private static readonly Rational[] OneLetter = [0, 1, -1, 3, -5, new(1, 3), new(-7, 2), 40];
    private static readonly (Rational K, Rational M)[] TwoLetters =
        [(0, 0), (1, 0), (0, 1), (-3, 5), (2, 2), (new(1, 2), -4), (4, -4), (10, 1), (0, -7)];

    // one letter: a bound next to a shift, and a letter in front of the variable
    public static TheoryData<int> Single => new(Enumerable.Range(0, 9));

    private static Condition SingleCondition(int which) => which switch
    {
        0 => Fn.Sin(X - K) > 0 & X > 0,
        1 => Fn.Sin(X - K) >= 0 & X >= 1 & X < 9,
        2 => Fn.Cos(X - K) > 0 & X < K & X * X < 100,
        3 => Fn.Sin(K * X) > 0,
        4 => Fn.Cos(K * X) >= new Rational(1, 2) & X > 0 & X <= 7,
        5 => Fn.Tan((K * X) - 1) < 2 & X > 0,
        6 => Fn.Sin(2 * K * X) > 0 & Fn.Cos(K * X) < 0,
        7 => Fn.Tan(X - K) > 1 & Fn.Sin(X) > 0,
        _ => Fn.Sin(X - K) > 0 & Fn.Sin(X) > 2,
    };

    [Theory]
    [MemberData(nameof(Single))]
    public void TheCasesHoldExactlyWhereTheConditionHolds(int which)
    {
        var condition = SingleCondition(which);
        var set = Assert.IsType<ParametricPeriodicSet>(condition.Solve(X).Parametric);
        foreach (var k in OneLetter)
        {
            var at = set.At(K.Is(k));
            for (int i = -150; i <= 150; i++)
            {
                var p = new Rational((i * 13) + 1, 71);
                Assert.Equal(condition.Holds(X.Is(p), K.Is(k)), at.Contains(p));
            }
        }
    }

    public static TheoryData<int> Pairs => new(Enumerable.Range(0, 4));

    [Theory]
    [MemberData(nameof(Pairs))]
    public void TwoLettersAreDividedIntoCases(int which)
    {
        var condition = which switch
        {
            0 => Fn.Sin(X - K) > 0 & Fn.Sin(X - M) > 0,
            1 => Fn.Sin(X - K) >= 0 & Fn.Cos((2 * X) - (2 * M)) < new Rational(1, 2) & X > 0,
            2 => Fn.Sin((K * X) - M) > 0,
            _ => Fn.Cos(X - K) <= new Rational(1, 2) & Fn.Sin((X - M) / 2) >= 0,
        };
        var set = condition.Solve(X).Parametric!;
        foreach (var (k, m) in TwoLetters)
        {
            var at = set.At(K.Is(k), M.Is(m));
            for (int i = -150; i <= 150; i++)
            {
                var p = new Rational((i * 13) + 1, 71);
                Assert.Equal(condition.Holds(X.Is(p), K.Is(k), M.Is(m)), at.Contains(p));
            }
        }
    }

    [Fact]
    public void ExactlyOneCaseHolds()
    {
        var set = (Fn.Sin(X - K) > 0 & Fn.Sin(X - M) > 0).Solve(X).Parametric!;
        Assert.NotNull(set.Difference);
        Assert.StartsWith("with d = ", set.ToString(), StringComparison.Ordinal);
        foreach (var (k, m) in TwoLetters)
        {
            Assert.Single(set.Cases, c => c.When!.Holds(K.Is(k), M.Is(m)));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(-7)]
    [InlineData(31)]
    public void TheFirstIndexIsTheFirstIntervalThatMeetsTheBound(int k)
    {
        var set = (Fn.Sin(X - K) > 0 & X > 0 & X < 50).Solve(X).Parametric!;
        var interval = Assert.Single(Assert.Single(set.Cases).Intervals);
        var first = interval.First!.Substitute(K.Name, Expression.Constant(k)).Evaluate(20);
        var last = interval.Last!.Substitute(K.Name, Expression.Constant(k)).Evaluate(20);
        // the intervals (k + 2 pi n, k + pi + 2 pi n) meet (0, 50) exactly for first <= n <= last
        var meeting = Enumerable.Range(-30, 60).Where(n => k + ((2 * n + 1) * Math.PI) > 0 && k + (2 * n * Math.PI) < 50).ToList();
        Assert.Equal(meeting.Min(), (int)first.Numerator);
        Assert.Equal(meeting.Max(), (int)last.Numerator);
    }

    [Fact]
    public void TheTextNamesTheCasesAndTheIndex()
    {
        var factor = (Fn.Sin(K * X) > 0).Solve(X);
        Assert.Equal("k > 0: (2 * pi * n / k, (pi + 2 * pi * n) / k), n ∈ ℤ; k = 0: ∅; k < 0: ((pi - 2 * pi * n) / k, -2 * pi * n / k), n ∈ ℤ",
            factor.ToString());
        Assert.Equal("n", Assert.Single(factor.Parameters).Name);
        Assert.Contains("\\mathbb{Z}", factor.Parametric!.ToLatex(), StringComparison.Ordinal);
    }

    [Fact]
    public void ReadingWithoutValuesOrWithWrongOnesIsRefused()
    {
        var result = (Fn.Sin(K * X) > 0).Solve(X);
        Assert.Throws<InvalidOperationException>(() => result.Solution);
        Assert.Contains("k", Assert.Throws<ArgumentException>(() => result.Parametric!.At()).Message);
        Assert.Contains("m", Assert.Throws<ArgumentException>(() => result.Parametric!.At(K.Is(1), M.Is(2))).Message);
    }

    [Fact]
    public void WhatHasNoDescriptionIsRefusedWithTheReason()
    {
        var mixed = Assert.Throws<NotSupportedException>(() => (Fn.Sin(K * X) > 0 & Fn.Sin(X) > 0).Solve(X));
        Assert.Contains("k multiplies x", mixed.Message, StringComparison.Ordinal);
        Assert.Throws<NotSupportedException>(() => (Fn.Sin(X - K) > 0 & Fn.Sin(X + K) > 0 & Fn.Sin(X) > 0).Solve(X));
        var roots = Assert.Throws<NotSupportedException>(() => (Fn.Sin(X) > 0 & Fn.Cos(Fn.Sqrt(2) * X) > 0).Solve(X));
        Assert.Contains("quotient sqrt(2)", roots.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WithBoundsIncommensurablePeriodsGiveFinitelyManyIntervals()
    {
        var condition = Fn.Sin(X) > 0 & Fn.Cos(Fn.Sqrt(2) * X) > 0 & X > 0 & X < 20;
        var result = condition.Solve(X);
        for (int i = 0; i <= 500; i++)
        {
            var p = new Rational((i * 13) + 1, 331);
            Assert.Equal(condition.Holds(X.Is(p)), result.Contains(p));
        }
    }

    [Fact]
    public void ReadingWithValuesEvaluatesTheFloorOfNumbers()
    {
        var at = (Fn.Sin(X - K) > 0 & Fn.Sin(X - M) > 0).Solve(X).Parametric!.At(K.Is(0), M.Is(1));

        // (0, π) and (1, 1 + π) meet in (1, π)
        Assert.DoesNotContain("floor", at.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ANegativeSlopeStaysInTheNumerator()
    {
        var result = new EquationSolver().Solve(Fn.Sin(-K * X), X);
        Assert.DoesNotContain(result.Solutions, s => s.ToString()!.Contains("/ -", StringComparison.Ordinal));
    }
}
