namespace AxiomSharp.Languages;

/// <summary>A state of an automaton. It is an object; the name is only for display.</summary>
public sealed class State
{
    internal State(string name) => Name = name;

    /// <summary>The label shown in traces and drawings.</summary>
    public string Name { get; }

    /// <summary>The label.</summary>
    public override string ToString() => Name;
}

/// <summary>A bound on the work of constructions whose result can be exponentially large; reaching it throws, nothing is cut off.</summary>
public sealed record LanguageLimit(int States = 100_000, CancellationToken Cancellation = default)
{
    /// <summary>100 000 states and no cancellation.</summary>
    public static LanguageLimit Default { get; } = new();

    internal static LanguageLimit Or(LanguageLimit? limit) => limit ?? Default;

    internal void Check(int size)
    {
        Cancellation.ThrowIfCancellationRequested();
        if (size > States)
        {
            throw new StateLimitException($"The construction needs more than {States} states or nodes; raise LanguageLimit.States if that is intended.");
        }
    }
}

/// <summary>A <see cref="LanguageLimit"/> was reached.</summary>
public sealed class StateLimitException : InvalidOperationException
{
    /// <summary>The exception.</summary>
    public StateLimitException()
    {
    }

    /// <summary>With a message.</summary>
    public StateLimitException(string message)
        : base(message)
    {
    }

    /// <summary>With a message and the cause.</summary>
    public StateLimitException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>A move that reads one letter.</summary>
public sealed record Transition<TSymbol>(State From, TSymbol Symbol, State To);

/// <summary>A move without reading (empty word).</summary>
public sealed record EmptyMove(State From, State To);

/// <summary>The run of a word: the set of states before the first letter and after each letter.</summary>
public sealed partial record AutomatonRun<TSymbol>(ImmutableArray<TSymbol> Word, ImmutableArray<ImmutableArray<State>> States, bool Accepted);

/// <summary>A yes-or-no answer about two languages, with a shortest word that refutes it.</summary>
public sealed partial record LanguageComparison<TSymbol>(bool Holds, ImmutableArray<TSymbol>? Counterexample);

/// <summary>The result of the subset construction: the automaton and, for each of its states, the states it stands for.</summary>
public sealed partial record Determinization<TSymbol>(FiniteAutomaton<TSymbol> Automaton, IReadOnlyDictionary<State, ImmutableArray<State>> Subsets)
    where TSymbol : notnull;

/// <summary>One refinement of Hopcroft's algorithm: a block is split by the states that reach the splitter with the letter.</summary>
public sealed partial record PartitionSplit<TSymbol>(
    ImmutableArray<State> Splitter, TSymbol Symbol, ImmutableArray<State> Inside, ImmutableArray<State> Outside);

/// <summary>
/// The minimal complete deterministic automaton. <paramref name="Classes"/> lists for each of its states the states of the
/// determinised input that were merged; <paramref name="Splits"/> are the refinement steps (only for up to 64 states).
/// </summary>
public sealed partial record Minimization<TSymbol>(
    FiniteAutomaton<TSymbol> Automaton,
    Determinization<TSymbol> Determinized,
    IReadOnlyDictionary<State, ImmutableArray<State>> Classes,
    ImmutableArray<PartitionSplit<TSymbol>> Splits)
    where TSymbol : notnull;

/// <summary>Collects states and moves; <see cref="Build"/> gives the immutable automaton.</summary>
public sealed class AutomatonBuilder<TSymbol>
    where TSymbol : notnull
{
    private readonly ImmutableArray<TSymbol> _alphabet;
    private readonly Dictionary<TSymbol, int> _letters = [];
    private readonly List<State> _states = [];
    private readonly Dictionary<State, int> _index = [];
    private readonly List<SortedSet<int>[]> _moves = [];
    private readonly List<SortedSet<int>> _empty = [];
    private readonly SortedSet<int> _start = [];
    private readonly SortedSet<int> _accepting = [];

    /// <summary>A builder over this alphabet; the order of the letters is the order of all listings.</summary>
    /// <exception cref="ArgumentException">A repeated letter.</exception>
    public AutomatonBuilder(params IEnumerable<TSymbol> alphabet)
    {
        ArgumentNullException.ThrowIfNull(alphabet);
        _alphabet = [.. alphabet];
        foreach (var letter in _alphabet)
        {
            if (!_letters.TryAdd(letter, _letters.Count))
            {
                throw new ArgumentException($"The letter {letter} is given twice.", nameof(alphabet));
            }
        }
    }

    /// <summary>A new state.</summary>
    public State Add(bool accepting = false, string? name = null)
    {
        var state = new State(name ?? $"q{_states.Count}");
        _index[state] = _states.Count;
        _states.Add(state);
        _moves.Add([.. _alphabet.Select(_ => new SortedSet<int>())]);
        _empty.Add([]);
        if (accepting)
        {
            _accepting.Add(_states.Count - 1);
        }

        return state;
    }

    /// <summary>Makes states starting states.</summary>
    public AutomatonBuilder<TSymbol> Start(params ReadOnlySpan<State> states)
    {
        foreach (var state in states)
        {
            _start.Add(Index(state));
        }

        return this;
    }

    /// <summary>Makes states accepting states.</summary>
    public AutomatonBuilder<TSymbol> Accept(params ReadOnlySpan<State> states)
    {
        foreach (var state in states)
        {
            _accepting.Add(Index(state));
        }

        return this;
    }

    /// <summary>A move from <paramref name="from"/> to <paramref name="to"/> for each of the letters.</summary>
    public AutomatonBuilder<TSymbol> On(State from, State to, params ReadOnlySpan<TSymbol> symbols)
    {
        foreach (var symbol in symbols)
        {
            _moves[Index(from)][Letter(symbol)].Add(Index(to));
        }

        return this;
    }

    /// <summary>A move without reading a letter.</summary>
    public AutomatonBuilder<TSymbol> Empty(State from, State to)
    {
        _empty[Index(from)].Add(Index(to));
        return this;
    }

    /// <summary>Adds a move: <c>builder[q, 'a'] = p;</c> (a second assignment adds a second target).</summary>
    public State this[State from, TSymbol symbol]
    {
        set => _moves[Index(from)][Letter(symbol)].Add(Index(value));
    }

    /// <summary>The automaton.</summary>
    public FiniteAutomaton<TSymbol> Build() => new(
        _alphabet,
        [.. _states],
        [.. _start],
        [.. Enumerable.Range(0, _states.Count).Select(_accepting.Contains)],
        [.. _moves.Select(row => row.Select(s => s.ToArray()).ToArray())],
        [.. _empty.Select(s => s.ToArray())]);

    private int Index(State state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return _index.TryGetValue(state, out var i) ? i : throw new ArgumentException($"The state {state} belongs to another automaton.");
    }

    private int Letter(TSymbol symbol) => _letters.TryGetValue(symbol, out var k)
        ? k
        : throw new ArgumentException($"The letter {symbol} is not in the alphabet.");
}
