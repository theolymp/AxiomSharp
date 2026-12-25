using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.Logic.Tests;

/// <summary>The text grammar of <see cref="BooleanParser"/> and the notations of <see cref="BooleanExpression.ToString(BooleanStyle)"/>.</summary>
public class BooleanSyntaxTests
{
    private static readonly BooleanExpression A = BooleanExpression.Variable("a");
    private static readonly BooleanExpression B = BooleanExpression.Variable("b");
    private static readonly BooleanExpression C = BooleanExpression.Variable("c");

    private static BooleanExpression Read(string text) => BooleanExpression.Parse(text);

    [Theory]
    [InlineData("~a")]
    [InlineData("!a")]
    [InlineData("-a")]
    [InlineData("−a")]
    [InlineData("¬a")]
    [InlineData("a'")]
    [InlineData("a’")]
    [InlineData("not a")]
    [InlineData("NOT(a)")]
    public void EveryNegation(string text) => Assert.Equal(!A, Read(text));

    [Fact]
    public void EveryBinaryConnective()
    {
        foreach (var op in new[] { "&", "&&", "*", "·", "∧", "and", "AND" })
        {
            Assert.Equal(A & B, Read($"a {op} b"));
        }

        foreach (var op in new[] { "|", "||", "+", "∨", "or", "Or" })
        {
            Assert.Equal(A | B, Read($"a {op} b"));
        }

        foreach (var op in new[] { "^", "⊕", "xor" })
        {
            Assert.Equal(A ^ B, Read($"a {op} b"));
        }

        foreach (var op in new[] { "->", "=>", "→", "⇒" })
        {
            Assert.Equal(A.Implies(B), Read($"a {op} b"));
        }

        foreach (var op in new[] { "<->", "<=>", "↔", "⇔" })
        {
            Assert.Equal(A.Iff(B), Read($"a {op} b"));
        }

        Assert.Equal(!(A & B), Read("a nand b"));
        Assert.Equal(!(A | B), Read("a nor b"));
    }

    [Fact]
    public void ConstantsAndMixedSpellings()
    {
        Assert.Equal(BooleanExpression.True | false, Read("1 | 0"));
        Assert.Equal(BooleanExpression.True & false, Read("TRUE && False"));
        Assert.Equal((!A & B) | !C, Read("not a and b || -c"));
    }

    [Fact]
    public void Precedence()
    {
        // nand binds like and, nor like or, both left-associative; the minus binds like every negation
        Assert.Equal(!(A & B) | C, Read("a nand b | c"));
        Assert.Equal(!((A & B) | C), Read("a & b nor c"));
        Assert.Equal((A | (B ^ (A & !C))).Implies(C), Read("a or b xor a and -c -> c"));
        // the prime binds tighter than a prefix negation: ¬(a') = ¬¬a
        Assert.Equal(!!A, Read("~a'"));
        Assert.Equal(!(A | B), Read("(a | b)'"));
    }

    [Fact]
    public void MinusAndArrowDoNotCollide()
    {
        Assert.Equal(A.Implies(!B), Read("a->-b"));
        Assert.Equal(A.Iff(!B), Read("a<->-b"));
        Assert.Equal(!!A, Read("--a"));
    }

    [Theory]
    [InlineData("a - b")]
    [InlineData("a -b")]
    [InlineData("(a - b)")]
    [InlineData("a --> b")]
    [InlineData("a + b - c")]
    [InlineData("a' - b")]
    public void BinaryMinusIsAnErrorWithAHint(string text)
    {
        var error = Assert.Throws<FormatException>(() => Read(text));
        Assert.Contains("negation, not a difference", error.Message);
        Assert.Contains("a & -b", error.Message);
    }

    [Theory]
    [InlineData("and")]
    [InlineData("a and")]
    [InlineData("2")]
    [InlineData("10 | a")]
    [InlineData("a & ' b")]
    [InlineData("a b")]   // juxtaposition needs engineering notation
    [InlineData("'a")]
    public void SyntaxErrors(string text) => Assert.Throws<FormatException>(() => Read(text));

    [Fact]
    public void EngineeringNotation()
    {
        Assert.Equal((A & !B) | C, Read("ab' + c"));
        Assert.Equal(A & (B | C), Read("a(b + c)"));
        Assert.Equal(A & B & C, Read("a b * c"));
        // names with digits or underscores stay whole, the reserved words too
        Assert.Equal(BooleanExpression.Variable("x1") & !BooleanExpression.Variable("in_2"), Read("x1 in_2'"));
        Assert.Equal(!A | B, Read("not a + b"));
    }

    [Theory]
    // without an engineering mark every one of these is what it was before
    [InlineData("ab", "ab")]
    [InlineData("rain", "rain")]
    [InlineData("x1", "x1")]
    [InlineData("_q", "_q")]
    [InlineData("android", "android")]
    public void LongNamesStayVariables(string text, string name) => Assert.Equal(BooleanExpression.Variable(name), Read(text));

    [Fact]
    public void EarlierTextsKeepTheirMeaning()
    {
        var p = BooleanExpression.Variable("p");
        var q = BooleanExpression.Variable("q");
        var r = BooleanExpression.Variable("r");
        Assert.Equal((p & q) | (q ^ r) | r, Read("p & q | q ^ r | r"));
        Assert.Equal(p.Implies(q.Implies(r)), Read("p -> q -> r"));
        Assert.Equal(p.Iff(q.Implies(r)), Read("p <-> q -> r"));
        Assert.Equal(!p | (q & true), Read("¬p ∨ (q ∧ ⊤)"));
        Assert.Equal(!(p && q) | BooleanExpression.False, Read("~(p && q) || false"));
    }

    [Fact]
    public void KnownLimit_APrimeIsNoLongerPartOfAName()
    {
        // p' is the negation of p; a variable with a prime is only available through Variable
        Assert.Equal(!BooleanExpression.Variable("p"), Read("p'"));
        Assert.Equal("p'", BooleanExpression.Variable("p'").ToString());
    }

    [Fact]
    public void CSharpNegationOperators()
    {
        Assert.Equal(!A, ~A);
        Assert.Equal(!A, -A);
        Assert.Equal(!A | (B & !C), -A | B & ~C);
        var x = Expression.Variable("x");
        var all = x.ForAll(PredicateExpression.CreatePredicate("P", x));
        Assert.Equal((BooleanExpression)new NotExpression(all), -all);
        Assert.Equal((BooleanExpression)new NotExpression(all), ~all);
        // the minus on an arithmetic expression stays arithmetic
        Assert.IsAssignableFrom<Expression>(-x);
    }

    [Fact]
    public void SeveralVariablesAtOnce()
    {
        var (a, b, c) = BooleanExpression.Variables("a", "b", "c");
        Assert.Equal([A, B, C], [a, b, c]);
        Assert.Throws<InvalidOperationException>(() => { var (_, _) = BooleanExpression.Variables("a"); });
    }

    [Fact]
    public void MinimalParentheses()
    {
        var f = (!A & B) | C.Implies(A).Iff(B ^ !(A | C));
        Assert.Equal("¬a ∧ b ∨ (c → a ↔ b ⊕ ¬(a ∨ c))", f.ToString(BooleanStyle.Symbols));
        Assert.Equal("!a & b | (c -> a <-> b ^ !(a | c))", f.ToString(BooleanStyle.CSharp));
        Assert.Equal("a'b + (c -> a <-> b ⊕ (a + c)')", f.ToString(BooleanStyle.Engineering));
        // the grouping of a tree is kept: left-associative chains need none, right-nested ones do
        Assert.Equal("a ∧ b ∧ (c ∧ a)", (A & B & (C & A)).ToString(BooleanStyle.Symbols));
        Assert.Equal("a → b → c", A.Implies(B.Implies(C)).ToString(BooleanStyle.Symbols));
        Assert.Equal("(a → b) → c", A.Implies(B).Implies(C).ToString(BooleanStyle.Symbols));
        Assert.Equal("⊤ ∨ ⊥", (BooleanExpression.True | false).ToString(BooleanStyle.Symbols));
    }

    [Fact]
    public void EngineeringProductsStayUnambiguous()
    {
        // "ab" alone would be one name; "o r" and "n o t" next to each other would be reserved words
        Assert.Equal("a · b", (A & B).ToString(BooleanStyle.Engineering));
        var letters = "not".Select(l => BooleanExpression.Variable(l.ToString())).ToArray();
        var f = (letters[0] & letters[1] & letters[2]) | A;
        Assert.Equal("no · t + a", f.ToString(BooleanStyle.Engineering));
        Assert.Equal(f, Read(f.ToString(BooleanStyle.Engineering)));
        var x1 = BooleanExpression.Variable("x1");
        Assert.Equal("a · x1 · a + 1 · a", ((A & x1 & A) | (BooleanExpression.True & A)).ToString(BooleanStyle.Engineering));
        Assert.Throws<InvalidOperationException>(() => (A & BooleanExpression.Variable("rain")).ToString(BooleanStyle.Engineering));
        Assert.Throws<ArgumentOutOfRangeException>(() => A.ToString((BooleanStyle)7));
    }

    [Fact]
    public void DefaultTextOfEveryNodeTypeReadsBack()
    {
        foreach (var f in new[] { !A, A & B, A | B, A ^ B, A.Implies(B), A.Iff(B), A.Nand(B), A.Nor(B), BooleanExpression.True, BooleanExpression.False })
        {
            Assert.Equal(f, Read(f.ToString()!));
        }

        Assert.Equal("(a IFF b)", A.Iff(B).ToString());
        Assert.Equal(A.Iff(B), Read("a iff b"));
    }

    [Theory]
    [InlineData(null, "a b c rain x1 _y")]     // the default ToString()
    [InlineData(BooleanStyle.Symbols, "a b c rain x1 _y")]
    [InlineData(BooleanStyle.CSharp, "a b c rain x1 _y")]
    [InlineData(BooleanStyle.Engineering, "a n d o r t u e x1 _y q_a")]
    public void EveryStyleReadsBackToTheSameTree(BooleanStyle? style, string names)
    {
        var pool = names.Split(' ').Select(BooleanExpression.Variable).Append(BooleanExpression.True).Append(BooleanExpression.False).ToArray();
        var random = new Random(20261225);
        BooleanExpression Formula(int depth)
        {
            if (depth == 0 || random.Next(4) == 0)
            {
                return pool[random.Next(pool.Length)];
            }

            var left = Formula(depth - 1);
            return random.Next(8) switch
            {
                0 => !left,
                1 or 2 => left & Formula(depth - 1),
                3 => left | Formula(depth - 1),
                4 => left ^ Formula(depth - 1),
                5 => left.Implies(Formula(depth - 1)),
                6 => left.Iff(Formula(depth - 1)),
                _ => left & Formula(depth - 1) & Formula(depth - 1),
            };
        }

        for (int i = 0; i < 4000; i++)
        {
            var formula = Formula(1 + i % 6);
            var text = style is { } s ? formula.ToString(s) : formula.ToString()!;
            Assert.True(BooleanParser.TryParse(text, out var read) && formula.Equals(read), $"{formula} was written as {text}");
        }
    }
}
