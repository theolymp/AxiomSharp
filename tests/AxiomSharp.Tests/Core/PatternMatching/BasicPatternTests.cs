#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.PatternMatching;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Tests.Core.PatternMatching;

public class BasicPatternTests
{
    [Fact]
    public void VariablePattern_MatchesAnyExpression_BindsCorrectly()
    {
        // Arrange
        var pattern = Pattern.Var("x");
        var expression = Expression.Variable("y");

        // Act
        var result = pattern.Match(expression);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Context.GetBinding("x").Should().Be(expression);
    }

    [Fact]
    public void VariablePattern_SameVariable_RequiresEqualBinding()
    {
        // Arrange
        var pattern = Pattern.Add(Pattern.Var("x"), Pattern.Var("x")); // x + x
        var expr1 = Expression.Variable("a") + Expression.Variable("a"); // a + a
        var expr2 = Expression.Variable("a") + Expression.Variable("b"); // a + b

        // Act & Assert
        pattern.Match(expr1).IsSuccess.Should().BeTrue();
        pattern.Match(expr2).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void ConstantPattern_MatchesExactValue_Only()
    {
        // Arrange
        var pattern = Pattern.Const(42);
        var matchingExpr = Expression.Constant(new Rational(42, 1));
        var nonMatchingExpr = Expression.Constant(new Rational(43, 1));

        // Act & Assert
        pattern.Match(matchingExpr).IsSuccess.Should().BeTrue();
        pattern.Match(nonMatchingExpr).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void SymbolPattern_MatchesSpecificVariable_Only()
    {
        // Arrange
        var pattern = Pattern.Symbol("x");
        var matchingExpr = Expression.Variable("x");
        var nonMatchingExpr = Expression.Variable("y");

        // Act & Assert
        pattern.Match(matchingExpr).IsSuccess.Should().BeTrue();
        pattern.Match(nonMatchingExpr).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void AddPattern_MatchesAddition_BindsOperands()
    {
        // Arrange
        var pattern = Pattern.Add(Pattern.Var("a"), Pattern.Var("b"));
        var expression = Expression.Variable("x") + Expression.Constant(new Rational(5, 1));

        // Act
        var result = pattern.Match(expression);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Context.GetBinding("a").Should().BeEquivalentTo(Expression.Variable("x"));
        result.Context.GetBinding("b").Should().BeEquivalentTo(Expression.Constant(new Rational(5, 1)));
    }

    [Fact]
    public void SubtractPattern_MatchesSubtraction_BindsOperands()
    {
        // Arrange
        var pattern = Pattern.Subtract(Pattern.Var("a"), Pattern.Var("b"));
        var expression = Expression.Variable("x") - Expression.Constant(new Rational(3, 1));

        // Act
        var result = pattern.Match(expression);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Context.GetBinding("a").Should().BeEquivalentTo(Expression.Variable("x"));
        result.Context.GetBinding("b").Should().BeEquivalentTo(Expression.Constant(new Rational(3, 1)));
    }

    [Fact]
    public void MultiplyPattern_MatchesMultiplication_BindsOperands()
    {
        // Arrange
        var pattern = Pattern.Multiply(Pattern.Var("a"), Pattern.Var("b"));
        var expression = Expression.Variable("x") * Expression.Constant(new Rational(2, 1));

        // Act
        var result = pattern.Match(expression);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Context.GetBinding("a").Should().BeEquivalentTo(Expression.Variable("x"));
        result.Context.GetBinding("b").Should().BeEquivalentTo(Expression.Constant(new Rational(2, 1)));
    }

    [Fact]
    public void DividePattern_MatchesDivision_BindsOperands()
    {
        // Arrange
        var pattern = Pattern.Divide(Pattern.Var("a"), Pattern.Var("b"));
        var expression = Expression.Variable("x") / Expression.Constant(new Rational(4, 1));

        // Act
        var result = pattern.Match(expression);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Context.GetBinding("a").Should().BeEquivalentTo(Expression.Variable("x"));
        result.Context.GetBinding("b").Should().BeEquivalentTo(Expression.Constant(new Rational(4, 1)));
    }

    [Fact]
    public void PowerPattern_MatchesPower_BindsOperands()
    {
        // Arrange
        var pattern = Pattern.Power(Pattern.Var("base"), Pattern.Var("exp"));
        var expression = Expression.Pow(Expression.Variable("x"), Expression.Constant(new Rational(2, 1)));

        // Act
        var result = pattern.Match(expression);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Context.GetBinding("base").Should().BeEquivalentTo(Expression.Variable("x"));
        result.Context.GetBinding("exp").Should().BeEquivalentTo(Expression.Constant(new Rational(2, 1)));
    }

    [Fact]
    public void NegatePattern_MatchesNegation_BindsOperand()
    {
        // Arrange
        var pattern = Pattern.Negate(Pattern.Var("a"));
        var expression = -Expression.Variable("x");

        // Act
        var result = pattern.Match(expression);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Context.GetBinding("a").Should().BeEquivalentTo(Expression.Variable("x"));
    }

    [Fact]
    public void FunctionPattern_MatchesFunction_BindsArgument()
    {
        // Arrange
        var pattern = Pattern.Function("sin", Pattern.Var("arg"));
        var expression = Expression.Sin(Expression.Variable("x"));

        // Act
        var result = pattern.Match(expression);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Context.GetBinding("arg").Should().BeEquivalentTo(Expression.Variable("x"));
    }

    [Fact]
    public void FunctionPattern_WrongFunctionName_DoesNotMatch()
    {
        // Arrange
        var pattern = Pattern.Function("sin", Pattern.Var("arg"));
        var expression = Expression.Cos(Expression.Variable("x"));

        // Act
        var result = pattern.Match(expression);

        // Assert
        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void NestedPattern_MatchesComplexExpression()
    {
        // Arrange
        // Pattern: (a + b) * c
        var pattern = Pattern.Multiply(
            Pattern.Add(Pattern.Var("a"), Pattern.Var("b")),
            Pattern.Var("c")
        );

        // Expression: (x + 2) * y
        var expression = (Expression.Variable("x") + Expression.Constant(new Rational(2, 1))) * Expression.Variable("y");

        // Act
        var result = pattern.Match(expression);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Context.GetBinding("a").Should().BeEquivalentTo(Expression.Variable("x"));
        result.Context.GetBinding("b").Should().BeEquivalentTo(Expression.Constant(new Rational(2, 1)));
        result.Context.GetBinding("c").Should().BeEquivalentTo(Expression.Variable("y"));
    }

    [Fact]
    public void PatternBuilder_FluentSyntax_WorksCorrectly()
    {
        // Arrange
        var pattern = Pattern.Var("a").Add(Pattern.Var("b")).Multiply(Pattern.Const(2));

        // Expression: (x + y) * 2
        var expression = (Expression.Variable("x") + Expression.Variable("y")) * Expression.Constant(new Rational(2, 1));

        // Act
        var result = pattern.Match(expression);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Context.GetBinding("a").Should().BeEquivalentTo(Expression.Variable("x"));
        result.Context.GetBinding("b").Should().BeEquivalentTo(Expression.Variable("y"));
    }

    [Fact]
    public void TryMatchExtension_ReturnsBindingsDirectly()
    {
        // Arrange
        var pattern = Pattern.Add(Pattern.Var("x"), Pattern.Const(1));
        var expression = Expression.Variable("a") + Expression.Constant(Rational.One);

        // Act
        var success = pattern.TryMatch(expression, out var bindings);

        // Assert
        success.Should().BeTrue();
        bindings.Should().ContainKey("x");
        bindings["x"].Should().BeEquivalentTo(Expression.Variable("a"));
    }

    [Theory]
    [InlineData("Zero", 0)]
    [InlineData("One", 1)]
    [InlineData("NegativeOne", -1)]
    public void PredefinedConstantPatterns_MatchCorrectValues(string patternName, int expectedValue)
    {
        // Arrange
        var pattern = patternName switch
        {
            "Zero" => Pattern.Zero,
            "One" => Pattern.One,
            "NegativeOne" => Pattern.NegativeOne,
            _ => throw new ArgumentException($"Unknown pattern: {patternName}")
        };

        var expression = Expression.Constant(new Rational(expectedValue, 1));

        // Act
        var result = pattern.Match(expression);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void AnyPattern_MatchesAnyExpression()
    {
        // Arrange
        var pattern = Pattern.Any();
        var expressions = new[]
        {
            Expression.Variable("x"),
            Expression.Constant(new Rational(42, 1)),
            Expression.Variable("a") + Expression.Variable("b"),
            Expression.Sin(Expression.Variable("theta"))
        };

        // Act & Assert
        foreach (var expr in expressions)
        {
            pattern.Match(expr).IsSuccess.Should().BeTrue();
        }
    }
}
