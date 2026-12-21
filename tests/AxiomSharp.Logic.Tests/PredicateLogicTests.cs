using AxiomSharp.Core.Expressions;
using AxiomSharp.Logic;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Logic.Tests;

/// <summary>
/// Tests for predicate logic, quantifiers, and first-order logic
/// Based on first-order predicate logic principles
/// </summary>
public class PredicateLogicTests
{
    [Fact]
    public void UnaryPredicateExpression_Creation_HasCorrectProperties()
    {
        // Arrange
        var x = Expression.Variable("x");
        var predicate = PredicateExpression.CreatePredicate("P", x);

        // Act & Assert
        predicate.Should().BeOfType<UnaryPredicateExpression>();
        predicate.ToString().Should().Contain("P");
        predicate.ToString().Should().Contain("x");
    }

    [Fact]
    public void NaryPredicateExpression_Creation_HasCorrectProperties()
    {
        // Arrange
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var predicate = PredicateExpression.CreatePredicate("R", x, y);

        // Act & Assert
        predicate.Should().BeOfType<NaryPredicateExpression>();
        predicate.ToString().Should().Contain("R");
        predicate.ToString().Should().Contain("x");
        predicate.ToString().Should().Contain("y");
    }

    [Fact]
    public void FiniteDomain_Creation_ContainsAllElements()
    {
        // Arrange
        var elements = new[] { 1, 2, 3 };
        var domain = new FiniteDomain<int>(elements);

        // Act & Assert
        domain.Elements.Should().HaveCount(3);
        domain.Elements.Should().Contain(1);
        domain.Elements.Should().Contain(2);
        domain.Elements.Should().Contain(3);
    }

    [Fact]
    public void UniversalQuantifierExpression_Creation_HasCorrectProperties()
    {
        // Arrange: ∀x P(x)
        var x = Expression.Variable("x");
        var predicate = PredicateExpression.CreatePredicate("P", x);
        var universal = PredicateExpression.ForAll(x, predicate);

        // Act & Assert
        universal.Should().BeOfType<UniversalQuantifierExpression>();
        var universalQuantifier = (UniversalQuantifierExpression)universal;
        universalQuantifier.BoundVariable.Should().Be(x);
        universalQuantifier.Predicate.Should().Be(predicate);
    }

    [Fact]
    public void ExistentialQuantifierExpression_Creation_HasCorrectProperties()
    {
        // Arrange: ∃x P(x)
        var x = Expression.Variable("x");
        var predicate = PredicateExpression.CreatePredicate("P", x);
        var existential = PredicateExpression.Exists(x, predicate);

        // Act & Assert
        existential.Should().BeOfType<ExistentialQuantifierExpression>();
        var existentialQuantifier = (ExistentialQuantifierExpression)existential;
        existentialQuantifier.BoundVariable.Should().Be(x);
        existentialQuantifier.Predicate.Should().Be(predicate);
    }

    [Fact]
    public void BoundedUniversalQuantifier_Creation_HasCorrectProperties()
    {
        // Arrange: ∀x ∈ D P(x)
        var x = Expression.Variable("x");
        var predicate = PredicateExpression.CreatePredicate("P", x);
        var domain = Expression.Variable("D");
        var bounded = PredicateExpression.ForAllIn(x, domain, predicate);

        // Act & Assert
        bounded.Should().BeOfType<BoundedUniversalQuantifierExpression>();
        var boundedQuantifier = (BoundedUniversalQuantifierExpression)bounded;
        boundedQuantifier.BoundVariable.Should().Be(x);
        boundedQuantifier.Domain.Should().Be(domain);
        boundedQuantifier.Predicate.Should().Be(predicate);
    }

    [Fact]
    public void BoundedExistentialQuantifier_Creation_HasCorrectProperties()
    {
        // Arrange: ∃x ∈ D P(x)
        var x = Expression.Variable("x");
        var predicate = PredicateExpression.CreatePredicate("P", x);
        var domain = Expression.Variable("D");
        var bounded = PredicateExpression.ExistsIn(x, domain, predicate);

        // Act & Assert
        bounded.Should().BeOfType<BoundedExistentialQuantifierExpression>();
        var boundedQuantifier = (BoundedExistentialQuantifierExpression)bounded;
        boundedQuantifier.BoundVariable.Should().Be(x);
        boundedQuantifier.Domain.Should().Be(domain);
        boundedQuantifier.Predicate.Should().Be(predicate);
    }

    [Fact]
    public void QuantifierEvaluator_EvaluateForAll_WithAlwaysTruePredicate_ReturnsTrue()
    {
        // Arrange: ∀x ∈ {1,2,3} P(x) where P is always true
        var domain = new FiniteDomain<int>(new[] { 1, 2, 3 });
        domain.AddPredicate("P", (int x) => true); // Always true predicate

        // Act
        var result = QuantifierEvaluator.EvaluateForAll(domain, "P");

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void QuantifierEvaluator_EvaluateForAll_WithAlwaysFalsePredicate_ReturnsFalse()
    {
        // Arrange: ∀x ∈ {1,2,3} P(x) where P is always false
        var domain = new FiniteDomain<int>(new[] { 1, 2, 3 });
        domain.AddPredicate("P", (int x) => false); // Always false predicate

        // Act
        var result = QuantifierEvaluator.EvaluateForAll(domain, "P");

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void QuantifierEvaluator_EvaluateExists_WithSometimesTruePredicate_ReturnsTrue()
    {
        // Arrange: ∃x ∈ {1,2,3} P(x) where P(2) is true
        var domain = new FiniteDomain<int>(new[] { 1, 2, 3 });
        domain.AddPredicate("P", (int x) => x == 2); // True only for 2

        // Act
        var result = QuantifierEvaluator.EvaluateExists(domain, "P");

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void QuantifierEvaluator_EvaluateExists_WithAlwaysFalsePredicate_ReturnsFalse()
    {
        // Arrange: ∃x ∈ {1,2,3} P(x) where P is always false
        var domain = new FiniteDomain<int>(new[] { 1, 2, 3 });
        domain.AddPredicate("P", (int x) => false); // Always false predicate

        // Act
        var result = QuantifierEvaluator.EvaluateExists(domain, "P");

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void PredicateLogicExtensions_ForAll_CreatesUniversalQuantifier()
    {
        // Arrange
        var x = Expression.Variable("x");
        var predicate = PredicateExpression.CreatePredicate("P", x);

        // Act
        var universal = x.ForAll(predicate);

        // Assert
        universal.Should().BeOfType<UniversalQuantifierExpression>();
    }

    [Fact]
    public void PredicateLogicExtensions_Exists_CreatesExistentialQuantifier()
    {
        // Arrange
        var x = Expression.Variable("x");
        var predicate = PredicateExpression.CreatePredicate("P", x);

        // Act
        var existential = x.Exists(predicate);

        // Assert
        existential.Should().BeOfType<ExistentialQuantifierExpression>();
    }

    [Fact]
    public void UniversalQuantifierExpression_GetVariables_RemovesBoundVariable()
    {
        // Arrange: ∀x P(x, y) - x is bound, y is free
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var predicate = PredicateExpression.CreatePredicate("P", x, y);
        var quantified = PredicateExpression.ForAll(x, predicate);

        // Act
        var freeVars = quantified.GetVariables();

        // Assert
        freeVars.Should().Contain("y");
        freeVars.Should().NotContain("x"); // x is bound by the quantifier
    }

    [Fact]
    public void ExistentialQuantifierExpression_GetVariables_RemovesBoundVariable()
    {
        // Arrange: ∃x P(x, y) - x is bound, y is free
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var predicate = PredicateExpression.CreatePredicate("P", x, y);
        var quantified = PredicateExpression.Exists(x, predicate);

        // Act
        var freeVars = quantified.GetVariables();

        // Assert
        freeVars.Should().Contain("y");
        freeVars.Should().NotContain("x"); // x is bound by the quantifier
    }

    [Fact]
    public void ComplexPredicateExpression_NestedQuantifiers_HasCorrectStructure()
    {
        // Arrange: ∀x ∃y P(x, y)
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var predicate = PredicateExpression.CreatePredicate("P", x, y);
        var existential = PredicateExpression.Exists(y, predicate);
        var universal = PredicateExpression.ForAll(x, existential);

        // Act & Assert
        universal.Should().BeOfType<UniversalQuantifierExpression>();
        var universalQuantifier = (UniversalQuantifierExpression)universal;
        universalQuantifier.BoundVariable.Should().Be(x);
        universalQuantifier.Predicate.Should().BeOfType<ExistentialQuantifierExpression>();

        var innerExistential = (ExistentialQuantifierExpression)universalQuantifier.Predicate;
        innerExistential.BoundVariable.Should().Be(y);
        innerExistential.Predicate.Should().BeOfType<NaryPredicateExpression>();
    }

    [Fact]
    public void FiniteDomain_AddPredicate_AllowsPredicateEvaluation()
    {
        // Arrange
        var domain = new FiniteDomain<int>(new[] { 1, 2, 3, 4, 5 });
        domain.AddPredicate("IsEven", (int x) => x % 2 == 0);

        // Act & Assert
        domain.EvaluatePredicate("IsEven", 2).Should().BeTrue();
        domain.EvaluatePredicate("IsEven", 3).Should().BeFalse();
        domain.EvaluatePredicate("IsEven", 4).Should().BeTrue();
    }

    [Fact]
    public void UniversalQuantifierExpression_Evaluate_ThrowsInvalidOperationException()
    {
        // Arrange: ∀x P(x) cannot be evaluated without domain specification
        var x = Expression.Variable("x");
        var predicate = PredicateExpression.CreatePredicate("P", x);
        var universal = PredicateExpression.ForAll(x, predicate);
        var variables = new Dictionary<string, bool>();

        // Act & Assert
        universal.Invoking(u => u.Evaluate(variables))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*without domain specification*");
    }
}
