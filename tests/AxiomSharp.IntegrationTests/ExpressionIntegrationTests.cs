#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.IntegrationTests;

public class ExpressionIntegrationTests
{
    [Fact]
    public void CompleteAlgebraicExpression_EvaluatesCorrectly()
    {
        // Arrange: (x^2 + 2*x + 1) - (x + 1)^2 = 0 (should evaluate to 0 for any x)
        var x = Expression.Variable("x");
        var one = Expression.Constant(Rational.One);
        var two = Expression.Constant(new Rational(2, 1));

        var left = Expression.Pow(x, two) + two * x + one;  // x^2 + 2x + 1
        var right = Expression.Pow(x + one, two);           // (x + 1)^2
        var difference = left - right;

        var variables = new Dictionary<string, Rational>
        {
            ["x"] = new Rational(5, 1)  // Test with x = 5
        };

        // Act - Evaluate both sides
        var leftResult = left.Evaluate(variables);   // 5^2 + 2*5 + 1 = 25 + 10 + 1 = 36
        var rightResult = right.Evaluate(variables); // (5 + 1)^2 = 6^2 = 36
        var differenceResult = difference.Evaluate(variables);

        // Assert - Both should evaluate to the same value, difference should be 0
        leftResult.Should().Be(new Rational(36, 1));
        rightResult.Should().Be(new Rational(36, 1));
        differenceResult.Should().Be(Rational.Zero);
    }

    [Fact]
    public void TrigonometricIdentity_SinSquaredPlusCosSquared_EqualsOne()
    {
        // Arrange: sin^2(x) + cos^2(x) = 1 (approximately for specific value)
        var x = Expression.Variable("x");
        var two = Expression.Constant(new Rational(2, 1));

        var sinX = Expression.Sin(x);
        var cosX = Expression.Cos(x);
        var identity = Expression.Pow(sinX, two) + Expression.Pow(cosX, two);

        var variables = new Dictionary<string, Rational>
        {
            ["x"] = Rational.Zero  // sin(0) = 0, cos(0) = 1
        };

        // Act
        var result = identity.Evaluate(variables);

        // Assert - Should be approximately 1
        result.ToDouble().Should().BeApproximately(1.0, 0.001);
    }

    [Fact]
    public void ExponentialLogarithmIdentity_LogExpX_EqualsX()
    {
        // Arrange: log(exp(x)) = x (approximately)
        var x = Expression.Variable("x");
        var expression = Expression.Log(Expression.Exp(x));

        var variables = new Dictionary<string, Rational>
        {
            ["x"] = new Rational(2, 1)  // Test with x = 2
        };

        // Act
        var result = expression.Evaluate(variables);

        // Assert - Should be approximately 2
        result.ToDouble().Should().BeApproximately(2.0, 0.001);
    }

    [Fact]
    public void ComplexNestedExpression_WithMultipleVariables_EvaluatesCorrectly()
    {
        // Arrange: (a + b) * (c - d) / (e + 1)
        var a = Expression.Variable("a");
        var b = Expression.Variable("b");
        var c = Expression.Variable("c");
        var d = Expression.Variable("d");
        var e = Expression.Variable("e");
        var one = Expression.Constant(Rational.One);

        var expression = (a + b) * (c - d) / (e + one);

        var variables = new Dictionary<string, Rational>
        {
            ["a"] = new Rational(3, 1),  // 3
            ["b"] = new Rational(2, 1),  // 2
            ["c"] = new Rational(8, 1),  // 8
            ["d"] = new Rational(3, 1),  // 3
            ["e"] = new Rational(4, 1)   // 4
        };

        // Act: (3 + 2) * (8 - 3) / (4 + 1) = 5 * 5 / 5 = 5
        var result = expression.Evaluate(variables);

        // Assert
        result.Should().Be(new Rational(5, 1));
    }

    [Fact]
    public void VariableCollection_FromComplexExpression_GathersAllVariables()
    {
        // Arrange: sin(x) + cos(y) + log(z) + exp(w)
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var z = Expression.Variable("z");
        var w = Expression.Variable("w");

        var expression = Expression.Sin(x) + Expression.Cos(y) + Expression.Log(z) + Expression.Exp(w);

        // Act
        var variables = expression.GetVariables();

        // Assert
        variables.Should().HaveCount(4);
        variables.Should().Contain("x");
        variables.Should().Contain("y");
        variables.Should().Contain("z");
        variables.Should().Contain("w");
    }

    [Fact]
    public void ExpressionRewriting_CustomTransformation_WorksCorrectly()
    {
        // Arrange: Create a rewriter that converts x^2 to x * x
        var rewriter = new PowerToMultiplyRewriter();
        var x = Expression.Variable("x");
        var two = Expression.Constant(new Rational(2, 1));
        var power = Expression.Pow(x, two);

        // Act
        var rewritten = power.Accept(rewriter);

        // Assert
        rewritten.Should().BeOfType<MultiplyExpression>();
        var multiply = (MultiplyExpression)rewritten;
        multiply.Left.Should().BeEquivalentTo(x);
        multiply.Right.Should().BeEquivalentTo(x);
    }

    [Fact]
    public void SimplificationChain_MultipleRules_ProducesOptimalResult()
    {
        // Arrange: 0 * x + 1 * y + z * 1 - 0
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var z = Expression.Variable("z");
        var zero = Expression.Constant(Rational.Zero);
        var one = Expression.Constant(Rational.One);

        var expression = zero * x + one * y + z * one - zero;

        // Act
        var simplified = expression.Simplify();

        // Assert - Should simplify to just y + z
        simplified.Should().BeOfType<AddExpression>();
        var add = (AddExpression)simplified;
        add.Left.Should().BeEquivalentTo(y);
        add.Right.Should().BeEquivalentTo(z);
    }

    [Fact]
    public void FunctionComposition_NestedFunctions_EvaluatesCorrectly()
    {
        // Arrange: sin(cos(log(exp(x))))
        var x = Expression.Variable("x");
        var composed = Expression.Sin(Expression.Cos(Expression.Log(Expression.Exp(x))));

        var variables = new Dictionary<string, Rational>
        {
            ["x"] = Rational.Zero  // Should go through: 0 -> exp(0)=1 -> log(1)=0 -> cos(0)=1 -> sin(1)
        };

        // Act
        var result = composed.Evaluate(variables);

        // Assert - sin(cos(log(exp(0)))) = sin(cos(log(1))) = sin(cos(0)) = sin(1)
        var expected = Math.Sin(1.0);
        result.ToDouble().Should().BeApproximately(expected, 0.001);
    }

    [Fact]
    public void RationalArithmetic_PrecisionMaintained_ThroughComplexCalculations()
    {
        // Arrange: (1/3) + (1/6) + (1/2) = 1
        var oneThird = Expression.Constant(new Rational(1, 3));
        var oneSixth = Expression.Constant(new Rational(1, 6));
        var oneHalf = Expression.Constant(new Rational(1, 2));

        var sum = oneThird + oneSixth + oneHalf;

        // Act
        var result = sum.Evaluate(new Dictionary<string, Rational>());

        // Assert - Should be exactly 1, not approximately
        result.Should().Be(Rational.One);
        result.Numerator.Should().Be(1);
        result.Denominator.Should().Be(1);
    }
}

/// <summary>
/// Custom rewriter that converts x^2 to x * x for demonstration
/// </summary>
internal class PowerToMultiplyRewriter : ExpressionRewriter
{
    public override Expression VisitPower(PowerExpression expression)
    {
        if (expression.Exponent is ConstantExpression { Value: var exp } && exp == new Rational(2, 1))
        {
            var @base = expression.Base.Accept(this);
            return new MultiplyExpression(@base, @base);
        }

        return base.VisitPower(expression);
    }
}
