using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Unit tests for Integral Tables implementation
/// </summary>
public class IntegralTablesTests
{
    [Fact]
    public void LookupIntegral_Constant_ReturnsLinearFunction()
    {
        // Arrange - ∫5 dx = 5x + C
        var constant = Expression.Constant(new Rational(5));
        var variable = "x";

        // Act
        var result = IntegralTables.LookupIntegral(constant, variable);

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("Constant integration", result.Description);
        Assert.NotNull(result.Integral);

        // Result should be 5x
        Assert.IsType<MultiplyExpression>(result.Integral);
        var multiply = (MultiplyExpression)result.Integral;
        Assert.Contains(constant, multiply.Operands);
        Assert.Contains(Expression.Variable(variable), multiply.Operands);
    }

    [Fact]
    public void LookupIntegral_SimpleVariable_ReturnsPowerRule()
    {
        // Arrange - ∫x dx = x²/2 + C
        var variable = Expression.Variable("x");

        // Act
        var result = IntegralTables.LookupIntegral(variable, "x");

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("Power rule", result.Description);
        Assert.NotNull(result.Integral);

        // Result should be x²/2, represented as a quotient
        Assert.IsType<DivideExpression>(result.Integral);
    }

    [Fact]
    public void LookupIntegral_PowerFunction_ReturnsPowerRule()
    {
        // Arrange - ∫x³ dx = x⁴/4 + C
        var x = Expression.Variable("x");
        var power = Expression.Pow(x, Expression.Constant(new Rational(3)));

        // Act
        var result = IntegralTables.LookupIntegral(power, "x");

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("Power rule", result.Description);
        Assert.Contains("n=3", result.Description);
        Assert.NotNull(result.Integral);
    }

    [Fact]
    public void LookupIntegral_ReciprocalFunction_ReturnsLogarithm()
    {
        // Arrange - ∫1/x dx = ln|x| + C
        var x = Expression.Variable("x");
        var reciprocal = Expression.Pow(x, Expression.Constant(new Rational(-1)));

        // Act
        var result = IntegralTables.LookupIntegral(reciprocal, "x");

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("Logarithmic integration", result.Description);
        Assert.NotNull(result.Integral);

        // Result should involve ln and abs functions
        Assert.IsType<FunctionExpression>(result.Integral);
        var func = (FunctionExpression)result.Integral;
        Assert.Equal("ln", func.Name);
    }

    [Fact]
    public void LookupIntegral_ExponentialFunction_ReturnsExponential()
    {
        // Arrange - ∫e^x dx = e^x + C
        var x = Expression.Variable("x");
        var exponential = Expression.Function("exp", x);

        // Act
        var result = IntegralTables.LookupIntegral(exponential, "x");

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("exponential integration", result.Description);
        Assert.NotNull(result.Integral);

        // Result should be e^x
        Assert.IsType<FunctionExpression>(result.Integral);
        var func = (FunctionExpression)result.Integral;
        Assert.Equal("exp", func.Name);
    }

    [Theory]
    [InlineData("sin", "cos", true)] // ∫sin(x) dx = -cos(x)
    [InlineData("cos", "sin", false)] // ∫cos(x) dx = sin(x)
    [InlineData("tan", "ln", true)] // ∫tan(x) dx = -ln|cos(x)|
    public void LookupIntegral_TrigonometricFunctions_ReturnsCorrectIntegrals(
        string functionName, string expectedFunction, bool hasNegation)
    {
        // Arrange
        var x = Expression.Variable("x");
        var trigFunction = Expression.Function(functionName, x);

        // Act
        var result = IntegralTables.LookupIntegral(trigFunction, "x");

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("integration", result.Description, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(result.Integral);
        Assert.Contains(expectedFunction, result.Integral!.ToString());
    }

    [Theory]
    [InlineData("sinh", "cosh")]
    [InlineData("cosh", "sinh")]
    [InlineData("tanh", "ln")]
    public void LookupIntegral_HyperbolicFunctions_ReturnsCorrectIntegrals(
        string functionName, string expectedFunction)
    {
        // Arrange
        var x = Expression.Variable("x");
        var hyperbolicFunction = Expression.Function(functionName, x);

        // Act
        var result = IntegralTables.LookupIntegral(hyperbolicFunction, "x");

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("integration", result.Description, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(result.Integral);
        Assert.Contains(expectedFunction, result.Integral!.ToString());
    }

    [Theory]
    [InlineData("arcsin")]
    [InlineData("arccos")]
    [InlineData("arctan")]
    public void LookupIntegral_InverseTrigonometricFunctions_ReturnsIntegrationByParts(
        string functionName)
    {
        // Arrange
        var x = Expression.Variable("x");
        var inverseFunction = Expression.Function(functionName, x);

        // Act
        var result = IntegralTables.LookupIntegral(inverseFunction, "x");

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("by parts", result.Description, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(result.Integral);

        // Should have domain conditions for arcsin and arccos
        if (functionName == "arcsin" || functionName == "arccos")
        {
            Assert.NotNull(result.Conditions);
            Assert.NotEmpty(result.Conditions);
        }
    }

    [Fact]
    public void LookupIntegral_LogarithmicFunction_ReturnsIntegrationByParts()
    {
        // Arrange - ∫ln(x) dx = x·ln(x) - x + C
        var x = Expression.Variable("x");
        var logarithm = Expression.Function("ln", x);

        // Act
        var result = IntegralTables.LookupIntegral(logarithm, "x");

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("Integration by parts", result.Description);
        Assert.NotNull(result.Integral);
        Assert.NotNull(result.Conditions);
        Assert.NotEmpty(result.Conditions);
    }

    [Fact]
    public void LookupIntegral_ProductXLnX_ReturnsCorrectIntegral()
    {
        // Arrange - ∫x·ln(x) dx = (x²/2)·ln(x) - x²/4 + C
        var x = Expression.Variable("x");
        var ln = Expression.Function("ln", x);
        var product = x * ln;

        // Act
        var result = IntegralTables.LookupIntegral(product, "x");

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("Integration by parts", result.Description);
        Assert.NotNull(result.Integral);
    }

    [Fact]
    public void LookupIntegral_Sin2_ReturnsTrigonometricIdentityIntegral()
    {
        // Arrange - ∫sin²(x) dx = x/2 - sin(2x)/4 + C
        var x = Expression.Variable("x");
        var sin = Expression.Function("sin", x);
        var sin2 = Expression.Pow(sin, Expression.Constant(new Rational(2)));

        // Act
        var result = IntegralTables.LookupIntegral(sin2, "x");

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("Sin squared", result.Description);
        Assert.NotNull(result.Integral);
    }

    [Fact]
    public void LookupIntegral_Cos2_ReturnsTrigonometricIdentityIntegral()
    {
        // Arrange - ∫cos²(x) dx = x/2 + sin(2x)/4 + C
        var x = Expression.Variable("x");
        var cos = Expression.Function("cos", x);
        var cos2 = Expression.Pow(cos, Expression.Constant(new Rational(2)));

        // Act
        var result = IntegralTables.LookupIntegral(cos2, "x");

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("Cos squared", result.Description);
        Assert.NotNull(result.Integral);
    }

    [Fact]
    public void LookupIntegral_Sec2_ReturnsTangent()
    {
        // Arrange - ∫sec²(x) dx = tan(x) + C
        var x = Expression.Variable("x");
        var sec = Expression.Function("sec", x);
        var sec2 = Expression.Pow(sec, Expression.Constant(new Rational(2)));

        // Act
        var result = IntegralTables.LookupIntegral(sec2, "x");

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("Sec squared", result.Description);
        Assert.NotNull(result.Integral);

        // Result should be tan(x)
        Assert.IsType<FunctionExpression>(result.Integral);
        var func = (FunctionExpression)result.Integral;
        Assert.Equal("tan", func.Name);
    }

    [Fact]
    public void LookupIntegral_LinearArgument_ReturnsLinearIntegral()
    {
        // Arrange - ∫sin(2x) dx = -cos(2x)/2 + C
        var x = Expression.Variable("x");
        var twoX = Expression.Constant(new Rational(2)) * x;
        var sinTwoX = Expression.Function("sin", twoX);

        // Act
        var result = IntegralTables.LookupIntegral(sinTwoX, "x");

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("Linear argument", result.Description);
        Assert.NotNull(result.Integral);
    }

    [Fact]
    public void LookupIntegral_UnknownFunction_ReturnsNoMatch()
    {
        // Arrange - Some complex function not in tables
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var complex = Expression.Function("sin", x) *
            Expression.Function("exp", Expression.Pow(x, Expression.Constant(new Rational(2))));

        // Act
        var result = IntegralTables.LookupIntegral(complex, "x");

        // Assert
        Assert.False(result.IsExact);
        Assert.Contains("No pattern matched", result.Description);
        Assert.Null(result.Integral);
    }

    [Fact]
    public void LookupIntegral_NullIntegrand_ThrowsException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() =>
            IntegralTables.LookupIntegral(null!, "x"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void LookupIntegral_InvalidVariable_ThrowsException(string variable)
    {
        // Arrange
        var constant = Expression.Constant(new Rational(5));

        // Act & Assert
        Assert.Throws<ArgumentException>(() =>
            IntegralTables.LookupIntegral(constant, variable));
    }

    [Fact]
    public void IntegratePolynomial_ConstantWithRespectToDifferentVariable_ReturnsCorrectIntegral()
    {
        // Arrange - ∫5 dy = 5y + C (constant with respect to y)
        var constant = Expression.Constant(new Rational(5));

        // Act
        var result = IntegralTables.IntegratePolynomial(constant, "y");
        Assert.NotNull(result);

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("Constant integration", result.Description);

        // Result should be 5y
        var multiply = Assert.IsType<MultiplyExpression>(result.Integral);
        Assert.Contains(constant, multiply.Operands);
        Assert.Contains(Expression.Variable("y"), multiply.Operands);
    }

    [Fact]
    public void IntegrateExponential_PowerWithConstantBase_ReturnsCorrectIntegral()
    {
        // Arrange - ∫2^x dx = 2^x/ln(2) + C
        var x = Expression.Variable("x");
        var base2 = Expression.Constant(new Rational(2));
        var power = Expression.Pow(base2, x);

        // Act
        var result = IntegralTables.IntegrateExponential(power, "x");
        Assert.NotNull(result);

        // Assert
        Assert.True(result.IsExact);
        Assert.Contains("General exponential base", result.Description);
        Assert.NotNull(result.Integral);
        Assert.NotNull(result.Conditions);
        Assert.NotEmpty(result.Conditions);
    }

    [Theory]
    [InlineData(0, "x^1/1")]    // ∫x^0 dx = x
    [InlineData(1, "x^2/2")]    // ∫x^1 dx = x²/2
    [InlineData(2, "x^3/3")]    // ∫x^2 dx = x³/3
    [InlineData(-2, "x^-1/-1")] // ∫x^-2 dx = x^-1/(-1)
    public void IntegratePolynomial_PowersOfX_ReturnsCorrectPowerRule(int exponent, string expectedDescription)
    {
        // Arrange
        var x = Expression.Variable("x");
        var power = Expression.Pow(x, Expression.Constant(new Rational(exponent)));

        // Act
        var result = IntegralTables.IntegratePolynomial(power, "x");
        Assert.NotNull(result);

        // Assert
        if (exponent == -1)
        {
            // Special case: should return ln|x|
            Assert.Contains("Logarithmic", result.Description);
        }
        else
        {
            Assert.True(result.IsExact);
            Assert.Contains($"n={exponent}", result.Description);
            Assert.NotNull(result.Integral);
        }
    }
}
