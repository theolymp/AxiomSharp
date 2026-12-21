using System.Collections.Immutable;
using AxiomSharp.Logic;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Logic.Tests;

/// <summary>
/// Tests for BooleanExpression and derived classes
/// Based on Boolean algebra and propositional logic
/// </summary>
public class BooleanExpressionTests
{
    [Fact]
    public void BooleanConstant_True_EvaluatesCorrectly()
    {
        // Arrange
        var trueConstant = PropositionalLogic.True;
        var variables = new Dictionary<string, bool>();

        // Act
        var result = trueConstant.Evaluate(variables);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void BooleanConstant_False_EvaluatesCorrectly()
    {
        // Arrange
        var falseConstant = PropositionalLogic.False;
        var variables = new Dictionary<string, bool>();

        // Act
        var result = falseConstant.Evaluate(variables);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void BooleanVariable_WithAssignment_EvaluatesCorrectly()
    {
        // Arrange
        var variable = PropositionalLogic.Variable("p");
        var variables = new Dictionary<string, bool> { ["p"] = true };

        // Act
        var result = variable.Evaluate(variables);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void BooleanVariable_GetVariables_ReturnsVariableName()
    {
        // Arrange
        var variable = PropositionalLogic.Variable("p");

        // Act
        var variables = variable.GetVariables();

        // Assert
        variables.Should().Contain("p");
        variables.Should().HaveCount(1);
    }

    [Fact]
    public void NotExpression_WithTrue_ReturnsFalse()
    {
        // Arrange
        var notTrue = PropositionalLogic.Not(PropositionalLogic.True);
        var variables = new Dictionary<string, bool>();

        // Act
        var result = notTrue.Evaluate(variables);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void NotExpression_WithFalse_ReturnsTrue()
    {
        // Arrange
        var notFalse = PropositionalLogic.Not(PropositionalLogic.False);
        var variables = new Dictionary<string, bool>();

        // Act
        var result = notFalse.Evaluate(variables);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void AndExpression_TrueAndTrue_ReturnsTrue()
    {
        // Arrange
        var andExpr = PropositionalLogic.And(PropositionalLogic.True, PropositionalLogic.True);
        var variables = new Dictionary<string, bool>();

        // Act
        var result = andExpr.Evaluate(variables);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void AndExpression_TrueAndFalse_ReturnsFalse()
    {
        // Arrange
        var andExpr = PropositionalLogic.And(PropositionalLogic.True, PropositionalLogic.False);
        var variables = new Dictionary<string, bool>();

        // Act
        var result = andExpr.Evaluate(variables);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void OrExpression_FalseOrTrue_ReturnsTrue()
    {
        // Arrange
        var orExpr = PropositionalLogic.Or(PropositionalLogic.False, PropositionalLogic.True);
        var variables = new Dictionary<string, bool>();

        // Act
        var result = orExpr.Evaluate(variables);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void OrExpression_FalseOrFalse_ReturnsFalse()
    {
        // Arrange
        var orExpr = PropositionalLogic.Or(PropositionalLogic.False, PropositionalLogic.False);
        var variables = new Dictionary<string, bool>();

        // Act
        var result = orExpr.Evaluate(variables);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void XorExpression_TrueXorFalse_ReturnsTrue()
    {
        // Arrange
        var xorExpr = PropositionalLogic.Xor(PropositionalLogic.True, PropositionalLogic.False);
        var variables = new Dictionary<string, bool>();

        // Act
        var result = xorExpr.Evaluate(variables);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void XorExpression_TrueXorTrue_ReturnsFalse()
    {
        // Arrange
        var xorExpr = PropositionalLogic.Xor(PropositionalLogic.True, PropositionalLogic.True);
        var variables = new Dictionary<string, bool>();

        // Act
        var result = xorExpr.Evaluate(variables);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void ImpliesExpression_TrueImpliesFalse_ReturnsFalse()
    {
        // Arrange
        var impliesExpr = PropositionalLogic.Implies(PropositionalLogic.True, PropositionalLogic.False);
        var variables = new Dictionary<string, bool>();

        // Act
        var result = impliesExpr.Evaluate(variables);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void ImpliesExpression_FalseImpliesTrue_ReturnsTrue()
    {
        // Arrange
        var impliesExpr = PropositionalLogic.Implies(PropositionalLogic.False, PropositionalLogic.True);
        var variables = new Dictionary<string, bool>();

        // Act
        var result = impliesExpr.Evaluate(variables);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IffExpression_TrueIffTrue_ReturnsTrue()
    {
        // Arrange
        var iffExpr = PropositionalLogic.Iff(PropositionalLogic.True, PropositionalLogic.True);
        var variables = new Dictionary<string, bool>();

        // Act
        var result = iffExpr.Evaluate(variables);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IffExpression_TrueIffFalse_ReturnsFalse()
    {
        // Arrange
        var iffExpr = PropositionalLogic.Iff(PropositionalLogic.True, PropositionalLogic.False);
        var variables = new Dictionary<string, bool>();

        // Act
        var result = iffExpr.Evaluate(variables);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void ComplexExpression_WithVariables_EvaluatesCorrectly()
    {
        // Arrange: (p AND q) OR (NOT p AND r)
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        var expr = PropositionalLogic.Or(
            PropositionalLogic.And(p, q),
            PropositionalLogic.And(PropositionalLogic.Not(p), r)
        );

        var variables = new Dictionary<string, bool>
        {
            ["p"] = false,
            ["q"] = true,
            ["r"] = true
        };

        // Act
        var result = expr.Evaluate(variables);

        // Assert
        result.Should().BeTrue(); // (false AND true) OR (NOT false AND true) = false OR true = true
    }

    [Fact]
    public void GetVariables_ComplexExpression_ReturnsAllVariables()
    {
        // Arrange: (p AND q) OR r
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        var expr = PropositionalLogic.Or(
            PropositionalLogic.And(p, q),
            r
        );

        // Act
        var variables = expr.GetVariables();

        // Assert
        variables.Should().Contain("p");
        variables.Should().Contain("q");
        variables.Should().Contain("r");
        variables.Should().HaveCount(3);
    }

    [Fact]
    public void AndMultiple_ThreeVariables_EvaluatesCorrectly()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        var expr = PropositionalLogic.AndMultiple(p, q, r);
        var variables = new Dictionary<string, bool>
        {
            ["p"] = true,
            ["q"] = true,
            ["r"] = true
        };

        // Act
        var result = expr.Evaluate(variables);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void OrMultiple_ThreeVariables_EvaluatesCorrectly()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        var expr = PropositionalLogic.OrMultiple(p, q, r);
        var variables = new Dictionary<string, bool>
        {
            ["p"] = false,
            ["q"] = false,
            ["r"] = true
        };

        // Act
        var result = expr.Evaluate(variables);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void NandExpression_TrueAndTrue_ReturnsFalse()
    {
        // Arrange
        var nandExpr = PropositionalLogic.Nand(PropositionalLogic.True, PropositionalLogic.True);
        var variables = new Dictionary<string, bool>();

        // Act
        var result = nandExpr.Evaluate(variables);

        // Assert
        result.Should().BeFalse(); // NOT (true AND true) = NOT true = false
    }

    [Fact]
    public void NorExpression_FalseOrFalse_ReturnsTrue()
    {
        // Arrange
        var norExpr = PropositionalLogic.Nor(PropositionalLogic.False, PropositionalLogic.False);
        var variables = new Dictionary<string, bool>();

        // Act
        var result = norExpr.Evaluate(variables);

        // Assert
        result.Should().BeTrue(); // NOT (false OR false) = NOT false = true
    }
}
