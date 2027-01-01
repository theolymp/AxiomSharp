namespace AxiomSharp.Languages;

/// <summary>Where the head goes after writing.</summary>
public enum HeadMove
{
    /// <summary>One cell to the left.</summary>
    Left,

    /// <summary>No movement.</summary>
    Stay,

    /// <summary>One cell to the right.</summary>
    Right,
}

/// <summary>A rule $\delta(q,a)=(p,b,d)$.</summary>
public sealed record TuringTransition<T>(State From, T Read, T Write, HeadMove Move, State To)
    where T : notnull
{
    /// <summary>The rule with an arrow.</summary>
    public override string ToString() => $"({From.Name}, {Read}) → ({Write}, {Move}, {To.Name})";
}

/// <summary>
/// State, head position and the part of the tape that holds something or the head; <paramref name="Start"/> is the
/// position of its first cell, position 0 the first letter of the input.
/// </summary>
public sealed partial record TuringConfiguration<T>(State State, int Head, int Start, ImmutableArray<T> Tape)
    where T : notnull
{
    /// <summary>The cells with the state in brackets before the scanned cell.</summary>
    public override string ToString() => string.Join(' ', Tape.Select((c, i) => i == Head - Start ? $"[{State.Name}] {c}" : c.ToString()));
}

/// <summary>The answer of a run, the number of steps made and the last configuration.</summary>
public sealed record TuringRun<T>(MachineOutcome Outcome, long Steps, TuringConfiguration<T> Final)
    where T : notnull;

/// <summary>Collects states and rules: <c>m[q, 'a'] = ('x', HeadMove.Right, p);</c>. A second rule for the same pair replaces the first.</summary>
public sealed class TuringBuilder<T>(T blank)
    where T : notnull
{
    private readonly List<State> _states = [];
    private readonly HashSet<State> _accepting = [];
    private readonly Dictionary<(State, T), TuringTransition<T>> _rules = [];

    /// <summary>A new state; entering an accepting state halts and accepts.</summary>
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

    /// <summary>What to write, where to go and the next state, when <paramref name="read"/> is scanned in <paramref name="from"/>.</summary>
    public (T Write, HeadMove Move, State Next) this[State from, T read]
    {
        get => _rules[(from, read)] is var r ? (r.Write, r.Move, r.To) : default;
        set
        {
            Own(from);
            Own(value.Next);
            _rules[(from, read)] = new(from, read, value.Write, value.Move, value.Next);
        }
    }

    private void Own(State state)
    {
        if (!_states.Contains(state))
        {
            throw new ArgumentException($"The state {state.Name} belongs to another machine.");
        }
    }

    /// <summary>The machine with its start state.</summary>
    public TuringMachine<T> Build(State start)
    {
        Own(start);
        return new([.. _states], [.. _accepting], new(_rules), start, blank);
    }
}

/// <summary>A deterministic Turing machine with one tape, infinite in both directions. A missing rule halts and rejects.</summary>
public sealed class TuringMachine<T>
    where T : notnull
{
    private readonly ImmutableHashSet<State> _accepting;
    private readonly Dictionary<(State, T), TuringTransition<T>> _rules;

    internal TuringMachine(ImmutableArray<State> states, ImmutableHashSet<State> accepting, Dictionary<(State, T), TuringTransition<T>> rules, State start, T blank)
    {
        (States, _accepting, _rules, Start, Blank) = (states, accepting, rules, start, blank);
    }

    /// <summary>The states.</summary>
    public ImmutableArray<State> States { get; }

    /// <summary>The rules in the order of the states.</summary>
    public ImmutableArray<TuringTransition<T>> Transitions => [.. _rules.Values.OrderBy(r => States.IndexOf(r.From))];

    /// <summary>The start state.</summary>
    public State Start { get; }

    /// <summary>The symbol of an empty cell.</summary>
    public T Blank { get; }

    /// <summary>
    /// Runs the machine on the input. A repeated configuration is found by the method of Brent (one saved
    /// configuration, renewed after 1, 2, 4, ... steps) and proves that the machine never halts. A machine that runs
    /// away along the tape never repeats and ends with <see cref="MachineOutcome.LimitReached"/>.
    /// </summary>
    public TuringRun<T> Run(IEnumerable<T> input, long maxSteps = 100_000, CancellationToken cancellation = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxSteps);
        var tape = new Tape(this, input);
        var (savedState, savedHead, saved) = (tape.State, tape.Head, new Dictionary<int, T>(tape.Cells));
        long steps = 0, power = 1, since = 0;
        var differences = 0; // cells in which the tape differs from the saved one
        while (true)
        {
            if (_accepting.Contains(tape.State))
            {
                return new(MachineOutcome.Accepted, steps, tape.Snapshot());
            }

            if (!_rules.TryGetValue((tape.State, tape.Read(tape.Cells, tape.Head)), out var rule))
            {
                return new(MachineOutcome.Rejected, steps, tape.Snapshot());
            }

            if (steps == maxSteps)
            {
                return new(MachineOutcome.LimitReached, steps, tape.Snapshot());
            }

            cancellation.ThrowIfCancellationRequested();
            var other = tape.Read(saved, tape.Head);
            var differed = !EqualityComparer<T>.Default.Equals(tape.Read(tape.Cells, tape.Head), other);
            differences += (EqualityComparer<T>.Default.Equals(rule.Write, other) ? 0 : 1) - (differed ? 1 : 0);
            tape.Apply(rule);
            steps++;
            since++;
            if (differences == 0 && tape.State == savedState && tape.Head == savedHead)
            {
                return new(MachineOutcome.Loops, steps, tape.Snapshot());
            }

            if (since == power)
            {
                (savedState, savedHead, saved) = (tape.State, tape.Head, new(tape.Cells));
                (power, since, differences) = (power * 2, 0, 0);
            }
        }
    }

    /// <summary>The configurations from the start, one per step, until the machine halts or <paramref name="maxSteps"/> steps are made.</summary>
    public IEnumerable<TuringConfiguration<T>> Trace(IEnumerable<T> input, long maxSteps = 10_000)
    {
        var tape = new Tape(this, input);
        yield return tape.Snapshot();
        for (long step = 0; step < maxSteps && !_accepting.Contains(tape.State)
            && _rules.TryGetValue((tape.State, tape.Read(tape.Cells, tape.Head)), out var rule); step++)
        {
            tape.Apply(rule);
            yield return tape.Snapshot();
        }
    }

    // only the cells that are not blank are stored
    private sealed class Tape
    {
        private readonly T _blank;

        public Tape(TuringMachine<T> machine, IEnumerable<T> input)
        {
            ArgumentNullException.ThrowIfNull(input);
            (_blank, State) = (machine.Blank, machine.Start);
            var position = 0;
            foreach (var letter in input)
            {
                Write(position++, letter);
            }
        }

        public Dictionary<int, T> Cells { get; } = [];

        public State State { get; private set; }

        public int Head { get; private set; }

        public T Read(Dictionary<int, T> cells, int position) => cells.TryGetValue(position, out var symbol) ? symbol : _blank;

        public void Apply(TuringTransition<T> rule)
        {
            Write(Head, rule.Write);
            Head += rule.Move switch { HeadMove.Left => -1, HeadMove.Right => 1, _ => 0 };
            State = rule.To;
        }

        private void Write(int position, T symbol)
        {
            if (EqualityComparer<T>.Default.Equals(symbol, _blank))
            {
                Cells.Remove(position);
            }
            else
            {
                Cells[position] = symbol;
            }
        }

        public TuringConfiguration<T> Snapshot()
        {
            var first = Cells.Count == 0 ? Head : Math.Min(Head, Cells.Keys.Min());
            var last = Cells.Count == 0 ? Head : Math.Max(Head, Cells.Keys.Max());
            return new(State, Head, first, [.. Enumerable.Range(first, last - first + 1).Select(i => Read(Cells, i))]);
        }
    }
}
