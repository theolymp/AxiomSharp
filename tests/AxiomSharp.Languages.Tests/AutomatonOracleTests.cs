using AxiomSharp.Languages;

namespace AxiomSharp.Languages.Tests;

// against brute force over all short words
public class AutomatonOracleTests
{
    [Fact]
    public void ClosureOperationsAgreeWithTheirDefinition()
    {
        var random = new Random(94);
        var words = Brute.Words("ab", 6).ToList();
        for (var round = 0; round < 60; round++)
        {
            var (x, y) = (Brute.Random(random, 3), Brute.Random(random, 3));
            var (p, q) = (x.ToAutomaton("ab"), y.ToAutomaton("ab"));
            var (union, both, difference, complement) = (p.Union(q), p.Intersect(q), p.Except(q), p.Complement());
            var (joined, star, reversed) = (p.Concat(q), p.Star(), p.Reverse());
            foreach (var w in words)
            {
                var (inX, inY) = (Brute.Matches(x, w), Brute.Matches(y, w));
                Assert.Equal(inX || inY, union.Accepts(w));
                Assert.Equal(inX && inY, both.Accepts(w));
                Assert.Equal(inX && !inY, difference.Accepts(w));
                Assert.Equal(!inX, complement.Accepts(w));
                Assert.Equal(Brute.Matches(x * y, w), joined.Accepts(w));
                Assert.Equal(Brute.Matches(x.Star(), w), star.Accepts(w));
                Assert.Equal(Brute.Matches(x, new string([.. w.Reverse()])), reversed.Accepts(w));
            }
        }
    }

    [Fact]
    public void EquivalenceAndShortestCounterexampleAgainstBruteForce()
    {
        var random = new Random(7);
        var words = Brute.Words("ab", 9).ToList();
        for (var round = 0; round < 150; round++)
        {
            var (x, y) = (Brute.Random(random, 3), Brute.Random(random, 3));
            var (p, q) = (x.ToAutomaton("ab"), y.ToAutomaton("ab"));
            var (equal, subset) = (p.EquivalentTo(q), p.IsSubsetOf(q));

            // words are listed by length and then alphabetically, so the first mismatch is the expected counterexample
            var differ = words.FirstOrDefault(w => Brute.Matches(x, w) != Brute.Matches(y, w));
            var missing = words.FirstOrDefault(w => Brute.Matches(x, w) && !Brute.Matches(y, w));
            Assert.Equal(differ is null, equal.Holds);
            Assert.Equal(missing is null, subset.Holds);
            Assert.Equal(differ, equal.Counterexample is { } c ? new string([.. c]) : null);
            Assert.Equal(missing, subset.Counterexample is { } d ? new string([.. d]) : null);
        }
    }

    [Fact]
    public void MinimalStateNumberMatchesMyhillNerode()
    {
        var random = new Random(11);
        for (var round = 0; round < 80; round++)
        {
            var e = Brute.Random(random, 3);
            var automaton = e.ToAutomaton("ab");
            var minimal = automaton.Minimize().Automaton;
            var m = minimal.States.Length;
            Assert.True(m <= 9);

            // prefixes and suffixes up to the state number separate all classes
            var suffixes = Brute.Words("ab", m).ToList();
            var classes = Brute.Words("ab", m)
                .Select(u => string.Concat(suffixes.Select(v => Brute.Matches(e, u + v) ? '1' : '0')))
                .Distinct()
                .Count();
            Assert.Equal(classes, m);
            Assert.True(automaton.EquivalentTo(minimal).Holds);
        }
    }

    [Fact]
    public void CanonicalFormsOfEqualLanguagesAgree()
    {
        var first = Regular.Parse("(a|b)*").ToAutomaton().Canonical();
        var second = Regular.Parse("(a*b*)*").ToAutomaton().Canonical();
        Assert.Equal(Moves(first), Moves(second));
        Assert.Equal(first.AcceptingStates.Select(q => q.Name), second.AcceptingStates.Select(q => q.Name));

        static IEnumerable<string> Moves(FiniteAutomaton<char> a) => a.Transitions.Select(t => $"{t.From} {t.Symbol} {t.To}");
    }

    [Fact]
    public void TheEmptyAutomatonHasTheEmptyExpression()
        => Assert.Equal("∅", new AutomatonBuilder<char>('a').Build().ToRegularExpression().ToString());
}
