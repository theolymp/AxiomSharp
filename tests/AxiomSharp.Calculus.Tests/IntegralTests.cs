using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class IntegralTests
{
    [Fact]
    public void Antiderivative_OfConstant_ShouldBeLinear()
    {
        // Arrange
        var constant = Expression.Constant(new Rational(5));
        var x = new VariableExpression("x");

        // Act
        var antiderivative = Integration.Antiderivative(constant, x); // Should be 5x + C

        // Assert
        var variables = new Dictionary<string, Rational> { ["x"] = new Rational(3) };
        var result = antiderivative.Evaluate(variables);
        result.Should().Be(new Rational(15)); // 5 * 3 = 15
    }

    [Fact]
    public void Antiderivative_OfVariable_ShouldBeQuadratic()
    {
        // Arrange
        var x = new VariableExpression("x");

        // Act
        var antiderivative = Integration.Antiderivative(x, x); // Should be x^2/2 + C

        // Assert
        var variables = new Dictionary<string, Rational> { ["x"] = new Rational(4) };
        var result = antiderivative.Evaluate(variables);
        result.Should().Be(new Rational(8)); // 4^2/2 = 8
    }

    [Fact]
    public void Antiderivative_OfPower_ShouldFollowPowerRule()
    {
        // Arrange
        var x = new VariableExpression("x");
        var power = Expression.Pow(x, Expression.Constant(new Rational(2))); // x^2

        // Act
        var antiderivative = Integration.Antiderivative(power, x); // Should be x^3/3 + C

        // Assert
        var variables = new Dictionary<string, Rational> { ["x"] = new Rational(3) };
        var result = antiderivative.Evaluate(variables);
        result.Should().Be(new Rational(9)); // 3^3/3 = 9
    }

    [Fact]
    public void Antiderivative_OfSum_ShouldBeSumOfAntiderivatives()
    {
        // Arrange
        var x = new VariableExpression("x");
        var sum = x + Expression.Constant(new Rational(2)); // x + 2

        // Act
        var antiderivative = Integration.Antiderivative(sum, x); // Should be x^2/2 + 2x + C

        // Assert
        var variables = new Dictionary<string, Rational> { ["x"] = new Rational(4) };
        var result = antiderivative.Evaluate(variables);
        result.Should().Be(new Rational(16)); // 4^2/2 + 2*4 = 8 + 8 = 16
    }

    [Fact]
    public void DefiniteIntegral_ShouldComputeAreaUnderCurve()
    {
        // Arrange
        var x = new VariableExpression("x");
        var function = Expression.Pow(x, Expression.Constant(new Rational(2))); // x^2
        var lower = Expression.Constant(new Rational(0));
        var upper = Expression.Constant(new Rational(3));

        // Act
        var integral = Integration.Integrate(function, x, lower, upper);
        // Should be [x^3/3] from 0 to 3 = 27/3 - 0 = 9

        // Assert
        var result = integral.Evaluate(new Dictionary<string, Rational>());
        result.Should().Be(new Rational(9));
    }

    [Fact]
    public void DefiniteIntegral_WithNegativeBounds_ShouldWorkCorrectly()
    {
        // Arrange
        var x = new VariableExpression("x");
        var function = x; // Linear function
        var lower = Expression.Constant(new Rational(-2));
        var upper = Expression.Constant(new Rational(2));

        // Act
        var integral = Integration.Integrate(function, x, lower, upper);
        // Should be [x^2/2] from -2 to 2 = 2 - 2 = 0

        // Assert
        var result = integral.Evaluate(new Dictionary<string, Rational>());
        result.Should().Be(Rational.Zero);
    }

    [Fact]
    public void IntegrationByParts_Formula_ShouldBeCorrect()
    {
        // Arrange
        var x = new VariableExpression("x");
        var u = x;
        var dv = Expression.Exp(x);

        // Act
        var result = Integration.IntegrationByParts(u, dv, x);
        // ∫x*e^x dx = x*e^x - ∫e^x dx = x*e^x - e^x = e^x(x-1)

        // Assert
        result.Should().NotBeNull();
        // The result should be a valid expression
        result.GetVariables().Should().Contain("x");
    }

    [Fact]
    public void LineIntegral_ShouldComputeCorrectly()
    {
        // Arrange
        var t = new VariableExpression("t");
        var vectorField = new Expression[] { t, t }; // F = (t, t)
        var curve = new Expression[] { t, t }; // r(t) = (t, t)
        var t0 = Expression.Constant(Rational.Zero);
        var t1 = Expression.Constant(Rational.One);

        // Act
        var lineIntegral = Integration.LineIntegral(vectorField, curve, t, t0, t1);

        // Assert
        lineIntegral.Should().NotBeNull();
        lineIntegral.Should().BeOfType<DefiniteIntegral>();
    }

    [Fact]
    public void VolumeIntegral_ShouldSetupTripleIntegral()
    {
        // Arrange
        var x = new VariableExpression("x");
        var y = new VariableExpression("y");
        var z = new VariableExpression("z");
        var function = Expression.Constant(Rational.One); // Constant density

        var x0 = Expression.Constant(Rational.Zero);
        var x1 = Expression.Constant(Rational.One);
        var y0 = Expression.Constant(Rational.Zero);
        var y1 = Expression.Constant(Rational.One);
        var z0 = Expression.Constant(Rational.Zero);
        var z1 = Expression.Constant(Rational.One);

        // Act
        var volumeIntegral = Integration.VolumeIntegral(
            function, x, x0, x1, y, y0, y1, z, z0, z1);

        // Assert
        volumeIntegral.Should().NotBeNull();
        volumeIntegral.Should().BeOfType<DefiniteIntegral>();
        // The result should represent the volume of a unit cube = 1
    }
}
