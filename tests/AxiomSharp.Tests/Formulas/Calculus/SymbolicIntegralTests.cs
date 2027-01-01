#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Formulas.Calculus;

namespace AxiomSharp.Tests.Formulas.Calculus;

public class SymbolicIntegralTests
{
    private readonly SymbolicIntegral _integral = new();

    [Fact]
    public void Integrate_Constant_ReturnsLinear()
    {
        // Arrange: ∫ 5 dx
        var constant = Expression.Constant(new Rational(5, 1));

        // Act
        var result = _integral.Integrate(constant, "x");

        // Assert: ∫ 5 dx = 5x + C
        var x = Expression.Variable("x");
        var expectedBase = constant * x;

        // Result should be 5x + C1 (where C1 is the integration constant)
        Assert.Contains("AddExpression", result.GetType().Name);
        Assert.Contains("5", result.ToString());
    }

    [Fact]
    public void Integrate_Variable_ReturnsQuadratic()
    {
        // Arrange: ∫ x dx
        var x = Expression.Variable("x");

        // Act
        var result = _integral.Integrate(x, "x");

        // Assert: ∫ x dx = x²/2 + C
        Assert.Contains("AddExpression", result.GetType().Name);
        Assert.Contains("2", result.ToString());
    }

    [Fact]
    public void Integrate_DifferentVariable_TreatsAsConstant()
    {
        // Arrange: ∫ y dx (y is constant with respect to x)
        var y = Expression.Variable("y");

        // Act
        var result = _integral.Integrate(y, "x");

        // Assert: ∫ y dx = y*x + C
        Assert.Contains("AddExpression", result.GetType().Name);
        Assert.Contains("y", result.ToString());
        Assert.Contains("x", result.ToString());
    }

    [Fact]
    public void Integrate_Addition_DistributesIntegral()
    {
        // Arrange: ∫ (x + 5) dx
        var x = Expression.Variable("x");
        var expression = x + Expression.Constant(new Rational(5, 1));

        // Act
        var result = _integral.Integrate(expression, "x");

        // Assert: ∫ (x + 5) dx = x²/2 + 5x + C
        Assert.Contains("AddExpression", result.GetType().Name);
    }

    [Fact]
    public void Integrate_Subtraction_DistributesIntegral()
    {
        // Arrange: ∫ (x - 3) dx
        var x = Expression.Variable("x");
        var expression = x - Expression.Constant(new Rational(3, 1));

        // Act
        var result = _integral.Integrate(expression, "x");

        // Assert: ∫ (x - 3) dx = x²/2 - 3x + C
        Assert.Contains("AddExpression", result.GetType().Name);
    }

    [Fact]
    public void Integrate_ConstantMultiple_FactorsOut()
    {
        // Arrange: ∫ 3x dx
        var x = Expression.Variable("x");
        var expression = Expression.Constant(new Rational(3, 1)) * x;

        // Act
        var result = _integral.Integrate(expression, "x");

        // Assert: ∫ 3x dx = 3 * x²/2 + C = 3x²/2 + C
        Assert.Contains("AddExpression", result.GetType().Name);
        Assert.Contains("3", result.ToString());
    }

    [Fact]
    public void Integrate_Power_UsesPowerRule()
    {
        // Arrange: ∫ x² dx
        var x = Expression.Variable("x");
        var expression = Expression.Pow(x, Expression.Constant(new Rational(2, 1)));

        // Act
        var result = _integral.Integrate(expression, "x");

        // Assert: ∫ x² dx = x³/3 + C (verify structure)
        Assert.Contains("AddExpression", result.GetType().Name);
        Assert.Contains("^", result.ToString()); // Contains x³
        Assert.Contains("/", result.ToString()); // Contains division by 3
    }

    [Fact]
    public void Integrate_InversePower_ReturnsLogarithm()
    {
        // Arrange: ∫ x⁻¹ dx
        var x = Expression.Variable("x");
        var expression = Expression.Pow(x, Expression.Constant(Rational.NegativeOne));

        // Act
        var result = _integral.Integrate(expression, "x");

        // Assert: ∫ x⁻¹ dx = ln|x| + C
        Assert.Contains("AddExpression", result.GetType().Name);
        Assert.Contains("ln", result.ToString());
    }

    [Fact]
    public void Integrate_Negation_NegatesResult()
    {
        // Arrange: ∫ -x dx
        var x = Expression.Variable("x");
        var expression = -x;

        // Act
        var result = _integral.Integrate(expression, "x");

        // Assert: ∫ -x dx = -x²/2 + C
        Assert.Contains("AddExpression", result.GetType().Name);
        Assert.Equal("-1/2 * x^2 + C1", result.ToString());
    }

    [Fact]
    public void DefiniteIntegral_SimpleFunction_EvaluatesCorrectly()
    {
        // Arrange: ∫₀¹ x dx
        var x = Expression.Variable("x");
        var lowerBound = Rational.Zero;
        var upperBound = Rational.One;

        // Act
        var result = _integral.DefiniteIntegral(x, "x", lowerBound, upperBound);

        // Assert: ∫₀¹ x dx = [x²/2]₀¹ = 1/2 - 0 = 1/2
        Assert.Equal(new Rational(1, 2), result);
    }

    [Fact]
    public void DefiniteIntegral_Constant_EvaluatesCorrectly()
    {
        // Arrange: ∫₀² 3 dx
        var constant = Expression.Constant(new Rational(3, 1));
        var lowerBound = Rational.Zero;
        var upperBound = new Rational(2, 1);

        // Act
        var result = _integral.DefiniteIntegral(constant, "x", lowerBound, upperBound);

        // Assert: ∫₀² 3 dx = [3x]₀² = 6 - 0 = 6
        Assert.Equal(new Rational(6, 1), result);
    }

    [Fact]
    public void MultipleIntegral_SimpleFunction_EvaluatesCorrectly()
    {
        // Arrange: ∫₀¹ ∫₀¹ 1 dy dx
        var constant = Expression.Constant(Rational.One);
        var bounds = new List<IntegrationBounds>
        {
            new("y", Rational.Zero, Rational.One),
            new("x", Rational.Zero, Rational.One)
        };

        // Act
        var result = _integral.MultipleIntegral(constant, bounds);

        // Assert: Double integral of 1 over unit square = 1
        Assert.Equal(Rational.One, result);
    }

    [Fact]
    public void Integrate_SinFunction_ReturnsCos()
    {
        // Arrange: ∫ sin(x) dx
        var x = Expression.Variable("x");
        var expression = Expression.Function("sin", x);

        // Act
        var result = _integral.Integrate(expression, "x");

        // Assert: ∫ sin(x) dx = -cos(x) + C
        Assert.Contains("AddExpression", result.GetType().Name);
        Assert.Contains("cos", result.ToString());
        Assert.Equal("-cos(x) + C1", result.ToString());
    }

    [Fact]
    public void Integrate_CosFunction_ReturnsSin()
    {
        // Arrange: ∫ cos(x) dx
        var x = Expression.Variable("x");
        var expression = Expression.Function("cos", x);

        // Act
        var result = _integral.Integrate(expression, "x");

        // Assert: ∫ cos(x) dx = sin(x) + C
        Assert.Contains("AddExpression", result.GetType().Name);
        Assert.Contains("sin", result.ToString());
    }

    [Fact]
    public void Integrate_ExpFunction_ReturnsSelf()
    {
        // Arrange: ∫ exp(x) dx
        var x = Expression.Variable("x");
        var expression = Expression.Function("exp", x);

        // Act
        var result = _integral.Integrate(expression, "x");

        // Assert: ∫ exp(x) dx = exp(x) + C
        Assert.Contains("AddExpression", result.GetType().Name);
        Assert.Contains("exp", result.ToString());
    }

    [Fact]
    public void Integrate_LnFunction_ReturnsIntegrationByParts()
    {
        // Arrange: ∫ ln(x) dx
        var x = Expression.Variable("x");
        var expression = Expression.Function("ln", x);

        // Act
        var result = _integral.Integrate(expression, "x");

        // Assert: ∫ ln(x) dx = x*ln(x) - x + C
        Assert.Contains("AddExpression", result.GetType().Name);
        Assert.Contains("ln", result.ToString());
    }

    [Theory]
    [InlineData("x")]
    [InlineData("y")]
    [InlineData("variable")]
    public void Integrate_WithNullExpression_ThrowsArgumentNullException(string variable)
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => _integral.Integrate(null!, variable));
    }

    [Fact]
    public void Integrate_WithNullVariable_ThrowsArgumentNullException()
    {
        // Arrange
        var expression = Expression.Variable("x");

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => _integral.Integrate(expression, (string)null!));
    }

    [Fact]
    public void Integrate_WithEmptyVariable_ThrowsArgumentException()
    {
        // Arrange
        var expression = Expression.Variable("x");

        // Act & Assert
        Assert.Throws<ArgumentException>(() => _integral.Integrate(expression, ""));
    }

    [Fact]
    public void DefiniteIntegral_WithNullExpression_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() =>
            _integral.DefiniteIntegral(null!, "x", Rational.Zero, Rational.One));
    }

    [Fact]
    public void MultipleIntegral_WithEmptyBounds_ThrowsArgumentException()
    {
        // Arrange
        var expression = Expression.Variable("x");
        var emptyBounds = new List<IntegrationBounds>();

        // Act & Assert
        Assert.Throws<ArgumentException>(() =>
            _integral.MultipleIntegral(expression, emptyBounds));
    }

    [Fact]
    public void MultipleIntegral_WithNullBounds_ThrowsArgumentNullException()
    {
        // Arrange
        var expression = Expression.Variable("x");

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() =>
            _integral.MultipleIntegral(expression, null!));
    }
}
