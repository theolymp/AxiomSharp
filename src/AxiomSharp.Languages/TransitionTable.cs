namespace AxiomSharp.Languages;

// a complete deterministic automaton as a table: Delta[state * Letters + letter]
internal sealed record TransitionTable(int Letters, int Start, int[] Delta, bool[] Accepting)
{
    public int Size => Accepting.Length;

    public int Next(int state, int letter) => Delta[(state * Letters) + letter];

    public FiniteAutomaton<TSymbol> ToAutomaton<TSymbol>(ImmutableArray<TSymbol> alphabet, Func<int, string> name)
        where TSymbol : notnull
        => new(
            alphabet,
            [.. Enumerable.Range(0, Size).Select(i => new State(name(i)))],
            [Start],
            Accepting,
            [.. Enumerable.Range(0, Size).Select(i => Enumerable.Range(0, Letters).Select(k => new[] { Next(i, k) }).ToArray())],
            [.. Enumerable.Range(0, Size).Select(_ => Array.Empty<int>())]);

    // Hopcroft. All states must be reachable (as after the subset construction). The result is numbered breadth first.
    public (TransitionTable Table, List<List<int>> Classes) Minimize(LanguageLimit limit, Action<int[], int, int[], int[]>? split)
    {
        var n = Size;
        var inverse = new List<int>?[n * Letters];
        for (var s = 0; s < n; s++)
        {
            for (var k = 0; k < Letters; k++)
            {
                (inverse[(Next(s, k) * Letters) + k] ??= []).Add(s);
            }
        }

        // blocks are ranges of `elements`; the first `marked` of a block are the ones hit by the splitter
        var elements = Enumerable.Range(0, n).OrderBy(s => Accepting[s] ? 0 : 1).ToArray();
        var position = new int[n];
        var block = new int[n];
        var first = new List<int>();
        var end = new List<int>();
        var marked = new List<int>();
        var accepting = Accepting.Count(a => a);
        void AddBlock(int from, int to)
        {
            for (var i = from; i < to; i++)
            {
                block[elements[i]] = first.Count;
            }

            first.Add(from);
            end.Add(to);
            marked.Add(0);
        }

        for (var i = 0; i < n; i++)
        {
            position[elements[i]] = i;
        }

        if (accepting > 0)
        {
            AddBlock(0, accepting);
        }

        if (accepting < n)
        {
            AddBlock(accepting, n);
        }

        var waiting = new Stack<(int Block, int Letter)>();
        var queued = new HashSet<(int, int)>();
        void Push(int b, int k)
        {
            if (queued.Add((b, k)))
            {
                waiting.Push((b, k));
            }
        }

        for (var b = 0; b < first.Count; b++)
        {
            for (var k = 0; k < Letters; k++)
            {
                Push(b, k);
            }
        }

        var touched = new List<int>();
        while (waiting.TryPop(out var item))
        {
            limit.Cancellation.ThrowIfCancellationRequested();
            queued.Remove(item);
            var splitter = elements[first[item.Block]..end[item.Block]];
            touched.Clear();
            foreach (var target in splitter)
            {
                foreach (var s in inverse[(target * Letters) + item.Letter] ?? [])
                {
                    var b = block[s];
                    if (marked[b] == 0)
                    {
                        touched.Add(b);
                    }

                    var to = first[b] + marked[b];
                    if (position[s] >= to)
                    {
                        var moved = elements[to];
                        (elements[position[s]], elements[to]) = (moved, s);
                        (position[moved], position[s]) = (position[s], to);
                        marked[b]++;
                    }
                }
            }

            foreach (var b in touched)
            {
                var cut = first[b] + marked[b];
                marked[b] = 0;
                if (cut == end[b])
                {
                    continue;
                }

                split?.Invoke(splitter, item.Letter, elements[first[b]..cut], elements[cut..end[b]]);

                // the smaller part becomes the new block
                var added = first.Count;
                if (cut - first[b] <= end[b] - cut)
                {
                    AddBlock(first[b], cut);
                    first[b] = cut;
                }
                else
                {
                    AddBlock(cut, end[b]);
                    end[b] = cut;
                }

                for (var k = 0; k < Letters; k++)
                {
                    Push(added, k);
                }
            }
        }

        var number = new int[first.Count];
        Array.Fill(number, -1);
        var order = new List<int> { block[Start] };
        number[block[Start]] = 0;
        var delta = new List<int>();
        for (var i = 0; i < order.Count; i++)
        {
            var representative = elements[first[order[i]]];
            for (var k = 0; k < Letters; k++)
            {
                var b = block[Next(representative, k)];
                if (number[b] < 0)
                {
                    number[b] = order.Count;
                    order.Add(b);
                }

                delta.Add(number[b]);
            }
        }

        var table = new TransitionTable(Letters, 0, [.. delta], [.. order.Select(b => Accepting[elements[first[b]]])]);
        return (table, [.. order.Select(b => elements[first[b]..end[b]].ToList())]);
    }

    // states from which an accepting state can be reached
    public bool[] Useful()
    {
        var back = Enumerable.Range(0, Size).Select(_ => new List<int>()).ToArray();
        for (var s = 0; s < Size; s++)
        {
            for (var k = 0; k < Letters; k++)
            {
                back[Next(s, k)].Add(s);
            }
        }

        var useful = (bool[])Accepting.Clone();
        var open = new Stack<int>(Enumerable.Range(0, Size).Where(s => Accepting[s]));
        while (open.TryPop(out var t))
        {
            foreach (var s in back[t])
            {
                if (!useful[s])
                {
                    useful[s] = true;
                    open.Push(s);
                }
            }
        }

        return useful;
    }

    // of an automaton with all states reachable: -1 for the empty language, null if there are words of any length
    public int? LongestWord()
    {
        var useful = Useful();
        var pending = new int[Size];
        for (var s = 0; s < Size; s++)
        {
            for (var k = 0; k < Letters && useful[s]; k++)
            {
                if (useful[Next(s, k)])
                {
                    pending[Next(s, k)]++;
                }
            }
        }

        // longest path by peeling states without predecessors; a remainder is a cycle
        var open = new Stack<int>(Enumerable.Range(0, Size).Where(s => useful[s] && pending[s] == 0));
        var length = new int[Size];
        var longest = -1;
        var done = 0;
        while (open.TryPop(out var s))
        {
            done++;
            if (Accepting[s])
            {
                longest = Math.Max(longest, length[s]);
            }

            for (var k = 0; k < Letters; k++)
            {
                var t = Next(s, k);
                if (useful[t])
                {
                    length[t] = Math.Max(length[t], length[s] + 1);
                    if (--pending[t] == 0)
                    {
                        open.Push(t);
                    }
                }
            }
        }

        return done == useful.Count(u => u) ? longest : null;
    }
}
