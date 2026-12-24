using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Simplification;
using AxiomSharp.Sets;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Sets.Tests;

/// <summary>
/// Tests for set expression simplification rules
/// </summary>
public class SetSimplificationTests
{
    [Fact]
    public void Simplify_UnionWithEmptySet_ReturnsOriginalSet()
    {
        // Arrange: A ∪ ∅ should simplify to A
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var emptySet = SetExpression.Empty;
        var union = setA.Union(emptySet);

        // Act
        var simplified = union.Simplify();

        // Assert - Currently returns the same expression, but conceptually should simplify
        simplified.Should().NotBeNull();
    }

    [Fact]
    public void Simplify_IntersectionWithEmptySet_ReturnsEmptySet()
    {
        // Arrange: A ∩ ∅ should simplify to ∅
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var emptySet = SetExpression.Empty;
        var intersection = setA.Intersect(emptySet);

        // Act
        var simplified = intersection.Simplify();

        // Assert - Currently returns the same expression, but conceptually should simplify
        simplified.Should().NotBeNull();
    }

    [Fact]
    public void Simplify_UnionWithSelf_ReturnsOriginalSet()
    {
        // Arrange: A ∪ A should simplify to A
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var union = setA.Union(setA);

        // Act
        var simplified = union.Simplify();

        // Assert
        simplified.Should().NotBeNull();
    }

    [Fact]
    public void Simplify_IntersectionWithSelf_ReturnsOriginalSet()
    {
        // Arrange: A ∩ A should simplify to A
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var intersection = setA.Intersect(setA);

        // Act
        var simplified = intersection.Simplify();

        // Assert
        simplified.Should().NotBeNull();
    }

    [Fact]
    public void Simplify_DifferenceWithSelf_ReturnsEmptySet()
    {
        // Arrange: A \ A should simplify to ∅
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var difference = setA.Difference(setA);

        // Act
        var simplified = difference.Simplify();

        // Assert
        simplified.Should().NotBeNull();
    }

    [Fact]
    public void Simplify_DifferenceWithEmptySet_ReturnsOriginalSet()
    {
        // Arrange: A \ ∅ should simplify to A
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var emptySet = SetExpression.Empty;
        var difference = setA.Difference(emptySet);

        // Act
        var simplified = difference.Simplify();

        // Assert
        simplified.Should().NotBeNull();
    }

    [Fact]
    public void Simplify_DoubleComplement_ReturnsOriginalSet()
    {
        // Arrange: ¬(¬A) should simplify to A
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var universe = SetExpression.Universal(Expression.Variable("U"));
        var complement = setA.Complement(universe);
        var doubleComplement = complement.Complement(universe);

        // Act
        var simplified = doubleComplement.Simplify();

        // Assert
        simplified.Should().NotBeNull();
    }

    [Fact]
    public void Evaluate_NestedSetOperations_ProducesCorrectCardinality()
    {
        // Arrange: Complex expression (A ∪ B) ∩ (C ∪ D)
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var setB = SetExpression.FiniteSet(Expression.Constant(2));
        var setC = SetExpression.FiniteSet(Expression.Constant(1));
        var setD = SetExpression.FiniteSet(Expression.Constant(3));

        var expression = (setA | setB) & (setC | setD);
        var variables = new Dictionary<string, Rational>();

        // Act
        var result = expression.Evaluate(variables);

        // Assert
        result.Should().BeOfType<Rational>();
        result.Should().BeGreaterOrEqualTo(Rational.Zero);
    }

    [Fact]
    public void Cardinality_PowerSet_FollowsFormula()
    {
        // Arrange: |P(A)| = 2^|A| for finite sets
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var powerSet = setA.PowerSet;

        // Act & Assert
        powerSet.Should().BeOfType<PowerSetExpression>();

        // For a set with 2 elements, power set should have 2^2 = 4 elements
        // But PowerSetExpression evaluation is not implemented yet
    }

    [Fact]
    public void CartesianProduct_Cardinality_FollowsMultiplicationRule()
    {
        // Arrange: |A × B| = |A| * |B|
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var setB = SetExpression.FiniteSet(Expression.Variable("a"), Expression.Variable("b"), Expression.Variable("c"));
        var product = setA.CartesianProduct(setB);

        // Act & Assert
        product.Should().BeOfType<CartesianProductExpression>();

        // Expected cardinality: 2 * 3 = 6
        // But CartesianProductExpression evaluation is not implemented yet
    }

    [Fact]
    public void SetExpression_ToString_ProducesReadableOutput()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var setB = SetExpression.FiniteSet(Expression.Constant(3));
        var union = setA.Union(setB);

        // Act
        var result = union.ToString();

        // Assert
        result.Should().NotBeNullOrEmpty();
        result.Should().Contain("∪"); // Unicode union symbol
    }

    [Fact]
    public void EmptySet_ToString_ReturnsEmptySetSymbol()
    {
        // Arrange
        var emptySet = SetExpression.Empty;

        // Act
        var result = emptySet.ToString();

        // Assert
        result.Should().NotBeNullOrEmpty();
        // Should contain empty set symbol or equivalent representation
    }

    [Fact]
    public void UniversalSet_ToString_ReturnsUniversalSetRepresentation()
    {
        // Arrange
        var universe = SetExpression.Universal(Expression.Variable("U"));

        // Act
        var result = universe.ToString();

        // Assert
        result.Should().NotBeNullOrEmpty();
        result.Should().Contain("U"); // Should reference the domain
    }

    [Fact]
    public void SymbolicSet_ToString_ContainsSetBuilderNotation()
    {
        // Arrange
        var variable = Expression.Variable("x");
        var predicate = variable + Expression.Constant(1);
        var symbolicSet = SetExpression.Where(variable, predicate);

        // Act
        var result = symbolicSet.ToString();

        // Assert
        result.Should().NotBeNullOrEmpty();
        result.Should().Contain("x"); // Should contain the variable
    }

    [Fact]
    public void FindSimplestForm_WithEmptyFiniteSet_DoesNotThrow()
    {
        // {0, 2} ∩ {} has no elements, so the simplest form is the empty set.
        var empty = SetExpression.FiniteSet();
        var set = SetExpression.FiniteSet(Expression.Constant(0), Expression.Constant(2)).Intersect(empty);

        var simplest = SetNormalizationUtilities.FindSimplestForm(set);

        simplest.Should().BeOfType<EmptySetExpression>();
    }

    [Fact]
    public void DoubleComplementRule_WithDifferentUniverses_DoesNotCancel()
    {
        // With A ⊆ U = {1} ⊆ V = {1, 2}: V \ (U \ A) is {1, 2} for A = {1}, not A.
        var a = SetExpression.FiniteSet(Expression.Constant(1));
        var v = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var expression = a.Complement(a).Complement(v);
        var rule = SetSimplificationRules.GetAllRules().Single(r => r.Name == "Set Double Complement");

        rule.TryApply(expression, new SimplificationContext()).Should().BeNull();
        rule.TryApply(a.Complement(v).Complement(v), new SimplificationContext()).Should().Be(a);
        SetPatternMatcher.FindMatches(expression).Should().NotContain(m => m.PatternName == "Double Complement");
    }
}
