namespace AxiomSharp.Languages;

/// <summary>How a run of a machine ended. A reached limit is never a rejection.</summary>
public enum MachineOutcome
{
    /// <summary>The word was accepted.</summary>
    Accepted,

    /// <summary>Proved not accepted: every run ended without accepting.</summary>
    Rejected,

    /// <summary>The limit was reached before an answer; nothing is known about the word.</summary>
    LimitReached,

    /// <summary>A configuration repeated, so the machine never halts (Turing machines only).</summary>
    Loops,
}

/// <summary>When a pushdown automaton accepts, after the whole word has been read.</summary>
public enum PushdownAcceptance
{
    /// <summary>In an accepting state.</summary>
    FinalState,

    /// <summary>With an empty stack.</summary>
    EmptyStack,
}

/// <summary>
/// A move of a pushdown automaton: in <paramref name="From"/> with <paramref name="Pop"/> on top, read
/// <paramref name="Input"/> (nothing if <paramref name="ReadsInput"/> is false), go to <paramref name="To"/> and put
/// <paramref name="Push"/> in place of the top, its first symbol uppermost.
/// </summary>
public sealed partial record PushdownMove<T, TStack>(State From, bool ReadsInput, T? Input, TStack Pop, State To, ImmutableArray<TStack> Push)
    where T : notnull
    where TStack : notnull
{
    /// <summary>The move as $(q, a, A) \to (p, \gamma)$.</summary>
    public override string ToString() =>
        $"({From.Name}, {(ReadsInput ? Input!.ToString() : "ε")}, {Pop}) → ({To.Name}, {(Push.IsEmpty ? "ε" : string.Join(' ', Push))})";
}

/// <summary>A state, the number of letters read and the stack, top first.</summary>
public sealed partial record PushdownConfiguration<TStack>(State State, int Position, ImmutableArray<TStack> Stack)
    where TStack : notnull
{
    /// <summary>State, position and stack.</summary>
    public override string ToString() => $"{State.Name}, {Position}: {(Stack.IsEmpty ? "ε" : string.Join(' ', Stack))}";
}

/// <summary>
/// The answer of a run. The trace leads to the accepting configuration; without acceptance to a configuration that
/// had read the most letters. <paramref name="Explored"/> counts the configurations searched.
/// </summary>
public sealed partial record PushdownRun<TStack>(MachineOutcome Outcome, ImmutableArray<PushdownConfiguration<TStack>> Trace, int Explored)
    where TStack : notnull;

/// <summary>Collects states and moves of a pushdown automaton.</summary>
public sealed class PushdownBuilder<T, TStack>
    where T : notnull
    where TStack : notnull
{
    private readonly List<State> _states = [];
    private readonly HashSet<State> _accepting = [];
    private readonly List<PushdownMove<T, TStack>> _moves = [];

    /// <summary>A new state.</summary>
    public State Add(bool accepting = false, string? name = null)
    {
        var state = new State(name ?? $"q{_states.Count}");
        _states.Add(state);
        if (accepting)
        {
            _accepting.Add(state);
        }

        return state;
    }

    /// <summary>A move that reads a letter.</summary>
    public PushdownBuilder<T, TStack> On(State from, T input, TStack pop, State to, params ReadOnlySpan<TStack> push) =>
        Move(new(from, true, input, pop, to, [.. push]));

    /// <summary>A move that reads nothing.</summary>
    public PushdownBuilder<T, TStack> Empty(State from, TStack pop, State to, params ReadOnlySpan<TStack> push) =>
        Move(new(from, false, default, pop, to, [.. push]));

    private PushdownBuilder<T, TStack> Move(PushdownMove<T, TStack> move)
    {
        Own(move.From);
        Own(move.To);
        _moves.Add(move);
        return this;
    }

    private void Own(State state)
    {
        if (!_states.Contains(state))
        {
            throw new ArgumentException($"The state {state.Name} belongs to another automaton.");
        }
    }

    /// <summary>The automaton with its start state, the first stack symbol and the way it accepts.</summary>
    public PushdownAutomaton<T, TStack> Build(State start, TStack bottom, PushdownAcceptance acceptance = PushdownAcceptance.FinalState)
    {
        Own(start);
        return new([.. _states], [.. _accepting], [.. _moves], start, bottom, acceptance, null);
    }
}

/// <summary>A nondeterministic pushdown automaton. These accept exactly the context-free languages.</summary>
public sealed class PushdownAutomaton<T, TStack>
    where T : notnull
    where TStack : notnull
{
    private readonly ImmutableHashSet<State> _accepting;

    // the least number of letters a stack symbol still needs, known for automata made from grammars
    private readonly Func<TStack, int>? _weight;

    internal PushdownAutomaton(ImmutableArray<State> states, ImmutableHashSet<State> accepting, ImmutableArray<PushdownMove<T, TStack>> moves,
        State start, TStack bottom, PushdownAcceptance acceptance, Func<TStack, int>? weight)
    {
        (States, _accepting, Moves, Start, Bottom, Acceptance, _weight) = (states, accepting, moves, start, bottom, acceptance, weight);
    }

    /// <summary>The states.</summary>
    public ImmutableArray<State> States { get; }

    /// <summary>The moves.</summary>
    public ImmutableArray<PushdownMove<T, TStack>> Moves { get; }

    /// <summary>The start state.</summary>
    public State Start { get; }

    /// <summary>The stack symbol at the start.</summary>
    public TStack Bottom { get; }

    /// <summary>How the automaton accepts.</summary>
    public PushdownAcceptance Acceptance { get; }

    /// <summary>Whether the state is accepting.</summary>
    public bool IsAccepting(State state) => _accepting.Contains(state);

    /// <summary>
    /// Searches all runs breadth first, so an accepting trace is a shortest one. Empty moves can grow the stack without
    /// end; then the answer is <see cref="MachineOutcome.LimitReached"/>.
    /// </summary>
    public PushdownRun<TStack> Run(IEnumerable<T> word, int maxConfigurations = 100_000, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(word);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConfigurations);
        ImmutableArray<T> letters = [.. word];
        var moves = Moves.ToLookup(m => (m.From, m.Pop));

        // stacks share their lower parts: entry 0 is the empty stack
        var stacks = new List<(TStack? Top, int Below, long Weight)> { (default, 0, 0) };
        var numbers = new Dictionary<(TStack, int), int>();
        int Push(TStack symbol, int below)
        {
            if (!numbers.TryGetValue((symbol, below), out var number))
            {
                numbers[(symbol, below)] = number = stacks.Count;
                stacks.Add((symbol, below, stacks[below].Weight + (_weight?.Invoke(symbol) ?? 0)));
            }

            return number;
        }

        var found = new List<(State State, int Position, int Stack, int Parent)> { (Start, 0, Push(Bottom, 0), -1) };
        var seen = new HashSet<(State, int, int)> { (Start, 0, found[0].Stack) };
        var furthest = 0;
        var cut = false;
        for (var i = 0; i < found.Count; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            var (state, position, stack, _) = found[i];
            if (position > found[furthest].Position)
            {
                furthest = i;
            }

            if (position == letters.Length && (Acceptance == PushdownAcceptance.EmptyStack ? stack == 0 : _accepting.Contains(state)))
            {
                return Answer(MachineOutcome.Accepted, i);
            }

            if (stack == 0)
            {
                continue;
            }

            var (top, below, _) = stacks[stack];
            foreach (var move in moves[(state, top!)])
            {
                if (move.ReadsInput && (position == letters.Length || !EqualityComparer<T>.Default.Equals(move.Input, letters[position])))
                {
                    continue;
                }

                var next = below;
                for (var k = move.Push.Length - 1; k >= 0; k--)
                {
                    next = Push(move.Push[k], next);
                }

                var read = position + (move.ReadsInput ? 1 : 0);

                // this much stack can never be matched with the letters that are left: a sound pruning
                if (stacks[next].Weight > letters.Length - read || !seen.Add((move.To, read, next)))
                {
                    continue;
                }

                if (found.Count == maxConfigurations)
                {
                    cut = true;
                    break;
                }

                found.Add((move.To, read, next, i));
            }
        }

        return Answer(cut ? MachineOutcome.LimitReached : MachineOutcome.Rejected, furthest);

        PushdownRun<TStack> Answer(MachineOutcome outcome, int last)
        {
            var trace = new List<PushdownConfiguration<TStack>>();
            for (var i = last; i >= 0; i = found[i].Parent)
            {
                var content = ImmutableArray.CreateBuilder<TStack>();
                for (var s = found[i].Stack; s != 0; s = stacks[s].Below)
                {
                    content.Add(stacks[s].Top!);
                }

                trace.Add(new(found[i].State, found[i].Position, content.ToImmutable()));
            }

            trace.Reverse();
            return new(outcome, [.. trace], found.Count);
        }
    }
}

public sealed partial class Grammar<T>
{
    /// <summary>
    /// The top-down automaton with one state that accepts by empty stack: replace a nonterminal on top by a right-hand
    /// side, or match a letter on top with the next letter of the word. Branches whose stack needs more letters than
    /// are left are cut, so for a grammar in Chomsky normal form every run ends; rules for the empty word can let the
    /// stack grow without end.
    /// </summary>
    public PushdownAutomaton<T, GrammarSymbol<T>> ToPushdownAutomaton()
    {
        // the least length of a word of each productive nonterminal
        var least = new Dictionary<Nonterminal, int>();
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var rule in Rules.Where(r => r.Body.All(s => s.Nonterminal is not { } n || least.ContainsKey(n))))
            {
                var length = (int)Math.Min(int.MaxValue, rule.Body.Sum(s => s.Nonterminal is { } n ? (long)least[n] : 1));
                if (!least.TryGetValue(rule.Head, out var old) || length < old)
                {
                    least[rule.Head] = length;
                    changed = true;
                }
            }
        }

        var state = new State("q");
        var moves = Rules.Select(r => new PushdownMove<T, GrammarSymbol<T>>(state, false, default, r.Head, state, r.Body))
            .Concat(Terminals.Select(t => new PushdownMove<T, GrammarSymbol<T>>(state, true, t, t, state, [])));
        return new([state], [], [.. moves], state, Start, PushdownAcceptance.EmptyStack,
            x => x.Nonterminal is { } n ? least.GetValueOrDefault(n, int.MaxValue) : 1);
    }
}
