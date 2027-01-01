using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory;

/// <summary>A Steiner tree: its edges and their total weight.</summary>
public sealed partial record SteinerTreeResult<TVertex>(List<Graph<TVertex>.Edge<TVertex>> Edges, Rational Weight) where TVertex : IEquatable<TVertex>;

public static partial class GraphAlgorithms
{
    /// <summary>
    /// A cheapest tree that connects all terminals in an undirected graph with non-negative weights (Dreyfus–Wagner), or <c>null</c> if they are in different
    /// components. Exact; $O(3^k n + 2^k m \log n)$ for $k$ terminals, at most 13 terminals and $3^k n \le 5 \cdot 10^7$ (so up to 31
    /// vertices with 13 terminals).
    /// </summary>
    /// <exception cref="ArgumentException">The graph is directed, has a negative weight or a terminal is not a vertex.</exception>
    /// <exception cref="NotSupportedException">The instance is over the limits.</exception>
    public static SteinerTreeResult<TVertex>? SteinerTree<TVertex>(Graph<TVertex> graph, IEnumerable<TVertex> terminals) where TVertex : IEquatable<TVertex>
    {
        RequireUndirected(graph);
        RequireNonNegative(graph);
        ArgumentNullException.ThrowIfNull(terminals);
        var vertices = graph.Vertices.ToList();
        var index = IndexOf(vertices);
        var wanted = terminals.Distinct().ToList();
        if (!wanted.All(index.ContainsKey))
        {
            throw new ArgumentException("Every terminal must be a vertex of the graph.", nameof(terminals));
        }

        int k = wanted.Count, n = vertices.Count;
        if (k < 2)
        {
            return new SteinerTreeResult<TVertex>([], Rational.Zero);
        }

        if (k > 13 || Math.Pow(3, k) * n > 5e7)
        {
            throw new NotSupportedException("Too many terminals or vertices for the exact Steiner tree (at most 13 terminals and 3^k n <= 5e7).");
        }

        var cost = new Rational?[1 << k, n];
        var split = new int[1 << k, n]; // > 0: join of this part and the rest; < 0: one edge to vertex -split - 1
        for (int i = 0; i < k; i++)
        {
            cost[1 << i, index[wanted[i]]] = Rational.Zero;
        }

        for (int s = 1; s < 1 << k; s++)
        {
            for (int part = (s - 1) & s; part > 0; part = (part - 1) & s)
            {
                for (int v = 0; v < n; v++)
                {
                    if (cost[part, v] is { } a && cost[s ^ part, v] is { } b && (cost[s, v] is not { } old || a + b < old))
                    {
                        (cost[s, v], split[s, v]) = (a + b, part);
                    }
                }
            }

            var queue = new PriorityQueue<int, Rational>();
            for (int v = 0; v < n; v++)
            {
                if (cost[s, v] is { } c)
                {
                    queue.Enqueue(v, c);
                }
            }

            while (queue.TryDequeue(out int u, out var d))
            {
                if (d != cost[s, u])
                {
                    continue;
                }

                foreach (var edge in graph.GetEdges(vertices[u]))
                {
                    int w = index[edge.Target];
                    var next = d + edge.Weight;
                    if (cost[s, w] is not { } old || next < old)
                    {
                        (cost[s, w], split[s, w]) = (next, -u - 1);
                        queue.Enqueue(w, next);
                    }
                }
            }
        }

        int all = (1 << k) - 1, root = index[wanted[0]];
        if (cost[all, root] is null)
        {
            return null;
        }

        var used = new List<Graph<TVertex>.Edge<TVertex>>();
        var todo = new Stack<(int Set, int Vertex)>([(all, root)]);
        while (todo.Count > 0)
        {
            var (s, v) = todo.Pop();
            int how = split[s, v];
            if (how < 0)
            {
                used.Add(graph.GetEdge(vertices[-how - 1], vertices[v])!);
                todo.Push((s, -how - 1));
            }
            else if (how > 0)
            {
                todo.Push((how, v));
                todo.Push((s ^ how, v));
            }
        }

        // with weights of 0 the parts may overlap: keep a spanning tree of the union and cut off the leaves that are no terminals
        var union = new Graph<TVertex>();
        foreach (var edge in used)
        {
            union.AddEdge(edge.Source, edge.Target, edge.Weight);
        }

        var tree = KruskalMST(union);
        var keep = wanted.ToHashSet();
        while (true)
        {
            var degree = tree.SelectMany(e => new[] { e.Source, e.Target }).CountBy(v => v).ToDictionary();
            bool Dangling(TVertex v) => degree[v] == 1 && !keep.Contains(v);
            if (tree.RemoveAll(e => Dangling(e.Source) || Dangling(e.Target)) == 0)
            {
                return new SteinerTreeResult<TVertex>(tree, tree.Aggregate(Rational.Zero, (sum, e) => sum + e.Weight));
            }
        }
    }

    /// <summary>
    /// A smallest dominating set of an undirected graph: every vertex is in it or has a neighbour in it. Exact branch and bound per component, exponential in the
    /// worst case, for at most 50 vertices (random graphs and grids took under a second, a chain of 5-cycles with 50 vertices about half a minute).
    /// </summary>
    /// <exception cref="ArgumentException">The graph is directed.</exception>
    /// <exception cref="NotSupportedException">The graph has more than 50 vertices.</exception>
    public static List<TVertex> MinimumDominatingSet<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        RequireUndirected(graph);
        var vertices = graph.Vertices.ToList();
        int n = vertices.Count;
        if (n > 50)
        {
            throw new NotSupportedException("The exact dominating set is limited to 50 vertices.");
        }

        var adjacent = UndirectedNeighbours(vertices, graph, out _);
        var closed = adjacent.Select((a, v) => a.Aggregate(1UL << v, (m, w) => m | (1UL << w))).ToArray();
        var gain = new int[n];
        List<int> best = [];
        var narrowFirst = Enumerable.Range(0, n).OrderBy(v => BitOperations.PopCount(closed[v])).ToArray();
        var chosen = new List<int>();

        // every component is solved on its own: their sizes add up, and the search does not multiply
        var result = new List<int>();
        for (ulong rest = (1UL << n) - 1; rest != 0;)
        {
            ulong component = rest & (~rest + 1), before = 0;
            while (component != before)
            {
                before = component;
                for (ulong members = before; members != 0; members &= members - 1)
                {
                    component |= closed[BitOperations.TrailingZeroCount(members)];
                }
            }

            best = [.. Enumerable.Range(0, n).Where(v => (component >> v & 1) != 0)];
            Branch(component);
            result.AddRange(best);
            rest &= ~component;
        }

        return [.. result.Order().Select(i => vertices[i])];

        void Branch(ulong open)
        {
            if (open == 0)
            {
                if (chosen.Count < best.Count)
                {
                    best = [.. chosen];
                }

                return;
            }

            // every open vertex pays one share of the best dominator that could cover it: no dominator collects more than one whole, so the
            // shares (rounded down, hence still a lower bound) add up to at most the number of vertices still needed
            const long whole = 1_000_000;
            for (int u = 0; u < n; u++)
            {
                gain[u] = BitOperations.PopCount(closed[u] & open);
            }

            long shares = 0;
            for (ulong rest = open; rest != 0; rest &= rest - 1)
            {
                int most = 1;
                for (ulong near = closed[BitOperations.TrailingZeroCount(rest)]; near != 0; near &= near - 1)
                {
                    most = Math.Max(most, gain[BitOperations.TrailingZeroCount(near)]);
                }

                shares += whole / most;
            }

            // two open vertices with disjoint closed neighbourhoods need two different dominators
            int apart = 0;
            ulong taken = 0;
            foreach (int v in narrowFirst)
            {
                if ((open >> v & 1) != 0 && (closed[v] & taken) == 0)
                {
                    taken |= closed[v];
                    apart++;
                }
            }

            if (chosen.Count + Math.Max(apart, (int)((shares + whole - 1) / whole)) >= best.Count)
            {
                return;
            }

            // one of the closed neighbours of the hardest open vertex must be chosen
            int hardest = -1;
            for (ulong rest = open; rest != 0; rest &= rest - 1)
            {
                int v = BitOperations.TrailingZeroCount(rest);
                if (hardest < 0 || BitOperations.PopCount(closed[v]) < BitOperations.PopCount(closed[hardest]))
                {
                    hardest = v;
                }
            }

            foreach (int v in Enumerable.Range(0, n).Where(v => (closed[hardest] >> v & 1) != 0).OrderByDescending(v => BitOperations.PopCount(closed[v] & open)))
            {
                chosen.Add(v);
                Branch(open & ~closed[v]);
                chosen.RemoveAt(chosen.Count - 1);
            }
        }
    }

    /// <summary>
    /// A smallest set of vertices that meets every cycle (every directed cycle in a directed graph); a vertex with a loop is always in it. Exact: branch on the
    /// vertices of a shortest cycle, bounded by a packing of disjoint cycles and by the arcs an acyclic rest can have. Exponential in the worst case, for at most
    /// 30 vertices (random graphs of that size took up to about 10 s).
    /// </summary>
    /// <exception cref="NotSupportedException">The graph has more than 30 vertices.</exception>
    public static List<TVertex> MinimumFeedbackVertexSet<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        var vertices = graph.Vertices.ToList();
        int n = vertices.Count;
        if (n > 30)
        {
            throw new NotSupportedException("The exact feedback vertex set is limited to 30 vertices.");
        }

        var index = IndexOf(vertices);
        var next = vertices.Select(v => graph.GetEdges(v).Select(e => index[e.Target]).ToHashSet()).ToArray();
        var best = Enumerable.Range(0, n).ToList();
        var removed = new bool[n];
        var kept = new bool[n];
        var chosen = new List<int>();
        Branch();
        return [.. best.Select(i => vertices[i])];

        void Branch()
        {
            var cycle = ShortestCycle(next, graph.IsDirected, removed);
            if (cycle is null)
            {
                if (chosen.Count < best.Count)
                {
                    best = [.. chosen];
                }

                return;
            }

            var packed = (bool[])removed.Clone();
            int bound = chosen.Count;
            for (var other = cycle; other is not null && bound < best.Count; other = ShortestCycle(next, graph.IsDirected, packed))
            {
                bound++;
                other.ForEach(v => packed[v] = true);
            }

            if (Math.Max(bound, chosen.Count + DegreeBound()) >= best.Count)
            {
                return;
            }

            var forbidden = new List<int>();
            foreach (int v in cycle.Where(v => !kept[v]))
            {
                removed[v] = true;
                chosen.Add(v);
                Branch();
                chosen.RemoveAt(chosen.Count - 1);
                removed[v] = false;
                kept[v] = true; // the remaining branches do without v
                forbidden.Add(v);
            }

            forbidden.ForEach(v => kept[v] = false);
        }

        // the fewest further vertices whose arcs can account for all arcs that an acyclic rest cannot have: a forest on r vertices has at most r - 1
        // edges, an acyclic digraph at most r(r - 1)/2 arcs; only vertices not yet fixed as kept may go
        int DegreeBound()
        {
            var degree = new int[n];
            int left = 0, arcs = 0;
            for (int u = 0; u < n; u++)
            {
                if (removed[u])
                {
                    continue;
                }

                left++;
                foreach (int v in next[u])
                {
                    if (v != u && !removed[v])
                    {
                        arcs++;
                        degree[u]++;
                        if (graph.IsDirected)
                        {
                            degree[v]++;
                        }
                    }
                }
            }

            if (!graph.IsDirected)
            {
                arcs /= 2;
            }

            var candidates = Enumerable.Range(0, n).Where(v => !removed[v] && !kept[v]).Select(v => degree[v]).OrderDescending().ToList();
            for (int k = 0; ; k++)
            {
                int rest = left - k;
                if (arcs <= (graph.IsDirected ? rest * (rest - 1) / 2 : Math.Max(0, rest - 1)))
                {
                    return k;
                }

                if (k == candidates.Count)
                {
                    return n; // the kept vertices alone have a cycle
                }

                arcs -= candidates[k];
            }
        }
    }
}
