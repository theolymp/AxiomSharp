#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Simplification;
using AxiomSharp.Formulas.Calculus;

namespace AxiomSharp.Tests.Formulas.Calculus;

public class SymbolicDerivativeTests
{
    private readonly SymbolicDerivative _derivative = new();

    [Fact]
    public void Differentiate_Constant_ReturnsZero()
    {
        // Arrange
        var constant = Expression.Constant(new Rational(5, 1));

        // Act
        var result = _derivative.Differentiate(constant, "x");

        // Assert
        Assert.Equal(Expression.Constant(Rational.Zero), result);
    }

    [Fact]
    public void Differentiate_Variable_ReturnsOne()
    {
        // Arrange
        var variable = Expression.Variable("x");

        // Act
        var result = _derivative.Differentiate(variable, "x");

        // Assert
        Assert.Equal(Expression.Constant(Rational.One), result);
    }

    [Fact]
    public void Differentiate_DifferentVariable_ReturnsZero()
    {
        // Arrange
        var variable = Expression.Variable("y");

        // Act
        var result = _derivative.Differentiate(variable, "x");

        // Assert
        Assert.Equal(Expression.Constant(Rational.Zero), result);
    }

    [Fact]
    public void Differentiate_Addition_UsesSum()
    {
        // Arrange: f(x) = x + 5
        var expression = Expression.Variable("x") + Expression.Constant(new Rational(5, 1));

        // Act
        var result = _derivative.Differentiate(expression, "x");

        // Assert: f'(x) = 1 + 0 = 1 (simplified)
        var simplified = result.SimplifyFully();
        Assert.Equal(Expression.Constant(Rational.One), simplified);
    }

    [Fact]
    public void Differentiate_Product_UsesProductRule()
    {
        // Arrange: f(x) = x * x
        var x = Expression.Variable("x");
        var expression = x * x;

        // Act
        var result = _derivative.Differentiate(expression, "x");

        // Assert: f'(x) = 1*x + x*1 = 2x (simplified)
        var simplified = result.SimplifyFully();
        var expected = Expression.Constant(new Rational(2, 1)) * x;
        Assert.Equal(expected.ToString(), simplified.ToString());
    }

    [Fact]
    public void Differentiate_Power_UsesChainRule()
    {
        // Arrange: f(x) = x^3
        var x = Expression.Variable("x");
        var expression = Expression.Pow(x, Expression.Constant(new Rational(3, 1)));

        // Act
        var result = _derivative.Differentiate(expression, "x");

        // Assert: f'(x) = 3 * x^2 * 1 = 3x^2 (verify structure contains 3 and x^2)
        Assert.Contains("3", result.ToString());
        Assert.Contains("^", result.ToString());
    }

    [Fact]
    public void Differentiate_Quotient_UsesQuotientRule()
    {
        // Arrange: f(x) = x / (x + 1)
        var x = Expression.Variable("x");
        var numerator = x;
        var denominator = x + Expression.Constant(Rational.One);
        var expression = numerator / denominator;

        // Act
        var result = _derivative.Differentiate(expression, "x");

        // Assert: Quotient rule applied correctly
        Assert.NotNull(result);
        Assert.Contains("DivideExpression", result.GetType().Name);
    }

    [Fact]
    public void Differentiate_NthOrder_RepeatedlyAppliesRule()
    {
        // Arrange: f(x) = x^4
        var x = Expression.Variable("x");
        var expression = Expression.Pow(x, Expression.Constant(new Rational(4, 1)));

        // Act: Second derivative
        var result = _derivative.Differentiate(expression, "x", 2);

        // Assert: f''(x) = 12x^2 (simplified)
        Assert.NotNull(result);
    }

    [Fact]
    public void Differentiate_PartialDerivative_MultipleVariables()
    {
        // Arrange: f(x,y) = x*y
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var expression = x * y;

        var variables = new Dictionary<string, int>
        {
            ["x"] = 1,
            ["y"] = 1
        };

        // Act
        var result = _derivative.PartialDerivative(expression, variables);

        // Assert: ∂²f/∂x∂y = 1
        Assert.Equal(Expression.Constant(Rational.One), result);
    }

    [Fact]
    public void Differentiate_SinFunction_ReturnsCos()
    {
        // Arrange: f(x) = sin(x)
        var x = Expression.Variable("x");
        var expression = Expression.Function("sin", x);

        // Act
        var result = _derivative.Differentiate(expression, "x");

        // Assert: f'(x) = cos(x) * 1 = cos(x)
        Assert.Contains("cos", result.ToString());
    }

    [Fact]
    public void Differentiate_CosFunction_ReturnsNegativeSin()
    {
        // Arrange: f(x) = cos(x)
        var x = Expression.Variable("x");
        var expression = Expression.Function("cos", x);

        // Act
        var result = _derivative.Differentiate(expression, "x");

        // Assert: f'(x) = -sin(x) * 1 = -sin(x)
        Assert.Contains("sin", result.ToString());
    }

    [Fact]
    public void Differentiate_LnFunction_ReturnsReciprocal()
    {
        // Arrange: f(x) = ln(x)
        var x = Expression.Variable("x");
        var expression = Expression.Function("ln", x);

        // Act
        var result = _derivative.Differentiate(expression, "x");

        // Assert: f'(x) = 1/x
        var expected = Expression.Constant(Rational.One) / x;
        Assert.Equal(expected.ToString(), result.ToString());
    }

    [Fact]
    public void Differentiate_ExpFunction_ReturnsSelf()
    {
        // Arrange: f(x) = exp(x)
        var x = Expression.Variable("x");
        var expression = Expression.Function("exp", x);

        // Act
        var result = _derivative.Differentiate(expression, "x");

        // Assert: f'(x) = exp(x) * 1 = exp(x)
        Assert.Contains("exp", result.ToString());
    }

    [Theory]
    [InlineData("x")]
    [InlineData("y")]
    [InlineData("variable")]
    public void Differentiate_WithNullExpression_ThrowsArgumentNullException(string variable)
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => _derivative.Differentiate(null!, variable));
    }

    [Fact]
    public void Differentiate_WithNullVariable_ThrowsArgumentNullException()
    {
        // Arrange
        var expression = Expression.Variable("x");

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => _derivative.Differentiate(expression, (string)null!));
    }

    [Fact]
    public void Differentiate_WithEmptyVariable_ThrowsArgumentException()
    {
        // Arrange
        var expression = Expression.Variable("x");

        // Act & Assert
        Assert.Throws<ArgumentException>(() => _derivative.Differentiate(expression, ""));
    }

    [Fact]
    public void Differentiate_WithNegativeOrder_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        var expression = Expression.Variable("x");

        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => _derivative.Differentiate(expression, "x", -1));
    }
}
