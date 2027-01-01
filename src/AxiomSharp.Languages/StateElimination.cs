namespace AxiomSharp.Languages;

public sealed partial class FiniteAutomaton<TSymbol>
{
    /// <summary>
    /// A regular expression for the language, by removing one state after another from the automaton or, if that has fewer
    /// states, from the minimal one. It is correct but not in general the shortest.
    /// </summary>
    /// <exception cref="StateLimitException">The expression would have more nodes than the limit allows.</exception>
    public RegularExpression<TSymbol> ToRegularExpression(LanguageLimit? limit = null)
    {
        var bound = LanguageLimit.Or(limit);
        TransitionTable? minimal = null;
        try
        {
            minimal = Minimal(bound);
        }
        catch (StateLimitException)
        {
            // too many subsets: the automaton itself is smaller
        }

        // edges of a generalised automaton with a new start -2 and end -1
        var edges = new Dictionary<(int From, int To), RegularExpression<TSymbol>>();
        void Join(int from, int to, RegularExpression<TSymbol> label)
            => edges[(from, to)] = edges.TryGetValue((from, to), out var old)
                ? RegularExpression<TSymbol>.Rewrite(RegularKind.Union, [old, label])
                : label;

        List<int> states;
        if (minimal is { } table && table.Size <= States.Length)
        {
            var useful = table.Useful();
            states = [.. Enumerable.Range(0, table.Size).Where(s => useful[s])];
            if (useful[0])
            {
                Join(-2, 0, Regular.EmptyWord<TSymbol>());
            }

            foreach (var s in states)
            {
                if (table.Accepting[s])
                {
                    Join(s, -1, Regular.EmptyWord<TSymbol>());
                }

                for (var k = 0; k < Alphabet.Length; k++)
                {
                    if (useful[table.Next(s, k)])
                    {
                        Join(s, table.Next(s, k), Regular.Letter(Alphabet[k]));
                    }
                }
            }
        }
        else
        {
            states = [.. Enumerable.Range(0, States.Length)];
            foreach (var s in _start)
            {
                Join(-2, s, Regular.EmptyWord<TSymbol>());
            }

            foreach (var s in states)
            {
                if (_accepting[s])
                {
                    Join(s, -1, Regular.EmptyWord<TSymbol>());
                }

                for (var k = 0; k < Alphabet.Length; k++)
                {
                    foreach (var t in _moves[s][k])
                    {
                        Join(s, t, Regular.Letter(Alphabet[k]));
                    }
                }

                foreach (var t in _empty[s])
                {
                    Join(s, t, Regular.EmptyWord<TSymbol>());
                }
            }
        }

        while (states.Count > 0)
        {
            bound.Cancellation.ThrowIfCancellationRequested();
            var victim = states.MinBy(s => edges.Keys.Count(e => e.To == s && e.From != s) * edges.Keys.Count(e => e.From == s && e.To != s));
            var loop = edges.TryGetValue((victim, victim), out var l) ? RegularExpression<TSymbol>.Rewrite(RegularKind.Star, [l]) : Regular.EmptyWord<TSymbol>();
            var into = edges.Where(e => e.Key.To == victim && e.Key.From != victim).ToList();
            var outOf = edges.Where(e => e.Key.From == victim && e.Key.To != victim).ToList();
            foreach (var key in edges.Keys.Where(e => e.From == victim || e.To == victim).ToList())
            {
                edges.Remove(key);
            }

            foreach (var a in into)
            {
                foreach (var b in outOf)
                {
                    Join(a.Key.From, b.Key.To, RegularExpression<TSymbol>.Rewrite(RegularKind.Concatenation, [a.Value, loop, b.Value]));
                    bound.Check(edges[(a.Key.From, b.Key.To)].Size);
                }
            }

            states.Remove(victim);
        }

        return edges.TryGetValue((-2, -1), out var result) ? result : Regular.Empty<TSymbol>();
    }
}
