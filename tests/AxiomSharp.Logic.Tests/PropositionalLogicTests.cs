using AxiomSharp.Logic;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Logic.Tests;

/// <summary>
/// Tests for PropositionalLogic class methods
/// Testing tautologies, contradictions, satisfiability, and normal forms
/// </summary>
public class PropositionalLogicTests
{
    [Fact]
    public void IsTautology_TrueConstant_ReturnsTrue()
    {
        // Arrange
        var expr = PropositionalLogic.True;

        // Act
        var result = PropositionalLogic.IsTautology(expr);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsTautology_POrNotP_ReturnsTrue()
    {
        // Arrange: p OR (NOT p) - Law of Excluded Middle
        var p = PropositionalLogic.Variable("p");
        var expr = PropositionalLogic.Or(p, PropositionalLogic.Not(p));

        // Act
        var result = PropositionalLogic.IsTautology(expr);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsTautology_SimpleVariable_ReturnsFalse()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");

        // Act
        var result = PropositionalLogic.IsTautology(p);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void IsContradiction_FalseConstant_ReturnsTrue()
    {
        // Arrange
        var expr = PropositionalLogic.False;

        // Act
        var result = PropositionalLogic.IsContradiction(expr);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsContradiction_PAndNotP_ReturnsTrue()
    {
        // Arrange: p AND (NOT p) - Contradiction
        var p = PropositionalLogic.Variable("p");
        var expr = PropositionalLogic.And(p, PropositionalLogic.Not(p));

        // Act
        var result = PropositionalLogic.IsContradiction(expr);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsContradiction_SimpleVariable_ReturnsFalse()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");

        // Act
        var result = PropositionalLogic.IsContradiction(p);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void IsSatisfiable_SimpleVariable_ReturnsTrue()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");

        // Act
        var result = PropositionalLogic.IsSatisfiable(p);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsSatisfiable_Contradiction_ReturnsFalse()
    {
        // Arrange: p AND (NOT p)
        var p = PropositionalLogic.Variable("p");
        var expr = PropositionalLogic.And(p, PropositionalLogic.Not(p));

        // Act
        var result = PropositionalLogic.IsSatisfiable(expr);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void FindSatisfyingAssignments_SimpleVariable_ReturnsCorrectAssignments()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");

        // Act
        var assignments = PropositionalLogic.FindSatisfyingAssignments(p).ToList();

        // Assert
        assignments.Should().HaveCount(1);
        assignments[0]["p"].Should().BeTrue();
    }

    [Fact]
    public void FindSatisfyingAssignments_POrQ_ReturnsThreeAssignments()
    {
        // Arrange: p OR q (satisfiable when at least one is true)
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var expr = PropositionalLogic.Or(p, q);

        // Act
        var assignments = PropositionalLogic.FindSatisfyingAssignments(expr).ToList();

        // Assert
        assignments.Should().HaveCount(3); // (T,T), (T,F), (F,T)

        // Check that false, false is not included
        assignments.Should().NotContain(a => !a["p"] && !a["q"]);
    }

    [Fact]
    public void AreEquivalent_PAndPEquivalentToP_ReturnsTrue()
    {
        // Arrange: p AND p ≡ p (Idempotent Law)
        var p = PropositionalLogic.Variable("p");
        var expr1 = PropositionalLogic.And(p, p);
        var expr2 = p;

        // Act
        var result = PropositionalLogic.AreEquivalent(expr1, expr2);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void AreEquivalent_DeMorganLaw_ReturnsTrue()
    {
        // Arrange: NOT (p AND q) ≡ (NOT p) OR (NOT q)
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");

        var expr1 = PropositionalLogic.Not(PropositionalLogic.And(p, q));
        var expr2 = PropositionalLogic.Or(PropositionalLogic.Not(p), PropositionalLogic.Not(q));

        // Act
        var result = PropositionalLogic.AreEquivalent(expr1, expr2);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void AreEquivalent_DifferentExpressions_ReturnsFalse()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");

        var expr1 = PropositionalLogic.And(p, q);
        var expr2 = PropositionalLogic.Or(p, q);

        // Act
        var result = PropositionalLogic.AreEquivalent(expr1, expr2);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void GenerateTruthTable_SimpleVariable_ReturnsCorrectTable()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");

        // Act
        var truthTable = PropositionalLogic.GenerateTruthTable(p).ToList();

        // Assert
        truthTable.Should().HaveCount(2);

        var falseRow = truthTable.First(row => !row.Variables["p"]);
        var trueRow = truthTable.First(row => row.Variables["p"]);

        falseRow.Result.Should().BeFalse();
        trueRow.Result.Should().BeTrue();
    }

    [Fact]
    public void GenerateTruthTable_PAndQ_ReturnsCorrectTable()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var expr = PropositionalLogic.And(p, q);

        // Act
        var truthTable = PropositionalLogic.GenerateTruthTable(expr).ToList();

        // Assert
        truthTable.Should().HaveCount(4);

        var trueTrueRow = truthTable.First(row => row.Variables["p"] && row.Variables["q"]);
        var trueFalseRow = truthTable.First(row => row.Variables["p"] && !row.Variables["q"]);
        var falseTrueRow = truthTable.First(row => !row.Variables["p"] && row.Variables["q"]);
        var falseFalseRow = truthTable.First(row => !row.Variables["p"] && !row.Variables["q"]);

        trueTrueRow.Result.Should().BeTrue();
        trueFalseRow.Result.Should().BeFalse();
        falseTrueRow.Result.Should().BeFalse();
        falseFalseRow.Result.Should().BeFalse();
    }

    [Fact]
    public void ToDNF_SimpleVariable_ReturnsVariable()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");

        // Act
        var dnf = PropositionalLogic.ToDNF(p);

        // Assert
        dnf.Should().BeOfType<BooleanVariable>();
        var variables = new Dictionary<string, bool> { ["p"] = true };
        dnf.Evaluate(variables).Should().BeTrue();
    }

    [Fact]
    public void ToDNF_PAndQ_ReturnsCorrectDNF()
    {
        // Arrange
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var expr = PropositionalLogic.And(p, q);

        // Act
        var dnf = PropositionalLogic.ToDNF(expr);

        // Assert
        // Should be equivalent to original expression
        PropositionalLogic.AreEquivalent(expr, dnf).Should().BeTrue();
    }

    [Fact]
    public void ToDNF_Contradiction_ReturnsFalse()
    {
        // Arrange: p AND (NOT p)
        var p = PropositionalLogic.Variable("p");
        var expr = PropositionalLogic.And(p, PropositionalLogic.Not(p));

        // Act
        var dnf = PropositionalLogic.ToDNF(expr);

        // Assert
        dnf.Should().BeEquivalentTo(PropositionalLogic.False);
    }

    [Theory]
    [InlineData(true, true, true)]   // T ∧ T = T
    [InlineData(true, false, false)] // T ∧ F = F
    [InlineData(false, true, false)] // F ∧ T = F
    [InlineData(false, false, false)] // F ∧ F = F
    public void AndOperation_TruthTable_IsCorrect(bool p, bool q, bool expected)
    {
        // Arrange
        var pVar = PropositionalLogic.Variable("p");
        var qVar = PropositionalLogic.Variable("q");
        var expr = PropositionalLogic.And(pVar, qVar);
        var variables = new Dictionary<string, bool> { ["p"] = p, ["q"] = q };

        // Act
        var result = expr.Evaluate(variables);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(true, true, true)]   // T ∨ T = T
    [InlineData(true, false, true)]  // T ∨ F = T
    [InlineData(false, true, true)]  // F ∨ T = T
    [InlineData(false, false, false)] // F ∨ F = F
    public void OrOperation_TruthTable_IsCorrect(bool p, bool q, bool expected)
    {
        // Arrange
        var pVar = PropositionalLogic.Variable("p");
        var qVar = PropositionalLogic.Variable("q");
        var expr = PropositionalLogic.Or(pVar, qVar);
        var variables = new Dictionary<string, bool> { ["p"] = p, ["q"] = q };

        // Act
        var result = expr.Evaluate(variables);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(true, true, false)]  // T ⊕ T = F
    [InlineData(true, false, true)]  // T ⊕ F = T
    [InlineData(false, true, true)]  // F ⊕ T = T
    [InlineData(false, false, false)] // F ⊕ F = F
    public void XorOperation_TruthTable_IsCorrect(bool p, bool q, bool expected)
    {
        // Arrange
        var pVar = PropositionalLogic.Variable("p");
        var qVar = PropositionalLogic.Variable("q");
        var expr = PropositionalLogic.Xor(pVar, qVar);
        var variables = new Dictionary<string, bool> { ["p"] = p, ["q"] = q };

        // Act
        var result = expr.Evaluate(variables);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(true, true, true)]   // T → T = T
    [InlineData(true, false, false)] // T → F = F
    [InlineData(false, true, true)]  // F → T = T
    [InlineData(false, false, true)] // F → F = T
    public void ImpliesOperation_TruthTable_IsCorrect(bool p, bool q, bool expected)
    {
        // Arrange
        var pVar = PropositionalLogic.Variable("p");
        var qVar = PropositionalLogic.Variable("q");
        var expr = PropositionalLogic.Implies(pVar, qVar);
        var variables = new Dictionary<string, bool> { ["p"] = p, ["q"] = q };

        // Act
        var result = expr.Evaluate(variables);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(true, true, true)]   // T ↔ T = T
    [InlineData(true, false, false)] // T ↔ F = F
    [InlineData(false, true, false)] // F ↔ T = F
    [InlineData(false, false, true)] // F ↔ F = T
    public void IffOperation_TruthTable_IsCorrect(bool p, bool q, bool expected)
    {
        // Arrange
        var pVar = PropositionalLogic.Variable("p");
        var qVar = PropositionalLogic.Variable("q");
        var expr = PropositionalLogic.Iff(pVar, qVar);
        var variables = new Dictionary<string, bool> { ["p"] = p, ["q"] = q };

        // Act
        var result = expr.Evaluate(variables);

        // Assert
        result.Should().Be(expected);
    }
}
