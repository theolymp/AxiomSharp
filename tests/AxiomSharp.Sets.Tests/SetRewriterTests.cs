using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using static AxiomSharp.Sets.IntervalAlgebra;

namespace AxiomSharp.Sets.Tests;

public class SetRewriterTests
{
    private static Expression C(int v) => Expression.Constant(v);
    private static SetExpression S(params int[] v) => SetExpression.FiniteSet(v.Select(C));
    private static readonly SetExpression A = SetExpression.Where(Expression.Variable("x"), Expression.Variable("a"));
    private static readonly SetExpression B = SetExpression.Where(Expression.Variable("x"), Expression.Variable("b"));
    private static readonly SetExpression U = SetExpression.Universal(Expression.Variable("R"));
    private static readonly Dictionary<string, Rational> None = new();

    [Fact]
    public void ExplicitSets_HaveValueEquality()
    {
        Assert.Equal(S(1, 2, 3), S(3, 2, 1));
        Assert.Equal(S(1, 2, 3).GetHashCode(), S(3, 1, 2).GetHashCode());
        Assert.NotEqual(S(1, 2), S(1, 2, 3));
        Assert.Equal(S(1, 2).Union(S(3)), S(2, 1).Union(S(3)));
    }

    [Fact]
    public void Simplify_MergesExplicitSets()
    {
        Assert.Equal(S(1, 2, 3, 4), S(1, 2, 3).Union(S(3, 4)).Simplify());
        Assert.Equal(S(3), S(1, 2, 3).Intersect(S(3, 4)).Simplify());
        Assert.Equal(S(1, 2), S(1, 2, 3).Difference(S(3, 4)).Simplify());
        Assert.Equal(SetExpression.Empty, S(1, 2).Intersect(S(3)).Simplify());
        Assert.Equal(SetExpression.Empty, S(1).Difference(S(1, 2)).Simplify());
        Assert.Equal(S(3), S(1, 2, 5).Complement(S(1, 2, 3, 5)).Simplify());   // universe minus set
    }

    [Fact]
    public void Simplify_IdentityDominationIdempotence()
    {
        Assert.Equal(A, A.Union(SetExpression.Empty).Simplify());
        Assert.Equal(U, A.Union(U).Simplify());
        Assert.Equal(SetExpression.Empty, A.Intersect(SetExpression.Empty).Simplify());
        Assert.Equal(A, A.Intersect(U).Simplify());
        Assert.Equal(A, A.Union(A).Simplify());
        Assert.Equal(A, A.Intersect(A).Simplify());
        Assert.Equal(SetExpression.Empty, A.Difference(A).Simplify());
        Assert.Equal(A, A.Difference(SetExpression.Empty).Simplify());
        Assert.Equal(SetExpression.Empty, SetExpression.Empty.Difference(A).Simplify());
    }

    [Fact]
    public void Simplify_AbsorptionAndComplementLaws()
    {
        Assert.Equal(A, A.Union(A.Intersect(B)).Simplify());
        Assert.Equal(A, A.Intersect(A.Union(B)).Simplify());
        Assert.Equal(A, A.Union(A.Difference(B)).Simplify());
        Assert.Equal(SetExpression.Empty, A.Difference(B).Intersect(B).Simplify());
        Assert.Equal(U, A.Union(A.Complement(U)).Simplify());
        Assert.Equal(SetExpression.Empty, A.Intersect(A.Complement(U)).Simplify());
        Assert.Equal(A, A.Complement(U).Complement(U).Simplify());
        Assert.Equal(SetExpression.Empty, SetExpression.Empty.Complement(U).Complement(U).Simplify());
    }

    [Fact]
    public void Simplify_NestedWithEmptyAndRepeatedOperands()
    {
        var expr = A.Union(B).Union(SetExpression.Empty).Union(A);      // (A u B) u empty u A = A u B
        Assert.Equal(A.Union(B), expr.Simplify());
        var untouched = A.Union(B.Union(U.Difference(A)));              // nothing applies except structure kept
        Assert.Equal(untouched, untouched.Simplify());
    }

    [Fact]
    public void PowerSetAndProduct_AreExpanded()
    {
        var p = S(1, 2, 3).PowerSet.Simplify();
        var fp = Assert.IsType<FiniteSetExpression>(p);
        Assert.Equal(8, fp.Elements.Count);
        Assert.Contains(SetExpression.Empty, fp.Elements);
        Assert.Contains(S(1, 3), fp.Elements);
        Assert.Contains(S(1, 2, 3), fp.Elements);

        var pe = SetExpression.Empty.PowerSet.Simplify();
        Assert.Equal(1, Assert.IsType<FiniteSetExpression>(pe).Elements.Count);

        var product = Assert.IsType<FiniteSetExpression>(S(1, 2).CartesianProduct(S(3, 4, 5)).Simplify());
        Assert.Equal(6, product.Elements.Count);
        Assert.Contains(new PairExpression(C(2), C(4)), product.Elements);
        Assert.Equal(SetExpression.Empty, SetExpression.Empty.CartesianProduct(S(1)).Simplify());
    }

    [Fact]
    public void Evaluate_NestedOperations_GiveExactCardinalities()
    {
        // (A u B) n (C u D) = {1,2} n {1,3} = {1}
        Assert.Equal(new Rational(1), ((S(1) | S(2)) & (S(1) | S(3))).Evaluate(None));
        // symmetric difference of {1,2} and {2,3} = {1,3}
        Assert.Equal(new Rational(2), (S(1, 2) ^ S(2, 3)).Evaluate(None));
        Assert.Equal(new Rational(3), (S(1, 2) | SetExpression.Empty | S(3)).Evaluate(None));
        Assert.Equal(new Rational(0), (S(1, 2) & SetExpression.Empty).Evaluate(None));
        Assert.Equal(new Rational(8), S(1, 2).Union(S(3)).PowerSet.Evaluate(None));
        Assert.Equal(new Rational(6), S(1, 2).CartesianProduct(S(3, 4, 5)).Evaluate(None));
        Assert.Throws<InvalidOperationException>(() => A.Intersect(S(1)).Evaluate(None));
    }

    [Fact]
    public void EmptySetIntersection_IsDeterministic()
    {
        for (int i = 0; i < 50; i++)
        {
            Assert.Equal(Rational.Zero, S(1, 2).Intersect(SetExpression.Empty).Evaluate(None));
        }
    }

    [Fact]
    public void Relations_OnExplicitSets()
    {
        Assert.Equal(Rational.One, S(1).IsSubsetOf(S(1, 2)).Evaluate(None));
        Assert.Equal(Rational.Zero, S(1, 3).IsSubsetOf(S(1, 2)).Evaluate(None));
        Assert.Equal(Rational.One, S(1).IsSubsetOf(S(1, 2)).Simplify().Evaluate(None));
        Assert.Equal(Rational.One, S(1).IsProperSubsetOf(S(1, 2)).Evaluate(None));
        Assert.Equal(Rational.Zero, S(1, 2).IsProperSubsetOf(S(2, 1)).Evaluate(None));
        Assert.Equal(Rational.One, SetExpression.Empty.IsSubsetOf(A).Simplify().Evaluate(None));
        Assert.Equal(Rational.One, S(1, 2).Contains(C(2)).Evaluate(None));
        Assert.Equal(Rational.Zero, SetExpression.Empty.Contains(C(2)).Simplify().Evaluate(None));
        Assert.Equal(Rational.One, (S(1) | S(2)).Contains(C(2)).Evaluate(None));
        Assert.Equal(C(3), S(1, 2, 3).Cardinality.Simplify());
    }

    [Fact]
    public void ToString_IsReadable()
    {
        Assert.Equal("{1, 2, 3}", S(3, 1, 2).ToString());
        Assert.Equal("({1} ∪ {2})", S(1).Union(S(2)).ToString());
    }

    [Fact]
    public void Latex_AndSteps()
    {
        Assert.Equal(@"\left\{1, 2\right\} \cup \left\{3\right\}", SetRewriter.ToLatex(S(1, 2).Union(S(3))));
        var run = Steps.Capture(() => A.Union(A.Intersect(B)).Simplify());
        Assert.Contains(run.Steps, s => s.Rule == "absorption law");
        var merge = Steps.Capture(() => S(1, 2).Union(S(2, 3)).Simplify());
        Assert.Contains(merge.Steps, s => s.Rule == "union of explicit sets");
    }

    // ------------------------------------------------------------------ intervals

    [Fact]
    public void Interval_Union_OfTouchingOpenIntervalsIsNotAnInterval()
    {
        Assert.Null(Interval.Open(0, 1).Union(Interval.Open(1, 2)));
        Assert.Equal(Interval.ClosedOpen(0, 2), Interval.Closed(0, 1).Union(Interval.ClosedOpen(1, 2)));
        Assert.Equal(Interval.Open(0, 3), Interval.Open(0, 2).Union(Interval.Open(1, 3)));
        Assert.Equal(Interval.Closed(0, 2), Interval.Closed(0, 1).Union(Interval.Closed(1, 2)));
        Assert.Equal(Interval.Closed(0, 1), Interval.Open(0, 1).Union(Interval.Closed(0, 1)));   // common bounds: closed wins
        Assert.Null(Interval.Closed(0, 1).Union(Interval.Closed(2, 3)));
    }

    [Fact]
    public void Interval_Intersection_UsesConjunctionOfClosedness()
    {
        Assert.Equal(Interval.Open(0, 1), Interval.Closed(0, 2).Intersection(Interval.Open(0, 1)));
        Assert.Equal(Interval.Open(0, 1), Interval.Open(0, 1).Intersection(Interval.Closed(0, 2)));
        Assert.Equal(Interval.Closed(1, 1), Interval.Closed(0, 1).Intersection(Interval.Closed(1, 2)));
        Assert.Null(Interval.ClosedOpen(0, 1).Intersection(Interval.Closed(1, 2)));
        Assert.Null(Interval.Open(0, 1).Intersection(Interval.Open(1, 2)));
        Assert.Null(Interval.Closed(0, 1).Intersection(Interval.Closed(2, 3)));
        Assert.Equal(Interval.OpenClosed(1, 2), Interval.Closed(0, 2).Intersection(Interval.OpenClosed(1, 5)));
    }

    [Fact]
    public void Interval_Difference_AndSubset()
    {
        var parts = Interval.Closed(0, 10).Difference(Interval.Open(2, 5));
        Assert.Equal(new[] { Interval.Closed(0, 2), Interval.Closed(5, 10) }, parts);
        Assert.Empty(Interval.Closed(1, 2).Difference(Interval.Closed(0, 3)));
        Assert.Equal(new[] { Interval.Closed(0, 1) }, Interval.Closed(0, 1).Difference(Interval.Closed(2, 3)));
        Assert.Equal(new[] { Interval.ClosedOpen(0, 1) }, Interval.Closed(0, 1).Difference(Interval.Closed(1, 1)));
        Assert.True(Interval.Open(1, 2).IsSubsetOf(Interval.Closed(1, 2)));
        Assert.False(Interval.Closed(1, 2).IsSubsetOf(Interval.Open(1, 2)));
        Assert.True(Interval.Open(1, 1).IsEmpty);
        Assert.False(Interval.Closed(1, 1).IsEmpty);
    }

    [Fact]
    public void Interval_RandomizedAgainstPointSamples()
    {
        var rng = new Random(2);
        Interval Random() => new(rng.Next(0, 6), rng.Next(0, 6), rng.Next(2) == 0, rng.Next(2) == 0);
        // sample points on a half-integer grid include every endpoint and every gap
        var points = Enumerable.Range(-1, 16).Select(i => new Rational(i, 2)).ToList();
        for (int t = 0; t < 500; t++)
        {
            var a = Random(); var b = Random();
            var inter = a.Intersection(b);
            foreach (var x in points)
            {
                Assert.Equal(a.Contains(x) && b.Contains(x), inter?.Contains(x) ?? false);
            }

            var union = a.Union(b);
            if (union is not null)
            {
                foreach (var x in points)
                {
                    Assert.Equal(a.Contains(x) || b.Contains(x), union.Contains(x));
                }
            }

            var diff = a.Difference(b);
            foreach (var x in points)
            {
                Assert.Equal(a.Contains(x) && !b.Contains(x), diff.Any(d => d.Contains(x)));
            }
        }
    }

    // ------------------------------------------------------------------ fuzzy sets, helpers

    [Fact]
    public void FuzzySet_RejectsDegreesOutsideUnitInterval()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FuzzySet<string>(new() { ["a"] = 1.5m }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FuzzySet<string>(new() { ["a"] = -0.1m }));
    }

    [Fact]
    public void FuzzySet_TNorms_AndAlphaCut()
    {
        var a = new FuzzySet<string>(new() { ["x"] = 0.6m, ["y"] = 0.9m });
        var b = new FuzzySet<string>(new() { ["x"] = 0.5m, ["z"] = 0.3m });
        Assert.Equal(0.3m, a.Intersection(b, TNorms.Product).MembershipDegree("x"));
        Assert.Equal(0.1m, a.Intersection(b, TNorms.Lukasiewicz).MembershipDegree("x"));
        Assert.Equal(0.5m, a.Intersection(b).MembershipDegree("x"));
        Assert.Equal(0.8m, a.Union(b, TConorms.ProbabilisticSum).MembershipDegree("x"));
        Assert.Equal(1m, a.Union(b, TConorms.BoundedSum).MembershipDegree("x"));
        Assert.Equal(new HashSet<string> { "x", "y" }, a.AlphaCut(0.6m));
        Assert.Equal(new HashSet<string> { "y" }, a.AlphaCut(0.7m));
    }

    [Fact]
    public void SetAlgebra_PowerSet_Lazy_AndComparerHash()
    {
        var set = new HashSet<int> { 1, 2, 3 };
        Assert.Equal(8, SetAlgebra.PowerSet(set).Count);
        Assert.Equal(8, SetAlgebra.EnumeratePowerSet(set).Count());
        Assert.Equal(1024, SetAlgebra.EnumeratePowerSet(new HashSet<int>(Enumerable.Range(0, 10))).Count());
        Assert.Throws<ArgumentException>(() => SetAlgebra.PowerSet(new HashSet<int>(Enumerable.Range(0, 27))));
        var comparer = new SetEqualityComparer<int>();
        Assert.Equal(comparer.GetHashCode(new HashSet<int> { 1, 2 }), comparer.GetHashCode(new HashSet<int> { 2, 1 }));
        Assert.NotEqual(comparer.GetHashCode(new HashSet<int> { 1, 2 }), comparer.GetHashCode(new HashSet<int> { 3, 4 }));
    }
}
