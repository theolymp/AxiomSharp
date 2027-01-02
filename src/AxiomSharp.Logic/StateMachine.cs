using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Logic;

/// <summary>Where the output of a state machine comes from.</summary>
public enum StateMachineKind
{
    /// <summary>The output belongs to the state.</summary>
    Moore = 1,

    /// <summary>The output belongs to the transition, that is to state and input.</summary>
    Mealy = 2,
}

/// <summary>
/// The states a machine passes for an input word and the outputs it gives. <see cref="States"/> starts with the initial state
/// and has one entry more than the word. A Mealy machine gives one output per input; a Moore machine gives the output of every
/// state it visits, so one more.
/// </summary>
public sealed record MachineRun<TState, TOutput>(ImmutableArray<TState> States, ImmutableArray<TOutput> Outputs)
{
    /// <summary>The state after the whole word.</summary>
    public TState Final => States[^1];

    /// <inheritdoc/>
    public override string ToString() => $"states {string.Join(" ", States)}; outputs {string.Join(" ", Outputs)}";
}

/// <summary>Whether two machines give the same outputs for every input word, and if not, a shortest word that shows it.</summary>
/// <param name="Equivalent">True if no input word tells the machines apart.</param>
/// <param name="Word">
/// A shortest distinguishing word, empty if <paramref name="Equivalent"/> is true. For two Moore machines the outputs differ in the
/// states reached after the word (the word is empty if already the initial outputs differ); otherwise the outputs of the last
/// input of the word differ.
/// </param>
public sealed record MachineComparison<TInput>(bool Equivalent, ImmutableArray<TInput> Word)
{
    /// <inheritdoc/>
    public override string ToString() => Equivalent ? "equivalent" : $"different after [{string.Join(", ", Word)}]";
}

/// <summary>The minimal machine and how the states of the original one were merged.</summary>
/// <param name="Machine">The minimal machine; every class is named by its first state.</param>
/// <param name="Classes">The classes of equivalent reachable states.</param>
/// <param name="Unreachable">The states no input word reaches; they are dropped.</param>
public sealed record StateMinimization<TState, TInput, TOutput>(
    StateMachine<TState, TInput, TOutput> Machine,
    ImmutableArray<ImmutableArray<TState>> Classes,
    ImmutableArray<TState> Unreachable)
    where TState : notnull
    where TInput : notnull
    where TOutput : notnull
{
    /// <inheritdoc />
    public override string ToString() =>
        $"{Machine.States.Length} states: {string.Join(", ", Classes.Select(c => "{" + string.Join(", ", c) + "}"))}"
        + (Unreachable.IsEmpty ? "" : $"; unreachable: {string.Join(", ", Unreachable)}");

    /// <summary>The state of the minimal machine that stands for a reachable state of the original one.</summary>
    /// <exception cref="ArgumentException">The state is unreachable or unknown.</exception>
    public TState Representative(TState state)
    {
        foreach (var group in Classes)
        {
            if (group.Contains(state))
            {
                return group[0];
            }
        }

        throw new ArgumentException($"{state} is not a reachable state of the machine.", nameof(state));
    }
}

/// <summary>Creates finite state machines. States, inputs and outputs are enum values or other objects.</summary>
public static class StateMachine
{
    /// <summary>
    /// A Mealy machine from its transitions <c>(from, input, to, output)</c>. Every state needs exactly one transition for every
    /// input that occurs in any row.
    /// </summary>
    /// <exception cref="ArgumentException">A transition is missing or given twice.</exception>
    public static StateMachine<TState, TInput, TOutput> Mealy<TState, TInput, TOutput>(
        TState initial, params ReadOnlySpan<(TState From, TInput On, TState To, TOutput Output)> transitions)
        where TState : notnull
        where TInput : notnull
        where TOutput : notnull
    {
        var builder = new MachineTable<TState, TInput>(initial);
        foreach (var (from, on, to, _) in transitions)
        {
            builder.Add(from, on, to);
        }

        var next = builder.Complete();
        var output = new TOutput[builder.States.Count, builder.Inputs.Count];
        foreach (var (from, on, _, value) in transitions)
        {
            output[builder.StateIndex[from], builder.InputIndex[on]] = value ?? throw new ArgumentNullException(nameof(transitions));
        }

        return new(StateMachineKind.Mealy, [.. builder.States], [.. builder.Inputs], next, output);
    }

    /// <summary>
    /// A Moore machine from the output of every state and the transitions <c>(from, input, to)</c>. Every state needs exactly one
    /// transition for every input that occurs in any row.
    /// </summary>
    /// <exception cref="ArgumentException">A transition or an output is missing or given twice.</exception>
    public static StateMachine<TState, TInput, TOutput> Moore<TState, TInput, TOutput>(
        TState initial, ReadOnlySpan<(TState State, TOutput Output)> outputs,
        params ReadOnlySpan<(TState From, TInput On, TState To)> transitions)
        where TState : notnull
        where TInput : notnull
        where TOutput : notnull
    {
        var builder = new MachineTable<TState, TInput>(initial);
        foreach (var (from, on, to) in transitions)
        {
            builder.Add(from, on, to);
        }

        var values = new Dictionary<TState, TOutput>();
        foreach (var (state, value) in outputs)
        {
            builder.State(state);
            if (!values.TryAdd(state, value ?? throw new ArgumentNullException(nameof(outputs))))
            {
                throw new ArgumentException($"The state {state} has two outputs.", nameof(outputs));
            }
        }

        var next = builder.Complete();
        var output = new TOutput[builder.States.Count, builder.Inputs.Count];
        for (int s = 0; s < builder.States.Count; s++)
        {
            if (!values.TryGetValue(builder.States[s], out var value))
            {
                throw new ArgumentException($"The state {builder.States[s]} has no output.", nameof(outputs));
            }

            for (int i = 0; i < builder.Inputs.Count; i++)
            {
                output[s, i] = value;
            }
        }

        return new(StateMachineKind.Moore, [.. builder.States], [.. builder.Inputs], next, output);
    }
}

// collects the states, inputs and transitions and checks that the transition function is total
internal sealed class MachineTable<TState, TInput>
    where TState : notnull
    where TInput : notnull
{
    private readonly Dictionary<(int, int), int> _rows = [];

    public MachineTable(TState initial) => State(initial);

    public List<TState> States { get; } = [];

    public List<TInput> Inputs { get; } = [];

    public Dictionary<TState, int> StateIndex { get; } = [];

    public Dictionary<TInput, int> InputIndex { get; } = [];

    public int State(TState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!StateIndex.TryGetValue(state, out int index))
        {
            StateIndex[state] = index = States.Count;
            States.Add(state);
        }

        return index;
    }

    public void Add(TState from, TInput on, TState to)
    {
        ArgumentNullException.ThrowIfNull(on);
        if (!InputIndex.TryGetValue(on, out int input))
        {
            InputIndex[on] = input = Inputs.Count;
            Inputs.Add(on);
        }

        int source = State(from);
        if (!_rows.TryAdd((source, input), State(to)))
        {
            throw new ArgumentException($"The state {from} has two transitions for the input {on}.");
        }
    }

    public int[,] Complete()
    {
        if (Inputs.Count == 0)
        {
            throw new ArgumentException("A state machine needs at least one transition.");
        }

        var next = new int[States.Count, Inputs.Count];
        for (int s = 0; s < States.Count; s++)
        {
            for (int i = 0; i < Inputs.Count; i++)
            {
                next[s, i] = _rows.TryGetValue((s, i), out int to) ? to
                    : throw new ArgumentException($"The state {States[s]} has no transition for the input {Inputs[i]}.");
            }
        }

        return next;
    }
}

/// <summary>
/// A deterministic finite state machine with a complete transition function, of Moore or Mealy kind. Create it with
/// <see cref="StateMachine.Moore"/> or <see cref="StateMachine.Mealy"/>.
/// </summary>
public sealed partial class StateMachine<TState, TInput, TOutput>
    where TState : notnull
    where TInput : notnull
    where TOutput : notnull
{
    private static readonly EqualityComparer<TOutput> Same = EqualityComparer<TOutput>.Default;
    private readonly int[,] _next;
    private readonly TOutput[,] _output;
    private readonly Dictionary<TState, int> _states;
    private readonly Dictionary<TInput, int> _inputs;

    internal StateMachine(StateMachineKind kind, ImmutableArray<TState> states, ImmutableArray<TInput> inputs, int[,] next, TOutput[,] output)
    {
        (Kind, States, Inputs, _next, _output) = (kind, states, inputs, next, output);
        _states = states.Select((s, i) => (s, i)).ToDictionary(p => p.s, p => p.i);
        _inputs = inputs.Select((s, i) => (s, i)).ToDictionary(p => p.s, p => p.i);
    }

    /// <summary>Moore or Mealy.</summary>
    public StateMachineKind Kind { get; }

    /// <summary>The states, the initial one first.</summary>
    public ImmutableArray<TState> States { get; }

    /// <summary>The input alphabet.</summary>
    public ImmutableArray<TInput> Inputs { get; }

    /// <summary>The state at the start.</summary>
    public TState InitialState => States[0];

    /// <summary>The state after an input.</summary>
    public TState Next(TState state, TInput input) => States[_next[IndexOf(state), IndexOf(input)]];

    /// <summary>The output for a state and an input; for a Moore machine it does not depend on the input.</summary>
    public TOutput Output(TState state, TInput input) => _output[IndexOf(state), IndexOf(input)];

    /// <summary>The output of a state of a Moore machine.</summary>
    /// <exception cref="InvalidOperationException">The machine is a Mealy machine.</exception>
    public TOutput Output(TState state) => Kind == StateMachineKind.Moore
        ? _output[IndexOf(state), 0]
        : throw new InvalidOperationException($"A Mealy machine has an output for state and input: Output({state}, input).");

    /// <summary>The run on an input word from the initial state.</summary>
    public MachineRun<TState, TOutput> Run(params ReadOnlySpan<TInput> word)
    {
        var states = ImmutableArray.CreateBuilder<TState>(word.Length + 1);
        var outputs = ImmutableArray.CreateBuilder<TOutput>(word.Length + 1);
        int s = 0;
        states.Add(States[s]);
        foreach (var input in word)
        {
            int i = IndexOf(input);
            outputs.Add(_output[s, i]);
            s = _next[s, i];
            states.Add(States[s]);
        }

        if (Kind == StateMachineKind.Moore)
        {
            outputs.Add(_output[s, 0]);
        }

        return new(states.ToImmutable(), outputs.ToImmutable());
    }

    /// <summary>The states that no input word reaches.</summary>
    public ImmutableArray<TState> UnreachableStates
    {
        get
        {
            var reached = Reachable();
            return [.. States.Where((_, s) => !reached[s])];
        }
    }

    /// <summary>
    /// A shortest input word that tells two states of this machine apart, or <c>null</c> if they are equivalent. For a Moore
    /// machine the outputs differ in the states reached after the word, for a Mealy machine at the last input of the word.
    /// </summary>
    public ImmutableArray<TInput>? DistinguishingWord(TState first, TState second)
        => Separate(this, IndexOf(first), IndexOf(second), Kind == StateMachineKind.Moore);

    /// <summary>Compares the two machines from their initial states over all input words.</summary>
    /// <exception cref="ArgumentException">The input alphabets differ.</exception>
    public MachineComparison<TInput> Compare<TOther>(StateMachine<TOther, TInput, TOutput> other)
        where TOther : notnull
    {
        ArgumentNullException.ThrowIfNull(other);
        if (Inputs.Length != other.Inputs.Length || !Inputs.All(other._inputs.ContainsKey))
        {
            throw new ArgumentException("The machines have different input alphabets.", nameof(other));
        }

        var word = Separate(other, 0, 0, Kind == StateMachineKind.Moore && other.Kind == StateMachineKind.Moore);
        return new(word is null, word ?? []);
    }

    /// <summary>
    /// The machine with the fewest states that gives the same outputs: unreachable states are dropped and equivalent states are
    /// merged by partition refinement.
    /// </summary>
    public StateMinimization<TState, TInput, TOutput> Minimize()
    {
        using var section = Steps.Section("State minimisation by partition refinement");
        var reached = Reachable();
        int n = States.Length, k = Inputs.Length;
        var block = new int[n];
        var firstOfRow = new List<int>();
        for (int s = 0; s < n; s++)
        {
            if (reached[s])
            {
                int found = firstOfRow.FindIndex(r => Enumerable.Range(0, k).All(i => Same.Equals(_output[r, i], _output[s, i])));
                block[s] = found >= 0 ? found : firstOfRow.Count;
                if (found < 0)
                {
                    firstOfRow.Add(s);
                }
            }
        }

        var members = Enumerable.Range(0, n).Where(s => reached[s]).ToArray();
        int count = firstOfRow.Count;
        while (true)
        {
            var keys = new Dictionary<string, int>(StringComparer.Ordinal);
            var refined = new int[n];
            foreach (int s in members)
            {
                var key = string.Join(",", Enumerable.Range(0, k).Select(i => block[_next[s, i]]).Prepend(block[s]));
                if (!keys.TryGetValue(key, out int b))
                {
                    keys[key] = b = keys.Count;
                }

                refined[s] = b;
            }

            block = refined;
            Steps.AddFormula("Number of classes", keys.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (keys.Count == count)
            {
                break;
            }

            count = keys.Count;
        }

        var classes = members.GroupBy(s => block[s]).Select(g => g.ToArray()).OrderBy(g => g[0]).ToArray();
        var number = new int[n];
        for (int c = 0; c < classes.Length; c++)
        {
            foreach (int s in classes[c])
            {
                number[s] = c;
            }
        }

        var next = new int[classes.Length, k];
        var output = new TOutput[classes.Length, k];
        for (int c = 0; c < classes.Length; c++)
        {
            for (int i = 0; i < k; i++)
            {
                next[c, i] = number[_next[classes[c][0], i]];
                output[c, i] = _output[classes[c][0], i];
            }
        }

        var machine = new StateMachine<TState, TInput, TOutput>(Kind, [.. classes.Select(g => States[g[0]])], Inputs, next, output);
        return new(machine, [.. classes.Select(g => g.Select(s => States[s]).ToImmutableArray())], UnreachableStates);
    }

    internal int IndexOf(TState state) => _states.TryGetValue(state ?? throw new ArgumentNullException(nameof(state)), out int s)
        ? s : throw new ArgumentException($"{state} is not a state of the machine.", nameof(state));

    internal int IndexOf(TInput input) => _inputs.TryGetValue(input ?? throw new ArgumentNullException(nameof(input)), out int i)
        ? i : throw new ArgumentException($"{input} is not an input of the machine.", nameof(input));

    private bool[] Reachable()
    {
        var reached = new bool[States.Length];
        var queue = new Queue<int>([0]);
        reached[0] = true;
        while (queue.TryDequeue(out int s))
        {
            for (int i = 0; i < Inputs.Length; i++)
            {
                if (!reached[_next[s, i]])
                {
                    reached[_next[s, i]] = true;
                    queue.Enqueue(_next[s, i]);
                }
            }
        }

        return reached;
    }

    // breadth-first search over pairs of states; byState compares the outputs of the states, otherwise of the transitions
    private ImmutableArray<TInput>? Separate<TOther>(StateMachine<TOther, TInput, TOutput> other, int first, int second, bool byState)
        where TOther : notnull
    {
        var map = Inputs.Select(i => other._inputs[i]).ToArray();
        var seen = new Dictionary<(int, int), ((int, int) From, int Input)> { [(first, second)] = ((-1, -1), -1) };
        var queue = new Queue<(int, int)>([(first, second)]);
        while (queue.TryDequeue(out var pair))
        {
            var (a, b) = pair;
            if (byState && !Same.Equals(_output[a, 0], other._output[b, 0]))
            {
                return Path(pair);
            }

            for (int i = 0; i < Inputs.Length; i++)
            {
                if (!byState && !Same.Equals(_output[a, i], other._output[b, map[i]]))
                {
                    return Path(pair).Add(Inputs[i]);
                }

                var to = (_next[a, i], other._next[b, map[i]]);
                if (seen.TryAdd(to, (pair, i)))
                {
                    queue.Enqueue(to);
                }
            }
        }

        return null;

        ImmutableArray<TInput> Path((int, int) end)
        {
            var word = new List<TInput>();
            for (var step = seen[end]; step.Input >= 0; step = seen[step.From])
            {
                word.Add(Inputs[step.Input]);
            }

            word.Reverse();
            return [.. word];
        }
    }
}
