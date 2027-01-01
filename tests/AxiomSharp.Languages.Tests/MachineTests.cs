namespace AxiomSharp.Languages.Tests;

public sealed class MachineTests
{
    private static IEnumerable<string> All(string letters, int length) =>
        Enumerable.Range(0, length).Aggregate((IEnumerable<IEnumerable<string>>)[[""]], (levels, _) =>
            levels.Append([.. levels.Last().SelectMany(w => letters.Select(c => w + c))])).SelectMany(l => l);

    [Fact]
    public void GrammarAutomatonAgreesWithTheGrammar()
    {
        var s = Nonterminal.New();
        var g = new GrammarBuilder<char>();
        g[s] = [['a', s, 'a'], ['b', s, 'b'], ['a'], ['b'], []];
        var grammar = g.Build(s);
        var automaton = grammar.ToPushdownAutomaton();

        foreach (var word in All("ab", 6))
        {
            var expected = word.SequenceEqual(word.Reverse()) ? MachineOutcome.Accepted : MachineOutcome.Rejected;
            Assert.Equal(expected, automaton.Run(word).Outcome);
        }

        var trace = automaton.Run("aba").Trace;
        Assert.Equal("q, 0: s", trace[0].ToString());
        Assert.Equal("q, 3: ε", trace[^1].ToString());
    }

    [Fact]
    public void LeftRecursionEndsAndAGrowingStackIsNotARejection()
    {
        var e = Nonterminal.New();
        var g = new GrammarBuilder<char>();
        g[e] = [[e, '+', '1'], ['1']];
        Assert.Equal(MachineOutcome.Rejected, g.Build(e).ToPushdownAutomaton().Run("1+").Outcome);

        var s = Nonterminal.New();
        var h = new GrammarBuilder<char>();
        h[s] = [[s, s], ['a'], []];
        var grammar = h.Build(s);
        Assert.Equal(MachineOutcome.LimitReached, grammar.ToPushdownAutomaton().Run("b", maxConfigurations: 500).Outcome);
        Assert.Equal(MachineOutcome.Rejected, grammar.ChomskyNormalForm().Grammar.ToPushdownAutomaton().Run("b").Outcome);
    }

    [Fact]
    public void AcceptanceByState()
    {
        var m = new PushdownBuilder<char, char>();
        var push = m.Add();
        var pop = m.Add();
        var done = m.Add(accepting: true);
        // 'Z' marks the bottom of the stack; a^n b^n with n >= 1
        m.On(push, 'a', 'Z', push, 'A', 'Z').On(push, 'a', 'A', push, 'A', 'A').On(push, 'b', 'A', pop).On(pop, 'b', 'A', pop).Empty(pop, 'Z', done, 'Z');
        var automaton = m.Build(push, 'Z');

        foreach (var word in All("ab", 6))
        {
            var n = word.Length / 2;
            var expected = n > 0 && word == new string('a', n) + new string('b', n);
            Assert.Equal(expected ? MachineOutcome.Accepted : MachineOutcome.Rejected, automaton.Run(word).Outcome);
        }
    }

    // a^n b^n c^n: cross out one a, one b and one c per round
    private static TuringMachine<char> ThreeEqualBlocks()
    {
        var m = new TuringBuilder<char>('_');
        var start = m.Add(name: "start");
        var findB = m.Add(name: "b");
        var findC = m.Add(name: "c");
        var back = m.Add(name: "back");
        var check = m.Add(name: "check");
        var accept = m.Add(accepting: true, name: "accept");
        m[start, '_'] = ('_', HeadMove.Stay, accept);
        m[start, 'a'] = ('X', HeadMove.Right, findB);
        m[start, 'Y'] = ('Y', HeadMove.Right, check);
        m[findB, 'a'] = ('a', HeadMove.Right, findB);
        m[findB, 'Y'] = ('Y', HeadMove.Right, findB);
        m[findB, 'b'] = ('Y', HeadMove.Right, findC);
        m[findC, 'b'] = ('b', HeadMove.Right, findC);
        m[findC, 'Z'] = ('Z', HeadMove.Right, findC);
        m[findC, 'c'] = ('Z', HeadMove.Left, back);
        foreach (var c in "abYZ")
        {
            m[back, c] = (c, HeadMove.Left, back);
        }

        m[back, 'X'] = ('X', HeadMove.Right, start);
        m[check, 'Y'] = ('Y', HeadMove.Right, check);
        m[check, 'Z'] = ('Z', HeadMove.Right, check);
        m[check, '_'] = ('_', HeadMove.Stay, accept);
        return m.Build(start);
    }

    [Fact]
    public void TuringMachineForThreeEqualBlocks()
    {
        var machine = ThreeEqualBlocks();
        foreach (var word in All("abc", 7))
        {
            var n = word.Length / 3;
            var expected = word == new string('a', n) + new string('b', n) + new string('c', n);
            Assert.Equal(expected ? MachineOutcome.Accepted : MachineOutcome.Rejected, machine.Run(word).Outcome);
        }

        var run = machine.Run("aabbcc");
        Assert.Equal("X X Y Y Z Z [accept] _", run.Final.ToString());
        Assert.Equal(run.Steps + 1, machine.Trace("aabbcc").Count());
        Assert.Equal("[start] a b c", machine.Trace("abc").First().ToString());
        Assert.Equal(MachineOutcome.LimitReached, machine.Run("aabbcc", maxSteps: 3).Outcome);
        // the limit does not hide a halt that has already happened
        Assert.Equal(MachineOutcome.Accepted, machine.Run("aabbcc", run.Steps).Outcome);
    }

    [Fact]
    public void RepeatedConfigurationsAreLoopsAndRunningAwayIsNot()
    {
        var m = new TuringBuilder<char>('_');
        var q = m.Add();
        var p = m.Add();
        m[q, 'a'] = ('a', HeadMove.Right, p);
        m[p, '_'] = ('_', HeadMove.Left, q);
        m[q, '_'] = ('_', HeadMove.Right, q);
        var machine = m.Build(q);

        // two steps and the same state, head and tape again
        Assert.Equal(MachineOutcome.Loops, machine.Run("a").Outcome);
        Assert.Equal(MachineOutcome.LimitReached, machine.Run("", 1000).Outcome);
    }

    // the three-state busy beaver for the number of ones: six ones, halting after 14 steps (Lin and Rado 1965)
    [Fact]
    public void ThreeStateBusyBeaver()
    {
        var m = new TuringBuilder<char>('0');
        var (a, b, c, halt) = (m.Add(name: "A"), m.Add(name: "B"), m.Add(name: "C"), m.Add(accepting: true, name: "H"));
        m[a, '0'] = ('1', HeadMove.Right, b);
        m[a, '1'] = ('1', HeadMove.Right, halt);
        m[b, '0'] = ('0', HeadMove.Right, c);
        m[b, '1'] = ('1', HeadMove.Right, b);
        m[c, '0'] = ('1', HeadMove.Left, c);
        m[c, '1'] = ('1', HeadMove.Left, a);

        var run = m.Build(a).Run("");

        Assert.Equal((MachineOutcome.Accepted, 14L, 6), (run.Outcome, run.Steps, run.Final.Tape.Count(x => x == '1')));
    }
}
