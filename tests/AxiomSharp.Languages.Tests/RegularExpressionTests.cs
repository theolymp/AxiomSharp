using AxiomSharp.Languages;

namespace AxiomSharp.Languages.Tests;

public class RegularExpressionTests
{
    [Fact]
    public void RandomExpressionsAgainstBruteForce()
    {
        var random = new Random(2);
        var words = Brute.Words("ab", 7).ToList();
        for (var round = 0; round < 300; round++)
        {
            var e = Brute.Random(random, 4);
            var automaton = e.ToAutomaton("ab");
            var simple = e.Simplify();
            var back = automaton.ToRegularExpression();
            var fromNfa = e.ToAutomaton("ab").Star().Reverse().ToRegularExpression();
            var parsed = Regular.Parse(e.ToString());
            foreach (var w in words)
            {
                var expected = Brute.Matches(e, w);
                Assert.True(expected == automaton.Accepts(w), $"automaton of {e} on {w}");
                Assert.True(expected == Brute.Matches(simple, w), $"{e} simplified to {simple} on {w}");
                Assert.True(expected == Brute.Matches(back, w), $"{e} came back as {back} on {w}");
                Assert.True(expected == Brute.Matches(parsed, w), $"{e} parsed as {parsed} on {w}");
                Assert.True(Brute.Matches(e.Star(), new string([.. w.Reverse()])) == Brute.Matches(fromNfa, w), $"{e} reversed star as {fromNfa} on {w}");
            }

            Assert.True(simple.Size <= e.Size, $"{e} -> {simple}");
        }
    }

    [Theory]
    [InlineData("ab|c*")]
    [InlineData("(a|b)*abb")]
    [InlineData("a(bc)*")]
    [InlineData("a?b")]
    [InlineData("\\*\\(a")]
    [InlineData("ε")]
    [InlineData("∅")]
    public void PrintingUsesFewBracketsAndIsReadBack(string text) => Assert.Equal(text, Regular.Parse(text).ToString());

    [Fact]
    public void Operators()
    {
        var (a, b) = (Regular.Letter('a'), Regular.Letter('b'));
        Assert.Equal("(a|b)*ab", ((a + b).Star() * a * b).ToString());
        Assert.Equal("aa*", a.Plus().ToString());
        Assert.Equal("a?", a.Optional().ToString());
        Assert.Equal("ababab", (a * b).Power(3).ToString());
        Assert.Equal("ε", a.Power(0).ToString());
        Assert.Equal("aaa", Regular.Parse("a{3}").ToString());
        Assert.Equal("\\left(a \\mid b\\right)^{*}", (a + b).Star().ToLatex());
        Assert.True(a.Plus().Matches("aa"));
        Assert.False(a.Plus().Matches(string.Empty));
        Assert.False(a.Matches("z"));
    }

    [Theory]
    [InlineData("(a*)*", "a*")]
    [InlineData("(ε|a)*", "a*")]
    [InlineData("a*a*", "a*")]
    [InlineData("ε|aa*", "a*")]
    [InlineData("a|a*", "a*")]
    [InlineData("a|a|∅b", "a")]
    [InlineData("∅*", "ε")]
    [InlineData("εaε", "a")]
    [InlineData("(a*|b)*", "(a|b)*")]
    public void Laws(string text, string simple) => Assert.Equal(simple, Regular.Parse(text).Simplify().ToString());

    [Fact]
    public void EquivalenceWithACounterexample()
    {
        Assert.True(Regular.Parse("(a|b)*").EquivalentTo(Regular.Parse("(a*b*)*")).Holds);
        var comparison = Regular.Parse("(ab)*").EquivalentTo(Regular.Parse("a*b*"));
        Assert.False(comparison.Holds);
        Assert.Equal("a", new string([.. comparison.Counterexample!.Value]));
    }

    [Theory]
    [InlineData("(")]
    [InlineData("a)")]
    [InlineData("*a")]
    [InlineData("a{x}")]
    [InlineData("a\\")]
    public void TextThatIsNoExpression(string text) => Assert.Throws<FormatException>(() => Regular.Parse(text));

    [Fact]
    public void LimitsAndMissingLetters()
    {
        Assert.Throws<ArgumentException>(() => Regular.Parse("ab").ToAutomaton("a"));
        Assert.Throws<StateLimitException>(() => Regular.Parse("a{100}").ToAutomaton(limit: new LanguageLimit(States: 50)));
        Assert.Throws<StateLimitException>(() => Regular.Parse("(a|b)*a(a|b){8}").ToAutomaton().ToRegularExpression(new LanguageLimit(States: 600)));
    }
}
