using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory;

/// <summary>
/// An ear decomposition. It exists exactly when the graph is 2-edge-connected (connected and without bridges): the first ear is a cycle, every further ear is a path
/// or cycle whose ends, and only they, lie on earlier ears. Ears are vertex sequences; a closed ear repeats its first vertex at the end. A loop is an ear of its own,
/// listed after all others.
/// </summary>
/// <param name="Ears">The ears, or <c>null</c> if the graph is not 2-edge-connected.</param>
/// <param name="Bridges">The bridges of the graph.</param>
/// <param name="IsConnected">Whether the graph is connected (the empty graph is not).</param>
public sealed partial record EarDecompositionResult<TVertex>(List<List<TVertex>>? Ears, List<Graph<TVertex>.Edge<TVertex>> Bridges, bool IsConnected)
    where TVertex : IEquatable<TVertex>
{
    /// <summary>Whether the graph is connected and has no bridge.</summary>
    public bool IsTwoEdgeConnected => Ears is not null;

    /// <summary>
    /// Whether all ears after the first are paths with two different ends, loops left aside (an open ear decomposition: no vertex separates the graph).
    /// </summary>
    public bool IsOpen => Ears is not null && Ears.Skip(1).All(e => !e[0].Equals(e[^1]) || e.Count == 2);
}

/// <summary>A cycle basis of minimum total weight; every cycle is the list of its edges in order.</summary>
public sealed partial record CycleBasis<TVertex>(List<List<Graph<TVertex>.Edge<TVertex>>> Cycles, Rational TotalWeight) where TVertex : IEquatable<TVertex>;

public static partial class GraphAlgorithms
{
    /// <summary>
    /// The girth, the number of edges of a shortest cycle (directed cycle in a directed graph), or <c>null</c> without cycles; a loop has length 1. Weights are
    /// ignored. One breadth-first search per edge, $O(m(n + m))$.
    /// </summary>
    public static int? Girth<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        var vertices = graph.Vertices.ToList();
        var index = IndexOf(vertices);
        var next = vertices.Select(v => graph.GetEdges(v).Select(e => index[e.Target]).ToHashSet()).ToArray();
        return ShortestCycle(next, graph.IsDirected, new bool[vertices.Count])?.Count;
    }

    // the vertices of a shortest cycle that avoids the removed ones: for every arc u -> v a shortest path from v back to u
    private static List<int>? ShortestCycle(HashSet<int>[] next, bool directed, bool[] removed)
    {
        List<int>? best = null;
        for (int u = 0; u < next.Length; u++)
        {
            if (removed[u])
            {
                continue;
            }

            foreach (int v in next[u])
            {
                if (removed[v])
                {
                    continue;
                }

                if (u == v)
                {
                    return [u];
                }

                var from = new Dictionary<int, int> { [v] = v };
                var queue = new Queue<int>([v]);
                while (queue.Count > 0 && !from.ContainsKey(u))
                {
                    int a = queue.Dequeue();
                    foreach (int b in next[a])
                    {
                        // an undirected cycle may not go straight back over the edge itself
                        if (!removed[b] && (directed || a != v || b != u) && from.TryAdd(b, a))
                        {
                            queue.Enqueue(b);
                        }
                    }
                }

                if (!from.ContainsKey(u))
                {
                    continue;
                }

                var cycle = new List<int> { u };
                for (int a = u; a != v; a = from[a])
                {
                    cycle.Add(from[a]);
                }

                cycle.Reverse();
                if (best is null || cycle.Count < best.Count)
                {
                    best = cycle;
                }
            }
        }

        return best;
    }

    /// <summary>
    /// A minimum weight basis of the cycle space of an undirected graph with non-negative weights: $m - n + c$ cycles ($c$ components) of which every cycle is a
    /// symmetric difference, with the least total weight. Method of de Pina: each step finds a cheapest cycle that is odd on a witness set, by shortest paths in the
    /// doubled graph; $O(\nu\, n\, m \log n)$ for $\nu$ basis cycles. A loop is a cycle of its own.
    /// </summary>
    /// <exception cref="ArgumentException">The graph is directed or has a negative weight.</exception>
    public static CycleBasis<TVertex> MinimumCycleBasis<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        RequireUndirected(graph);
        RequireNonNegative(graph);
        var vertices = graph.Vertices.ToList();
        var index = IndexOf(vertices);
        var edges = graph.Edges.ToList();
        int n = vertices.Count, m = edges.Count;
        var ends = edges.Select(e => (U: index[e.Source], V: index[e.Target])).ToArray();
        var incident = Enumerable.Range(0, n).Select(_ => new List<int>()).ToArray();
        for (int e = 0; e < m; e++)
        {
            incident[ends[e].U].Add(e);
            if (ends[e].U != ends[e].V)
            {
                incident[ends[e].V].Add(e);
            }
        }

        // the witnesses start as the edges outside a spanning forest
        var forest = new DisjointSets(n);
        var witnesses = new List<HashSet<int>>();
        for (int e = 0; e < m; e++)
        {
            if (!forest.Union(ends[e].U, ends[e].V))
            {
                witnesses.Add([e]);
            }
        }

        var cycles = new List<List<Graph<TVertex>.Edge<TVertex>>>();
        var total = Rational.Zero;
        for (int i = 0; i < witnesses.Count; i++)
        {
            (Rational Weight, List<int> Edges)? best = null;
            foreach (int start in witnesses[i].Select(e => ends[e].U).Distinct())
            {
                if (OddWalk(start) is { } found && (best is not { } known || found.Weight < known.Weight))
                {
                    best = found;
                }
            }

            var cycle = OddCycle(best!.Value.Edges, witnesses[i]);
            var listed = cycle.Select(e => edges[e]).ToList();
            cycles.Add(listed);
            total = listed.Aggregate(total, (sum, e) => sum + e.Weight);
            for (int j = i + 1; j < witnesses.Count; j++)
            {
                if (cycle.Count(witnesses[j].Contains) % 2 == 1)
                {
                    witnesses[j].SymmetricExceptWith(witnesses[i]);
                }
            }

            // a cheapest closed walk from start to the other copy of start, with its edges taken mod 2
            (Rational Weight, List<int> Edges)? OddWalk(int start)
            {
                var distance = new Rational?[2 * n];
                var via = new (int From, int Edge)[2 * n];
                var queue = new PriorityQueue<int, Rational>();
                distance[2 * start] = Rational.Zero;
                queue.Enqueue(2 * start, Rational.Zero);
                while (queue.TryDequeue(out int state, out var d))
                {
                    if (d != distance[state])
                    {
                        continue;
                    }

                    int u = state / 2;
                    foreach (int e in incident[u])
                    {
                        int w = ends[e].U == u ? ends[e].V : ends[e].U;
                        int target = 2 * w + ((state & 1) ^ (witnesses[i].Contains(e) ? 1 : 0));
                        var next = d + edges[e].Weight;
                        if (distance[target] is not { } old || next < old)
                        {
                            distance[target] = next;
                            via[target] = (state, e);
                            queue.Enqueue(target, next);
                        }
                    }
                }

                if (distance[2 * start + 1] is not { } length)
                {
                    return null;
                }

                var used = new HashSet<int>();
                for (int s = 2 * start + 1; s != 2 * start; s = via[s].From)
                {
                    if (!used.Remove(via[s].Edge))
                    {
                        used.Add(via[s].Edge);
                    }
                }

                return (length, [.. used]);
            }
        }

        // split an even subgraph into simple cycles and return one that is odd on the witness (its weight is not larger)
        List<int> OddCycle(List<int> even, HashSet<int> witness)
        {
            var left = new HashSet<int>(even);
            while (left.Count > 0)
            {
                var path = new List<int>();
                var seen = new Dictionary<int, int>();
                int u = ends[left.First()].U;
                while (!seen.ContainsKey(u))
                {
                    seen[u] = path.Count;
                    int previous = path.Count > 0 ? path[^1] : -1;
                    int e = incident[u].First(f => f != previous && left.Contains(f));
                    path.Add(e);
                    u = ends[e].U == u ? ends[e].V : ends[e].U;
                }

                var cycle = path[seen[u]..];
                if (cycle.Count(witness.Contains) % 2 == 1)
                {
                    return cycle;
                }

                left.ExceptWith(cycle);
            }

            throw new InvalidOperationException("An odd even subgraph contains an odd cycle.");
        }

        return new CycleBasis<TVertex>(cycles, total);
    }

    /// <summary>
    /// An ear decomposition of an undirected graph by Schmidt's chain decomposition, $O(n + m)$ apart from the bridge list. If there is none, the result
    /// says why: the graph is disconnected, or it has the listed bridges.
    /// </summary>
    /// <exception cref="ArgumentException">The graph is directed.</exception>
    public static EarDecompositionResult<TVertex> EarDecomposition<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        RequireUndirected(graph);
        var bridges = FindBridges(graph);
        if (graph.VertexCount == 0 || !graph.IsConnected())
        {
            return new EarDecompositionResult<TVertex>(null, bridges, false);
        }

        if (bridges.Count > 0)
        {
            return new EarDecompositionResult<TVertex>(null, bridges, true);
        }

        var order = new List<TVertex>();
        var parent = new Dictionary<TVertex, TVertex>();
        var time = new Dictionary<TVertex, int>();
        var stack = new Stack<(TVertex Vertex, TVertex From)>();
        var start = graph.Vertices.First();
        stack.Push((start, start));
        while (stack.Count > 0)
        {
            var (v, from) = stack.Pop();
            if (time.ContainsKey(v))
            {
                continue;
            }

            time[v] = order.Count;
            order.Add(v);
            parent[v] = from;
            foreach (var edge in graph.GetEdges(v))
            {
                if (!time.ContainsKey(edge.Target))
                {
                    stack.Push((edge.Target, v));
                }
            }
        }

        var visited = new HashSet<TVertex>();
        var ears = new List<List<TVertex>>();
        foreach (var v in order)
        {
            // back edges from v to its descendants
            foreach (var w in graph.GetEdges(v).Select(e => e.Target).Where(w => time[w] > time[v] && !parent[w].Equals(v)).OrderBy(w => time[w]))
            {
                visited.Add(v);
                var ear = new List<TVertex> { v };
                var u = w;
                while (visited.Add(u))
                {
                    ear.Add(u);
                    u = parent[u];
                }

                ear.Add(u);
                ears.Add(ear);
            }
        }

        ears.AddRange(order.Where(v => graph.HasEdge(v, v)).Select(v => new List<TVertex> { v, v }));
        return new EarDecompositionResult<TVertex>(ears, bridges, true);
    }
}
