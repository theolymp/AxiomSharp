using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class DerivativeTests
{
    [Fact]
    public void Derivative_OfConstant_ShouldBeZero()
    {
        // Arrange
        var constant = Expression.Constant(new Rational(5));
        var x = new VariableExpression("x");

        // Act
        var derivative = DifferentialCalculus.Differentiate(constant, x);

        // Assert
        derivative.Should().BeOfType<ConstantExpression>();
        var result = derivative.Evaluate(new Dictionary<string, Rational>());
        result.Should().Be(Rational.Zero);
    }

    [Fact]
    public void Derivative_OfVariable_ShouldBeOne()
    {
        // Arrange
        var x = new VariableExpression("x");

        // Act
        var derivative = DifferentialCalculus.Differentiate(x, x);

        // Assert
        derivative.Should().BeOfType<ConstantExpression>();
        var result = derivative.Evaluate(new Dictionary<string, Rational> { ["x"] = new Rational(2) });
        result.Should().Be(Rational.One);
    }

    [Fact]
    public void Derivative_OfPower_ShouldFollowPowerRule()
    {
        // Arrange
        var x = new VariableExpression("x");
        var power = Expression.Pow(x, Expression.Constant(new Rational(3))); // x^3

        // Act
        var derivative = DifferentialCalculus.Differentiate(power, x); // Should be 3x^2

        // Assert
        var variables = new Dictionary<string, Rational> { ["x"] = new Rational(2) };
        var result = derivative.Evaluate(variables);
        result.Should().Be(new Rational(12)); // 3 * 2^2 = 12
    }

    [Fact]
    public void Derivative_OfSum_ShouldBeSumOfDerivatives()
    {
        // Arrange
        var x = new VariableExpression("x");
        var sum = x + Expression.Pow(x, Expression.Constant(new Rational(2))); // x + x^2

        // Act
        var derivative = DifferentialCalculus.Differentiate(sum, x); // Should be 1 + 2x

        // Assert
        var variables = new Dictionary<string, Rational> { ["x"] = new Rational(3) };
        var result = derivative.Evaluate(variables);
        result.Should().Be(new Rational(7)); // 1 + 2*3 = 7
    }

    [Fact]
    public void Derivative_OfProduct_ShouldFollowProductRule()
    {
        // Arrange
        var x = new VariableExpression("x");
        var product = x * Expression.Pow(x, Expression.Constant(new Rational(2))); // x * x^2 = x^3

        // Act
        var derivative = DifferentialCalculus.Differentiate(product, x); // Should be 3x^2

        // Assert
        var variables = new Dictionary<string, Rational> { ["x"] = new Rational(2) };
        var result = derivative.Evaluate(variables);
        result.Should().Be(new Rational(12)); // 3 * 2^2 = 12
    }

    [Fact]
    public void Derivative_OfQuotient_ShouldFollowQuotientRule()
    {
        // Arrange
        var x = new VariableExpression("x");
        var numerator = Expression.Pow(x, Expression.Constant(new Rational(2))); // x^2
        var denominator = x + Expression.Constant(Rational.One); // x + 1
        var quotient = numerator / denominator;

        // Act
        var derivative = DifferentialCalculus.Differentiate(quotient, x);
        // Should be (2x(x+1) - x^2)/(x+1)^2 = (x^2 + 2x)/(x+1)^2

        // Assert
        var variables = new Dictionary<string, Rational> { ["x"] = new Rational(2) };
        var result = derivative.Evaluate(variables);
        result.Should().Be(new Rational(8, 9)); // (4 + 4)/9 = 8/9
    }

    [Fact]
    public void SecondDerivative_ShouldBeComputedCorrectly()
    {
        // Arrange
        var x = new VariableExpression("x");
        var function = Expression.Pow(x, Expression.Constant(new Rational(3))); // x^3

        // Act
        var secondDerivative = DifferentialCalculus.Differentiate(function, x, 2); // Should be 6x

        // Assert
        var variables = new Dictionary<string, Rational> { ["x"] = new Rational(2) };
        var result = secondDerivative.Evaluate(variables);
        result.Should().Be(new Rational(12)); // 6 * 2 = 12
    }

    [Fact]
    public void PartialDerivative_ShouldWorkForMultivariableFunctions()
    {
        // Arrange
        var x = new VariableExpression("x");
        var y = new VariableExpression("y");
        var function = x * x + y * y; // x^2 + y^2

        // Act
        var partialX = DifferentialCalculus.PartialDerivative(function, x); // Should be 2x
        var partialY = DifferentialCalculus.PartialDerivative(function, y); // Should be 2y

        // Assert
        var variables = new Dictionary<string, Rational>
        {
            ["x"] = new Rational(3),
            ["y"] = new Rational(4)
        };
        partialX.Evaluate(variables).Should().Be(new Rational(6)); // 2 * 3
        partialY.Evaluate(variables).Should().Be(new Rational(8)); // 2 * 4
    }

    [Fact]
    public void Gradient_ShouldReturnVectorOfPartialDerivatives()
    {
        // Arrange
        var x = new VariableExpression("x");
        var y = new VariableExpression("y");
        var function = x * x + y * y; // x^2 + y^2

        // Act
        var gradient = DifferentialCalculus.Gradient(function, x, y);

        // Assert
        gradient.Should().HaveCount(2);
        var variables = new Dictionary<string, Rational>
        {
            ["x"] = new Rational(3),
            ["y"] = new Rational(4)
        };
        gradient[0].Evaluate(variables).Should().Be(new Rational(6)); // ∂f/∂x = 2x = 6
        gradient[1].Evaluate(variables).Should().Be(new Rational(8)); // ∂f/∂y = 2y = 8
    }
}
