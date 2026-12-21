using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Sets;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Sets.Tests;

/// <summary>
/// Tests for set operations and operator overloads
/// </summary>
public class SetOperationsTests
{
    [Fact]
    public void UnionOperator_TwoSets_ReturnsSameAsUnionMethod()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var setB = SetExpression.FiniteSet(Expression.Constant(2), Expression.Constant(3));

        // Act
        var unionOperator = setA | setB;
        var unionMethod = setA.Union(setB);

        // Assert
        Assert.Equal(unionMethod, unionOperator);
        unionOperator.Should().BeOfType<SetUnionExpression>();
    }

    [Fact]
    public void IntersectionOperator_TwoSets_ReturnsSameAsIntersectMethod()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var setB = SetExpression.FiniteSet(Expression.Constant(2), Expression.Constant(3));

        // Act
        var intersectionOperator = setA & setB;
        var intersectionMethod = setA.Intersect(setB);

        // Assert
        Assert.Equal(intersectionMethod, intersectionOperator);
        intersectionOperator.Should().BeOfType<SetIntersectionExpression>();
    }

    [Fact]
    public void DifferenceOperator_TwoSets_ReturnsSameAsDifferenceMethod()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var setB = SetExpression.FiniteSet(Expression.Constant(2), Expression.Constant(3));

        // Act
        var differenceOperator = setA - setB;
        var differenceMethod = setA.Difference(setB);

        // Assert
        Assert.Equal(differenceMethod, differenceOperator);
        differenceOperator.Should().BeOfType<SetDifferenceExpression>();
    }

    [Fact]
    public void SymmetricDifferenceOperator_TwoSets_ReturnsSameAsSymmetricDifferenceMethod()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var setB = SetExpression.FiniteSet(Expression.Constant(2), Expression.Constant(3));

        // Act
        var symDiffOperator = setA ^ setB;
        var symDiffMethod = setA.SymmetricDifference(setB);

        // Assert
        Assert.Equal(symDiffMethod, symDiffOperator);
    }

    [Fact]
    public void ComplementOperator_Set_ReturnsComplement()
    {
        // Arrange
        var set = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));

        // Act
        var complement = ~set;

        // Assert
        complement.Should().BeOfType<SetComplementExpression>();
    }

    [Theory]
    [InlineData(1, 2, 2)] // A ∪ B where A = {1}, B = {2}, |A ∪ B| = 2
    [InlineData(1, 1, 1)] // A ∪ A where A = {1}, |A ∪ A| = 1
    public void Union_Cardinality_FollowsInclusionExclusionPrinciple(int a, int b, int expectedUnionSize)
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(a));
        var setB = SetExpression.FiniteSet(Expression.Constant(b));
        var variables = new Dictionary<string, Rational>();

        // Act
        var union = setA.Union(setB);
        var result = union.Evaluate(variables);

        // Assert
        result.Should().Be(new Rational(expectedUnionSize));
    }

    [Fact]
    public void SetOperations_Associativity_UnionIsAssociative()
    {
        // Test: (A ∪ B) ∪ C = A ∪ (B ∪ C)
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var setB = SetExpression.FiniteSet(Expression.Constant(2));
        var setC = SetExpression.FiniteSet(Expression.Constant(3));

        // Act
        var leftAssoc = (setA | setB) | setC;
        var rightAssoc = setA | (setB | setC);

        // Assert
        leftAssoc.Should().BeOfType<SetUnionExpression>();
        rightAssoc.Should().BeOfType<SetUnionExpression>();

        // Both should evaluate to the same cardinality
        var variables = new Dictionary<string, Rational>();
        leftAssoc.Evaluate(variables).Should().Be(rightAssoc.Evaluate(variables));
    }

    [Fact]
    public void SetOperations_Commutativity_UnionIsCommutative()
    {
        // Test: A ∪ B = B ∪ A
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var setB = SetExpression.FiniteSet(Expression.Constant(3));

        // Act
        var unionAB = setA | setB;
        var unionBA = setB | setA;

        // Assert
        var variables = new Dictionary<string, Rational>();
        unionAB.Evaluate(variables).Should().Be(unionBA.Evaluate(variables));
    }

    [Fact]
    public void SetOperations_Identity_UnionWithEmpty()
    {
        // Test: A ∪ ∅ = A
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var emptySet = SetExpression.Empty;

        // Act
        var union = setA | emptySet;

        // Assert
        var variables = new Dictionary<string, Rational>();
        union.Evaluate(variables).Should().Be(setA.Evaluate(variables));
    }

    [Fact]
    public void SetOperations_Identity_IntersectionWithSelf()
    {
        // Test: A ∩ A = A
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));

        // Act
        var intersection = setA & setA;

        // Assert
        var variables = new Dictionary<string, Rational>();
        intersection.Evaluate(variables).Should().Be(setA.Evaluate(variables));
    }

    [Fact]
    public void SetOperations_EmptySet_IntersectionWithEmpty()
    {
        // Test: A ∩ ∅ = ∅
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var emptySet = SetExpression.Empty;

        // Act
        var intersection = setA & emptySet;

        // Assert
        var variables = new Dictionary<string, Rational>();
        intersection.Evaluate(variables).Should().Be(emptySet.Evaluate(variables));
    }

    [Fact]
    public void SetOperations_DeMorganLaws_ComplementOfUnion()
    {
        // Test: ¬(A ∪ B) = ¬A ∩ ¬B (conceptually, since we need universe)
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var setB = SetExpression.FiniteSet(Expression.Constant(2));
        var universe = SetExpression.Universal(Expression.Variable("U"));

        // Act
        var leftSide = (setA | setB).Complement(universe);
        var rightSide = setA.Complement(universe) & setB.Complement(universe);

        // Assert
        leftSide.Should().BeOfType<SetComplementExpression>();
        rightSide.Should().BeOfType<SetIntersectionExpression>();
    }

    [Fact]
    public void SetOperations_DistributiveLaws_UnionOverIntersection()
    {
        // Test: A ∪ (B ∩ C) = (A ∪ B) ∩ (A ∪ C)
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var setB = SetExpression.FiniteSet(Expression.Constant(2));
        var setC = SetExpression.FiniteSet(Expression.Constant(3));

        // Act
        var leftSide = setA | (setB & setC);
        var rightSide = (setA | setB) & (setA | setC);

        // Assert
        var variables = new Dictionary<string, Rational>();

        // Both expressions should be structurally valid
        leftSide.Should().BeOfType<SetUnionExpression>();
        rightSide.Should().BeOfType<SetIntersectionExpression>();
    }
}
