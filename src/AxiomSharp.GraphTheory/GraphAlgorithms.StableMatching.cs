namespace AxiomSharp.GraphTheory;

public static partial class GraphAlgorithms
{
    /// <summary>
    /// A stable matching by the deferred acceptance method of Gale and Shapley, $O(\sum \text{list lengths} \cdot \log)$. The result is the best stable matching for
    /// every proposer. Lists may be incomplete: two participants can be matched only if each lists the other. Without <paramref name="capacities"/> every acceptor
    /// takes one proposer; a capacity gives the number of places of an acceptor (many-to-one, as for hospitals and residents).
    /// </summary>
    /// <param name="proposerPreferences">For every proposer the acceptable acceptors, best first.</param>
    /// <param name="acceptorPreferences">For every acceptor the acceptable proposers, best first.</param>
    /// <param name="capacities">Places per acceptor (default 1, also for acceptors not listed).</param>
    /// <returns>The matched pairs, in the order of the proposers.</returns>
    /// <exception cref="ArgumentException">A list names an unknown participant or one twice, or a capacity is negative or names no acceptor.</exception>
    public static List<(TProposer Proposer, TAcceptor Acceptor)> StableMatching<TProposer, TAcceptor>(
        IReadOnlyDictionary<TProposer, IReadOnlyList<TAcceptor>> proposerPreferences,
        IReadOnlyDictionary<TAcceptor, IReadOnlyList<TProposer>> acceptorPreferences,
        IReadOnlyDictionary<TAcceptor, int>? capacities = null)
        where TProposer : notnull where TAcceptor : notnull
    {
        var rank = Ranks(proposerPreferences, acceptorPreferences, capacities);
        // the proposers held by an acceptor, the worst on top
        var worstFirst = Comparer<int>.Create((x, y) => y.CompareTo(x));
        var held = acceptorPreferences.Keys.ToDictionary(a => a, _ => new PriorityQueue<TProposer, int>(worstFirst));
        var next = proposerPreferences.Keys.ToDictionary(p => p, _ => 0);
        var free = new Stack<TProposer>(proposerPreferences.Keys.Reverse());
        var matched = new Dictionary<TProposer, TAcceptor>();
        while (free.Count > 0)
        {
            var p = free.Pop();
            while (next[p] < proposerPreferences[p].Count)
            {
                var a = proposerPreferences[p][next[p]++];
                if (!rank[a].TryGetValue(p, out int r))
                {
                    continue;
                }

                held[a].Enqueue(p, r);
                matched[p] = a;
                if (held[a].Count <= (capacities?.GetValueOrDefault(a, 1) ?? 1))
                {
                    break;
                }

                var rejected = held[a].Dequeue();
                matched.Remove(rejected);
                if (!rejected.Equals(p))
                {
                    free.Push(rejected);
                    break;
                }
            }
        }

        return [.. proposerPreferences.Keys.Where(matched.ContainsKey).Select(p => (p, matched[p]))];
    }

    /// <summary>
    /// The blocking pairs of a matching: mutually acceptable pairs $(p, a)$, not matched together, where $p$ is unmatched or prefers $a$, and $a$ has a free place or
    /// prefers $p$ to one of its proposers. The matching is stable exactly when there is none.
    /// </summary>
    /// <exception cref="ArgumentException">The lists are invalid (see <see cref="StableMatching{TProposer, TAcceptor}"/>), or the pairs are not a matching of them:
    /// a proposer twice, an acceptor over its capacity or a pair that is not mutually acceptable.</exception>
    public static List<(TProposer Proposer, TAcceptor Acceptor)> BlockingPairs<TProposer, TAcceptor>(
        IReadOnlyDictionary<TProposer, IReadOnlyList<TAcceptor>> proposerPreferences,
        IReadOnlyDictionary<TAcceptor, IReadOnlyList<TProposer>> acceptorPreferences,
        IEnumerable<(TProposer Proposer, TAcceptor Acceptor)> matching,
        IReadOnlyDictionary<TAcceptor, int>? capacities = null)
        where TProposer : notnull where TAcceptor : notnull
    {
        ArgumentNullException.ThrowIfNull(matching);
        var rank = Ranks(proposerPreferences, acceptorPreferences, capacities);
        var partner = new Dictionary<TProposer, TAcceptor>();
        var held = acceptorPreferences.Keys.ToDictionary(a => a, _ => new List<int>());
        foreach (var (p, a) in matching)
        {
            if (!proposerPreferences.TryGetValue(p, out var list) || !list.Contains(a) || !rank[a].TryGetValue(p, out int r) || !partner.TryAdd(p, a))
            {
                throw new ArgumentException("Every pair must be mutually acceptable and every proposer matched at most once.", nameof(matching));
            }

            held[a].Add(r);
            if (held[a].Count > (capacities?.GetValueOrDefault(a, 1) ?? 1))
            {
                throw new ArgumentException("An acceptor has more partners than places.", nameof(matching));
            }
        }

        var worst = held.ToDictionary(h => h.Key, h => h.Value.DefaultIfEmpty(-1).Max());
        var blocking = new List<(TProposer, TAcceptor)>();
        foreach (var (p, list) in proposerPreferences)
        {
            foreach (var a in list)
            {
                if (partner.TryGetValue(p, out var current) && current.Equals(a))
                {
                    break; // everything further down is worse than the partner
                }

                if (rank[a].TryGetValue(p, out int r)
                    && (held[a].Count < (capacities?.GetValueOrDefault(a, 1) ?? 1) || worst[a] > r))
                {
                    blocking.Add((p, a));
                }
            }
        }

        return blocking;
    }

    private static Dictionary<TAcceptor, Dictionary<TProposer, int>> Ranks<TProposer, TAcceptor>(
        IReadOnlyDictionary<TProposer, IReadOnlyList<TAcceptor>> proposers,
        IReadOnlyDictionary<TAcceptor, IReadOnlyList<TProposer>> acceptors,
        IReadOnlyDictionary<TAcceptor, int>? capacities)
        where TProposer : notnull where TAcceptor : notnull
    {
        ArgumentNullException.ThrowIfNull(proposers);
        ArgumentNullException.ThrowIfNull(acceptors);
        if (proposers.Values.Any(l => l.Distinct().Count() != l.Count || !l.All(acceptors.ContainsKey))
            || acceptors.Values.Any(l => l.Distinct().Count() != l.Count || !l.All(proposers.ContainsKey)))
        {
            throw new ArgumentException("A preference list names an unknown participant or one twice.");
        }

        if (capacities is not null && capacities.Any(c => c.Value < 0 || !acceptors.ContainsKey(c.Key)))
        {
            throw new ArgumentException("Capacities must not be negative and must belong to acceptors.", nameof(capacities));
        }

        return acceptors.ToDictionary(a => a.Key, a => a.Value.Select((p, i) => (p, i)).ToDictionary(x => x.p, x => x.i));
    }
}
