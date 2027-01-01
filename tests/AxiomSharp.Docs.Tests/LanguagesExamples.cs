using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Languages;
using Xunit;

namespace AxiomSharp.Docs.Tests;

public class LanguagesExamples
{
    private enum Coin
    {
        Head,
        Tail,
    }

    [Fact]
    public void Automata()
    {
        #region Automata
        var b = new AutomatonBuilder<Coin>(Coin.Head, Coin.Tail);
        var (even, odd) = (b.Add(accepting: true), b.Add());
        b.Start(even);
        b[even, Coin.Head] = odd;                       // a short form for On
        b[odd, Coin.Head] = even;
        b.On(even, even, Coin.Tail).On(odd, odd, Coin.Tail);
        var evenHeads = b.Build();

        var yes = evenHeads.Accepts(Coin.Head, Coin.Tail, Coin.Head);   // True
        var run = evenHeads.Run(Coin.Head, Coin.Tail);                  // the states along the word
        var minimal = evenHeads.Minimize();                             // Hopcroft, with the splits
        var other = evenHeads.Complement().EquivalentTo(evenHeads);
        var witness = other.Counterexample;                             // the empty word, a shortest difference
        #endregion

        Assert.True(yes);
        Assert.Equal(3, run.States.Length);
        Assert.Equal(2, minimal.Automaton.States.Length);
        Assert.False(other.Holds);
        Assert.Empty(witness!.Value);
    }

    [Fact]
    public void Expressions()
    {
        #region Expressions
        var (a, b) = (Regular.Letter('a'), Regular.Letter('b'));
        var e = (a + b).Star() * a * b * b;                 // (a|b)*abb
        var parsed = Regular.Parse("(a|b)*abb");            // the same expression
        var same = e.Equals(parsed);
        var automaton = e.ToAutomaton();                    // position automaton (Glushkov)
        var back = automaton.Minimize().Automaton.ToRegularExpression();
        var equal = back.EquivalentTo(e).Holds;             // True
        var simple = Regular.Parse("(a*)*|ε").Simplify();   // a*
        var latex = e.ToLatex();
        #endregion

        Assert.True(same);
        Assert.True(equal);
        Assert.Equal("a*", simple.ToString());
        Assert.Equal("\\left(a \\mid b\\right)^{*}abb", latex);
    }

    [Fact]
    public void Counting()
    {
        #region Counting
        var noDoubleOne = Regular.Parse("(0|10)*1?").ToAutomaton();     // no "11"
        var ten = noDoubleOne.CountWords(10);                           // 144
        var many = noDoubleOne.CountWords(100_000);                     // exact, about 21 000 digits
        var g = noDoubleOne.GeneratingFunction();                       // (1 + x) / (1 - x - x^2)
        var recurrence = noDoubleOne.Recurrence();                      // a(n) = a(n-1) + a(n-2)
        var closed = noDoubleOne.ClosedForm()!;                         // powers of the golden ratio
        var rate = noDoubleOne.GrowthRate();                            // (1 + sqrt 5) / 2
        var first = noDoubleOne.Words().Take(6).Select(w => string.Concat(w));
        var drawn = noDoubleOne.RandomWord(20, new Random(1));          // every word of length 20 equally likely
        #endregion

        Assert.Equal(144, ten);
        Assert.True(many.GetBitLength() > 69_000);
        Assert.Equal(2, g.Numerator.Length);
        Assert.Equal(2, recurrence.Coefficients.Length);
        Assert.Equal(many, noDoubleOne.CountWords(100_000));
        Assert.Equal(noDoubleOne.CountWords(30), closed.At(30));
        Assert.True(Math.Abs(rate.Evaluate().ToDouble() - 1.618033988749895) < 1e-12);
        Assert.Equal(["", "0", "1", "00", "01", "10"], first);
        Assert.True(noDoubleOne.Accepts(drawn!.Value));
    }

    [Fact]
    public void Diagrams()
    {
        #region Diagrams
        var automaton = Regular.Parse("(0|10)*1?").ToAutomaton().Minimize().Automaton;
        var svg = automaton.ToSvg();    // start arrow, double circles, one label per pair of states
        var dot = automaton.ToDot();    // Graphviz, for larger automata
        #endregion

        Assert.StartsWith("<svg", svg);
        Assert.Contains("doublecircle", dot);
    }

    [Fact]
    public void Grammars()
    {
        #region Grammars
        var s = Nonterminal.New();                           // named after the variable
        var g = new GrammarBuilder<char>();
        g[s] = [['(', s, ')', s], []];                       // balanced brackets
        var dyck = g.Build(s);

        var parse = dyck.Parse("(())()");                    // tree of least height, number of trees: 1
        var drawing = parse.Tree!.ToSvg();
        var ambiguity = dyck.CheckAmbiguity();               // ProvedUnambiguous (LL(1))
        var words = dyck.CountWords(100);                    // the Catalan number C_50, exactly
        var normal = dyck.ChomskyNormalForm();               // grammar and every stage
        var regular = dyck.HasRegularShape;                  // False
        #endregion

        Assert.Equal(1, parse.Trees.Value);
        Assert.StartsWith("<svg", drawing);
        Assert.Equal(AmbiguityStatus.ProvedUnambiguous, ambiguity.Status);
        // binom(100, 50)/51
        Assert.Equal("1978261657756160653623774456", words.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(7, normal.Steps.Length);
        Assert.False(regular);
    }

    [Fact]
    public void Pushdown()
    {
        #region Pushdown
        var e = Nonterminal.New();
        var g = new GrammarBuilder<char>();
        g[e] = [[e, '+', '1'], ['1']];                       // left recursion is allowed
        var automaton = g.Build(e).ToPushdownAutomaton();

        var run = automaton.Run("1+1");                      // Accepted
        var stacks = string.Join('\n', run.Trace);           // state, letters read, stack top first
        var no = automaton.Run("1+").Outcome;                // Rejected: every run was followed to its end
        #endregion

        Assert.Equal(MachineOutcome.Accepted, run.Outcome);
        Assert.Equal("q, 0: e", run.Trace[0].ToString());
        Assert.EndsWith("q, 3: ε", stacks);
        Assert.Equal(MachineOutcome.Rejected, no);
    }

    [Fact]
    public void Turing()
    {
        #region Turing
        var m = new TuringBuilder<char>('_');                // the blank
        var carry = m.Add();
        var done = m.Add(accepting: true);
        m[carry, '1'] = ('0', HeadMove.Right, carry);        // add one to a binary number, lowest digit first
        m[carry, '0'] = ('1', HeadMove.Stay, done);
        m[carry, '_'] = ('1', HeadMove.Stay, done);
        var increment = m.Build(carry);

        var run = increment.Run("111");                      // 7 + 1: the tape then holds 0001
        var steps = increment.Trace("111").ToList();         // one configuration per step
        #endregion

        Assert.Equal(MachineOutcome.Accepted, run.Outcome);
        Assert.Equal("0 0 0 [q1] 1", run.Final.ToString());
        Assert.Equal(steps.Count - 1, run.Steps);
    }
}
