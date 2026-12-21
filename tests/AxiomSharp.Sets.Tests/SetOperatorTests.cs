using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Sets.Tests;

/// <summary>Operators of set expressions, intervals and fuzzy sets agree with the named methods.</summary>
public class SetOperatorTests
{
    private static readonly SetExpression A = SetExpression.FiniteSet(1, 2, 3);
    private static readonly SetExpression B = SetExpression.FiniteSet(3, 4);

    [Fact]
    public void ExpressionOperatorsBuildTheSameTrees()
    {
        Assert.Equal(A.Union(B), A | B);
        Assert.Equal(A.Intersect(B), A & B);
        Assert.Equal(A.Difference(B), A - B);
        Assert.Equal(A.SymmetricDifference(B), A ^ B);
    }

    [Fact]
    public void InclusionOperators()
    {
        // {1,2} ⊆ {1,2,3}: true; {1,2,3} ⊆ {1,2,3}: true but not proper; {3,4} ⊆ {1,2,3}: false
        var small = SetExpression.FiniteSet(1, 2);
        Assert.Equal(A.IsSubsetOf(B), A <= B);
        Assert.Equal(B.IsSubsetOf(A), A >= B);
        Assert.Equal(A.IsProperSubsetOf(B), A < B);
        Assert.Equal(B.IsProperSubsetOf(A), A > B);
        Assert.Equal(Rational.One, (small <= A).Evaluate());
        Assert.Equal(Rational.One, (A <= A).Evaluate());
        Assert.Equal(Rational.Zero, (A < A).Evaluate());
        Assert.Equal(Rational.One, (small < A).Evaluate());
        Assert.Equal(Rational.Zero, (B <= A).Evaluate());
        Assert.Equal(Rational.One, (A >= small).Evaluate());
    }

    [Fact]
    public void IntervalOperators()
    {
        var a = IntervalAlgebra.Interval.Closed(0, 2);
        var b = IntervalAlgebra.Interval.ClosedOpen(1, 5);
        Assert.Equal(a.Union(b), a | b);
        Assert.Equal(a.Intersection(b), a & b);
        Assert.Null(IntervalAlgebra.Interval.Open(0, 1) | IntervalAlgebra.Interval.Open(1, 2));
        Assert.Null(IntervalAlgebra.Interval.Closed(0, 1) & IntervalAlgebra.Interval.Closed(2, 3));
    }

    [Fact]
    public void FuzzyOperators()
    {
        var warm = new FuzzySet<string>(new Dictionary<string, decimal> { ["summer"] = 0.8m, ["spring"] = 0.4m });
        var sunny = new FuzzySet<string>(new Dictionary<string, decimal> { ["summer"] = 0.5m, ["autumn"] = 1m });
        Assert.Equal(0.8m, (warm | sunny).MembershipDegree("summer"));   // max
        Assert.Equal(0.5m, (warm & sunny).MembershipDegree("summer"));   // min
        Assert.Equal(1m, (warm | sunny).MembershipDegree("autumn"));
        Assert.Equal(0m, (warm & sunny).MembershipDegree("autumn"));
    }
}
