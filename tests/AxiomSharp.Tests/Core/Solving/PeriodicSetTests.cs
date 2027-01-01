using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

public class PeriodicSetTests
{
    private const int Samples = 200;

    private static readonly VariableExpression X = (VariableExpression)Expression.Variable("x");

    private static readonly Rational Half = new(1, 2);

    // the expected texts follow from the unit circle; every case is also compared with the relation itself
    public static TheoryData<int, string> Cases => new()
    {
        { 0, "(1/6 * pi + 2 * k * pi, 5/6 * pi + 2 * k * pi), k ∈ ℤ" },
        { 1, "[1/4 * pi + k * pi, 1/2 * pi + k * pi), k ∈ ℤ" },
        { 2, "{1/2 * pi + 2 * k * pi}, k ∈ ℤ" },
        { 3, "(1/6 * pi + k * pi, 5/6 * pi + k * pi), k ∈ ℤ" },
        { 4, "(2/9 * pi + 2/3 * k * pi, 4/9 * pi + 2/3 * k * pi), k ∈ ℤ" },
        { 5, "[-1/6 * pi + 2 * k * pi, 7/6 * pi + 2 * k * pi], k ∈ ℤ" },
        { 6, "(2 * k * pi, 1/6 * pi + 2 * k * pi) ∪ (5/6 * pi + 2 * k * pi, pi + 2 * k * pi), k ∈ ℤ" },
        { 7, "(arcsin(exp(-1)) + 2 * k * pi, pi - arcsin(exp(-1)) + 2 * k * pi), k ∈ ℤ" },
        { 8, "(arccos(1/4) + 2 * k * pi, 1/2 * pi + 2 * k * pi] ∪ [3/2 * pi + 2 * k * pi, -arccos(1/4) + 2 * pi + 2 * k * pi), k ∈ ℤ" },
        { 9, "(2 * k, 2 * k + 1), k ∈ ℤ" },
        { 10, "(2 * k * pi, 1/2 * pi + 2 * k * pi), k ∈ ℤ" },
        { 11, "(1/2 * pi + k * pi, pi + k * pi), k ∈ ℤ" },
        { 12, "[12 * k + 1, 12 * k + 5], k ∈ ℤ" },
        { 13, "(90 * k, 90 * k + 45), k ∈ ℤ" },
    };

    private static Condition[] Relations => Build(X);

    private static Condition[] Build(VariableExpression x) =>
    [
        Fn.Sin(x) > Half,
        Fn.Tan(x) >= 1,
        Fn.Sin(x) >= 1,
        Fn.Sin(x) * Fn.Sin(x) > new Rational(1, 4),
        2 * Fn.Cos(3 * x) + 1 < 0,
        Fn.Sin(x) + Fn.Cos(2 * x) >= 0,
        1 / Fn.Sin(x) > 2,
        Fn.Ln(Fn.Sin(x)) > -1,
        Fn.Sqrt(Fn.Cos(x)) < Half,
        Fn.Sin(Expression.Pi * x) > 0,
        (Fn.Sin(x) > 0) & (Fn.Cos(x) > 0),
        Fn.Cot(x) < 0,
        2 * Fn.Sin(Expression.Pi * x / 6) + 5 >= 6,
        Fn.Sin(Expression.Pi * x / 45) > 0,
    ];

    [Theory]
    [MemberData(nameof(Cases))]
    public void PeriodicSolutionsAgreeWithTheRelationAtRandomPoints(int index, string expected)
    {
        var condition = Relations[index];
        var result = condition.Solve(X);

        Assert.Equal(expected, result.ToString());
        Assert.True(result.IsExact);
        Assert.NotNull(result.Periodic);
        var random = new Random(100 + index);
        int inside = 0;
        for (int i = 0; i < Samples; i++)
        {
            var t = new Rational(random.Next(-30_000, 30_000), 997);
            bool holds = Holds(condition, t);
            Assert.True(holds == result.Contains(t), $"{condition} at {t}: {holds}");
            inside += holds ? 1 : 0;
        }

        // Only the single points of sin x >= 1 are not met by a random rational number
        Assert.Equal(index == 2, inside == 0);
    }

    // interval arithmetic decides the sign of each relation; where it is not defined the relation does not hold
    private static bool Holds(Condition condition, Rational t)
    {
        if (condition is Condition.Conjunction both)
        {
            return Holds(both.Left, t) && Holds(both.Right, t);
        }

        var relation = Assert.IsType<Condition.Relation>(condition);
        if (CertifiedRoots.SignAt((relation.Left - relation.Right).Simplify(), "x", t) is not { } sign)
        {
            return false;
        }

        return relation.Kind switch
        {
            RelationKind.Less => sign < 0,
            RelationKind.LessOrEqual => sign <= 0,
            RelationKind.Greater => sign > 0,
            _ => sign >= 0,
        };
    }

    [Fact]
    public void AllAndNothingAreOrdinarySets()
    {
        var all = (Fn.Sin(X) <= 1).Solve(X);
        var none = (Fn.Sin(X) > 1).Solve(X);

        Assert.Null(all.Periodic);
        Assert.True(all.Solution.IsAll);
        Assert.True(none.Solution.IsEmpty);
    }

    [Fact]
    public void EqualSetsHaveOneForm()
    {
        var first = (Fn.Sin(X) > Half).Solve(X).Periodic!;

        Assert.Equal(first, (2 * Fn.Sin(X) - 1 > 0).Solve(X).Periodic);
        // cos(x - pi/2) = sin x
        Assert.Equal(first, (Fn.Cos(X - (Expression.Pi / 2)) > Half).Solve(X).Periodic);
        // sin^2 x > 1/4 has the period pi, although sin has 2 pi
        var square = (Fn.Sin(X) * Fn.Sin(X) > new Rational(1, 4)).Solve(X).Periodic!;
        Assert.Equal(0, RealOrder.Compare(square.Period, Expression.Pi));
        Assert.Equal(square, (Fn.Abs(Fn.Sin(X)) > Half).Solve(X).Periodic);
        Assert.NotEqual(first, square);
    }

    [Fact]
    public void ComplementUnionAndIntersection()
    {
        var above = (Fn.Sin(X) > Half).Solve(X).Periodic!;
        var below = (Fn.Sin(X) <= Half).Solve(X).Periodic!;
        var cosine = (Fn.Cos(X) > 0).Solve(X).Periodic!;

        Assert.Equal(below, above.Complement());
        Assert.True(above.Union(below).IsAll);
        Assert.True(above.Intersect(below).IsEmpty);
        Assert.Equal((Fn.Sin(X) > Half & (Fn.Cos(X) > 0)).Solve(X).Periodic, above.Intersect(cosine));
        var random = new Random(7);
        for (int i = 0; i < Samples; i++)
        {
            var t = new Rational(random.Next(-30_000, 30_000), 991);
            Assert.Equal(above.Contains(t) || cosine.Contains(t), above.Union(cosine).Contains(t));
        }
    }

    [Fact]
    public void SetsWithDifferentPeriodsAreCombinedOverTheCommonOne()
    {
        // the periods 2 pi, pi and 2 pi/3
        var sine = (Fn.Sin(X) > Half).Solve(X).Periodic!;
        var tangent = (Fn.Tan(X) >= 1).Solve(X).Periodic!;
        var triple = (2 * Fn.Cos(3 * X) + 1 < 0).Solve(X).Periodic!;

        var random = new Random(11);
        foreach (var (a, b) in new[] { (sine, tangent), (tangent, triple), (triple, sine) })
        {
            var (union, both) = (a.Union(b), a.Intersect(b));
            for (int i = 0; i < Samples; i++)
            {
                var t = new Rational(random.Next(-30_000, 30_000), 983);
                Assert.Equal(a.Contains(t) || b.Contains(t), union.Contains(t));
                Assert.Equal(a.Contains(t) && b.Contains(t), both.Contains(t));
            }
        }
    }

    [Fact]
    public void BoundedWindowGivesAFiniteList()
    {
        var above = (Fn.Sin(X) > Half).Solve(X).Periodic!;

        var window = above.Intersect(RealInterval.Closed(Expression.Constant(0), Expression.Constant(10)));

        Assert.Equal("(1/6 * pi, 5/6 * pi) ∪ (13/6 * pi, 17/6 * pi)", window.ToString());
        Assert.Equal(window, ((Fn.Sin(X) > Half) & (X >= 0) & (X <= 10)).Solve(X).Solution);
        Assert.Throws<ArgumentException>(() => above.Intersect(RealInterval.GreaterThan(Expression.Constant(0))));
        Assert.Throws<ArgumentException>(() => above.Intersect(RealInterval.Closed(Expression.Constant(0), Expression.Constant(100_000_000))));
    }

    [Fact]
    public void BoundariesAreTheMembersOfTheEquationFamilies()
    {
        var set = (Fn.Sin(X) >= Half).Solve(X).Periodic!;
        var open = (Fn.Sin(X) > Half).Solve(X).Periodic!;
        var families = Fn.Sin(X).EqualTo(Half).Solve(X).Families;

        Assert.Equal(2, families.Length);
        foreach (var family in families)
        {
            for (int k = -3; k <= 3; k++)
            {
                var boundary = RealInterval.Point(family.Substitute("k", Expression.Constant(k)).Simplify());
                Assert.False(set.Intersect(boundary).IsEmpty);
                Assert.True(open.Intersect(boundary).IsEmpty);
            }
        }
    }

    [Fact]
    public void TextAndLatex()
    {
        var wrapped = (Fn.Sin(X) < 1).Solve(X);
        var tangent = (Fn.Tan(X) >= 1).Solve(X).Periodic!;

        // the interval over the end of [0, 2 pi) is written in one piece
        Assert.Equal("(-3/2 * pi + 2 * k * pi, 1/2 * pi + 2 * k * pi), k ∈ ℤ", wrapped.ToString());
        Assert.EndsWith(@"),\ k \in \mathbb{Z}", tangent.ToLatex());
        Assert.StartsWith("[", tangent.ToLatex());
        Assert.Throws<InvalidOperationException>(() => wrapped.Solution);
    }

    [Fact]
    public void SetsFromIntervals()
    {
        var pi = Expression.Pi;
        var over = PeriodicIntervalSet.Of(Expression.Constant(2), RealInterval.Closed(Expression.Constant(3), Expression.Constant(new Rational(9, 2))));

        // [3, 9/2] with period 2 is [1, 2] and [0, 1/2] in [0, 2)
        Assert.True(over.Contains(new Rational(1, 4)));
        Assert.True(over.Contains(new Rational(1)));
        Assert.False(over.Contains(new Rational(3, 4)));
        Assert.True(PeriodicIntervalSet.Of(pi, RealInterval.Closed(Expression.Constant(0), Expression.Constant(4))).IsAll);
        Assert.Throws<ArgumentException>(() => PeriodicIntervalSet.Of(Expression.Constant(0)));
        Assert.Throws<ArgumentException>(() => PeriodicIntervalSet.Of(pi, RealInterval.GreaterThan(pi)));
        Assert.Throws<NotSupportedException>(() => over.Union(PeriodicIntervalSet.Of(pi, RealInterval.Closed(Expression.Constant(0), Expression.Constant(1)))));
    }

    [Fact]
    public void WhatDoesNotRepeatIsRefused()
    {
        Assert.Throws<NotSupportedException>(() => (Fn.Sin(X) + Fn.Sin(Fn.Sqrt(2) * X) > 0).Solve(X));
        Assert.Throws<NotSupportedException>(() => (Fn.Sin(X * X) > 0).Solve(X));
        Assert.Throws<NotSupportedException>(() => (Fn.Sin(X) + Fn.Sin(Expression.Pi * X) > 0).Solve(X));
        Assert.Throws<NotSupportedException>(() => ((Fn.Sin(X) > Half) | (Fn.Sin(Expression.Pi * X) > 0)).Solve(X));

        // sin x > 1/2 on (π/6, 5π/6), cos x > 0 on (-π/2, π/2): together (-π/2, 5π/6)
        Assert.Equal("(-1/2 * pi + 2 * k * pi, 5/6 * pi + 2 * k * pi), k ∈ ℤ", ((Fn.Sin(X) > Half) | (Fn.Cos(X) > 0)).Solve(X).Periodic!.ToString());
    }

    [Fact]
    public void TheDomainOfTheVariableCutsTheSet()
    {
        var t = Var.New(Domain.Closed(0, 7));

        var result = (Fn.Sin(t) > Half).Solve(t);

        // sin 7 = 0.657 > 1/2, so the end of the domain belongs to the set
        Assert.Equal("(1/6 * pi, 5/6 * pi) ∪ (13/6 * pi, 7]", result.Solution.ToString());
    }

    // from the unit circle: sin x > 0 on (2kπ, 2kπ + π), cos x > 0 on (2kπ - π/2, 2kπ + π/2), tan x > 0 on (kπ, kπ + π/2)
    public static TheoryData<int, string> BoundsOnZeros => new()
    {
        { 0, "(0, pi) ∪ (2 * pi, 3 * pi)" },
        { 1, "(0, pi] ∪ [2 * pi, 3 * pi]" },
        { 2, "[0, pi]" },
        { 3, "[2 * pi, 3 * pi)" },
        { 4, "(0, 1/2 * pi) ∪ (2 * pi, 5/2 * pi)" },
        { 5, "[0, 1/2 * pi]" },
        { 6, "(0, pi) ∪ (2 * pi, 3 * pi)" },
        { 7, "(0, 1/2 * pi)" },
    };

    private static Condition[] Bounded(VariableExpression x) =>
    [
        (Fn.Sin(x) > 0) & (x > 0) & (x < 10),
        (Fn.Sin(x) >= 0) & (x > 0) & (x < 10),
        (Fn.Sin(x) >= 0) & (x >= 0) & (x <= Expression.Pi),
        (Fn.Sin(x) >= 0) & (x > Expression.Pi) & (x < 3 * Expression.Pi),
        (Fn.Sin(x) > 0) & (Fn.Cos(x) > 0) & (x > 0) & (x < 10),
        (Fn.Sin(x) >= 0) & (Fn.Cos(x) >= 0) & (x >= -Expression.Pi) & (x <= Expression.Pi / 2),
        (x * Fn.Sin(x) > 0) & (x > 0) & (x < 10),
        (Fn.Tan(x) > 0) & (x > 0) & (x < Expression.Pi),
    ];

    [Theory]
    [MemberData(nameof(BoundsOnZeros))]
    public void ABoundMayLieOnAZero(int index, string expected)
    {
        var result = Bounded(X)[index].Solve(X);

        Assert.Equal(expected, result.ToString());
        Assert.True(result.IsExact);
    }

    [Fact]
    public void TheDomainOfTheVariableMayBeTheMissingBound()
    {
        var u = Var.New(Domain.PositiveReals);

        var result = ((Fn.Sin(u) > 0) & (u < 10)).Solve(u);

        Assert.Equal("(0, pi) ∪ (2 * pi, 3 * pi)", result.ToString());
        Assert.Throws<NotSupportedException>(() => (Fn.Sin(u) > 0).Solve(u));
    }

    [Fact]
    public void ABoundOnOneSideOfAZeroIsNotEnough()
    {
        var error = Assert.Throws<NotSupportedException>(() => ((Fn.Sin(X) > 0) & (X > 0)).Solve(X));

        Assert.Contains("bound x from below and from above", error.Message);
    }

    [Fact]
    public void ManyWavesPerPeriodAreRefusedBeforeTheWork()
    {
        // cos(x)^100 is a polynomial of degree 100 in cos x
        var error = Assert.Throws<NotSupportedException>(() => (Expression.Pow(Fn.Cos(X), 100) > Half).Solve(X));

        Assert.Contains("too often", error.Message);
    }

    [Fact]
    public void AClosedFormOfHighDegreeAgreesWithTheRelation()
    {
        // degree 6 in sin(x/2): the ends are arcsines of roots of one polynomial of degree 12
        var condition = 2 * Expression.Pow(Fn.Cos(new Rational(-3, 2) * X), 2) + Fn.Sin(-X) < -Half;

        var result = condition.Solve(X);

        Assert.True(result.IsExact);
        var random = new Random(7);
        for (int i = 0; i < 50; i++)
        {
            var t = new Rational(random.Next(-30_000, 30_000), 997);
            Assert.Equal(Holds(condition, t), result.Contains(t));
        }
    }
}
