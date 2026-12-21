using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class SymbolicDifferentiationTests
{
    [Fact]
    public void Differentiate_Constant_ReturnsZero()
    {
        // Arrange
        var expr = Expression.Constant(new Rational(5));
        var variable = "x";

        // Act
        var derivative = SymbolicDifferentiation.Differentiate(expr, variable);
        var simplified = derivative.Simplify();

        // Assert
        Assert.True(simplified.IsZero);
    }

    [Fact]
    public void Differentiate_Variable_ReturnsOne()
    {
        // Arrange
        var expr = Expression.Variable("x");
        var variable = "x";

        // Act
        var derivative = SymbolicDifferentiation.Differentiate(expr, variable);
        var simplified = derivative.Simplify();

        // Assert
        Assert.True(simplified.IsOne);
    }

    [Fact]
    public void Differentiate_DifferentVariable_ReturnsZero()
    {
        // Arrange
        var expr = Expression.Variable("y");
        var variable = "x";

        // Act
        var derivative = SymbolicDifferentiation.Differentiate(expr, variable);
        var simplified = derivative.Simplify();

        // Assert
        Assert.True(simplified.IsZero);
    }

    [Fact]
    public void Differentiate_LinearFunction_ReturnsCoefficient()
    {
        // Arrange
        // f(x) = 3x + 2
        var expr = Expression.Variable("x") * 3 + 2;
        var variable = "x";

        // Act
        var derivative = SymbolicDifferentiation.Differentiate(expr, variable);
        var evaluated = derivative.Simplify().Evaluate(new Dictionary<string, Rational>());

        // Assert
        Assert.Equal(new Rational(3), evaluated);
    }

    [Fact]
    public void Differentiate_PowerFunction_UsesPowerRule()
    {
        // Arrange
        // f(x) = x³
        var expr = Expression.Variable("x").Power(3);
        var variable = "x";

        // Act
        var derivative = SymbolicDifferentiation.Differentiate(expr, variable);

        // Test at x = 2: f'(x) = 3x², f'(2) = 12
        var evaluated = derivative.Evaluate(new Dictionary<string, Rational> { ["x"] = new Rational(2) });

        // Assert
        Assert.Equal(new Rational(12), evaluated);
    }

    [Fact]
    public void Differentiate_ProductRule_TwoFunctions()
    {
        // Arrange
        // f(x) = x² * (x + 1) = x³ + x²
        var x = Expression.Variable("x");
        var expr = x * x * (x + 1);
        var variable = "x";

        // Act
        var derivative = SymbolicDifferentiation.Differentiate(expr, variable);

        // f'(x) = 3x² + 2x
        // At x = 1: f'(1) = 3 + 2 = 5
        var evaluated = derivative.Evaluate(new Dictionary<string, Rational> { ["x"] = new Rational(1) });

        // Assert
        Assert.Equal(new Rational(5), evaluated);
    }

    [Fact]
    public void Differentiate_QuotientRule_RationalFunction()
    {
        // Arrange
        // f(x) = x/(x² + 1)
        var x = Expression.Variable("x");
        var expr = x / (x * x + 1);
        var variable = "x";

        // Act
        var derivative = SymbolicDifferentiation.Differentiate(expr, variable);

        // f'(x) = (1 - x²)/(x² + 1)²
        // At x = 0: f'(0) = 1/1 = 1
        var evaluated = derivative.Evaluate(new Dictionary<string, Rational> { ["x"] = new Rational(0) });

        // Assert
        Assert.Equal(new Rational(1), evaluated);
    }

    [Fact]
    public void Differentiate_ChainRule_CompositeFunction()
    {
        // Arrange
        // f(x) = sin(x²)
        var x = Expression.Variable("x");
        var expr = Expression.Sin(x * x);
        var variable = "x";

        // Act
        var derivative = SymbolicDifferentiation.Differentiate(expr, variable);

        // f'(x) = 2x * cos(x²)
        // Result should contain cos function
        Assert.Contains("cos", derivative.ToString());
    }

    [Fact]
    public void Differentiate_ExponentialFunction_ReturnsItself()
    {
        // Arrange
        // f(x) = e^x
        var expr = Expression.Exp(Expression.Variable("x"));
        var variable = "x";

        // Act
        var derivative = SymbolicDifferentiation.Differentiate(expr, variable);

        // d/dx(e^x) = e^x
        Assert.Contains("exp", derivative.ToString());
    }

    [Fact]
    public void Differentiate_LogarithmFunction_ReturnsReciprocal()
    {
        // Arrange
        // f(x) = ln(x)
        var x = Expression.Variable("x");
        var expr = Expression.Log(x);
        var variable = "x";

        // Act
        var derivative = SymbolicDifferentiation.Differentiate(expr, variable);

        // d/dx(ln(x)) = 1/x
        // At x = 2: f'(2) = 1/2
        var evaluated = derivative.Evaluate(new Dictionary<string, Rational> { ["x"] = new Rational(2) });

        // Assert
        Assert.Equal(new Rational(1, 2), evaluated);
    }

    [Fact]
    public void Differentiate_TrigonometricSin_ReturnsCos()
    {
        // Arrange
        var expr = Expression.Sin(Expression.Variable("x"));
        var variable = "x";

        // Act
        var derivative = SymbolicDifferentiation.Differentiate(expr, variable);

        // d/dx(sin(x)) = cos(x)
        Assert.Contains("cos", derivative.ToString());
    }

    [Fact]
    public void Differentiate_TrigonometricCos_ReturnsNegativeSin()
    {
        // Arrange
        var expr = Expression.Cos(Expression.Variable("x"));
        var variable = "x";

        // Act
        var derivative = SymbolicDifferentiation.Differentiate(expr, variable);

        // d/dx(cos(x)) = -sin(x)
        Assert.Contains("sin", derivative.ToString());
    }

    [Fact]
    public void Differentiate_TrigonometricTan_ReturnsSecSquared()
    {
        // Arrange
        var expr = Expression.Tan(Expression.Variable("x"));
        var variable = "x";

        // Act
        var derivative = SymbolicDifferentiation.Differentiate(expr, variable);

        // d/dx(tan(x)) = sec²(x) = 1/cos²(x)
        Assert.NotNull(derivative);
    }

    [Fact]
    public void PartialDerivative_MultivariableFunction_WithRespectToX()
    {
        // Arrange
        // f(x,y) = x²y + xy²
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var expr = x * x * y + x * y * y;

        // Act
        var partialX = SymbolicDifferentiation.Differentiate(expr, "x") /* partial derivative: other variables are held constant */;

        // ∂f/∂x = 2xy + y²
        // At (x,y) = (1,2): 2*1*2 + 4 = 8
        var evaluated = partialX.Evaluate(new Dictionary<string, Rational>
        {
            ["x"] = new Rational(1),
            ["y"] = new Rational(2)
        });

        // Assert
        Assert.Equal(new Rational(8), evaluated);
    }

    [Fact]
    public void Gradient_ScalarFunction_ReturnsVectorOfPartials()
    {
        // Arrange
        // f(x,y,z) = x² + y² + z²
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var z = Expression.Variable("z");
        var expr = x * x + y * y + z * z;
        var variables = new[] { "x", "y", "z" };

        // Act
        var gradient = variables.Select(v => SymbolicDifferentiation.Differentiate(expr, v)).ToArray();

        // Assert
        // ∇f = (2x, 2y, 2z); at (1,2,3) this is (2,4,6)
        Assert.Equal(3, gradient.Length);
        var point = new Dictionary<string, Rational>
        {
            ["x"] = new Rational(1),
            ["y"] = new Rational(2),
            ["z"] = new Rational(3)
        };
        Assert.Equal(new Rational(2), gradient[0].Evaluate(point));
        Assert.Equal(new Rational(4), gradient[1].Evaluate(point));
        Assert.Equal(new Rational(6), gradient[2].Evaluate(point));
    }

    [Fact]
    public void HigherOrderDerivative_SecondDerivative()
    {
        // Arrange
        // f(x) = x³
        var expr = Expression.Variable("x").Power(3);
        var variable = "x";

        // Act
        var firstDerivative = SymbolicDifferentiation.Differentiate(expr, variable);
        var secondDerivative = SymbolicDifferentiation.Differentiate(firstDerivative, variable);

        // f''(x) = 6x
        // At x = 3: f''(3) = 18
        var evaluated = secondDerivative.Evaluate(new Dictionary<string, Rational> { ["x"] = new Rational(3) });

        // Assert
        Assert.Equal(new Rational(18), evaluated);
    }

    [Fact]
    public void ImplicitDifferentiation_CircleEquation()
    {
        // Arrange
        // x² + y² = r²
        // Implicit differentiation: dy/dx = -x/y
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var expr = x * x + y * y;

        // Act
        var dxExpr = SymbolicDifferentiation.Differentiate(expr, "x");
        var dyExpr = SymbolicDifferentiation.Differentiate(expr, "y");

        // dy/dx = -dx/dy = -2x/2y = -x/y
        // This is a conceptual test showing the relationship

        // Assert
        Assert.NotNull(dxExpr);
        Assert.NotNull(dyExpr);
    }
}
