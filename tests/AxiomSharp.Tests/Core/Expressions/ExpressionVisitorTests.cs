#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Tests.Core.Expressions;

public class ExpressionVisitorTests
{
    private class TestVisitor : ExpressionVisitor<string>
    {
        public override string VisitConstant(ConstantExpression expression)
            => $"Const({expression.Value})";

        public override string VisitVariable(VariableExpression expression)
            => $"Var({expression.Name})";

        public override string VisitAdd(AddExpression expression)
            => $"Add({expression.Left.Accept(this)}, {expression.Right.Accept(this)})";

        public override string VisitMultiply(MultiplyExpression expression)
            => $"Mul({expression.Left.Accept(this)}, {expression.Right.Accept(this)})";

        public override string VisitNegate(NegateExpression expression)
            => $"Neg({expression.Operand.Accept(this)})";
    }

    [Fact]
    public void ExpressionVisitor_VisitConstant_ReturnsExpectedString()
    {
        // Arrange
        var visitor = new TestVisitor();
        var constant = new ConstantExpression(new Rational(42, 1));

        // Act
        var result = constant.Accept(visitor);

        // Assert
        result.Should().Be("Const(42)");
    }

    [Fact]
    public void ExpressionVisitor_VisitVariable_ReturnsExpectedString()
    {
        // Arrange
        var visitor = new TestVisitor();
        var variable = new VariableExpression("x");

        // Act
        var result = variable.Accept(visitor);

        // Assert
        result.Should().Be("Var(x)");
    }

    [Fact]
    public void ExpressionVisitor_VisitComplexExpression_ReturnsExpectedString()
    {
        // Arrange
        var visitor = new TestVisitor();
        var x = Expression.Variable("x");
        var two = Expression.Constant(new Rational(2, 1));
        var expr = x + two; // Add(Var(x), Const(2))

        // Act
        var result = expr.Accept(visitor);

        // Assert
        result.Should().Be("Add(Var(x), Const(2))");
    }

    [Fact]
    public void ExpressionVisitor_VisitNestedExpression_ReturnsExpectedString()
    {
        // Arrange
        var visitor = new TestVisitor();
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var two = Expression.Constant(new Rational(2, 1));
        var expr = (x + y) * two; // Mul(Add(Var(x), Var(y)), Const(2))

        // Act
        var result = expr.Accept(visitor);

        // Assert
        result.Should().Be("Mul(Add(Var(x), Var(y)), Const(2))");
    }

    [Fact]
    public void ExpressionVisitor_VisitNegation_ReturnsExpectedString()
    {
        // Arrange
        var visitor = new TestVisitor();
        var x = Expression.Variable("x");
        var expr = -x; // Neg(Var(x))

        // Act
        var result = expr.Accept(visitor);

        // Assert
        result.Should().Be("Neg(Var(x))");
    }

    private class DefaultVisitorTest : ExpressionVisitor<int>
    {
        public override int VisitConstant(ConstantExpression expression) => 1;
        // Other methods will use DefaultVisit
    }

    [Fact]
    public void ExpressionVisitor_DefaultVisit_ThrowsNotImplementedException()
    {
        // Arrange
        var visitor = new DefaultVisitorTest();
        var variable = new VariableExpression("x");

        // Act & Assert
        var action = () => variable.Accept(visitor);
        action.Should().Throw<NotImplementedException>()
            .WithMessage("Visit method not implemented for VariableExpression");
    }

    [Fact]
    public void ExpressionRewriter_PreservesStructure_WhenNoChanges()
    {
        // Arrange
        var rewriter = new ExpressionRewriter();
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var expr = x + y;

        // Act
        var result = expr.Accept(rewriter);

        // Assert
        result.Should().BeSameAs(expr); // Reference equality for unchanged expressions
    }

    [Fact]
    public void ExpressionRewriter_TransformsCorrectly_WhenChildrenChange()
    {
        // Arrange
        var rewriter = new CustomRewriter(); // Replaces "x" with constant 5
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var expr = x + y; // Should become 5 + y

        // Act
        var result = expr.Accept(rewriter);

        // Assert
        result.Should().BeOfType<AddExpression>();
        var addResult = (AddExpression)result;
        addResult.Left.Should().BeOfType<ConstantExpression>()
            .Which.Value.Should().Be(new Rational(5, 1));
        addResult.Right.Should().BeOfType<VariableExpression>()
            .Which.Name.Should().Be("y");
    }

    private class CustomRewriter : ExpressionRewriter
    {
        public override Expression VisitVariable(VariableExpression expression)
        {
            return expression.Name == "x"
                ? Expression.Constant(new Rational(5, 1))
                : base.VisitVariable(expression);
        }
    }

    [Fact]
    public void ExpressionRewriter_BinaryExpressions_PreserveOptimization()
    {
        // Arrange
        var rewriter = new ExpressionRewriter();
        var left = Expression.Variable("x");
        var right = Expression.Variable("y");
        var multiply = new MultiplyExpression(left, right);

        // Act
        var result = multiply.Accept(rewriter);

        // Assert
        result.Should().BeSameAs(multiply); // No change, so same reference
    }

    [Fact]
    public void ExpressionRewriter_UnaryExpressions_PreserveOptimization()
    {
        // Arrange
        var rewriter = new ExpressionRewriter();
        var operand = Expression.Variable("x");
        var negate = new NegateExpression(operand);

        // Act
        var result = negate.Accept(rewriter);

        // Assert
        result.Should().BeSameAs(negate); // No change, so same reference
    }

    [Fact]
    public void ExpressionRewriter_FunctionExpression_PreserveOptimization()
    {
        // Arrange
        var rewriter = new ExpressionRewriter();
        var argument = Expression.Variable("x");
        var function = new FunctionExpression("sin", argument);

        // Act
        var result = function.Accept(rewriter);

        // Assert
        result.Should().BeSameAs(function); // No change, so same reference
    }

    private class CountingVisitor : ExpressionVisitor<int>
    {
        public override int VisitConstant(ConstantExpression expression) => 1;
        public override int VisitVariable(VariableExpression expression) => 1;
        public override int VisitAdd(AddExpression expression) => 1 + expression.Left.Accept(this) + expression.Right.Accept(this);
        public override int VisitSubtract(SubtractExpression expression) => 1 + expression.Left.Accept(this) + expression.Right.Accept(this);
        public override int VisitMultiply(MultiplyExpression expression) => 1 + expression.Left.Accept(this) + expression.Right.Accept(this);
        public override int VisitDivide(DivideExpression expression) => 1 + expression.Left.Accept(this) + expression.Right.Accept(this);
        public override int VisitPower(PowerExpression expression) => 1 + expression.Base.Accept(this) + expression.Exponent.Accept(this);
        public override int VisitNegate(NegateExpression expression) => 1 + expression.Operand.Accept(this);
        public override int VisitFunction(FunctionExpression expression) => 1 + expression.Argument.Accept(this);
    }

    [Fact]
    public void ExpressionVisitor_CountingVisitor_CountsNodesCorrectly()
    {
        // Arrange
        var visitor = new CountingVisitor();
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var two = Expression.Constant(new Rational(2, 1));
        var expr = (x + y) * two; // 5 nodes: *, +, x, y, 2

        // Act
        var count = expr.Accept(visitor);

        // Assert
        count.Should().Be(5);
    }
}
