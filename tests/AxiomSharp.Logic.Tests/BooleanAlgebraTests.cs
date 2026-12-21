using AxiomSharp.Logic;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Logic.Tests;

/// <summary>
/// Tests for Boolean algebra laws and logical equivalences
/// Based on fundamental laws of Boolean algebra and propositional logic
/// </summary>
public class BooleanAlgebraTests
{
    [Fact]
    public void IdentityLaws_AndWithTrue_IsEquivalentToOriginal()
    {
        // Law: p ∧ T ≡ p
        var p = PropositionalLogic.Variable("p");
        var expr1 = PropositionalLogic.And(p, PropositionalLogic.True);
        var expr2 = p;

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void IdentityLaws_OrWithFalse_IsEquivalentToOriginal()
    {
        // Law: p ∨ F ≡ p
        var p = PropositionalLogic.Variable("p");
        var expr1 = PropositionalLogic.Or(p, PropositionalLogic.False);
        var expr2 = p;

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void NullLaws_AndWithFalse_IsEquivalentToFalse()
    {
        // Law: p ∧ F ≡ F
        var p = PropositionalLogic.Variable("p");
        var expr1 = PropositionalLogic.And(p, PropositionalLogic.False);
        var expr2 = PropositionalLogic.False;

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void NullLaws_OrWithTrue_IsEquivalentToTrue()
    {
        // Law: p ∨ T ≡ T
        var p = PropositionalLogic.Variable("p");
        var expr1 = PropositionalLogic.Or(p, PropositionalLogic.True);
        var expr2 = PropositionalLogic.True;

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void IdempotentLaws_AndWithSelf_IsEquivalentToSelf()
    {
        // Law: p ∧ p ≡ p
        var p = PropositionalLogic.Variable("p");
        var expr1 = PropositionalLogic.And(p, p);
        var expr2 = p;

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void IdempotentLaws_OrWithSelf_IsEquivalentToSelf()
    {
        // Law: p ∨ p ≡ p
        var p = PropositionalLogic.Variable("p");
        var expr1 = PropositionalLogic.Or(p, p);
        var expr2 = p;

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void ComplementLaws_AndWithNegation_IsEquivalentToFalse()
    {
        // Law: p ∧ ¬p ≡ F
        var p = PropositionalLogic.Variable("p");
        var expr1 = PropositionalLogic.And(p, PropositionalLogic.Not(p));
        var expr2 = PropositionalLogic.False;

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void ComplementLaws_OrWithNegation_IsEquivalentToTrue()
    {
        // Law: p ∨ ¬p ≡ T
        var p = PropositionalLogic.Variable("p");
        var expr1 = PropositionalLogic.Or(p, PropositionalLogic.Not(p));
        var expr2 = PropositionalLogic.True;

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void CommutativeLaws_AndIsCommutative()
    {
        // Law: p ∧ q ≡ q ∧ p
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var expr1 = PropositionalLogic.And(p, q);
        var expr2 = PropositionalLogic.And(q, p);

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void CommutativeLaws_OrIsCommutative()
    {
        // Law: p ∨ q ≡ q ∨ p
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var expr1 = PropositionalLogic.Or(p, q);
        var expr2 = PropositionalLogic.Or(q, p);

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void AssociativeLaws_AndIsAssociative()
    {
        // Law: (p ∧ q) ∧ r ≡ p ∧ (q ∧ r)
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        var expr1 = PropositionalLogic.And(PropositionalLogic.And(p, q), r);
        var expr2 = PropositionalLogic.And(p, PropositionalLogic.And(q, r));

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void AssociativeLaws_OrIsAssociative()
    {
        // Law: (p ∨ q) ∨ r ≡ p ∨ (q ∨ r)
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        var expr1 = PropositionalLogic.Or(PropositionalLogic.Or(p, q), r);
        var expr2 = PropositionalLogic.Or(p, PropositionalLogic.Or(q, r));

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void DistributiveLaws_AndOverOr()
    {
        // Law: p ∧ (q ∨ r) ≡ (p ∧ q) ∨ (p ∧ r)
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        var expr1 = PropositionalLogic.And(p, PropositionalLogic.Or(q, r));
        var expr2 = PropositionalLogic.Or(
            PropositionalLogic.And(p, q),
            PropositionalLogic.And(p, r)
        );

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void DistributiveLaws_OrOverAnd()
    {
        // Law: p ∨ (q ∧ r) ≡ (p ∨ q) ∧ (p ∨ r)
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        var expr1 = PropositionalLogic.Or(p, PropositionalLogic.And(q, r));
        var expr2 = PropositionalLogic.And(
            PropositionalLogic.Or(p, q),
            PropositionalLogic.Or(p, r)
        );

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void DeMorganLaws_NotAndBecomesOrNot()
    {
        // Law: ¬(p ∧ q) ≡ ¬p ∨ ¬q
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");

        var expr1 = PropositionalLogic.Not(PropositionalLogic.And(p, q));
        var expr2 = PropositionalLogic.Or(
            PropositionalLogic.Not(p),
            PropositionalLogic.Not(q)
        );

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void DeMorganLaws_NotOrBecomesAndNot()
    {
        // Law: ¬(p ∨ q) ≡ ¬p ∧ ¬q
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");

        var expr1 = PropositionalLogic.Not(PropositionalLogic.Or(p, q));
        var expr2 = PropositionalLogic.And(
            PropositionalLogic.Not(p),
            PropositionalLogic.Not(q)
        );

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void DoubleNegationLaw_NotNotP_IsEquivalentToP()
    {
        // Law: ¬¬p ≡ p
        var p = PropositionalLogic.Variable("p");
        var expr1 = PropositionalLogic.Not(PropositionalLogic.Not(p));
        var expr2 = p;

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void AbsorptionLaws_AndAbsorbsOr()
    {
        // Law: p ∧ (p ∨ q) ≡ p
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");

        var expr1 = PropositionalLogic.And(p, PropositionalLogic.Or(p, q));
        var expr2 = p;

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void AbsorptionLaws_OrAbsorbsAnd()
    {
        // Law: p ∨ (p ∧ q) ≡ p
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");

        var expr1 = PropositionalLogic.Or(p, PropositionalLogic.And(p, q));
        var expr2 = p;

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void ImplicationEquivalence_PImpliesQ_IsEquivalentToNotPOrQ()
    {
        // Law: p → q ≡ ¬p ∨ q
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");

        var expr1 = PropositionalLogic.Implies(p, q);
        var expr2 = PropositionalLogic.Or(PropositionalLogic.Not(p), q);

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void BiconditionalEquivalence_PIffQ_IsEquivalentToImplicationBothWays()
    {
        // Law: p ↔ q ≡ (p → q) ∧ (q → p)
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");

        var expr1 = PropositionalLogic.Iff(p, q);
        var expr2 = PropositionalLogic.And(
            PropositionalLogic.Implies(p, q),
            PropositionalLogic.Implies(q, p)
        );

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void BiconditionalEquivalence_PIffQ_IsEquivalentToXorNegation()
    {
        // Law: p ↔ q ≡ ¬(p ⊕ q)
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");

        var expr1 = PropositionalLogic.Iff(p, q);
        var expr2 = PropositionalLogic.Not(PropositionalLogic.Xor(p, q));

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void ContrapositiveLaw_PImpliesQ_IsEquivalentToNotQImpliesNotP()
    {
        // Law: p → q ≡ ¬q → ¬p
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");

        var expr1 = PropositionalLogic.Implies(p, q);
        var expr2 = PropositionalLogic.Implies(PropositionalLogic.Not(q), PropositionalLogic.Not(p));

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void ExportationLaw_NestedImplication_IsEquivalentToConjunctionImplication()
    {
        // Law: (p ∧ q) → r ≡ p → (q → r)
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        var expr1 = PropositionalLogic.Implies(PropositionalLogic.And(p, q), r);
        var expr2 = PropositionalLogic.Implies(p, PropositionalLogic.Implies(q, r));

        // Act & Assert
        PropositionalLogic.AreEquivalent(expr1, expr2).Should().BeTrue();
    }

    [Fact]
    public void ModusPonens_ValidInference_IsTautology()
    {
        // Modus Ponens: ((p → q) ∧ p) → q is a tautology
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");

        var modusPonens = PropositionalLogic.Implies(
            PropositionalLogic.And(PropositionalLogic.Implies(p, q), p),
            q
        );

        // Act & Assert
        PropositionalLogic.IsTautology(modusPonens).Should().BeTrue();
    }

    [Fact]
    public void ModusTollens_ValidInference_IsTautology()
    {
        // Modus Tollens: ((p → q) ∧ ¬q) → ¬p is a tautology
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");

        var modusTollens = PropositionalLogic.Implies(
            PropositionalLogic.And(PropositionalLogic.Implies(p, q), PropositionalLogic.Not(q)),
            PropositionalLogic.Not(p)
        );

        // Act & Assert
        PropositionalLogic.IsTautology(modusTollens).Should().BeTrue();
    }

    [Fact]
    public void HypotheticalSyllogism_ValidInference_IsTautology()
    {
        // Hypothetical Syllogism: ((p → q) ∧ (q → r)) → (p → r) is a tautology
        var p = PropositionalLogic.Variable("p");
        var q = PropositionalLogic.Variable("q");
        var r = PropositionalLogic.Variable("r");

        var hypotheticalSyllogism = PropositionalLogic.Implies(
            PropositionalLogic.And(
                PropositionalLogic.Implies(p, q),
                PropositionalLogic.Implies(q, r)
            ),
            PropositionalLogic.Implies(p, r)
        );

        // Act & Assert
        PropositionalLogic.IsTautology(hypotheticalSyllogism).Should().BeTrue();
    }
}
