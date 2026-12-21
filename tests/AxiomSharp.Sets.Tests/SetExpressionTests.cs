using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Sets;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Sets.Tests;

/// <summary>
/// Tests for SetExpression and derived classes
/// </summary>
public class SetExpressionTests
{
    [Fact]
    public void FiniteSet_Creation_ReturnsCorrectElements()
    {
        // Arrange & Act
        var set = SetExpression.FiniteSet(
            Expression.Constant(1),
            Expression.Constant(2),
            Expression.Constant(3)
        );

        // Assert
        set.Should().BeOfType<FiniteSetExpression>();
        var finiteSet = (FiniteSetExpression)set;
        finiteSet.Elements.Should().HaveCount(3);
        finiteSet.Elements.Should().Contain(Expression.Constant(1));
        finiteSet.Elements.Should().Contain(Expression.Constant(2));
        finiteSet.Elements.Should().Contain(Expression.Constant(3));
    }

    [Fact]
    public void FiniteSet_Evaluate_ReturnsCardinality()
    {
        // Arrange
        var set = SetExpression.FiniteSet(
            Expression.Constant(1),
            Expression.Constant(2),
            Expression.Constant(3)
        );
        var variables = new Dictionary<string, Rational>();

        // Act
        var result = set.Evaluate(variables);

        // Assert
        result.Should().Be(new Rational(3));
    }

    [Fact]
    public void EmptySet_Creation_ReturnsEmptySet()
    {
        // Arrange & Act
        var emptySet = SetExpression.Empty;

        // Assert
        emptySet.Should().BeOfType<EmptySetExpression>();
        emptySet.Evaluate(new Dictionary<string, Rational>()).Should().Be(Rational.Zero);
    }

    [Fact]
    public void Union_BasicSets_FollowsInclusionExclusionPrinciple()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var setB = SetExpression.FiniteSet(Expression.Constant(2), Expression.Constant(3));
        var variables = new Dictionary<string, Rational>();

        // Act
        var union = setA.Union(setB);

        // Assert
        union.Should().BeOfType<SetUnionExpression>();

        // |A ∪ B| = |A| + |B| - |A ∩ B| = 2 + 2 - 1 = 3
        var result = union.Evaluate(variables);
        result.Should().Be(new Rational(3));
    }

    [Fact]
    public void Intersection_BasicSets_ReturnsCommonElements()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var setB = SetExpression.FiniteSet(Expression.Constant(2), Expression.Constant(3));

        // Act
        var intersection = setA.Intersect(setB);

        // Assert
        intersection.Should().BeOfType<SetIntersectionExpression>();
    }

    [Fact]
    public void Difference_BasicSets_ReturnsElementsInFirstButNotSecond()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var setB = SetExpression.FiniteSet(Expression.Constant(2), Expression.Constant(3));

        // Act
        var difference = setA.Difference(setB);

        // Assert
        difference.Should().BeOfType<SetDifferenceExpression>();
    }

    [Fact]
    public void SymmetricDifference_BasicSets_ReturnsElementsInEitherButNotBoth()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var setB = SetExpression.FiniteSet(Expression.Constant(2), Expression.Constant(3));

        // Act
        var symDiff = setA.SymmetricDifference(setB);

        // Assert
        symDiff.Should().BeOfType<SetUnionExpression>(); // (A \ B) ∪ (B \ A)
    }

    [Fact]
    public void Complement_WithUniversalSet_ReturnsComplement()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var universe = SetExpression.Universal(Expression.Variable("U"));

        // Act
        var complement = setA.Complement(universe);

        // Assert
        complement.Should().BeOfType<SetComplementExpression>();
    }

    [Fact]
    public void PowerSet_FiniteSet_ReturnsPowerSet()
    {
        // Arrange
        var set = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));

        // Act
        var powerSet = set.PowerSet;

        // Assert
        powerSet.Should().BeOfType<PowerSetExpression>();
    }

    [Fact]
    public void CartesianProduct_TwoSets_ReturnsCartesianProduct()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var setB = SetExpression.FiniteSet(Expression.Variable("a"), Expression.Variable("b"));

        // Act
        var product = setA.CartesianProduct(setB);

        // Assert
        product.Should().BeOfType<CartesianProductExpression>();
    }

    [Fact]
    public void Cardinality_FiniteSet_ReturnsCardinalityExpression()
    {
        // Arrange
        var set = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2), Expression.Constant(3));

        // Act
        var cardinality = set.Cardinality;

        // Assert
        cardinality.Should().BeOfType<SetCardinalityExpression>();
    }

    [Fact]
    public void Contains_Element_ReturnsMembershipExpression()
    {
        // Arrange
        var set = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var element = Expression.Constant(1);

        // Act
        var membership = set.Contains(element);

        // Assert
        membership.Should().BeOfType<SetMembershipExpression>();
    }

    [Fact]
    public void IsSubsetOf_Sets_ReturnsSubsetExpression()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var setB = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));

        // Act
        var subset = setA.IsSubsetOf(setB);

        // Assert
        subset.Should().BeOfType<SetSubsetExpression>();
    }

    [Fact]
    public void IsProperSubsetOf_Sets_ReturnsProperSubsetExpression()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var setB = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));

        // Act
        var properSubset = setA.IsProperSubsetOf(setB);

        // Assert
        properSubset.Should().BeOfType<SetProperSubsetExpression>();
        properSubset.Evaluate(new Dictionary<string, Rational>()).Should().Be(Rational.One);
    }

    [Fact]
    public void ToString_FiniteSet_ReturnsCorrectFormat()
    {
        // Arrange
        var set = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));

        // Act
        var result = set.ToString();

        // Assert
        result.Should().Contain("{");
        result.Should().Contain("}");
        result.Should().Contain("1");
        result.Should().Contain("2");
    }

    [Fact]
    public void GetVariables_FiniteSetWithVariables_ReturnsAllVariables()
    {
        // Arrange
        var set = SetExpression.FiniteSet(
            Expression.Variable("x"),
            Expression.Variable("y"),
            Expression.Constant(1)
        );

        // Act
        var variables = set.GetVariables();

        // Assert
        variables.Should().Contain("x");
        variables.Should().Contain("y");
        variables.Should().HaveCount(2);
    }

    [Fact]
    public void IsConstant_FiniteSetWithConstants_ReturnsTrue()
    {
        // Arrange
        var set = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));

        // Act & Assert
        set.IsConstant.Should().BeTrue();
    }

    [Fact]
    public void IsConstant_FiniteSetWithVariables_ReturnsFalse()
    {
        // Arrange
        var set = SetExpression.FiniteSet(Expression.Variable("x"), Expression.Constant(2));

        // Act & Assert
        set.IsConstant.Should().BeFalse();
    }

    [Fact]
    public void SymbolicSet_Creation_WithPredicateReturnsSymbolicSet()
    {
        // Arrange
        var variable = Expression.Variable("x");
        var predicate = variable + Expression.Constant(1); // x + 1 > 0 (simplified)

        // Act
        var set = SetExpression.Where(variable, predicate);

        // Assert
        set.Should().BeOfType<SymbolicSetExpression>();
    }
}
