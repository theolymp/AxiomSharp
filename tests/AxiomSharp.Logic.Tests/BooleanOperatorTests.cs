using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.Logic.Tests;

/// <summary>Operators, implicit conversions and the parser of <see cref="BooleanExpression"/>.</summary>
public class BooleanOperatorTests
{
    private static readonly BooleanExpression P = BooleanExpression.Variable("p");
    private static readonly BooleanExpression Q = BooleanExpression.Variable("q");
    private static readonly BooleanExpression R = BooleanExpression.Variable("r");

    [Fact]
    public void ShiftIsImplication() => Assert.Equal(P.Implies(Q), P >> Q);

    [Fact]
    public void ShortCircuitOperatorsBuildTheSameTreeAsBitwise()
    {
        Assert.Equal(P & Q, P && Q);
        Assert.Equal(P | Q, P || Q);
        Assert.Equal((P & Q) | R, (P && Q) || R);
    }

    [Fact]
    public void BoolConvertsToConstant()
    {
        BooleanExpression t = true;
        Assert.Equal(BooleanExpression.True, t);
        Assert.Equal(P & BooleanExpression.False, P & false);
        Assert.Equal(P.Implies(BooleanExpression.True), P >> true);
    }

    [Fact]
    public void ClosedFormulaIsUsableAsCondition()
    {
        // ⊤ ∨ (¬⊤ ∧ ⊥) = ⊤; conditions go through operator true
        BooleanExpression closed = BooleanExpression.True | (!BooleanExpression.True & false);
        Assert.True(closed ? true : false);
        if (BooleanExpression.False)
        {
            Assert.Fail("⊥ must be false");
        }

        if (!(BooleanExpression)false) { }
        else
        {
            Assert.Fail("¬⊥ must be true");
        }
    }

    [Fact]
    public void KnownLimit_FormulaWithFreeVariablesIsNotTrueAsCondition()
    {
        // pinned: a formula with free variables has no truth value, `if (p)` and even `if (p | !p)` take the else branch
        Assert.False(P ? true : false);
        Assert.False((P | !P) ? true : false);
    }

    [Fact]
    public void PrintingAFormulaDoesNotEvaluateIt()
    {
        // no implicit bool conversion, so the object overloads are chosen
        Assert.Equal("p", new System.Text.StringBuilder().Append(P).ToString());
    }

    [Fact]
    public void ShortCircuitOperatorsStillBuildFormulas()
    {
        // && and || go through operator false/&, not through the bool conversion
        Assert.Equal(P & Q, P && Q);
        Assert.Equal(P | Q, P || Q);
        // a closed left operand short-circuits to an equivalent result: ⊥ ∧ q = ⊥, ⊤ ∨ q = ⊤
        Assert.Equal(BooleanExpression.False, BooleanExpression.False && Q);
        Assert.Equal(BooleanExpression.True, BooleanExpression.True || Q);
    }

    [Theory]
    [InlineData("p & q", "p & q")]
    [InlineData("!(p & q)", "!(p & q)")]
    [InlineData("p -> q", "p >> q")]
    [InlineData("p => q", "p >> q")]
    [InlineData("p <-> q", "p.Iff(q)")]
    [InlineData("p ^ q", "p ^ q")]
    public void ParseMatchesOperators(string text, string _)
    {
        var parsed = BooleanExpression.Parse(text);
        BooleanExpression expected = text switch
        {
            "p & q" => P & Q,
            "!(p & q)" => !(P & Q),
            "p -> q" or "p => q" => P >> Q,
            "p <-> q" => P.Iff(Q),
            _ => P ^ Q,
        };
        Assert.Equal(expected, parsed);
    }

    [Fact]
    public void ParsePrecedenceAndAssociativity()
    {
        // & binds tighter than ^, ^ tighter than |, | tighter than ->, -> tighter than <->; -> is right-associative
        Assert.Equal((P & Q) | (Q ^ R) | R, BooleanExpression.Parse("p & q | q ^ r | r"));
        Assert.Equal(P >> (Q >> R), BooleanExpression.Parse("p -> q -> r"));
        Assert.Equal((P | Q) >> (P & R), BooleanExpression.Parse("p | q -> p & r"));
        Assert.Equal(P.Iff(Q >> R), BooleanExpression.Parse("p <-> q -> r"));
    }

    [Fact]
    public void ParseUnicodeAndConstants()
    {
        Assert.Equal(!P | (Q & BooleanExpression.True), BooleanExpression.Parse("¬p ∨ (q ∧ ⊤)"));
        Assert.Equal(P >> BooleanExpression.False, BooleanExpression.Parse("p → false"));
    }

    [Fact]
    public void ImplicitStringIsParsed()
    {
        BooleanExpression p = "p";
        Assert.Equal(P, p);
        Assert.Equal(P >> Q, (BooleanExpression)"p -> q");
        Assert.Equal(P & Q, P & "q");
    }

    [Theory]
    [InlineData("")]
    [InlineData("p &")]
    [InlineData("(p")]
    [InlineData("p q")]
    [InlineData("p # q")]
    public void ParseRejectsSyntaxErrors(string text)
    {
        Assert.Throws<FormatException>(() => BooleanExpression.Parse(text));
        Assert.False(BooleanParser.TryParse(text, out _));
    }

    [Fact]
    public void ParseIsSemanticallyCorrect()
    {
        // independent check: truth table of the textbook law (p -> q) <-> (!q -> !p)
        Assert.True(BooleanAlgebra.IsTautology(BooleanExpression.Parse("(p -> q) <-> (!q -> !p)")));
        Assert.False(BooleanAlgebra.IsTautology(BooleanExpression.Parse("(p -> q) <-> (q -> p)")));
    }

    [Fact]
    public void PredicateExpressionsUseTheSameOperators()
    {
        var x = Expression.Variable("x");
        var all = x.ForAll(PredicateExpression.CreatePredicate("P", x));
        var some = x.Exists(PredicateExpression.CreatePredicate("P", x));
        Assert.Equal(all.Implies(some), all >> some);
        Assert.Equal(new NotExpression(all) as BooleanExpression, !all);
    }
}
