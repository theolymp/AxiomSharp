#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.PatternMatching;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Tests.Core.PatternMatching;

public class AdvancedPatternTests
{
    [Fact]
    public void OrPattern_MatchesFirstAlternative()
    {
        // Arrange
        var pattern = AdvancedPattern.Or(
            Pattern.Const(1),
            Pattern.Const(2),
            Pattern.Symbol("x")
        );

        var expression = Expression.Constant(Rational.One);

        // Act
        var result = pattern.Match(expression);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void OrPattern_MatchesSecondAlternative()
    {
        // Arrange
        var pattern = AdvancedPattern.Or(
            Pattern.Const(1),
            Pattern.Symbol("x"),
            Pattern.Const(2)
        );

        var expression = Expression.Variable("x");

        // Act
        var result = pattern.Match(expression);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void OrPattern_NoAlternativeMatches_ReturnsFalse()
    {
        // Arrange
        var pattern = AdvancedPattern.Or(
            Pattern.Const(1),
            Pattern.Const(2),
            Pattern.Symbol("x")
        );

        var expression = Expression.Variable("y");

        // Act
        var result = pattern.Match(expression);

        // Assert
        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void PredicatePattern_MatchesWhenPredicateTrue()
    {
        // Arrange
        var pattern = AdvancedPattern.Where(
            expr => expr is ConstantExpression c && c.Value > Rational.Zero,
            "Positive constant"
        );

        var positiveExpr = Expression.Constant(new Rational(5, 1));
        var negativeExpr = Expression.Constant(new Rational(-3, 1));

        // Act & Assert
        pattern.Match(positiveExpr).IsSuccess.Should().BeTrue();
        pattern.Match(negativeExpr).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void ConditionalPattern_MatchesWhenConditionSatisfied()
    {
        // Arrange
        var pattern = AdvancedPattern.If(
            Pattern.Add(Pattern.Var("a"), Pattern.Var("b")),
            context =>
            {
                var a = context.GetBinding("a");
                var b = context.GetBinding("b");
                return a is ConstantExpression && b is ConstantExpression;
            },
            "Both operands are constants"
        );

        var constantsExpr = Expression.Constant(new Rational(2, 1)) + Expression.Constant(new Rational(3, 1));
        var mixedExpr = Expression.Variable("x") + Expression.Constant(new Rational(3, 1));

        // Act & Assert
        pattern.Match(constantsExpr).IsSuccess.Should().BeTrue();
        pattern.Match(mixedExpr).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void CommutativeAddPattern_MatchesBothOrders()
    {
        // Arrange
        var pattern = AdvancedPattern.CommutativeAdd(Pattern.Symbol("x"), Pattern.Const(1));

        var expr1 = Expression.Variable("x") + Expression.Constant(Rational.One);  // x + 1
        var expr2 = Expression.Constant(Rational.One) + Expression.Variable("x");  // 1 + x

        // Act & Assert
        pattern.Match(expr1).IsSuccess.Should().BeTrue();
        pattern.Match(expr2).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void CommutativeMultiplyPattern_MatchesBothOrders()
    {
        // Arrange
        var pattern = AdvancedPattern.CommutativeMultiply(Pattern.Var("a"), Pattern.Const(2));

        var expr1 = Expression.Variable("y") * Expression.Constant(new Rational(2, 1));  // y * 2
        var expr2 = Expression.Constant(new Rational(2, 1)) * Expression.Variable("y");  // 2 * y

        // Act & Assert
        var result1 = pattern.Match(expr1);
        var result2 = pattern.Match(expr2);

        result1.IsSuccess.Should().BeTrue();
        result2.IsSuccess.Should().BeTrue();

        result1.Context.GetBinding("a").Should().BeEquivalentTo(Expression.Variable("y"));
        result2.Context.GetBinding("a").Should().BeEquivalentTo(Expression.Variable("y"));
    }

    [Fact]
    public void PositiveConstantPattern_MatchesPositiveConstants()
    {
        // Arrange
        var pattern = AdvancedPattern.PositiveConstant;

        var positiveExpr = Expression.Constant(new Rational(5, 1));
        var negativeExpr = Expression.Constant(new Rational(-3, 1));
        var zeroExpr = Expression.Constant(Rational.Zero);

        // Act & Assert
        pattern.Match(positiveExpr).IsSuccess.Should().BeTrue();
        pattern.Match(negativeExpr).IsSuccess.Should().BeFalse();
        pattern.Match(zeroExpr).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void NegativeConstantPattern_MatchesNegativeConstants()
    {
        // Arrange
        var pattern = AdvancedPattern.NegativeConstant;

        var positiveExpr = Expression.Constant(new Rational(5, 1));
        var negativeExpr = Expression.Constant(new Rational(-3, 1));
        var zeroExpr = Expression.Constant(Rational.Zero);

        // Act & Assert
        pattern.Match(positiveExpr).IsSuccess.Should().BeFalse();
        pattern.Match(negativeExpr).IsSuccess.Should().BeTrue();
        pattern.Match(zeroExpr).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void IntegerConstantPattern_MatchesIntegerConstants()
    {
        // Arrange
        var pattern = AdvancedPattern.IntegerConstant;

        var integerExpr = Expression.Constant(new Rational(5, 1));
        var fractionExpr = Expression.Constant(new Rational(5, 2));

        // Act & Assert
        pattern.Match(integerExpr).IsSuccess.Should().BeTrue();
        pattern.Match(fractionExpr).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void ConstantInRangePattern_MatchesValuesInRange()
    {
        // Arrange
        var pattern = AdvancedPattern.ConstantInRange(new Rational(1, 1), new Rational(10, 1));

        var inRangeExpr = Expression.Constant(new Rational(5, 1));
        var belowRangeExpr = Expression.Constant(Rational.Zero);
        var aboveRangeExpr = Expression.Constant(new Rational(15, 1));
        var boundaryExpr = Expression.Constant(new Rational(1, 1));

        // Act & Assert
        pattern.Match(inRangeExpr).IsSuccess.Should().BeTrue();
        pattern.Match(belowRangeExpr).IsSuccess.Should().BeFalse();
        pattern.Match(aboveRangeExpr).IsSuccess.Should().BeFalse();
        pattern.Match(boundaryExpr).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void ComplexPattern_CombinesMultipleFeatures()
    {
        // Arrange: Match (positive_const * x) or (x * positive_const)
        var pattern = AdvancedPattern.CommutativeMultiply(
            AdvancedPattern.PositiveConstant,
            Pattern.Var("x")
        );

        var expr1 = Expression.Constant(new Rational(3, 1)) * Expression.Variable("y");
        var expr2 = Expression.Variable("z") * Expression.Constant(new Rational(7, 1));
        var expr3 = Expression.Constant(new Rational(-2, 1)) * Expression.Variable("w"); // negative constant

        // Act & Assert
        var result1 = pattern.Match(expr1);
        var result2 = pattern.Match(expr2);
        var result3 = pattern.Match(expr3);

        result1.IsSuccess.Should().BeTrue();
        result2.IsSuccess.Should().BeTrue();
        result3.IsSuccess.Should().BeFalse();

        result1.Context.GetBinding("x").Should().BeEquivalentTo(Expression.Variable("y"));
        result2.Context.GetBinding("x").Should().BeEquivalentTo(Expression.Variable("z"));
    }

    [Fact]
    public void NestedConditionalPattern_ChecksDeepConstraints()
    {
        // Arrange: Match a^n where n is a positive integer
        var pattern = AdvancedPattern.If(
            Pattern.Power(Pattern.Var("base"), Pattern.Var("exp")),
            context =>
            {
                var exp = context.GetBinding("exp");
                return exp is ConstantExpression c && c.Value.IsPositive && c.Value.IsInteger;
            },
            "Power with positive integer exponent"
        );

        var validExpr = Expression.Pow(Expression.Variable("x"), Expression.Constant(new Rational(3, 1)));
        var fractionalExpr = Expression.Pow(Expression.Variable("x"), Expression.Constant(new Rational(3, 2)));
        var negativeExpr = Expression.Pow(Expression.Variable("x"), Expression.Constant(new Rational(-2, 1)));

        // Act & Assert
        pattern.Match(validExpr).IsSuccess.Should().BeTrue();
        pattern.Match(fractionalExpr).IsSuccess.Should().BeFalse();
        pattern.Match(negativeExpr).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void PatternToString_ProducesReadableOutput()
    {
        // Arrange
        var pattern1 = Pattern.Add(Pattern.Var("x"), Pattern.Const(1));
        var pattern2 = AdvancedPattern.Or(Pattern.Symbol("a"), Pattern.Symbol("b"));
        var pattern3 = AdvancedPattern.CommutativeMultiply(Pattern.Var("x"), Pattern.Const(2));

        // Act
        var str1 = pattern1.ToString();
        var str2 = pattern2.ToString();
        var str3 = pattern3.ToString();

        // Assert
        str1.Should().Contain("$x").And.Contain("1").And.Contain("+");
        str2.Should().Contain("a").And.Contain("b").And.Contain("|");
        str3.Should().Contain("Commutative").And.Contain("*");
    }
}
