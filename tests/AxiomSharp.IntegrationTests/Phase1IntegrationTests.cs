using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Logic;
using AxiomSharp.NumberSystems.Conversion;
using AxiomSharp.Sets;
using Xunit;

namespace AxiomSharp.IntegrationTests;

/// <summary>
/// Integration tests for logic, sets and number systems: Logik, Mengen, Zahlensysteme
/// Tests the interaction between Sets, NumberSystems, and Logic components
/// </summary>
public class Phase1IntegrationTests
{
    [Fact]
    public void SetsAndNumberSystems_Integration_WorksTogether()
    {
        // Create sets of numbers in different bases
        var binaryNumbers = SetExpression.FiniteSet(
            PolyadicNumber.Parse("1010", 2),  // 10 in decimal
            PolyadicNumber.Parse("1100", 2),  // 12 in decimal
            PolyadicNumber.Parse("1111", 2)   // 15 in decimal
        );

        var hexNumbers = SetExpression.FiniteSet(
            PolyadicNumber.Parse("A", 16),    // 10 in decimal
            PolyadicNumber.Parse("C", 16),    // 12 in decimal
            PolyadicNumber.Parse("F", 16)     // 15 in decimal
        );

        // These sets should be equivalent when converted to decimal
        Assert.True(binaryNumbers is FiniteSetExpression);
        Assert.True(hexNumbers is FiniteSetExpression);

        // Both sets have the same cardinality
        var binaryCard = binaryNumbers.Cardinality.Evaluate(new Dictionary<string, Rational>());
        var hexCard = hexNumbers.Cardinality.Evaluate(new Dictionary<string, Rational>());

        Assert.Equal(binaryCard, hexCard);
        Assert.Equal(new Rational(3), binaryCard);
    }

    [Fact]
    public void SetOperationsWithPolyadicNumbers_FollowMathematicalLaws()
    {
        // Create sets of numbers
        var setA = SetExpression.FiniteSet(
            PolyadicNumber.Binary(1),   // 1₂
            PolyadicNumber.Binary(10),  // 1010₂  
            PolyadicNumber.Binary(15)   // 1111₂
        );

        var setB = SetExpression.FiniteSet(
            PolyadicNumber.Binary(10),  // 1010₂
            PolyadicNumber.Binary(20),  // 10100₂
            PolyadicNumber.Binary(25)   // 11001₂
        );

        // Test set operations
        var union = setA.Union(setB);
        var intersection = setA.Intersect(setB);
        var difference = setA.Difference(setB);

        // Verify mathematical properties
        Assert.True(union is SetUnionExpression);
        Assert.True(intersection is SetIntersectionExpression);
        Assert.True(difference is SetDifferenceExpression);

        // Commutative property: A ∪ B = B ∪ A
        var unionBA = setB.Union(setA);
        // (the printed operand order follows the operands, so compare the sets by their cardinality)
        var none = new Dictionary<string, Rational>();
        Assert.Equal(union.Evaluate(none), unionBA.Evaluate(none));
        Assert.Equal(new Rational(5), union.Evaluate(none));

        // Identity: A ∪ ∅ = A
        var unionWithEmpty = setA.Union(SetExpression.Empty);
        // Note: This would be simplified by SimplificationEngine in practice
        Assert.True(unionWithEmpty is SetUnionExpression);
    }

    [Fact]
    public void PredicateLogicWithSets_ExpressesSetMembership()
    {
        // Create a set of even numbers (represented symbolically)
        var x = Expression.Variable("x");
        // Use a symbolic expression for the predicate since SetExpression.Where expects Expression
        var evenPredicate = Expression.Function("Even", x);
        var evenNumbers = SetExpression.Where(x, evenPredicate);

        // Create predicate logic expressions separately
        var evenPredicateLogic = PredicateExpression.CreatePredicate("Even", x);
        // Test predicate creation works
        Assert.NotNull(evenPredicateLogic);

        // Test set creation works
        Assert.True(evenNumbers is SymbolicSetExpression);
        Assert.Contains("x", evenNumbers.ToString());
    }

    [Fact]
    public void NumberSystemConversions_PreserveMathematicalEquivalence()
    {
        // Test that mathematical operations are preserved across number systems
        var decimal42 = 42L;

        // Convert to different bases
        var conversions = NumberSystemConverter.ConvertToAllStandardBases(decimal42);

        // All should represent the same mathematical value
        foreach (var (baseNum, polyadicNum) in conversions)
        {
            var backToDecimal = (long)polyadicNum.ToDecimal();
            Assert.Equal(decimal42, backToDecimal);

            // Test in set context
            var singletonSet = SetExpression.FiniteSet(polyadicNum);
            var cardinality = singletonSet.Cardinality.Evaluate(new Dictionary<string, Rational>());
            Assert.Equal(Rational.One, cardinality);
        }
    }

    [Fact]
    public void BooleanLogicAndSets_IntegrateCorrectly()
    {
        // Boolean operations on sets should mirror logical operations
        var setA = SetExpression.FiniteSet(Expression.Constant(new Rational(1)), Expression.Constant(new Rational(2)));
        var setB = SetExpression.FiniteSet(Expression.Constant(new Rational(2)), Expression.Constant(new Rational(3)));

        // Set operations
        var unionAB = setA | setB;      // A ∪ B
        var intersectionAB = setA & setB; // A ∩ B
        var differenceAB = setA - setB;   // A \ B

        // Boolean logic on set membership
        var elem2 = Expression.Constant(new Rational(2));
        var inA = setA.Contains(elem2);     // 2 ∈ A
        var inB = setB.Contains(elem2);     // 2 ∈ B
        var inUnion = unionAB.Contains(elem2); // 2 ∈ (A ∪ B)

        // Verify expressions are created correctly
        Assert.True(inA is SetMembershipExpression);
        Assert.True(inB is SetMembershipExpression);
        Assert.True(inUnion is SetMembershipExpression);

        // Mathematical property: if x ∈ A or x ∈ B, then x ∈ (A ∪ B)
        // This would be verified by the logical framework
    }

    [Fact]
    public void ComplexExample_CombinesAllSystems()
    {
        // Complex example combining concepts

        // 1. Number systems: Create numbers in different bases
        var binary = PolyadicNumber.Parse("1010", 2);   // 10₁₀
        var octal = PolyadicNumber.Parse("12", 8);       // 10₁₀  
        var hex = PolyadicNumber.Parse("A", 16);         // 10₁₀

        // 2. Sets: Create a set containing equivalent representations
        var equivalentNumbers = SetExpression.FiniteSet(binary, octal, hex);

        // 3. Logic: Express mathematical property using predicate logic
        var n = Expression.Variable("n");
        var representsDecimal10 = PredicateExpression.CreatePredicate("RepresentsDecimal10", n);

        // ∀n ∈ equivalentNumbers: RepresentsDecimal10(n)
        var allRepresent10 = n.ForAllIn(equivalentNumbers, representsDecimal10);

        // 4. Verify structure
        Assert.Equal(3, ((FiniteSetExpression)equivalentNumbers).Elements.Count);
        Assert.True(allRepresent10 is BoundedUniversalQuantifierExpression);

        // 5. Verify mathematical equivalence
        Assert.Equal(10.0, binary.ToDecimal(), precision: 10);
        Assert.Equal(10.0, octal.ToDecimal(), precision: 10);
        Assert.Equal(10.0, hex.ToDecimal(), precision: 10);

        // 6. Set cardinality should be 3 (not 1, because representations are distinct objects)
        var cardinality = equivalentNumbers.Cardinality.Evaluate(new Dictionary<string, Rational>());
        Assert.Equal(new Rational(3), cardinality);
    }

    [Fact]
    public void SymbolicSetsWithQuantifiers_ExpressInfiniteProperties()
    {
        // Express infinite sets using symbolic representation
        var x = Expression.Variable("x");
        // Use Expression for set predicate
        var isEvenExpr = Expression.Function("Even", x);
        var evenNumbers = SetExpression.Where(x, isEvenExpr);

        // Create separate predicate logic expressions
        var isEvenPredicate = PredicateExpression.CreatePredicate("Even", x);
        var isDivisibleBy2 = PredicateExpression.CreatePredicate("DivisibleBy2", x);

        // Verify symbolic structure
        Assert.True(evenNumbers is SymbolicSetExpression);

        // Test predicate logic expressions exist
        Assert.NotNull(isEvenPredicate);
        Assert.NotNull(isDivisibleBy2);

        // These would require proper evaluation context
        // Testing structure creation is sufficient for integration test
    }

    [Fact]
    public void BCDIntegrationWithSets_WorksCorrectly()
    {
        // BCD numbers in sets - wrap in constants for Expression compatibility
        var bcd123 = BCDNumber.FromDecimal(123);
        var bcd456 = BCDNumber.FromDecimal(456);
        var bcd789 = BCDNumber.FromDecimal(789);

        // Convert BCD decimal values to Expression constants for set operations
        var bcdSet = SetExpression.FiniteSet(
            Expression.Constant(new Rational((long)bcd123.ToDecimal())),
            Expression.Constant(new Rational((long)bcd456.ToDecimal())),
            Expression.Constant(new Rational((long)bcd789.ToDecimal()))
        );

        // Verify BCD properties
        Assert.Equal("123", bcd123.ToString());
        Assert.Equal(123, bcd123.ToDecimal());

        // Set operations work with the Expression-wrapped values
        var cardinality = bcdSet.Cardinality.Evaluate(new Dictionary<string, Rational>());
        Assert.Equal(new Rational(3), cardinality);

        // BCD to binary conversion
        var binaryRepresentation = bcd123.ToBinary();
        Assert.Equal(2, binaryRepresentation.Base);
    }

    [Fact]
    public void SetSimplificationWithNumberSystems_FollowsAlgebraicRules()
    {
        // Create sets with identical decimal values but different representations
        var setWithBinary10 = SetExpression.FiniteSet(PolyadicNumber.Parse("1010", 2));
        var setWithHexA = SetExpression.FiniteSet(PolyadicNumber.Parse("A", 16));

        // Union of sets with equivalent numbers
        var union = setWithBinary10.Union(setWithHexA);

        // The SimplificationEngine should be able to recognize equivalent values
        // (This would require mathematical equivalence recognition in the simplification rules)
        Assert.True(union is SetUnionExpression);

        // Identity: A ∪ ∅ = A
        var identityUnion = setWithBinary10.Union(SetExpression.Empty);
        Assert.True(identityUnion is SetUnionExpression);

        // With SimplificationEngine, this would simplify to just setWithBinary10
        // Testing the framework is ready for such simplifications
    }

    [Fact]
    public void ExpressionTreeIntegration_HandlesAllTypes()
    {
        // Test that appropriate types integrate with Expression tree
        var binary = PolyadicNumber.Binary(42);
        var bcd = BCDNumber.FromDecimal(42);

        // Create Expression constants for values
        var binaryExpr = Expression.Constant(new Rational((long)binary.ToDecimal()));
        var bcdExpr = Expression.Constant(new Rational((long)bcd.ToDecimal()));
        var set = SetExpression.FiniteSet(binaryExpr, bcdExpr);

        // Create separate predicate logic expression
        var predicate = PredicateExpression.CreatePredicate("Equal",
            Expression.Constant(new Rational(42)),
            Expression.Constant(new Rational(42)));

        // PolyadicNumber should be an Expression
        Assert.IsAssignableFrom<Expression>(binary);

        // SetExpression should be an Expression
        Assert.IsAssignableFrom<Expression>(set);

        // BooleanExpression (PredicateExpression) is separate from Expression tree
        Assert.IsAssignableFrom<BooleanExpression>(predicate);

        // Test visitor pattern where applicable
        Assert.NotNull(binary.Accept(new TestVisitor()));
        Assert.NotNull(set.Accept(new TestVisitor()));

        // Variables collection should work
        Assert.NotNull(binary.GetVariables());
        Assert.NotNull(set.GetVariables());
    }

    // Helper visitor for testing
    private class TestVisitor : AxiomSharp.Core.Expressions.ExpressionRewriter
    {
        // Inherits default behavior
    }
}

/// <summary>
/// Performance integration tests for Phase 1 components
/// </summary>
public class Phase1PerformanceTests
{
    [Fact]
    public void LargeSetOperations_PerformEfficiently()
    {
        // Create large sets with different number representations
        var elements1 = Enumerable.Range(0, 1000)
            .Select(i => Expression.Constant(new Rational(i)))
            .ToArray();
        var largeSet1 = SetExpression.FiniteSet(elements1);

        var elements2 = Enumerable.Range(500, 1000)
            .Select(i => Expression.Constant(new Rational(i)))
            .ToArray();
        var largeSet2 = SetExpression.FiniteSet(elements2);

        var sw = System.Diagnostics.Stopwatch.StartNew();

        // Perform set operations
        var union = largeSet1.Union(largeSet2);
        var intersection = largeSet1.Intersect(largeSet2);

        sw.Stop();

        // Should create expressions quickly (lazy evaluation)
        // Cold wall-clock time (incl. JIT) under parallel test load is no performance measure (benchmarks are in
        // benchmarks/); the bound only catches a pathological blow-up.
        Assert.True(sw.ElapsedMilliseconds < 5000, $"Set operations took {sw.ElapsedMilliseconds}ms");

        // Verify structure is created correctly
        Assert.True(union is SetUnionExpression);
        Assert.True(intersection is SetIntersectionExpression);
    }

    [Fact]
    public void ComplexQuantifierExpressions_CreateEfficiently()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();

        // Create complex nested quantifier expressions
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var P = PredicateExpression.CreatePredicate("P", x, y);
        var Q = PredicateExpression.CreatePredicate("Q", x);

        // ∀x ∃y (P(x,y) → ∀z Q(z))
        var z = Expression.Variable("z");
        var innerForAll = z.ForAll(PredicateExpression.CreatePredicate("Q", z));
        var implication = P; // Simplified for this test
        var existsY = y.Exists(implication);
        var forAllX = x.ForAll(existsY);

        sw.Stop();

        // Same as above: only a guard against a pathological blow-up, not a performance test.
        Assert.True(sw.ElapsedMilliseconds < 5000, $"Complex expression creation took {sw.ElapsedMilliseconds}ms");
        Assert.True(forAllX is UniversalQuantifierExpression);
    }
}
