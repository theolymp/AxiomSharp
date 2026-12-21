#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Tests.Core.Expressions;

public class ExpressionTests
{
    [Fact]
    public void ConstantExpression_Evaluate_ReturnsValue()
    {
        // Arrange
        var constant = new ConstantExpression(new Rational(42, 1));
        var variables = new Dictionary<string, Rational>();

        // Act
        var result = constant.Evaluate(variables);

        // Assert
        result.Should().Be(new Rational(42, 1));
    }

    [Fact]
    public void ConstantExpression_GetVariables_ReturnsEmpty()
    {
        // Arrange
        var constant = new ConstantExpression(new Rational(42, 1));

        // Act
        var variables = constant.GetVariables();

        // Assert
        variables.Should().BeEmpty();
    }

    [Fact]
    public void ConstantExpression_IsConstant_ReturnsTrue()
    {
        // Arrange
        var constant = new ConstantExpression(new Rational(42, 1));

        // Act & Assert
        constant.IsConstant.Should().BeTrue();
    }

    [Fact]
    public void VariableExpression_Evaluate_WithVariable_ReturnsValue()
    {
        // Arrange
        var variable = new VariableExpression("x");
        var variables = new Dictionary<string, Rational> { ["x"] = new Rational(42, 1) };

        // Act
        var result = variable.Evaluate(variables);

        // Assert
        result.Should().Be(new Rational(42, 1));
    }

    [Fact]
    public void VariableExpression_Evaluate_WithoutVariable_ThrowsException()
    {
        // Arrange
        var variable = new VariableExpression("x");
        var variables = new Dictionary<string, Rational>();

        // Act & Assert
        var action = () => variable.Evaluate(variables);
        action.Should().Throw<ArgumentException>()
            .WithMessage("Variable 'x' not found in the provided variables.");
    }

    [Fact]
    public void VariableExpression_GetVariables_ReturnsVariableName()
    {
        // Arrange
        var variable = new VariableExpression("x");

        // Act
        var variables = variable.GetVariables();

        // Assert
        variables.Should().ContainSingle().Which.Should().Be("x");
    }

    [Fact]
    public void VariableExpression_IsConstant_ReturnsFalse()
    {
        // Arrange
        var variable = new VariableExpression("x");

        // Act & Assert
        variable.IsConstant.Should().BeFalse();
    }

    [Fact]
    public void AddExpression_Evaluate_ReturnsSum()
    {
        // Arrange
        var left = new ConstantExpression(new Rational(3, 1));
        var right = new ConstantExpression(new Rational(4, 1));
        var add = new AddExpression(left, right);
        var variables = new Dictionary<string, Rational>();

        // Act
        var result = add.Evaluate(variables);

        // Assert
        result.Should().Be(new Rational(7, 1));
    }

    [Fact]
    public void AddExpression_Simplify_ZeroPlusX_ReturnsX()
    {
        // Arrange
        var zero = new ConstantExpression(Rational.Zero);
        var x = new VariableExpression("x");
        var add = new AddExpression(zero, x);

        // Act
        var simplified = add.Simplify();

        // Assert
        simplified.Should().BeEquivalentTo(x);
    }

    [Fact]
    public void AddExpression_Simplify_XPlusZero_ReturnsX()
    {
        // Arrange
        var x = new VariableExpression("x");
        var zero = new ConstantExpression(Rational.Zero);
        var add = new AddExpression(x, zero);

        // Act
        var simplified = add.Simplify();

        // Assert
        simplified.Should().BeEquivalentTo(x);
    }

    [Fact]
    public void AddExpression_Simplify_ConstantFolding_ReturnsConstant()
    {
        // Arrange
        var left = new ConstantExpression(new Rational(3, 1));
        var right = new ConstantExpression(new Rational(4, 1));
        var add = new AddExpression(left, right);

        // Act
        var simplified = add.Simplify();

        // Assert
        simplified.Should().BeOfType<ConstantExpression>()
            .Which.Value.Should().Be(new Rational(7, 1));
    }

    [Fact]
    public void MultiplyExpression_Simplify_ZeroTimesX_ReturnsZero()
    {
        // Arrange
        var zero = new ConstantExpression(Rational.Zero);
        var x = new VariableExpression("x");
        var multiply = new MultiplyExpression(zero, x);

        // Act
        var simplified = multiply.Simplify();

        // Assert
        simplified.Should().BeOfType<ConstantExpression>()
            .Which.Value.Should().Be(Rational.Zero);
    }

    [Fact]
    public void MultiplyExpression_Simplify_OneTimesX_ReturnsX()
    {
        // Arrange
        var one = new ConstantExpression(Rational.One);
        var x = new VariableExpression("x");
        var multiply = new MultiplyExpression(one, x);

        // Act
        var simplified = multiply.Simplify();

        // Assert
        simplified.Should().BeEquivalentTo(x);
    }

    [Fact]
    public void DivideExpression_Simplify_XDivideOne_ReturnsX()
    {
        // Arrange
        var x = new VariableExpression("x");
        var one = new ConstantExpression(Rational.One);
        var divide = new DivideExpression(x, one);

        // Act
        var simplified = divide.Simplify();

        // Assert
        simplified.Should().BeEquivalentTo(x);
    }

    [Fact]
    public void DivideExpression_Evaluate_DivideByZero_ThrowsException()
    {
        // Arrange
        var x = new ConstantExpression(new Rational(1, 1));
        var zero = new ConstantExpression(Rational.Zero);
        var divide = new DivideExpression(x, zero);
        var variables = new Dictionary<string, Rational>();

        // Act & Assert
        var action = () => divide.Evaluate(variables);
        action.Should().Throw<DivideByZeroException>();
    }

    [Fact]
    public void PowerExpression_Simplify_XPowerZero_ReturnsOne()
    {
        // Arrange
        var x = new VariableExpression("x");
        var zero = new ConstantExpression(Rational.Zero);
        var power = new PowerExpression(x, zero);

        // Act
        var simplified = power.Simplify();

        // Assert
        simplified.Should().BeOfType<ConstantExpression>()
            .Which.Value.Should().Be(Rational.One);
    }

    [Fact]
    public void PowerExpression_Simplify_XPowerOne_ReturnsX()
    {
        // Arrange
        var x = new VariableExpression("x");
        var one = new ConstantExpression(Rational.One);
        var power = new PowerExpression(x, one);

        // Act
        var simplified = power.Simplify();

        // Assert
        simplified.Should().BeEquivalentTo(x);
    }

    [Fact]
    public void NegateExpression_Simplify_DoubleNegation_ReturnsOriginal()
    {
        // Arrange
        var x = new VariableExpression("x");
        var negate1 = new NegateExpression(x);
        var negate2 = new NegateExpression(negate1);

        // Act
        var simplified = negate2.Simplify();

        // Assert
        simplified.Should().BeEquivalentTo(x);
    }

    [Fact]
    public void FunctionExpression_Simplify_LogOne_ReturnsZero()
    {
        // Arrange
        var one = new ConstantExpression(Rational.One);
        var log = new FunctionExpression("log", one);

        // Act
        var simplified = log.Simplify();

        // Assert
        simplified.Should().BeOfType<ConstantExpression>()
            .Which.Value.Should().Be(Rational.Zero);
    }

    [Fact]
    public void FunctionExpression_Simplify_ExpZero_ReturnsOne()
    {
        // Arrange
        var zero = new ConstantExpression(Rational.Zero);
        var exp = new FunctionExpression("exp", zero);

        // Act
        var simplified = exp.Simplify();

        // Assert
        simplified.Should().BeOfType<ConstantExpression>()
            .Which.Value.Should().Be(Rational.One);
    }

    [Fact]
    public void Expression_OperatorOverloads_WorkCorrectly()
    {
        // Arrange
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var three = Expression.Constant(new Rational(3, 1));

        // Act
        var addition = x + y;
        var subtraction = x - y;
        var multiplication = x * three;
        var division = x / three;
        var negation = -x;
        var power = Expression.Pow(x, three);

        // Assert
        addition.Should().BeOfType<AddExpression>();
        subtraction.Should().BeOfType<SubtractExpression>();
        multiplication.Should().BeOfType<MultiplyExpression>();
        division.Should().BeOfType<DivideExpression>();
        negation.Should().BeOfType<NegateExpression>();
        power.Should().BeOfType<PowerExpression>();
    }

    [Fact]
    public void Expression_ImplicitConversion_FromInt_CreatesConstant()
    {
        // Arrange & Act
        Expression expr = 42;

        // Assert
        expr.Should().BeOfType<ConstantExpression>()
            .Which.Value.Should().Be(new Rational(42, 1));
    }

    [Fact]
    public void Expression_ImplicitConversion_FromRational_CreatesConstant()
    {
        // Arrange
        var rational = new Rational(3, 4);

        // Act
        Expression expr = rational;

        // Assert
        expr.Should().BeOfType<ConstantExpression>()
            .Which.Value.Should().Be(rational);
    }

    [Theory]
    [InlineData("3", "3")]
    [InlineData("x", "x")]
    [InlineData("3/4", "3/4")]
    public void Expression_ToString_FormatsCorrectly(string input, string expected)
    {
        // Arrange
        Expression expr = input == "x"
            ? Expression.Variable("x")
            : input == "3/4"
                ? new ConstantExpression(new Rational(3, 4))
                : Expression.Constant(new Rational(int.Parse(input), 1));

        // Act
        var result = expr.ToString("G", null);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void Expression_ComplexExpression_EvaluatesCorrectly()
    {
        // Arrange: (x + 2) * (y - 1) / 3
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var two = Expression.Constant(new Rational(2, 1));
        var one = Expression.Constant(new Rational(1, 1));
        var three = Expression.Constant(new Rational(3, 1));

        var expr = (x + two) * (y - one) / three;
        var variables = new Dictionary<string, Rational>
        {
            ["x"] = new Rational(4, 1),  // x = 4
            ["y"] = new Rational(7, 1)   // y = 7
        };

        // Act: (4 + 2) * (7 - 1) / 3 = 6 * 6 / 3 = 12
        var result = expr.Evaluate(variables);

        // Assert
        result.Should().Be(new Rational(12, 1));
    }

    [Fact]
    public void Expression_GetVariables_GathersAllVariables()
    {
        // Arrange: (x + y) * z
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var z = Expression.Variable("z");
        var expr = (x + y) * z;

        // Act
        var variables = expr.GetVariables();

        // Assert
        variables.Should().HaveCount(3);
        variables.Should().Contain("x");
        variables.Should().Contain("y");
        variables.Should().Contain("z");
    }
}
