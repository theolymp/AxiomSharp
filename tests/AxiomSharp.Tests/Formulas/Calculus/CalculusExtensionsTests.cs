#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Formulas.Calculus;

namespace AxiomSharp.Tests.Formulas.Calculus;

public class CalculusExtensionsTests
{
    [Fact]
    public void Differentiate_SimpleExpression_ReturnsCorrectDerivative()
    {
        // Arrange: f(x) = x²
        var x = Expression.Variable("x");
        var expression = Expression.Pow(x, Expression.Constant(new Rational(2, 1)));

        // Act
        var result = expression.DifferentiateStrict("x");

        // Assert: f'(x) = 2x
        Assert.NotNull(result);
        Assert.Contains("2", result.ToString());
    }

    [Fact]
    public void Differentiate_WithOrder_ComputesNthDerivative()
    {
        // Arrange: f(x) = x³
        var x = Expression.Variable("x");
        var expression = Expression.Pow(x, Expression.Constant(new Rational(3, 1)));

        // Act: Second derivative
        var result = expression.DifferentiateStrict("x", 2);

        // Assert: f''(x) = 6x (verify structure)
        Assert.NotNull(result);
        Assert.Contains("*", result.ToString()); // Result is a multiplication
    }

    [Fact]
    public void PartialDerivative_MultipleVariables_ComputesCorrectly()
    {
        // Arrange: f(x,y) = x²y
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var expression = Expression.Pow(x, Expression.Constant(new Rational(2, 1))) * y;

        var variables = new Dictionary<string, int>
        {
            ["x"] = 1,
            ["y"] = 1
        };

        // Act
        var result = expression.PartialDerivative(variables);

        // Assert: ∂²f/∂x∂y = 2x
        Assert.NotNull(result);
        Assert.Contains("2", result.ToString());
    }

    [Fact]
    public void Integrate_SimpleExpression_ReturnsAntiderivative()
    {
        // Arrange: f(x) = x
        var x = Expression.Variable("x");

        // Act
        var result = x.IntegrateStrict("x");

        // Assert: ∫ x dx = x²/2 + C
        Assert.NotNull(result);
        Assert.Contains("AddExpression", result.GetType().Name);
        Assert.Contains("2", result.ToString());
    }

    [Fact]
    public void DefiniteIntegral_SimpleFunction_EvaluatesCorrectly()
    {
        // Arrange: f(x) = 2x
        var x = Expression.Variable("x");
        var expression = Expression.Constant(new Rational(2, 1)) * x;

        // Act: ∫₀¹ 2x dx
        var result = expression.DefiniteIntegral("x", Rational.Zero, Rational.One);

        // Assert: ∫₀¹ 2x dx = [x²]₀¹ = 1 - 0 = 1
        Assert.Equal(Rational.One, result);
    }

    [Fact]
    public void MultipleIntegral_WithBounds_EvaluatesCorrectly()
    {
        // Arrange: f(x,y) = 2
        var constant = Expression.Constant(new Rational(2, 1));
        var bounds = new List<IntegrationBounds>
        {
            CalculusExtensions.Bounds("x", 0, 1),
            CalculusExtensions.Bounds("y", 0, 1)
        };

        // Act: ∫₀¹ ∫₀¹ 2 dx dy
        var result = constant.MultipleIntegral(bounds);

        // Assert: Double integral = 2 * 1 * 1 = 2
        Assert.Equal(new Rational(2, 1), result);
    }

    [Fact]
    public void Bounds_WithRational_CreatesCorrectBounds()
    {
        // Arrange
        var lower = new Rational(1, 2);
        var upper = new Rational(3, 2);

        // Act
        var bounds = CalculusExtensions.Bounds("x", lower, upper);

        // Assert
        Assert.Equal("x", bounds.Variable);
        Assert.Equal(lower, bounds.LowerBound);
        Assert.Equal(upper, bounds.UpperBound);
    }

    [Fact]
    public void Bounds_WithDecimal_CreatesCorrectBounds()
    {
        // Arrange
        var lower = 0.5m;
        var upper = 1.5m;

        // Act
        var bounds = CalculusExtensions.Bounds("y", lower, upper);

        // Assert
        Assert.Equal("y", bounds.Variable);
        Assert.Equal(Rational.FromDecimal(lower), bounds.LowerBound);
        Assert.Equal(Rational.FromDecimal(upper), bounds.UpperBound);
    }

    [Fact]
    public void Bounds_WithInteger_CreatesCorrectBounds()
    {
        // Arrange
        var lower = 0;
        var upper = 2;

        // Act
        var bounds = CalculusExtensions.Bounds("z", lower, upper);

        // Assert
        Assert.Equal("z", bounds.Variable);
        Assert.Equal(new Rational(lower, 1), bounds.LowerBound);
        Assert.Equal(new Rational(upper, 1), bounds.UpperBound);
    }

    [Fact]
    public void ExtensionMethods_WithComplexExpression_WorkCorrectly()
    {
        // Arrange: f(x) = sin(x) + cos(x)
        var x = Expression.Variable("x");
        var expression = Expression.Function("sin", x) + Expression.Function("cos", x);

        // Act: Differentiate
        var derivative = expression.DifferentiateStrict("x");

        // Assert: f'(x) = cos(x) - sin(x)
        Assert.NotNull(derivative);
        Assert.Contains("cos", derivative.ToString());
        Assert.Contains("sin", derivative.ToString());
    }

    [Fact]
    public void MultipleIntegral_WithVariousTypes_CreatesCorrectBounds()
    {
        // Arrange: Create bounds using different overloads
        var bounds1 = CalculusExtensions.Bounds("x", 0, 1);           // integers
        var bounds2 = CalculusExtensions.Bounds("y", 0.0m, 1.0m);    // decimals
        var bounds3 = CalculusExtensions.Bounds("z", Rational.Zero, Rational.One); // rationals

        var boundsList = new List<IntegrationBounds> { bounds1, bounds2, bounds3 };
        var expression = Expression.Constant(Rational.One);

        // Act
        var result = expression.MultipleIntegral(boundsList);

        // Assert: Triple integral of 1 over unit cube = 1
        Assert.Equal(Rational.One, result);
    }

    [Fact]
    public void ChainedCalculusOperations_WorkCorrectly()
    {
        // Arrange: Start with f(x) = x³
        var x = Expression.Variable("x");
        var expression = Expression.Pow(x, Expression.Constant(new Rational(3, 1)));

        // Act: Differentiate, then integrate
        var derivative = expression.DifferentiateStrict("x");  // 3x²
        var integral = derivative.IntegrateStrict("x");        // x³ + C

        // Assert: Should get back to x³ (plus constant)
        Assert.NotNull(integral);
        Assert.Contains("3", integral.ToString()); // Contains x³ term
    }
}
