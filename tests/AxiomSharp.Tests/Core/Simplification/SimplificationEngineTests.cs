#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Simplification;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Tests.Core.Simplification;

public class SimplificationEngineTests
{
    [Fact]
    public void CreateDefault_ContainsAllAlgebraicRules()
    {
        // Arrange & Act
        var engine = SimplificationEngine.CreateDefault();

        // Assert
        engine.Rules.Should().HaveCount(AlgebraicRules.All.Count);
        engine.Rules.Select(r => r.Name).Should().BeEquivalentTo(AlgebraicRules.All.Select(r => r.Name));
    }

    [Fact]
    public void CreateArithmetic_ContainsOnlyArithmeticRules()
    {
        // Arrange & Act
        var engine = SimplificationEngine.CreateArithmetic();

        // Assert
        var expectedCount = AlgebraicRules.ArithmeticRules.Count();
        engine.Rules.Should().HaveCount(expectedCount);
        engine.Rules.Should().AllSatisfy(r => r.Priority.Should().BeGreaterOrEqualTo(100));
    }

    [Fact]
    public void Simplify_BasicArithmetic_WorksCorrectly()
    {
        // Arrange
        var engine = SimplificationEngine.CreateDefault();
        var expr = Expression.Variable("x") + Expression.Constant(Rational.Zero);

        // Act
        var result = engine.Simplify(expr);

        // Assert
        result.Should().BeEquivalentTo(Expression.Variable("x"));
    }

    [Fact]
    public void Simplify_ChainedOperations_AppliesMultipleRules()
    {
        // Arrange
        var engine = SimplificationEngine.CreateDefault();
        var x = Expression.Variable("x");
        var expr = (x + Expression.Constant(Rational.Zero)) * Expression.Constant(Rational.One);

        // Act
        var result = engine.Simplify(expr);

        // Assert
        result.Should().BeEquivalentTo(x);
    }

    [Fact]
    public void Simplify_NestedExpressions_SimplifiesRecursively()
    {
        // Arrange
        var engine = SimplificationEngine.CreateDefault();
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var expr = (x + Expression.Constant(Rational.Zero)) + (y * Expression.Constant(Rational.One));

        // Act
        var result = engine.Simplify(expr);

        // Assert
        result.Should().BeEquivalentTo(x + y);
    }

    [Fact]
    public void Simplify_ConstantFolding_CombinesConstants()
    {
        // Arrange
        var engine = SimplificationEngine.CreateDefault();
        var expr = Expression.Constant(new Rational(3, 1)) + Expression.Constant(new Rational(4, 1));

        // Act
        var result = engine.Simplify(expr);

        // Assert
        result.Should().BeEquivalentTo(Expression.Constant(new Rational(7, 1)));
    }

    [Fact]
    public void Simplify_ComplexExpression_SimplifiesCompletely()
    {
        // Arrange
        var engine = SimplificationEngine.CreateDefault();
        var x = Expression.Variable("x");
        var expr = ((x * Expression.Constant(Rational.One)) + Expression.Constant(Rational.Zero)) -
                   (Expression.Constant(Rational.Zero) * Expression.Variable("y"));

        // Act
        var result = engine.Simplify(expr);

        // Assert
        result.Should().BeEquivalentTo(x);
    }

    [Fact]
    public void Simplify_WithMaxSteps_StopsAtLimit()
    {
        // Arrange
        var engine = SimplificationEngine.CreateDefault();
        var context = new SimplificationContext { MaxSteps = 1 };
        var x = Expression.Variable("x");
        var expr = x + Expression.Constant(Rational.Zero) + Expression.Constant(Rational.Zero);

        // Act
        var result = engine.Simplify(expr, context);

        // Assert
        context.CurrentStep.Should().Be(1);
        // Should have applied at least one simplification but not necessarily all
    }

    [Fact]
    public void Simplify_WithoutRecursion_OnlyAppliesToTopLevel()
    {
        // Arrange
        var engine = SimplificationEngine.CreateDefault();
        var context = new SimplificationContext { RecursiveSimplification = false };
        var x = Expression.Variable("x");
        var innerExpr = x + Expression.Constant(Rational.Zero); // This won't be simplified
        var expr = innerExpr * Expression.Constant(Rational.One); // This will be simplified

        // Act
        var result = engine.Simplify(expr, context);

        // Assert
        result.Should().BeEquivalentTo(innerExpr); // Inner expression remains unsimplified
    }

    [Fact]
    public void SimplifyWithDetails_ReturnsComprehensiveResult()
    {
        // Arrange
        var engine = SimplificationEngine.CreateDefault();
        var x = Expression.Variable("x");
        var expr = x + Expression.Constant(Rational.Zero);

        // Act
        var result = engine.SimplifyWithDetails(expr);

        // Assert
        result.OriginalExpression.Should().BeEquivalentTo(expr);
        result.SimplifiedExpression.Should().BeEquivalentTo(x);
        result.WasSimplified.Should().BeTrue();
        result.StepsApplied.Should().BeGreaterThan(0);
        result.TraceLog.Should().NotBeEmpty();
        result.GetSummary().Should().Contain("Simplified");
    }

    [Fact]
    public void SimplifyWithDetails_NoSimplification_ReturnsCorrectResult()
    {
        // Arrange
        var engine = SimplificationEngine.CreateDefault();
        var x = Expression.Variable("x");

        // Act
        var result = engine.SimplifyWithDetails(x);

        // Assert
        result.OriginalExpression.Should().BeEquivalentTo(x);
        result.SimplifiedExpression.Should().BeEquivalentTo(x);
        result.WasSimplified.Should().BeFalse();
        result.StepsApplied.Should().Be(0);
        result.GetSummary().Should().Contain("No simplification");
    }

    [Fact]
    public void AddRule_CustomRule_GetsApplied()
    {
        // Arrange
        var engine = new SimplificationEngine();
        var customRule = new TestRule();
        engine.AddRule(customRule);

        var expr = Expression.Variable("test");

        // Act
        var result = engine.Simplify(expr);

        // Assert
        result.Should().BeEquivalentTo(Expression.Constant(Rational.One));
    }

    [Fact]
    public void RemoveRule_ExistingRule_RemovesSuccessfully()
    {
        // Arrange
        var engine = SimplificationEngine.CreateDefault();
        var originalCount = engine.Rules.Count;

        // Act
        engine.RemoveRule("AddZero_Left");

        // Assert
        engine.Rules.Should().HaveCount(originalCount - 1);
        engine.Rules.Should().NotContain(r => r.Name == "AddZero_Left");
    }

    [Fact]
    public void ClearRules_RemovesAllRules()
    {
        // Arrange
        var engine = SimplificationEngine.CreateDefault();

        // Act
        engine.ClearRules();

        // Assert
        engine.Rules.Should().BeEmpty();
    }

    [Fact]
    public void ExtensionMethod_SimplifyFully_WorksCorrectly()
    {
        // Arrange
        var x = Expression.Variable("x");
        var expr = x + Expression.Constant(Rational.Zero);

        // Act
        var result = expr.SimplifyFully();

        // Assert
        result.Should().BeEquivalentTo(x);
    }

    [Fact]
    public void ExtensionMethod_SimplifyWithTrace_ReturnsDetails()
    {
        // Arrange
        var x = Expression.Variable("x");
        var expr = x + Expression.Constant(Rational.Zero);

        // Act
        var result = expr.SimplifyWithTrace();

        // Assert
        result.WasSimplified.Should().BeTrue();
        result.TraceLog.Should().NotBeEmpty();
    }

    [Fact]
    public void ExtensionMethod_SimplifyArithmetic_UsesArithmeticRulesOnly()
    {
        // Arrange
        var expr = Expression.Constant(new Rational(2, 1)) + Expression.Constant(new Rational(3, 1));

        // Act
        var result = expr.SimplifyArithmetic();

        // Assert
        result.Should().BeEquivalentTo(Expression.Constant(new Rational(5, 1)));
    }

    [Fact]
    public void SimplificationContext_Tracing_CapturesSteps()
    {
        // Arrange
        var engine = SimplificationEngine.CreateDefault();
        var context = new SimplificationContext { EnableTracing = true };
        var x = Expression.Variable("x");
        var expr = x + Expression.Constant(Rational.Zero);

        // Act
        engine.Simplify(expr, context);

        // Assert
        context.TraceLog.Should().NotBeEmpty();
        context.TraceLog.Should().Contain(log => log.Contains("AddZero_Left"));
    }

    [Fact]
    public void SimplificationContext_Properties_WorkCorrectly()
    {
        // Arrange
        var context = new SimplificationContext();

        // Act
        context.SetProperty("test", "value");
        context.SetProperty("number", 42);

        // Assert
        context.GetProperty<string>("test").Should().Be("value");
        context.GetProperty<int>("number", 0).Should().Be(42);
        context.GetProperty<string>("missing").Should().BeNull();
        context.GetProperty("missing", "default").Should().Be("default");
    }

    private class TestRule : ISimplificationRule
    {
        public string Name => "TestRule";
        public int Priority => 1000;

        public Expression? TryApply(Expression expression, SimplificationContext context)
        {
            if (expression is VariableExpression { Name: "test" })
            {
                return Expression.Constant(Rational.One);
            }
            return null;
        }
    }
}
