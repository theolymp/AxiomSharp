using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.Sets;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Sets.Tests;

/// <summary>
/// Tests for the visitor pattern with set expressions
/// Tests the ISetExpressionVisitor interface
/// </summary>
public class SetVisitorTests
{
    /// <summary>
    /// Mock visitor for testing purposes
    /// </summary>
    private class MockSetVisitor : ISetExpressionVisitor<string>
    {
        public string VisitFiniteSet(FiniteSetExpression finiteSet)
            => $"FiniteSet({finiteSet.Elements.Count} elements)";

        public string VisitEmptySet(EmptySetExpression emptySet)
            => "EmptySet";

        public string VisitUniversalSet(UniversalSetExpression universalSet)
            => $"UniversalSet({universalSet.Domain})";

        public string VisitSymbolicSet(SymbolicSetExpression symbolicSet)
            => $"SymbolicSet({symbolicSet.VariableExpr} | {symbolicSet.Predicate})";

        public string VisitSetUnion(SetUnionExpression union)
            => $"Union({union.Left.Accept(this)}, {union.Right.Accept(this)})";

        public string VisitSetIntersection(SetIntersectionExpression intersection)
            => $"Intersection({intersection.Left.Accept(this)}, {intersection.Right.Accept(this)})";

        public string VisitSetDifference(SetDifferenceExpression difference)
            => $"Difference({difference.Left.Accept(this)}, {difference.Right.Accept(this)})";

        public string VisitSetComplement(SetComplementExpression complement)
            => $"Complement({complement.Set.Accept(this)}, {complement.UniversalSet.Accept(this)})";

        public string VisitPowerSet(PowerSetExpression powerSet)
            => $"PowerSet({powerSet.Set.Accept(this)})";

        public string VisitCartesianProduct(CartesianProductExpression product)
            => $"CartesianProduct({product.Left.Accept(this)}, {product.Right.Accept(this)})";

        public string VisitSetCardinality(SetCardinalityExpression cardinality)
            => $"Cardinality({cardinality.Set.Accept(this)})";

        public string VisitSetMembership(SetMembershipExpression membership)
            => $"Membership({membership.Element}, {membership.Set.Accept(this)})";

        public string VisitSetSubset(SetSubsetExpression subset)
            => $"Subset({subset.Left.Accept(this)}, {subset.Right.Accept(this)})";

        // IExpressionVisitor<T> methods (not set-specific)
        public string VisitConstant(ConstantExpression constant) => constant.ToString();
        public string VisitVariable(VariableExpression variable) => variable.ToString();
        public string VisitAdd(AddExpression add) => add.ToString();
        public string VisitSubtract(SubtractExpression subtract) => subtract.ToString();
        public string VisitMultiply(MultiplyExpression multiply) => multiply.ToString();
        public string VisitDivide(DivideExpression divide) => divide.ToString();
        public string VisitPower(PowerExpression power) => power.ToString();
        public string VisitFunction(FunctionExpression function) => function.ToString();
        public string VisitNegate(NegateExpression negate) => negate.ToString();
    }

    [Fact]
    public void Accept_FiniteSet_CallsVisitFiniteSet()
    {
        // Arrange
        var finiteSet = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var visitor = new MockSetVisitor();

        // Act
        var result = finiteSet.Accept(visitor);

        // Assert
        result.Should().Be("FiniteSet(2 elements)");
    }

    [Fact]
    public void Accept_EmptySet_CallsVisitEmptySet()
    {
        // Arrange
        var emptySet = SetExpression.Empty;
        var visitor = new MockSetVisitor();

        // Act
        var result = emptySet.Accept(visitor);

        // Assert
        result.Should().Be("EmptySet");
    }

    [Fact]
    public void Accept_UniversalSet_CallsVisitUniversalSet()
    {
        // Arrange
        var universe = SetExpression.Universal(Expression.Variable("U"));
        var visitor = new MockSetVisitor();

        // Act
        var result = universe.Accept(visitor);

        // Assert
        result.Should().Be("UniversalSet(U)");
    }

    [Fact]
    public void Accept_SymbolicSet_CallsVisitSymbolicSet()
    {
        // Arrange
        var variable = Expression.Variable("x");
        var predicate = variable + Expression.Constant(1);
        var symbolicSet = SetExpression.Where(variable, predicate);
        var visitor = new MockSetVisitor();

        // Act
        var result = symbolicSet.Accept(visitor);

        // Assert
        result.Should().Contain("SymbolicSet");
        result.Should().Contain("x");
    }

    [Fact]
    public void Accept_SetUnion_CallsVisitSetUnion()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var setB = SetExpression.FiniteSet(Expression.Constant(2));
        var union = setA.Union(setB);
        var visitor = new MockSetVisitor();

        // Act
        var result = union.Accept(visitor);

        // Assert
        result.Should().StartWith("Union(");
        result.Should().Contain("FiniteSet(1 elements)");
    }

    [Fact]
    public void Accept_SetIntersection_CallsVisitSetIntersection()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var setB = SetExpression.FiniteSet(Expression.Constant(2));
        var intersection = setA.Intersect(setB);
        var visitor = new MockSetVisitor();

        // Act
        var result = intersection.Accept(visitor);

        // Assert
        result.Should().StartWith("Intersection(");
        result.Should().Contain("FiniteSet(1 elements)");
    }

    [Fact]
    public void Accept_SetDifference_CallsVisitSetDifference()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var setB = SetExpression.FiniteSet(Expression.Constant(2));
        var difference = setA.Difference(setB);
        var visitor = new MockSetVisitor();

        // Act
        var result = difference.Accept(visitor);

        // Assert
        result.Should().StartWith("Difference(");
        result.Should().Contain("FiniteSet(1 elements)");
    }

    [Fact]
    public void Accept_SetComplement_CallsVisitSetComplement()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var universe = SetExpression.Universal(Expression.Variable("U"));
        var complement = setA.Complement(universe);
        var visitor = new MockSetVisitor();

        // Act
        var result = complement.Accept(visitor);

        // Assert
        result.Should().StartWith("Complement(");
        result.Should().Contain("FiniteSet(1 elements)");
        result.Should().Contain("UniversalSet(U)");
    }

    [Fact]
    public void Accept_PowerSet_CallsVisitPowerSet()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var powerSet = setA.PowerSet;
        var visitor = new MockSetVisitor();

        // Act
        var result = powerSet.Accept(visitor);

        // Assert
        result.Should().StartWith("PowerSet(");
        result.Should().Contain("FiniteSet(1 elements)");
    }

    [Fact]
    public void Accept_CartesianProduct_CallsVisitCartesianProduct()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var setB = SetExpression.FiniteSet(Expression.Constant(2));
        var product = setA.CartesianProduct(setB);
        var visitor = new MockSetVisitor();

        // Act
        var result = product.Accept(visitor);

        // Assert
        result.Should().StartWith("CartesianProduct(");
        result.Should().Contain("FiniteSet(1 elements)");
    }

    [Fact]
    public void Accept_SetCardinality_CallsVisitSetCardinality()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var cardinality = setA.Cardinality;
        var visitor = new MockSetVisitor();

        // Act
        var result = cardinality.Accept(visitor);

        // Assert
        result.Should().StartWith("Cardinality(");
        result.Should().Contain("FiniteSet(1 elements)");
    }

    [Fact]
    public void Accept_SetMembership_CallsVisitSetMembership()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var element = Expression.Constant(1);
        var membership = setA.Contains(element);
        var visitor = new MockSetVisitor();

        // Act
        var result = membership.Accept(visitor);

        // Assert
        result.Should().StartWith("Membership(");
        result.Should().Contain("1");
    }

    [Fact]
    public void Accept_SetSubset_CallsVisitSetSubset()
    {
        // Arrange
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var setB = SetExpression.FiniteSet(Expression.Constant(1), Expression.Constant(2));
        var subset = setA.IsSubsetOf(setB);
        var visitor = new MockSetVisitor();

        // Act
        var result = subset.Accept(visitor);

        // Assert
        result.Should().StartWith("Subset(");
        result.Should().Contain("FiniteSet");
    }

    [Fact]
    public void Accept_ComplexExpression_HandlesNestedCalls()
    {
        // Arrange: (A ∪ B) ∩ C
        var setA = SetExpression.FiniteSet(Expression.Constant(1));
        var setB = SetExpression.FiniteSet(Expression.Constant(2));
        var setC = SetExpression.FiniteSet(Expression.Constant(3));
        var complex = (setA | setB) & setC;
        var visitor = new MockSetVisitor();

        // Act
        var result = complex.Accept(visitor);

        // Assert
        result.Should().StartWith("Intersection(");
        result.Should().Contain("Union(");
        result.Should().Contain("FiniteSet(1 elements)");
    }

    [Fact]
    public void Accept_NonSetVisitor_ReturnsOriginalExpression()
    {
        // Arrange
        var finiteSet = SetExpression.FiniteSet(Expression.Constant(1));

        // Use a regular expression visitor that doesn't implement ISetExpressionVisitor
        var nonSetVisitor = new MockExpressionVisitor();

        // Act
        var result = finiteSet.Accept(nonSetVisitor);

        // Assert
        result.Should().Be(finiteSet); // Should return the original expression
    }

    /// <summary>
    /// Mock expression visitor that doesn't implement ISetExpressionVisitor
    /// </summary>
    private class MockExpressionVisitor : IExpressionVisitor<Expression>
    {
        public Expression VisitConstant(ConstantExpression constant) => constant;
        public Expression VisitVariable(VariableExpression variable) => variable;
        public Expression VisitAdd(AddExpression add) => add;
        public Expression VisitSubtract(SubtractExpression subtract) => subtract;
        public Expression VisitMultiply(MultiplyExpression multiply) => multiply;
        public Expression VisitDivide(DivideExpression divide) => divide;
        public Expression VisitPower(PowerExpression power) => power;
        public Expression VisitFunction(FunctionExpression function) => function;
        public Expression VisitNegate(NegateExpression negate) => negate;
    }
}
