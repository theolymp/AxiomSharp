using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Sets.Tests;

/// <summary>Membership and inclusion decided structurally, without listing large power sets or universal sets.</summary>
public class SetMembershipTests
{
    private static readonly Dictionary<string, Rational> None = new();
    private static readonly Expression X = Expression.Variable("x");
    private static Expression C(int v) => Expression.Constant(new Rational(v));
    private static SetExpression S(params int[] v) => SetExpression.FiniteSet(v.Select(C));
    private static SetExpression Range(int n) => SetExpression.FiniteSet(Enumerable.Range(1, n).Select(C));

    [Fact]
    public void LargePowerSets()
    {
        // P({1..20}) has 2^20 elements and is never listed: {3, 7} is a member, {3, 21} is not
        var p = Range(20).PowerSet;
        Assert.Equal(Rational.One, p.Contains(S(3, 7)).Evaluate(None));
        Assert.Equal(Rational.Zero, p.Contains(S(3, 21)).Evaluate(None));
        Assert.Equal(Rational.One, p.Contains(SetExpression.Empty).Evaluate(None));
        Assert.Equal(Rational.Zero, p.Contains(C(3)).Evaluate(None));              // a number is not a subset
        Assert.Equal(Rational.Pow(new Rational(2), 20), p.Evaluate(None));
        // P(A) ⊆ P(B) iff A ⊆ B; P({1..20}) ⊂ P({1..21})
        Assert.Equal(Rational.One, p.IsSubsetOf(Range(21).PowerSet).Evaluate(None));
        Assert.Equal(Rational.Zero, Range(21).PowerSet.IsSubsetOf(p).Evaluate(None));
        Assert.Equal(Rational.One, new SetProperSubsetExpression(p, Range(21).PowerSet).Evaluate(None));
        Assert.Equal(Rational.Zero, new SetProperSubsetExpression(p, p).Evaluate(None));
        // Simplify() decides the same relations
        Assert.Equal(Expression.Constant(Rational.One), p.Contains(S(1, 2)).Simplify());
    }

    [Fact]
    public void UniversalAndSetBuilderSets()
    {
        var u = SetExpression.Universal(Expression.Variable("R"));
        // every element belongs to the universe; A ⊆ U for every A
        Assert.Equal(Rational.One, u.Contains(C(5)).Evaluate(None));
        Assert.Equal(Rational.One, S(1, 2).IsSubsetOf(u).Evaluate(None));
        Assert.Equal(Rational.Zero, S(1, 2).Complement(u).Contains(C(1)).Evaluate(None));
        Assert.Equal(Rational.One, S(1, 2).Complement(u).Contains(C(3)).Evaluate(None));

        // {x | x^2 - 4} contains every x with x^2 - 4 != 0 (the predicate is true where it is non-zero)
        var notPlusMinusTwo = SetExpression.Where(X, X * X - 4);
        Assert.Equal(Rational.One, notPlusMinusTwo.Contains(C(3)).Evaluate(None));
        Assert.Equal(Rational.Zero, notPlusMinusTwo.Contains(C(-2)).Evaluate(None));
        // {1..5} ∩ {x | x^2 - 4} = {1, 3, 4, 5}; {1..5} \ {x | x^2 - 4} = {2}
        Assert.Equal(new Rational(4), Range(5).Intersect(notPlusMinusTwo).Evaluate(None));
        Assert.Equal(new Rational(1), Range(5).Difference(notPlusMinusTwo).Evaluate(None));
        Assert.Equal(new Rational(4), notPlusMinusTwo.Intersect(Range(5)).Evaluate(None));
        Assert.Equal(Rational.One, S(1, 3).IsSubsetOf(notPlusMinusTwo).Evaluate(None));
        Assert.Equal(Rational.Zero, S(1, 2).IsSubsetOf(notPlusMinusTwo).Evaluate(None));
    }

    [Fact]
    public void ProductsUnionsAndUndecidedCases()
    {
        var product = S(1, 2).CartesianProduct(Range(20).PowerSet);
        Assert.Equal(Rational.One, product.Contains(new PairExpression(C(1), S(4, 5))).Evaluate(None));
        Assert.Equal(Rational.Zero, product.Contains(new PairExpression(C(3), S(4, 5))).Evaluate(None));
        // A ∪ B ⊆ C iff both are
        Assert.Equal(Rational.One, S(1).Union(S(2)).IsSubsetOf(S(1, 2, 3)).Evaluate(None));
        // a set-builder set with a free parameter a: membership is undecided
        var a = SetExpression.Where(X, Expression.Variable("a"));
        Assert.Throws<InvalidOperationException>(() => a.Contains(C(1)).Evaluate(None));
        Assert.Throws<InvalidOperationException>(() => S(1).IsSubsetOf(a).Evaluate(None));
        // x ∈ {1, 2} depends on x; x ∈ {x, 1} does not
        Assert.Throws<InvalidOperationException>(() => S(1, 2).Contains(X).Evaluate(None));
        Assert.Equal(Rational.One, SetExpression.FiniteSet(X, C(1)).Contains(X).Evaluate(None));
    }
}
