namespace AxiomSharp.Languages;

/// <summary>
/// A finite automaton, in general nondeterministic with moves without a letter. It accepts a word if some path from a start
/// state that reads it ends in an accepting state. The alphabet is part of it: the complement depends on it.
/// </summary>
public sealed partial class FiniteAutomaton<TSymbol>
    where TSymbol : notnull
{
    private readonly bool[] _accepting;
    private readonly int[][][] _moves; // state, letter, targets
    private readonly int[][] _empty;
    private readonly int[] _start;
    private readonly Dictionary<TSymbol, int> _letters;

    internal FiniteAutomaton(ImmutableArray<TSymbol> alphabet, ImmutableArray<State> states, int[] start, bool[] accepting, int[][][] moves, int[][] empty)
    {
        Alphabet = alphabet;
        States = states;
        _start = start;
        _accepting = accepting;
        _moves = moves;
        _empty = empty;
        _letters = alphabet.Select((s, k) => (s, k)).ToDictionary(x => x.s, x => x.k);
    }

    /// <summary>The letters.</summary>
    public ImmutableArray<TSymbol> Alphabet { get; }

    /// <summary>The states.</summary>
    public ImmutableArray<State> States { get; }

    /// <summary>The start states.</summary>
    public IEnumerable<State> StartStates => _start.Select(i => States[i]);

    /// <summary>The accepting states.</summary>
    public IEnumerable<State> AcceptingStates => States.Where((_, i) => _accepting[i]);

    /// <summary>The moves that read a letter.</summary>
    public IEnumerable<Transition<TSymbol>> Transitions =>
        from i in Enumerable.Range(0, States.Length)
        from k in Enumerable.Range(0, Alphabet.Length)
        from j in _moves[i][k]
        select new Transition<TSymbol>(States[i], Alphabet[k], States[j]);

    /// <summary>The moves without a letter.</summary>
    public IEnumerable<EmptyMove> EmptyMoves =>
        from i in Enumerable.Range(0, States.Length)
        from j in _empty[i]
        select new EmptyMove(States[i], States[j]);

    /// <summary>At most one start state, no empty moves, at most one target per state and letter (moves may be missing).</summary>
    public bool IsDeterministic => _start.Length <= 1 && _empty.All(e => e.Length == 0) && _moves.All(r => r.All(t => t.Length <= 1));

    /// <summary>Deterministic with exactly one start state and one move per state and letter.</summary>
    public bool IsComplete => IsDeterministic && _start.Length == 1 && _moves.All(r => r.All(t => t.Length == 1));

    /// <summary>Whether the word is accepted.</summary>
    public bool Accepts(params IEnumerable<TSymbol> word) => Run(word).Accepted;

    /// <summary>The sets of states along the word.</summary>
    /// <exception cref="ArgumentException">A letter outside the alphabet.</exception>
    public AutomatonRun<TSymbol> Run(params IEnumerable<TSymbol> word)
    {
        ArgumentNullException.ThrowIfNull(word);
        ImmutableArray<TSymbol> letters = [.. word];
        var current = Closure(_start);
        var trace = ImmutableArray.CreateBuilder<ImmutableArray<State>>(letters.Length + 1);
        trace.Add([.. current.Select(i => States[i])]);
        foreach (var letter in letters)
        {
            if (!_letters.TryGetValue(letter, out var k))
            {
                throw new ArgumentException($"The letter {letter} is not in the alphabet.", nameof(word));
            }

            current = Closure(current.SelectMany(i => _moves[i][k]));
            trace.Add([.. current.Select(i => States[i])]);
        }

        return new AutomatonRun<TSymbol>(letters, trace.MoveToImmutable(), current.Any(i => _accepting[i]));
    }

    /// <summary>
    /// The subset construction: a complete deterministic automaton whose states are the reachable sets of states, the empty
    /// set included if it occurs.
    /// </summary>
    /// <exception cref="StateLimitException">More sets than the limit allows.</exception>
    public Determinization<TSymbol> Determinize(LanguageLimit? limit = null)
    {
        var (dfa, sets) = Subsets(LanguageLimit.Or(limit));
        var states = dfa.ToAutomaton(Alphabet, i => "{" + string.Join(",", sets[i].Select(j => States[j].Name)) + "}");
        if (sets.Count <= 64)
        {
            for (var i = 0; i < sets.Count; i++)
            {
                Steps.Add($"subset {states.States[i]}: " + string.Join(", ", Alphabet.Select((s, k) => $"{s} -> {states.States[dfa.Next(i, k)]}")), Expression.Constant(new Rational(i + 1)), "subset construction");
            }
        }

        return new Determinization<TSymbol>(states, sets.Select((set, i) => (i, set)).ToDictionary(x => states.States[x.i], x => x.set.Select(j => States[j]).ToImmutableArray()));
    }

    /// <summary>The minimal complete deterministic automaton by Hopcroft's partition refinement.</summary>
    public Minimization<TSymbol> Minimize(LanguageLimit? limit = null)
    {
        var bound = LanguageLimit.Or(limit);
        var determinized = Determinize(bound);
        var dfa = determinized.Automaton.Table(bound);
        var splits = ImmutableArray.CreateBuilder<PartitionSplit<TSymbol>>();
        var all = determinized.Automaton.States;
        ImmutableArray<State> Named(IEnumerable<int> items) => [.. items.Order().Select(i => all[i])];
        var (minimal, classes) = dfa.Minimize(bound, dfa.Size <= 64
            ? (splitter, k, inside, outside) => splits.Add(new PartitionSplit<TSymbol>(Named(splitter), Alphabet[k], Named(inside), Named(outside)))
            : null);
        var result = minimal.ToAutomaton(Alphabet, i => $"m{i}");
        Steps.Add("states that accept the same continuations are merged", Expression.Constant(new Rational(minimal.Size)), "Hopcroft");
        return new Minimization<TSymbol>(
            result,
            determinized,
            classes.Select((c, i) => (c, i)).ToDictionary(x => result.States[x.i], x => Named(x.c)),
            splits.ToImmutable());
    }

    /// <summary>
    /// The canonical form: the minimal automaton with states numbered in breadth-first order of the alphabet. Two automata over
    /// the same alphabet have the same language exactly if their canonical forms have the same moves and accepting states.
    /// </summary>
    public FiniteAutomaton<TSymbol> Canonical(LanguageLimit? limit = null) => Minimal(LanguageLimit.Or(limit)).ToAutomaton(Alphabet, i => $"m{i}");

    /// <summary>The words over the alphabet that are not accepted.</summary>
    public FiniteAutomaton<TSymbol> Complement(LanguageLimit? limit = null)
    {
        var (dfa, _) = Subsets(LanguageLimit.Or(limit));
        return new TransitionTable(dfa.Letters, dfa.Start, dfa.Delta, [.. dfa.Accepting.Select(a => !a)]).ToAutomaton(Alphabet, i => $"q{i}");
    }

    /// <summary>The words of both.</summary>
    public FiniteAutomaton<TSymbol> Union(FiniteAutomaton<TSymbol> other, LanguageLimit? limit = null) => Product(other, (a, b) => a || b, limit);

    /// <summary>The words common to both.</summary>
    public FiniteAutomaton<TSymbol> Intersect(FiniteAutomaton<TSymbol> other, LanguageLimit? limit = null) => Product(other, (a, b) => a && b, limit);

    /// <summary>The words of this language that are not in the other.</summary>
    public FiniteAutomaton<TSymbol> Except(FiniteAutomaton<TSymbol> other, LanguageLimit? limit = null) => Product(other, (a, b) => a && !b, limit);

    /// <summary>A word of this language followed by one of the other.</summary>
    public FiniteAutomaton<TSymbol> Concat(FiniteAutomaton<TSymbol> other)
    {
        var (states, moves, empty, accepting) = Join(other);
        var n = States.Length;
        for (var i = 0; i < n; i++)
        {
            if (accepting[i])
            {
                empty[i] = [.. empty[i], .. other._start.Select(j => j + n)];
                accepting[i] = false;
            }
        }

        return new(Alphabet, states, _start, accepting, moves, empty);
    }

    /// <summary>Any number of words one after another, the empty word included.</summary>
    public FiniteAutomaton<TSymbol> Star()
    {
        var n = States.Length;
        var hub = new State("s");
        var empty = _empty.Select((e, i) => _accepting[i] ? [.. e, n] : e).Append(_start).ToArray();
        return new(
            Alphabet,
            [.. States.Select(s => new State(s.Name)), hub],
            [n],
            [.. new bool[n], true],
            [.. _moves, [.. Alphabet.Select(_ => Array.Empty<int>())]],
            empty);
    }

    /// <summary>The words read backwards.</summary>
    public FiniteAutomaton<TSymbol> Reverse()
    {
        var n = States.Length;
        var moves = Enumerable.Range(0, n).Select(_ => Alphabet.Select(_ => new List<int>()).ToArray()).ToArray();
        var empty = Enumerable.Range(0, n).Select(_ => new List<int>()).ToArray();
        for (var i = 0; i < n; i++)
        {
            for (var k = 0; k < Alphabet.Length; k++)
            {
                foreach (var j in _moves[i][k])
                {
                    moves[j][k].Add(i);
                }
            }

            foreach (var j in _empty[i])
            {
                empty[j].Add(i);
            }
        }

        return new(
            Alphabet,
            States,
            [.. Enumerable.Range(0, n).Where(i => _accepting[i])],
            [.. Enumerable.Range(0, n).Select(_start.Contains)],
            [.. moves.Select(r => r.Select(l => l.ToArray()).ToArray())],
            [.. empty.Select(l => l.ToArray())]);
    }

    /// <summary>No word is accepted.</summary>
    public bool IsEmpty => !Reachable().Any(i => _accepting[i]);

    /// <summary>Only finitely many words are accepted: no cycle through a letter lies on a path from start to acceptance.</summary>
    public bool IsFinite => Minimal(LanguageLimit.Default).LongestWord() is not null;

    /// <summary>The first accepted word by length, then by the order of the alphabet; <c>null</c> for the empty language.</summary>
    public ImmutableArray<TSymbol>? ShortestWord(LanguageLimit? limit = null)
    {
        var (dfa, _) = Subsets(LanguageLimit.Or(limit));
        return Search(dfa, dfa, (a, _) => a, LanguageLimit.Or(limit));
    }

    /// <summary>Whether both accept the same words, else a shortest word in exactly one of them.</summary>
    public LanguageComparison<TSymbol> EquivalentTo(FiniteAutomaton<TSymbol> other, LanguageLimit? limit = null) => Compare(other, (a, b) => a != b, limit);

    /// <summary>Whether every word of this language is in the other, else a shortest word that is not.</summary>
    public LanguageComparison<TSymbol> IsSubsetOf(FiniteAutomaton<TSymbol> other, LanguageLimit? limit = null) => Compare(other, (a, b) => a && !b, limit);

    private LanguageComparison<TSymbol> Compare(FiniteAutomaton<TSymbol> other, Func<bool, bool, bool> bad, LanguageLimit? limit)
    {
        var bound = LanguageLimit.Or(limit);
        var word = Search(Subsets(bound).Table, Align(other).Subsets(bound).Table, bad, bound);
        return new(word is null, word);
    }

    // breadth first over pairs of states, so the first hit is a shortest word, the first of its length in alphabet order
    private ImmutableArray<TSymbol>? Search(TransitionTable first, TransitionTable second, Func<bool, bool, bool> hit, LanguageLimit limit)
    {
        var from = new Dictionary<(int, int), ((int, int) Previous, int Letter)> { [(first.Start, second.Start)] = (default, -1) };
        var queue = new Queue<(int A, int B)>([(first.Start, second.Start)]);
        while (queue.TryDequeue(out var pair))
        {
            if (hit(first.Accepting[pair.A], second.Accepting[pair.B]))
            {
                var word = new List<TSymbol>();
                for (var step = from[pair]; step.Letter >= 0; step = from[step.Previous])
                {
                    word.Add(Alphabet[step.Letter]);
                }

                word.Reverse();
                return [.. word];
            }

            for (var k = 0; k < Alphabet.Length; k++)
            {
                var next = (first.Next(pair.A, k), second.Next(pair.B, k));
                if (from.TryAdd(next, (pair, k)))
                {
                    limit.Check(from.Count);
                    queue.Enqueue(next);
                }
            }
        }

        return null;
    }

    private FiniteAutomaton<TSymbol> Product(FiniteAutomaton<TSymbol> other, Func<bool, bool, bool> accept, LanguageLimit? limit)
    {
        var bound = LanguageLimit.Or(limit);
        var first = Subsets(bound).Table;
        var second = Align(other).Subsets(bound).Table;
        var index = new Dictionary<(int, int), int> { [(first.Start, second.Start)] = 0 };
        var pairs = new List<(int A, int B)> { (first.Start, second.Start) };
        var delta = new List<int>();
        for (var i = 0; i < pairs.Count; i++)
        {
            for (var k = 0; k < Alphabet.Length; k++)
            {
                var next = (first.Next(pairs[i].A, k), second.Next(pairs[i].B, k));
                if (!index.TryGetValue(next, out var j))
                {
                    index[next] = j = pairs.Count;
                    pairs.Add(next);
                    bound.Check(pairs.Count);
                }

                delta.Add(j);
            }
        }

        return new TransitionTable(Alphabet.Length, 0, [.. delta], [.. pairs.Select(p => accept(first.Accepting[p.A], second.Accepting[p.B]))])
            .ToAutomaton(Alphabet, i => $"q{i}");
    }

    // the other automaton with its letters in the order of this one
    private FiniteAutomaton<TSymbol> Align(FiniteAutomaton<TSymbol> other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (other.Alphabet.Length != Alphabet.Length || !Alphabet.All(other._letters.ContainsKey))
        {
            throw new ArgumentException("Both automata need the same alphabet.", nameof(other));
        }

        return new(Alphabet, other.States, other._start, other._accepting, [.. other._moves.Select(r => Alphabet.Select(s => r[other._letters[s]]).ToArray())], other._empty);
    }

    private (ImmutableArray<State>, int[][][], int[][], bool[]) Join(FiniteAutomaton<TSymbol> other)
    {
        var second = Align(other);
        var n = States.Length;
        return (
            [.. States.Select(s => new State(s.Name)).Concat(second.States.Select(s => new State(s.Name + "'")))],
            [.. _moves, .. second._moves.Select(r => r.Select(t => t.Select(j => j + n).ToArray()).ToArray())],
            [.. _empty, .. second._empty.Select(t => t.Select(j => j + n).ToArray())],
            [.. _accepting, .. second._accepting]);
    }

    private HashSet<int> Reachable()
    {
        var seen = new HashSet<int>(_start);
        var open = new Stack<int>(_start);
        while (open.TryPop(out var i))
        {
            foreach (var j in _empty[i].Concat(_moves[i].SelectMany(t => t)))
            {
                if (seen.Add(j))
                {
                    open.Push(j);
                }
            }
        }

        return seen;
    }

    private int[] Closure(IEnumerable<int> states)
    {
        var seen = new HashSet<int>();
        var open = new Stack<int>();
        foreach (var s in states)
        {
            if (seen.Add(s))
            {
                open.Push(s);
            }
        }

        while (open.TryPop(out var i))
        {
            foreach (var j in _empty[i])
            {
                if (seen.Add(j))
                {
                    open.Push(j);
                }
            }
        }

        int[] result = [.. seen];
        Array.Sort(result);
        return result;
    }

    private (TransitionTable Table, List<int[]> Sets) Subsets(LanguageLimit limit)
    {
        var sets = new List<int[]> { Closure(_start) };
        var index = new Dictionary<int[], int>(new SetComparer()) { [sets[0]] = 0 };
        var delta = new List<int>();
        limit.Check(1);
        for (var i = 0; i < sets.Count; i++)
        {
            for (var k = 0; k < Alphabet.Length; k++)
            {
                var next = Closure(sets[i].SelectMany(s => _moves[s][k]));
                if (!index.TryGetValue(next, out var j))
                {
                    index[next] = j = sets.Count;
                    sets.Add(next);
                    limit.Check(sets.Count);
                }

                delta.Add(j);
            }
        }

        return (new TransitionTable(Alphabet.Length, 0, [.. delta], [.. sets.Select(s => s.Any(i => _accepting[i]))]), sets);
    }

    // of a complete deterministic automaton
    private TransitionTable Table(LanguageLimit limit)
    {
        limit.Check(States.Length);
        return new(Alphabet.Length, _start[0], [.. _moves.SelectMany(r => r.Select(t => t[0]))], _accepting);
    }

    internal TransitionTable Minimal(LanguageLimit limit) => Subsets(limit).Table.Minimize(limit, null).Table;

    private sealed class SetComparer : IEqualityComparer<int[]>
    {
        public bool Equals(int[]? x, int[]? y) => x.AsSpan().SequenceEqual(y);

        public int GetHashCode(int[] obj)
        {
            var hash = default(HashCode);
            foreach (var i in obj)
            {
                hash.Add(i);
            }

            return hash.ToHashCode();
        }
    }
}
