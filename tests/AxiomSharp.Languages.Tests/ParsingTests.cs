using System.Numerics;

namespace AxiomSharp.Languages.Tests;

public sealed class ParsingTests
{
    // all words over {a, b} up to the length
    private static IEnumerable<string> All(int length) =>
        length == 0 ? [""] : All(length - 1).Concat(All(length - 1).Where(w => w.Length == length - 1).SelectMany(w => new[] { w + "a", w + "b" }));

    [Fact]
    public void DyckWordsAreCatalanNumbersAndTheGrammarIsProvedUnambiguous()
    {
        var dyck = GrammarTests.Dyck();

        Assert.Equal(AmbiguityStatus.ProvedUnambiguous, dyck.CheckAmbiguity().Status);
        // Catalan numbers C_n = binom(2n, n)/(n + 1) for 2n letters, none for an odd length
        BigInteger[] catalan = [1, 1, 2, 5, 14, 42, 132];
        for (var n = 0; n < catalan.Length; n++)
        {
            Assert.Equal(new WordCount(catalan[n], WordCountMethod.UnambiguousGrammar), dyck.CountWords(2 * n));
        }

        Assert.Equal(0, dyck.CountWords(5).Count);
        // C_50, far beyond listing
        Assert.Equal(BigInteger.Parse("1978261657756160653623774456", System.Globalization.CultureInfo.InvariantCulture), dyck.CountWords(100).Count);
    }

    [Fact]
    public void AmbiguousSumsHaveCatalanManyTrees()
    {
        var e = Nonterminal.New();
        var g = new GrammarBuilder<char>();
        g[e] = [[e, '+', e], ['1']];
        var grammar = g.Build(e);

        var check = grammar.CheckAmbiguity();
        Assert.Equal(AmbiguityStatus.Ambiguous, check.Status);
        Assert.Equal("1+1+1", new string([.. check.Witness!.Value]));
        // n plus signs can be bracketed in C_n ways
        Assert.Equal(14, grammar.Parse("1+1+1+1+1").Trees.Value);
        Assert.Equal("1+1", new string([.. grammar.Parse("1+1").Tree!.Yield()]));
        Assert.False(grammar.Parse("1+").Accepted);
        Assert.False(grammar.IsFinite);
        Assert.Equal("1", new string([.. grammar.ShortestWord()!.Value]));
    }

    [Fact]
    public void CyclesGiveInfinitelyManyTrees()
    {
        var s = Nonterminal.New();
        var g = new GrammarBuilder<char>();
        g[s] = [[s, s], ['a'], []];
        var grammar = g.Build(s);

        Assert.True(grammar.Parse("a").Trees.IsInfinite);
        Assert.True(grammar.Parse("").Trees.IsInfinite);
        Assert.Equal("∞", grammar.Parse("aa").Trees.ToString());
        Assert.Contains("<svg", grammar.Parse("aa").Tree!.ToSvg(), StringComparison.Ordinal);
    }

    [Fact]
    public void RandomGrammarsAgreeWithEnumerationOfDerivations()
    {
        var random = new Random(97);
        for (var round = 0; round < 150; round++)
        {
            Nonterminal[] n = [Nonterminal.New("S"), Nonterminal.New("A"), Nonterminal.New("B")];
            var g = new GrammarBuilder<char>();
            var count = random.Next(2, 8);
            for (var r = 0; r < count; r++)
            {
                g.Add(n[r == 0 ? 0 : random.Next(3)], [.. Enumerable.Range(0, random.Next(4)).Select(_ =>
                    random.Next(2) == 0 ? (GrammarSymbol<char>)n[random.Next(3)] : (random.Next(2) == 0 ? 'a' : 'b'))]);
            }

            var grammar = g.Build(n[0]);
            var expected = grammar.Words(4).Select(w => new string([.. w])).ToHashSet();
            var normal = grammar.ChomskyNormalForm().Grammar;
            var clean = grammar.Clean().Grammar;
            foreach (var word in All(4))
            {
                var parse = grammar.Parse(word);
                Assert.True(expected.Contains(word) == parse.Accepted, $"{word}\n{grammar}");
                Assert.True(parse.Accepted == normal.Accepts(word), $"normal form, {word}\n{grammar}");
                Assert.True(parse.Accepted == clean.Accepts(word), $"cleaned, {word}\n{grammar}");
                if (parse.Accepted)
                {
                    Assert.Equal(word, new string([.. parse.Tree!.Yield()]));
                }

                if (!parse.Trees.IsInfinite)
                {
                    Assert.True(parse.Trees.Value == Derivations(grammar, word), $"trees of '{word}'\n{grammar}");
                }
            }

            if (grammar.IsLl1())
            {
                for (var length = 0; length <= 4; length++)
                {
                    Assert.True(expected.Count(w => w.Length == length) == grammar.CountWords(length).Count, $"{length}\n{grammar}");
                }
            }
        }
    }

    // the number of trees by listing them up to a height that a finite number of trees cannot exceed
    private static BigInteger Derivations(Grammar<char> grammar, string word)
    {
        var memo = new Dictionary<(Nonterminal, int, int, int), BigInteger>();
        var height = grammar.Nonterminals.Length * ((2 * word.Length) + 1);

        BigInteger Head(Nonterminal n, int i, int j, int h)
        {
            if (h == 0)
            {
                return 0;
            }

            if (!memo.TryGetValue((n, i, j, h), out var total))
            {
                foreach (var rule in grammar.Rules.Where(r => r.Head == n))
                {
                    total += Body(rule, 0, i, j, h);
                }

                memo[(n, i, j, h)] = total;
            }

            return total;
        }

        BigInteger Body(GrammarRule<char> rule, int k, int i, int j, int h)
        {
            if (k == rule.Body.Length)
            {
                return i == j ? 1 : 0;
            }

            if (rule.Body[k].Nonterminal is not { } n)
            {
                return i < j && word[i] == rule.Body[k].Terminal ? Body(rule, k + 1, i + 1, j, h) : 0;
            }

            BigInteger total = 0;
            for (var m = i; m <= j; m++)
            {
                var rest = Body(rule, k + 1, m, j, h);
                if (!rest.IsZero)
                {
                    total += Head(n, i, m, h - 1) * rest;
                }
            }

            return total;
        }

        return Head(grammar.Start, 0, word.Length, height);
    }

    [Fact]
    public void RightLinearGrammarsAndAutomata()
    {
        var even = Nonterminal.New();
        var odd = Nonterminal.New();
        var g = new GrammarBuilder<char>();
        g[even] = [['a', odd], ['b', even], []];
        g[odd] = [['a', even], ['b', odd]];
        var grammar = g.Build(even);

        var automaton = grammar.ToAutomaton();
        var back = Grammar<char>.From(automaton);
        foreach (var word in All(5))
        {
            var expected = word.Count(c => c == 'a') % 2 == 0;
            Assert.Equal(expected, automaton.Accepts(word));
            Assert.Equal(expected, back.Accepts(word));
        }

        Assert.Throws<InvalidOperationException>(() => GrammarTests.Dyck().ToAutomaton());
    }
}
