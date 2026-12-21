using AxiomSharp.Logic;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Logic.Tests;

/// <summary>
/// Tests for the visitor pattern with Boolean expressions
/// Tests the IBooleanExpressionVisitor interface
/// </summary>
public class BooleanVisitorTests
{
    /// <summary>
    /// Mock visitor for testing purposes - counts operations
    /// </summary>
    private class OperationCountVisitor : IBooleanExpressionVisitor<int>
    {
        public int VisitConstant(BooleanConstant constant) => 0;
        public int VisitVariable(BooleanVariable variable) => 0;
        public int VisitNot(NotExpression not) => 1 + not.Operand.Accept(this);
        public int VisitAnd(AndExpression and) => 1 + and.Left.Accept(this) + and.Right.Accept(this);
        public int VisitOr(OrExpression or) => 1 + or.Left.Accept(this) + or.Right.Accept(this);
        public int VisitXor(XorExpression xor) => 1 + xor.Left.Accept(this) + xor.Right.Accept(this);
        public int VisitImplies(ImpliesExpression implies) => 1 + implies.Antecedent.Accept(this) + implies.Consequent.Accept(this);
        public int VisitIff(IffExpression iff) => 1 + iff.Left.Accept(this) + iff.Right.Accept(this);
    }

    /// <summary>
    /// Mock visitor for testing purposes - converts to string representation
    /// </summary>
    private class StringRepresentationVisitor : IBooleanExpressionVisitor<string>
    {
        public string VisitConstant(BooleanConstant constant) => constant.Value.ToString().ToUpper();
        public string VisitVariable(BooleanVariable variable) => variable.Name;
        public string VisitNot(NotExpression not) => $"¬({not.Operand.Accept(this)})";
        public string VisitAnd(AndExpression and) => $"({and.Left.Accept(this)} ∧ {and.Right.Accept(this)})";
        public string VisitOr(OrExpression or) => $"({or.Left.Accept(this)} ∨ {or.Right.Accept(this)})";
        public string VisitXor(XorExpression xor) => $"({xor.Left.Accept(this)} ⊕ {xor.Right.Accept(this)})";
        public string VisitImplies(ImpliesExpression implies) => $"({implies.Antecedent.Accept(this)} → {implies.Consequent.Accept(this)})";
        public string VisitIff(IffExpression iff) => $"({iff.Left.Accept(this)} ↔ {iff.Right.Accept(this)})";
    }

    [Fact]
    public void Accept_BooleanConstant_CallsVisitConstant()
    {
        // Arrange
        var constant = PropositionalLogic.True;
        var visitor = new StringRepresentationVisitor();

        // Act
        var result = constant.Accept(visitor);

        // Assert
        result.Should().Be("TRUE");
    }

    [Fact]
    public void Accept_BooleanVariable_CallsVisitVariable()
    {
        // Arrange
        var variable = PropositionalLogic.Variable("p");
        var visitor = new StringRepresentationVisitor();

        // Act
        var result = variable.Accept(visitor);

        // Assert
        result.Should().Be("p");
    }

    [Fact]
    public void Accept_NotExpression_CallsVisitNot()
    {
        // Arrange
        var notExpr = PropositionalLogic.Not(PropositionalLogic.Variable("p"));
        var visitor = new StringRepresentationVisitor();

        // Act
        var result = notExpr.Accept(visitor);

        // Assert
        result.Should().Be("¬(p)");
    }

    [Fact]
    public void Accept_AndExpression_CallsVisitAnd()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var andExpr = PropositionalLogic.And(p, q);
        var visitor = new StringRepresentationVisitor();

        // Act
        var result = andExpr.Accept(visitor);

        // Assert
        result.Should().Be("(p ∧ q)");
    }

    [Fact]
    public void Accept_OrExpression_CallsVisitOr()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var orExpr = PropositionalLogic.Or(p, q);
        var visitor = new StringRepresentationVisitor();

        // Act
        var result = orExpr.Accept(visitor);

        // Assert
        result.Should().Be("(p ∨ q)");
    }

    [Fact]
    public void Accept_XorExpression_CallsVisitXor()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var xorExpr = PropositionalLogic.Xor(p, q);
        var visitor = new StringRepresentationVisitor();

        // Act
        var result = xorExpr.Accept(visitor);

        // Assert
        result.Should().Be("(p ⊕ q)");
    }

    [Fact]
    public void Accept_ImpliesExpression_CallsVisitImplies()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var impliesExpr = PropositionalLogic.Implies(p, q);
        var visitor = new StringRepresentationVisitor();

        // Act
        var result = impliesExpr.Accept(visitor);

        // Assert
        result.Should().Be("(p → q)");
    }

    [Fact]
    public void Accept_IffExpression_CallsVisitIff()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var iffExpr = PropositionalLogic.Iff(p, q);
        var visitor = new StringRepresentationVisitor();

        // Act
        var result = iffExpr.Accept(visitor);

        // Assert
        result.Should().Be("(p ↔ q)");
    }

    [Fact]
    public void Accept_ComplexExpression_HandlesNestedStructure()
    {
        // Arrange: (p AND q) OR (NOT r)
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        var complex = PropositionalLogic.Or(
            PropositionalLogic.And(p, q),
            PropositionalLogic.Not(r)
        );
        var visitor = new StringRepresentationVisitor();

        // Act
        var result = complex.Accept(visitor);

        // Assert
        result.Should().Be("((p ∧ q) ∨ ¬(r))");
    }

    [Fact]
    public void Accept_OperationCounter_CountsCorrectly()
    {
        // Arrange: (p AND q) OR (NOT r) - should have 3 operations
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        var complex = PropositionalLogic.Or(
            PropositionalLogic.And(p, q),
            PropositionalLogic.Not(r)
        );
        var visitor = new OperationCountVisitor();

        // Act
        var count = complex.Accept(visitor);

        // Assert
        count.Should().Be(3); // OR + AND + NOT = 3 operations
    }

    [Fact]
    public void Accept_SimpleVariable_CountsZeroOperations()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");
        var visitor = new OperationCountVisitor();

        // Act
        var count = p.Accept(visitor);

        // Assert
        count.Should().Be(0); // Variables and constants count as 0 operations
    }

    [Fact]
    public void Accept_ComplexNestedExpression_ProducesCorrectString()
    {
        // Arrange: ((p → q) ∧ (q → r)) → (p → r) - Transitivity of implication
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        var premise = PropositionalLogic.And(
            PropositionalLogic.Implies(p, q),
            PropositionalLogic.Implies(q, r)
        );
        var conclusion = PropositionalLogic.Implies(p, r);
        var transitivity = PropositionalLogic.Implies(premise, conclusion);

        var visitor = new StringRepresentationVisitor();

        // Act
        var result = transitivity.Accept(visitor);

        // Assert
        result.Should().Be("(((p → q) ∧ (q → r)) → (p → r))");
    }

    [Fact]
    public void Accept_DeMorganExpression_ProducesCorrectString()
    {
        // Arrange: ¬(p ∧ q) ↔ (¬p ∨ ¬q) - De Morgan's Law
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");

        var leftSide = PropositionalLogic.Not(PropositionalLogic.And(p, q));
        var rightSide = PropositionalLogic.Or(
            PropositionalLogic.Not(p),
            PropositionalLogic.Not(q)
        );
        var deMorgan = PropositionalLogic.Iff(leftSide, rightSide);

        var visitor = new StringRepresentationVisitor();

        // Act
        var result = deMorgan.Accept(visitor);

        // Assert
        result.Should().Be("(¬((p ∧ q)) ↔ (¬(p) ∨ ¬(q)))");
    }

    [Fact]
    public void Accept_MultipleOperations_CountsAllOperations()
    {
        // Arrange: ((p AND q) OR r) XOR (NOT s) - should have 4 operations
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");
        var s = PropositionalLogic.Variable("s");

        var complex = PropositionalLogic.Xor(
            PropositionalLogic.Or(
                PropositionalLogic.And(p, q),
                r
            ),
            PropositionalLogic.Not(s)
        );
        var visitor = new OperationCountVisitor();

        // Act
        var count = complex.Accept(visitor);

        // Assert
        count.Should().Be(4); // XOR + OR + AND + NOT = 4 operations
    }
}
