using AxiomSharp.Languages;

namespace AxiomSharp.Languages.Tests;

public class AutomatonTests
{
    private enum Coin
    {
        Head,
        Tail,
    }

    private sealed record Token(string Word);

    // k-th letter from the end is 1
    private static FiniteAutomaton<char> FromTheEnd(int k)
    {
        var b = new AutomatonBuilder<char>('0', '1');
        var start = b.Add();
        b.Start(start).On(start, start, '0', '1');
        var last = b.Add(accepting: k == 1);
        b[start, '1'] = last;
        for (var i = 1; i < k; i++)
        {
            var next = b.Add(accepting: i == k - 1);
            b.On(last, next, '0', '1');
            last = next;
        }

        return b.Build();
    }

    // binary numbers divisible by k, most significant digit first
    private static FiniteAutomaton<int> Divisible(int k, int radix)
    {
        var b = new AutomatonBuilder<int>(Enumerable.Range(0, radix));
        var states = Enumerable.Range(0, k).Select(r => b.Add(accepting: r == 0, name: $"{r}")).ToList();
        b.Start(states[0]);
        for (var r = 0; r < k; r++)
        {
            for (var d = 0; d < radix; d++)
            {
                b[states[r], d] = states[((r * radix) + d) % k];
            }
        }

        return b.Build();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(10)]
    public void KthLetterFromTheEndNeedsTwoToTheKStates(int k)
    {
        // the last k letters have to be remembered: 2^k different continuations
        var automaton = FromTheEnd(k);
        Assert.False(automaton.IsDeterministic);
        Assert.Equal(1 << k, automaton.Determinize().Automaton.States.Length);
        Assert.Equal(1 << k, automaton.Minimize().Automaton.States.Length);
        Assert.True(automaton.Accepts("1" + new string('0', k - 1)));
        Assert.False(automaton.Accepts(new string('0', k + 3)));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(7, 10)]
    [InlineData(6, 2)]
    public void DivisibilityByDigits(int k, int radix)
    {
        var automaton = Divisible(k, radix);
        Assert.True(automaton.IsComplete);
        for (var n = 1; n < 500; n++)
        {
            var digits = new List<int>();
            for (var m = n; m > 0; m /= radix)
            {
                digits.Insert(0, m % radix);
            }

            Assert.Equal(n % k == 0, automaton.Accepts(digits));
        }

        // 6 in base 2: the states r and r+3 differ only in whether the number is even after one more digit,
        // so 0, {1,4}, {2,5}, 3 remain; for coprime k and radix all k residues differ
        Assert.Equal((k, radix) == (6, 2) ? 4 : k, automaton.Minimize().Automaton.States.Length);
    }

    [Fact]
    public void RunShowsTheSetsOfStates()
    {
        var run = FromTheEnd(2).Run("10");
        Assert.True(run.Accepted);
        Assert.Equal(["q0", "q0 q1", "q0 q2"], run.States.Select(s => string.Join(" ", s.Select(q => q.Name))));
    }

    [Fact]
    public void LettersOfAnyType()
    {
        var b = new AutomatonBuilder<Coin>(Coin.Head, Coin.Tail);
        var (even, odd) = (b.Add(accepting: true), b.Add());
        b.Start(even).On(even, odd, Coin.Head).On(odd, even, Coin.Head).On(even, even, Coin.Tail).On(odd, odd, Coin.Tail);
        Assert.True(b.Build().Accepts(Coin.Head, Coin.Tail, Coin.Head));
        Assert.False(b.Build().Accepts(Coin.Head));

        var (go, stop) = (new Token("go"), new Token("stop"));
        var tokens = new AutomatonBuilder<Token>(go, stop);
        var (s, t) = (tokens.Add(), tokens.Add(accepting: true));
        tokens.Start(s).On(s, s, go).On(s, t, stop);
        Assert.Equal([stop], tokens.Build().ShortestWord()!.Value.ToArray());
    }

    [Fact]
    public void EmptyMovesAndUnreachableStates()
    {
        var b = new AutomatonBuilder<char>('a');
        var (p, q, lost) = (b.Add(), b.Add(accepting: true), b.Add(accepting: true));
        b.Start(p).Empty(p, q).On(q, q, 'a').On(lost, lost, 'a');
        var automaton = b.Build();
        Assert.True(automaton.Accepts(string.Empty));
        Assert.True(automaton.Accepts("aaa"));
        Assert.Single(automaton.Minimize().Automaton.States);
        Assert.False(automaton.IsFinite);
    }

    [Fact]
    public void EmptyLanguageEmptyWordAndEmptyAlphabet()
    {
        var none = new AutomatonBuilder<char>('a').Build();
        Assert.True(none.IsEmpty);
        Assert.True(none.IsFinite);
        Assert.Null(none.ShortestWord());

        var b = new AutomatonBuilder<char>();
        b.Start(b.Add(accepting: true));
        var onlyEmptyWord = b.Build();
        Assert.True(onlyEmptyWord.Accepts(string.Empty));
        Assert.True(onlyEmptyWord.IsFinite);
        Assert.Empty(onlyEmptyWord.ShortestWord()!.Value);
        Assert.True(onlyEmptyWord.Complement().IsEmpty);
        Assert.Single(onlyEmptyWord.Minimize().Automaton.States);
    }

    [Fact]
    public void PartialDeterministicAutomaton()
    {
        var b = new AutomatonBuilder<char>('a', 'b');
        var (p, q) = (b.Add(), b.Add(accepting: true));
        b.Start(p).On(p, q, 'a');
        var automaton = b.Build();
        Assert.True(automaton.IsDeterministic);
        Assert.False(automaton.IsComplete);
        Assert.True(automaton.IsFinite);

        // the minimal complete automaton has the dead state as well
        var minimal = automaton.Minimize().Automaton;
        Assert.True(minimal.IsComplete);
        Assert.Equal(3, minimal.States.Length);
        Assert.Equal(string.Empty, new string([.. automaton.Complement().ShortestWord()!.Value]));
    }

    [Fact]
    public void StepsOfSubsetsAndPartitions()
    {
        var minimization = FromTheEnd(2).Minimize();
        var sets = minimization.Determinized.Subsets.Values.Select(s => string.Join(" ", s.Select(q => q.Name))).Order().ToArray();
        Assert.Equal(["q0", "q0 q1", "q0 q1 q2", "q0 q2"], sets);
        Assert.NotEmpty(minimization.Splits);
        Assert.Equal(4, minimization.Classes.Count);
    }

    [Fact]
    public void Limits()
    {
        Assert.Throws<StateLimitException>(() => FromTheEnd(20).Determinize(new LanguageLimit(States: 1000)));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Assert.Throws<OperationCanceledException>(() => FromTheEnd(5).Minimize(new LanguageLimit(Cancellation: cancelled.Token)));
    }

    [Fact]
    public void WrongInput()
    {
        var b = new AutomatonBuilder<char>('a');
        var p = b.Add();
        Assert.Throws<ArgumentException>(() => b.On(p, p, 'x'));
        Assert.Throws<ArgumentException>(() => new AutomatonBuilder<char>('a').Start(p));
        Assert.Throws<ArgumentException>(() => new AutomatonBuilder<char>('a', 'a'));
        Assert.Throws<ArgumentException>(() => b.Build().Accepts("x"));
        Assert.Throws<ArgumentException>(() => b.Build().EquivalentTo(new AutomatonBuilder<char>('b').Build()));
    }
}
