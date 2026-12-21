using AxiomSharp.Logic;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Logic.Tests;

/// <summary>
/// Tests for Propositional Logic
/// </summary>
public class BooleanAlgebraCanonTests
{
    [Fact]
    public void TruthTable_BasicOperations_ShouldMatchTruthTable()
    {
        var p = BooleanExpression.Variable("p");
        var q = BooleanExpression.Variable("q");

        // Test all combinations
        var testCases = new[]
        {
        new { p = false, q = false },
        new { p = false, q = true },
        new { p = true, q = false },
        new { p = true, q = true }
    };

        foreach (var testCase in testCases)
        {
            var variables = new Dictionary<string, bool>
            {
                ["p"] = testCase.p,
                ["q"] = testCase.q
            };

            // AND operation (p ∧ q)
            var andResult = p.And(q).Evaluate(variables);
            var expectedAnd = testCase.p && testCase.q;
            Assert.Equal(expectedAnd, andResult);

            // OR operation (p ∨ q)
            var orResult = p.Or(q).Evaluate(variables);
            var expectedOr = testCase.p || testCase.q;
            Assert.Equal(expectedOr, orResult);

            // NOT operation (¬p)
            var notResult = p.Not().Evaluate(variables);
            var expectedNot = !testCase.p;
            Assert.Equal(expectedNot, notResult);

            // XOR operation (p ⊕ q)
            var xorResult = p.Xor(q).Evaluate(variables);
            var expectedXor = testCase.p ^ testCase.q;
            Assert.Equal(expectedXor, xorResult);
        }
    }

    [Theory]
    [InlineData("p", "q", true)]  // p ∧ q = q ∧ p
    [InlineData("a", "b", true)]  // a ∧ b = b ∧ a
    public void CommutativeLaws_ShouldHold(string var1, string var2, bool expected)
    {
        // Arrange
        var p = BooleanExpression.Variable(var1);
        var q = BooleanExpression.Variable(var2);

        // Act
        var leftConjunction = p.And(q);
        var rightConjunction = q.And(p);
        var leftDisjunction = p.Or(q);
        var rightDisjunction = q.Or(p);

        // Assert - Commutative laws.1
        BooleanAlgebra.GenerateTruthTable(leftConjunction).Rows
            .Select(r => r.Result)
            .SequenceEqual(BooleanAlgebra.GenerateTruthTable(rightConjunction).Rows.Select(r => r.Result))
            .Should().Be(expected);

        BooleanAlgebra.GenerateTruthTable(leftDisjunction).Rows
            .Select(r => r.Result)
            .SequenceEqual(BooleanAlgebra.GenerateTruthTable(rightDisjunction).Rows.Select(r => r.Result))
            .Should().Be(expected);
    }

    [Fact]
    public void AssociativeLaws_ShouldHold()
    {
        // Arrange
        var p = BooleanExpression.Variable("p");
        var q = BooleanExpression.Variable("q");
        var r = BooleanExpression.Variable("r");

        // Act
        var leftAssocConjunction = p.And(q.And(r));
        var rightAssocConjunction = p.And(q).And(r);
        var leftAssocDisjunction = p.Or(q.Or(r));
        var rightAssocDisjunction = p.Or(q).Or(r);

        // Assert - Associative laws: p∧(q∧r) = (p∧q)∧r
        var leftTable = BooleanAlgebra.GenerateTruthTable(leftAssocConjunction);
        var rightTable = BooleanAlgebra.GenerateTruthTable(rightAssocConjunction);

        for (int i = 0; i < leftTable.Rows.Count; i++)
        {
            leftTable.Rows[i].Result.Should().Be(rightTable.Rows[i].Result);
        }

        // Assert disjunction associativity: p∨(q∨r) = (p∨q)∨r
        leftTable = BooleanAlgebra.GenerateTruthTable(leftAssocDisjunction);
        rightTable = BooleanAlgebra.GenerateTruthTable(rightAssocDisjunction);

        for (int i = 0; i < leftTable.Rows.Count; i++)
        {
            leftTable.Rows[i].Result.Should().Be(rightTable.Rows[i].Result);
        }
    }
}
