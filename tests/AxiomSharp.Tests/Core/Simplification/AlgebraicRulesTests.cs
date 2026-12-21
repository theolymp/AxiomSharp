#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Simplification;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Tests.Core.Simplification;

public class AlgebraicRulesTests
{
    private readonly SimplificationContext _context = new();

    [Fact]
    public void AddZero_Left_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "AddZero_Left");
        var expr = Expression.Variable("x") + Expression.Constant(Rational.Zero);

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(Expression.Variable("x"));
    }

    [Fact]
    public void AddZero_Right_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "AddZero_Left");
        var expr = Expression.Constant(Rational.Zero) + Expression.Variable("x");

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(Expression.Variable("x"));
    }

    [Fact]
    public void MultiplyOne_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "MultiplyOne");
        var expr1 = Expression.Variable("x") * Expression.Constant(Rational.One);
        var expr2 = Expression.Constant(Rational.One) * Expression.Variable("y");

        // Act
        var result1 = rule.TryApply(expr1, _context);
        var result2 = rule.TryApply(expr2, _context);

        // Assert
        result1.Should().BeEquivalentTo(Expression.Variable("x"));
        result2.Should().BeEquivalentTo(Expression.Variable("y"));
    }

    [Fact]
    public void MultiplyZero_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "MultiplyZero");
        var expr1 = Expression.Variable("x") * Expression.Constant(Rational.Zero);
        var expr2 = Expression.Constant(Rational.Zero) * Expression.Variable("y");

        // Act
        var result1 = rule.TryApply(expr1, _context);
        var result2 = rule.TryApply(expr2, _context);

        // Assert
        result1.Should().BeEquivalentTo(Expression.Constant(Rational.Zero));
        result2.Should().BeEquivalentTo(Expression.Constant(Rational.Zero));
    }

    [Fact]
    public void AdditiveInverse_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "AdditiveInverse");
        var x = Expression.Variable("x");
        var expr1 = x + (-x);
        var expr2 = (-x) + x;

        // Act
        var result1 = rule.TryApply(expr1, _context);
        var result2 = rule.TryApply(expr2, _context);

        // Assert
        result1.Should().BeEquivalentTo(Expression.Constant(Rational.Zero));
        result2.Should().BeEquivalentTo(Expression.Constant(Rational.Zero));
    }

    [Fact]
    public void SubtractZero_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "SubtractZero");
        var expr = Expression.Variable("x") - Expression.Constant(Rational.Zero);

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(Expression.Variable("x"));
    }

    [Fact]
    public void SubtractSelf_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "SubtractSelf");
        var x = Expression.Variable("x");
        var expr = x - x;

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(Expression.Constant(Rational.Zero));
    }

    [Fact]
    public void DivideOne_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "DivideOne");
        var expr = Expression.Variable("x") / Expression.Constant(Rational.One);

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(Expression.Variable("x"));
    }

    [Fact]
    public void DivideSelf_NonZero_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "DivideSelf");
        var x = Expression.Variable("x");
        var expr = x / x;

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(Expression.Constant(Rational.One));
    }

    [Fact]
    public void DivideSelf_Zero_DoesNotSimplify()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "DivideSelf");
        var zero = Expression.Constant(Rational.Zero);
        var expr = zero / zero;

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeNull(); // Should not simplify 0/0
    }

    [Fact]
    public void PowerZero_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "PowerZero");
        var expr = Expression.Pow(Expression.Variable("x"), Expression.Constant(Rational.Zero));

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(Expression.Constant(Rational.One));
    }

    [Fact]
    public void PowerOne_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "PowerOne");
        var expr = Expression.Pow(Expression.Variable("x"), Expression.Constant(Rational.One));

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(Expression.Variable("x"));
    }

    [Fact]
    public void DoubleNegation_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "DoubleNegation");
        var x = Expression.Variable("x");
        var expr = -(-x);

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(x);
    }

    [Fact]
    public void NegateAddition_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "NegateAddition");
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var expr = -(x + y);

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo((-x) + (-y));
    }

    [Fact]
    public void NegateSubtraction_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "NegateSubtraction");
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var expr = -(x - y);

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(y - x);
    }

    [Fact]
    public void AddConstants_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "AddConstants");
        var expr = Expression.Constant(new Rational(3, 1)) + Expression.Constant(new Rational(4, 1));

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(Expression.Constant(new Rational(7, 1)));
    }

    [Fact]
    public void MultiplyConstants_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "MultiplyConstants");
        var expr = Expression.Constant(new Rational(3, 1)) * Expression.Constant(new Rational(4, 1));

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(Expression.Constant(new Rational(12, 1)));
    }

    [Fact]
    public void CombineLikeTerms_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "CombineLikeTerms");
        var x = Expression.Variable("x");
        var expr = x + x;

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(Expression.Constant(new Rational(2, 1)) * x);
    }

    [Fact]
    public void FactorCommonTerms_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "FactorCommonTerms");
        var a = Expression.Constant(new Rational(2, 1));
        var b = Expression.Constant(new Rational(3, 1));
        var x = Expression.Variable("x");
        var expr = (a * x) + (b * x);

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo((a + b) * x);
    }

    [Fact]
    public void ZeroDivision_NonZeroDivisor_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "ZeroDivision");
        var expr = Expression.Constant(Rational.Zero) / Expression.Variable("x");

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(Expression.Constant(Rational.Zero));
    }

    [Fact]
    public void ZeroDivision_ZeroDivisor_DoesNotSimplify()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "ZeroDivision");
        var zero = Expression.Constant(Rational.Zero);
        var expr = zero / zero;

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeNull(); // Should not simplify 0/0
    }

    [Fact]
    public void ProductOfPowers_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "ProductOfPowers");
        var x = Expression.Variable("x");
        var a = Expression.Constant(new Rational(2, 1));
        var b = Expression.Constant(new Rational(3, 1));
        var expr = Expression.Pow(x, a) * Expression.Pow(x, b);

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(Expression.Pow(x, a + b));
    }

    [Fact]
    public void PowerOfPower_SimplifiesCorrectly()
    {
        // Arrange
        var rule = AlgebraicRules.All.First(r => r.Name == "PowerOfPower");
        var x = Expression.Variable("x");
        var a = Expression.Constant(new Rational(2, 1));
        var b = Expression.Constant(new Rational(3, 1));
        var expr = Expression.Pow(Expression.Pow(x, a), b);

        // Act
        var result = rule.TryApply(expr, _context);

        // Assert
        result.Should().BeEquivalentTo(Expression.Pow(x, a * b));
    }

    [Fact]
    public void AllRules_HaveUniqueNames()
    {
        // Arrange & Act
        var ruleNames = AlgebraicRules.All.Select(r => r.Name).ToList();
        var uniqueNames = ruleNames.Distinct().ToList();

        // Assert
        ruleNames.Should().HaveCount(uniqueNames.Count, "all rules should have unique names");
    }

    [Fact]
    public void AllRules_HaveValidPriorities()
    {
        // Arrange & Act
        var priorities = AlgebraicRules.All.Select(r => r.Priority).ToList();

        // Assert
        priorities.Should().AllSatisfy(p => p.Should().BeGreaterOrEqualTo(0));
        priorities.Should().Contain(p => p >= 100, "should have high-priority arithmetic rules");
        priorities.Should().Contain(p => p < 100, "should have lower-priority transformation rules");
    }

    [Theory]
    [InlineData("ArithmeticRules")]
    [InlineData("IdentityRules")]
    [InlineData("StructuralRules")]
    public void RuleCategorization_ReturnsNonEmptyCollections(string categoryName)
    {
        // Arrange & Act
        var rules = categoryName switch
        {
            "ArithmeticRules" => AlgebraicRules.ArithmeticRules,
            "IdentityRules" => AlgebraicRules.IdentityRules,
            "StructuralRules" => AlgebraicRules.StructuralRules,
            _ => throw new ArgumentException($"Unknown category: {categoryName}")
        };

        // Assert
        rules.Should().NotBeEmpty($"{categoryName} should contain at least one rule");
    }

    [Fact]
    public void Pythagorean_identity_in_sums()
    {
        // sin² u + cos² u = 1 for every u, also with a common factor and a coefficient
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        Expression Sin2(Expression u) => Expression.Pow(Expression.Sin(u), 2);
        Expression Cos2(Expression u) => Expression.Pow(Expression.Cos(u), 2);
        (Sin2(x) + Cos2(x)).Simplify().Should().Be(Expression.Constant(1));
        (3 * Sin2(2 * x) + 3 * Cos2(2 * x) + 1).Simplify().Should().Be(Expression.Constant(4));
        (y * Sin2(x) + y * Cos2(x)).Simplify().Should().Be(y);
        // 1 - sin² x = cos² x and 2 - 2cos² x = 2 sin² x
        (1 - Sin2(x)).Simplify().Should().Be(Cos2(x));
        (2 - 2 * Cos2(x)).Simplify().Should().Be((2 * Sin2(x)).Simplify());
        // different arguments stay apart
        (Sin2(x) + Cos2(y)).Simplify().Should().NotBe(Expression.Constant(1));
    }
}
