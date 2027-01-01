namespace AxiomSharp.Languages.Tests;

public sealed class GrammarTests
{
    internal static Grammar<char> Dyck()
    {
        var s = Nonterminal.New();
        var g = new GrammarBuilder<char>();
        g[s] = [['(', s, ')', s], []];
        return g.Build(s);
    }

    [Fact]
    public void NamesRulesAndShapes()
    {
        var s = Nonterminal.New();
        var g = new GrammarBuilder<char>();
        g[s] = RightHandSides.Of<char>('a', s, 'b') | [];
        var grammar = g.Build(s);

        Assert.Equal("s → a s b | ε", grammar.ToString());
        Assert.True(grammar.Check(GrammarShape.Linear).Holds);
        var right = grammar.Check(GrammarShape.RightLinear);
        Assert.False(right.Holds);
        Assert.Equal("RightLinear: no, s → a s b", right.ToString());
        Assert.False(grammar.HasRegularShape);
        Assert.False(Dyck().Check(GrammarShape.Linear).Holds);
    }

    [Fact]
    public void CleaningRemovesWhatItSays()
    {
        var s = Nonterminal.New();
        var a = Nonterminal.New();
        var never = Nonterminal.New();
        var alone = Nonterminal.New();
        var g = new GrammarBuilder<char>();
        g[s] = [[a], [never, 'x']];
        g[a] = [['a', a], []];
        g[never] = [['n', never]];
        g[alone] = [['y']];
        var clean = g.Build(s).Clean().Grammar;

        Assert.DoesNotContain(never, clean.Nonterminals);
        Assert.DoesNotContain(alone, clean.Nonterminals);
        // only the start keeps a rule for the empty word, no rule is a single nonterminal
        Assert.All(clean.Rules, r => Assert.True(r.Body.Length > 0 || r.Head == clean.Start));
        Assert.DoesNotContain(clean.Rules, r => r.Body.Length == 1 && !r.Body[0].IsTerminal);
    }

    [Fact]
    public void ChomskyNormalFormHasTheShape()
    {
        var normal = Dyck().ChomskyNormalForm();
        var grammar = normal.Grammar;

        Assert.All(grammar.Rules, r => Assert.True(
            (r.Body.Length == 2 && r.Body.All(x => !x.IsTerminal && x.Nonterminal != grammar.Start))
            || (r.Body.Length == 1 && r.Body[0].IsTerminal)
            || (r.Body.IsEmpty && r.Head == grammar.Start)));
        Assert.Equal(7, normal.Steps.Length);
    }
}
