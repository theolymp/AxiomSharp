using AxiomSharp.Core.Expressions;
using AxiomSharp.Sets;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/sets.md.</summary>
public class SetsExamples
{
    private static readonly Dictionary<string, Rational> NoVariables = new();

    [Fact]
    public void FiniteSetCounting()
    {
        #region FiniteSetCounting
        var a = Expression.FiniteSet(1, 2, 3);
        var b = Expression.FiniteSet(3, 4);

        // Operators build an expression tree; Evaluate() returns the cardinality (exact Rational)
        Rational union = (a | b).Evaluate();                // |A ∪ B| = 4
        Rational intersection = (a & b).Evaluate();         // |A ∩ B| = 1
        Rational difference = (a - b).Evaluate();           // |A \ B| = 2
        Rational symmetric = (a ^ b).Evaluate();            // |A △ B| = 3
        Rational product = a.CartesianProduct(b).Evaluate();// |A × B| = 6
        Rational powerSet = a.PowerSet.Evaluate();          // |P(A)| = 2^3

        // Membership and inclusion are 0/1-valued expressions; <= is ⊆, < is ⊂
        Rational twoInA = a.Contains(2).Evaluate();         // 1
        Rational subset = (Expression.FiniteSet(1, 2) <= a).Evaluate();   // 1

        // The explicit form: the same trees built by the named methods
        Rational unionExplicit = a.Union(b).Evaluate(NoVariables);
        Rational subsetExplicit = Expression.FiniteSet(1, 2).IsSubsetOf(a).Evaluate(NoVariables);
        #endregion

        Assert.Equal(new Rational(4), union);
        Assert.Equal(new Rational(1), intersection);
        Assert.Equal(new Rational(2), difference);
        Assert.Equal(new Rational(6), product);
        Assert.Equal(new Rational(8), powerSet);
        Assert.Equal(Rational.One, twoInA);
        Assert.Equal(new Rational(3), symmetric);
        Assert.Equal(Rational.One, subset);
        Assert.Equal(union, unionExplicit);
        Assert.Equal(subset, subsetExplicit);
        Assert.Equal(Rational.Zero, (a < a).Evaluate());   // proper inclusion is irreflexive
        Assert.Equal(Rational.One, (a >= Expression.FiniteSet(3)).Evaluate());
        // |A ∪ B| = |A| + |B| - |A ∩ B|
        Assert.Equal(union, new Rational(3) + new Rational(2) - intersection);
    }

    [Fact]
    public void MembershipWithoutListing()
    {
        #region MembershipWithoutListing
        var x = Expression.Variable("x");
        var oneToTwenty = Expression.FiniteSet(Enumerable.Range(1, 20).Select(i => (Expression)i).ToArray());
        var universe = SetExpression.Universal(Expression.Variable("R"));

        // X ∈ P(A) iff X ⊆ A: decided without listing the 2^20 subsets
        Rational member = oneToTwenty.PowerSet.Contains(Expression.FiniteSet(3, 7)).Evaluate();   // 1
        Rational memberShort = (Expression.FiniteSet(3, 7) <= oneToTwenty).Evaluate();          // the same, as inclusion

        // every element belongs to the universe; 5 ∈ {1, 2}^c (complement in U)
        Rational inComplement = Expression.FiniteSet(1, 2).Complement(universe).Contains(5).Evaluate();  // 1

        // set-builder notation: x ∈ {x | P(x)} iff P(x) != 0; here P(x) = x^2 - 4 excludes ±2
        var notTwo = SetExpression.Where(x, x * x - 4);
        Rational count = (Expression.FiniteSet(1, 2, 3) & notTwo).Evaluate();   // |{1, 3}| = 2
        #endregion

        Assert.Equal(Rational.One, member);
        Assert.Equal(member, memberShort);
        Assert.Equal(Rational.One, inComplement);
        Assert.Equal(new Rational(2), count);
    }

    [Fact]
    public void SymbolicSimplification()
    {
        #region SymbolicSimplification
        var a = Expression.FiniteSet(Expression.Variable("a"), Expression.Variable("b"));
        var c = Expression.FiniteSet(Expression.Variable("c"));
        var universe = SetExpression.Universal(Expression.Variable("R"));

        // Identity, idempotence and complement laws fire without knowing the elements
        Expression identity = (a | SetExpression.Empty).Simplify();         // A ∪ ∅ = A
        Expression idempotent = (a | a).Simplify();                         // A ∪ A = A
        Expression dominated = (a & SetExpression.Empty).Simplify();        // A ∩ ∅ = ∅
        Expression doubleComplement =
            a.Complement(universe).Complement(universe).Simplify();         // (A^c)^c = A; ~a uses the symbolic universe "Universe"
        Expression explicitForm = a.Union(SetExpression.Empty).Simplify();  // explicit form of the first line

        // The normalization engine applies absorption: A ∪ (A ∩ C) = A
        SetExpression absorbed = SetNormalizationEngine.Normalize(a | (a & c));
        #endregion

        Assert.Equal(explicitForm, identity);
        Assert.Equal(a, identity);
        Assert.Equal(a, idempotent);
        Assert.Equal(SetExpression.Empty, dominated);
        Assert.Equal(a, doubleComplement);
        Assert.Equal(a, absorbed);
        Assert.True(SetNormalizationUtilities.AreNormalizedEquivalent(a | c, c | a));
    }

    [Fact]
    public void SetLawsOnConcreteSets()
    {
        #region SetLawsOnConcreteSets
        var a = new HashSet<int> { 1, 2, 3 };
        var b = new HashSet<int> { 3, 4 };
        var c = new HashSet<int> { 4, 5 };
        var universe = new HashSet<int> { 1, 2, 3, 4, 5, 6 };

        bool commutative = SetAlgebra.VerifyCommutativeLaw(a, b);
        bool associative = SetAlgebra.VerifyAssociativeLaw(a, b, c);
        bool distributive = SetAlgebra.VerifyDistributiveLaw(a, b, c);
        bool deMorgan = SetAlgebra.VerifyDeMorganLaw(a, b, universe);
        bool absorption = SetAlgebra.VerifyAbsorptionLaw(a, b);

        // P(A) = { X | X ⊆ A } has 2^|A| elements, A × B has |A|·|B|
        var powerSet = SetAlgebra.PowerSet(a);
        var product = SetAlgebra.CartesianProduct(a, b);
        #endregion

        Assert.True(commutative && associative && distributive && deMorgan && absorption);
        Assert.Equal(8, powerSet.Count);
        Assert.Equal(6, product.Count);
        Assert.Contains((1, 4), product);
    }

    [Fact]
    public void Relations()
    {
        #region Relations
        var domain = new HashSet<int>(Enumerable.Range(0, 6));

        // Congruence modulo 3 is an equivalence relation ...
        var congruent = new HashSet<(int, int)>(
            from x in domain from y in domain where (x - y) % 3 == 0 select (x, y));
        bool equivalence = RelationAlgebra.IsEquivalenceRelation(congruent, domain);

        // ... "less than or equal" is an order relation, but not symmetric
        var lessEqual = new HashSet<(int, int)>(
            from x in domain from y in domain where x <= y select (x, y));
        bool order = RelationAlgebra.IsOrderRelation(lessEqual, domain);
        bool symmetric = RelationAlgebra.IsSymmetric(lessEqual);
        #endregion

        Assert.True(equivalence);
        Assert.True(order);
        Assert.False(symmetric);
    }

    [Fact]
    public void Intervals()
    {
        #region Intervals
        var closed = IntervalAlgebra.Interval.Closed(0, 2);        // [0, 2]
        var rightOpen = IntervalAlgebra.Interval.ClosedOpen(1, 5);  // [1, 5)

        var union = closed | rightOpen;                    // [0, 5)
        var intersection = closed & rightOpen;// [1, 2]
        bool contains = rightOpen.Contains(5.Over(2));   // 5/2 ∈ [1, 5)
        Rational length = rightOpen.Length;                // 4
        #endregion

        Assert.Equal("[0,5)", union!.ToString());
        Assert.Equal("[1,2]", intersection!.ToString());
        Assert.True(contains);
        Assert.Equal(new Rational(4), length);
        Assert.False(rightOpen.Contains(new Rational(5)));
    }

    [Fact]
    public void FuzzySets()
    {
        #region FuzzySets
        var warm = new FuzzySet<string>(new Dictionary<string, decimal> { ["spring"] = 0.2m, ["summer"] = 0.8m });
        var sunny = new FuzzySet<string>(new Dictionary<string, decimal> { ["summer"] = 0.5m, ["autumn"] = 1m });
        var seasons = new HashSet<string> { "spring", "summer", "autumn", "winter" };

        decimal union = (warm | sunny).MembershipDegree("summer");               // max(0.8, 0.5) = 0.8
        decimal intersection = (warm & sunny).MembershipDegree("summer"); // min(0.8, 0.5) = 0.5
        decimal complement = warm.Complement(seasons).MembershipDegree("winter");   // 1 - 0 = 1

        decimal height = warm.Height;          // sup m(x) = 0.8
        decimal cardinality = warm.Cardinality; // Σ m(x) = 1.0
        int supportSize = warm.Support.Count;   // 2 elements with m(x) > 0
        #endregion

        Assert.Equal(0.8m, union);
        Assert.Equal(0.5m, intersection);
        Assert.Equal(1m, complement);
        Assert.Equal(0.8m, height);
        Assert.Equal(1.0m, cardinality);
        Assert.Equal(2, supportSize);
    }

    [Fact]
    public void SetRewriting()
    {
        #region SetRewriting
        var a = Expression.FiniteSet(1, 2, 3);
        var b = Expression.FiniteSet(3, 4);

        // Explicit sets are merged; every rule application is a step
        Solution<Expression> merged = Steps.Capture(() => (a | b).Simplify());   // {1, 2, 3, 4}

        // Nested expressions on explicit sets can be evaluated: (A ∪ B) ∩ (A \ B) = {1, 2, 3, 4} ∩ {1, 2} = {1, 2}
        SetExpression nested = (a | b) & (a - b);
        Rational size = nested.Evaluate();                                  // 2

        // The power set of an explicit set is listed: 2^3 = 8 subsets
        var subsets = (FiniteSetExpression)a.PowerSet.Simplify();

        // Touching open intervals do not form an interval, but [0,1] ∪ (1,2) = [0,2)
        var gap = IntervalAlgebra.Interval.Open(0, 1) | IntervalAlgebra.Interval.Open(1, 2);              // null
        var joined = IntervalAlgebra.Interval.Closed(0, 1) | IntervalAlgebra.Interval.Open(1, 2);         // [0,2)
        #endregion

        Assert.Equal(Expression.FiniteSet(1, 2, 3, 4), merged.Value);
        Assert.Contains(merged.Steps, step => step.Rule == "union of explicit sets");
        Assert.Equal(new Rational(2), size);
        Assert.Equal(8, subsets.Elements.Count);
        Assert.Null(gap);
        Assert.Equal("[0,2)", joined!.ToString());
    }
}
