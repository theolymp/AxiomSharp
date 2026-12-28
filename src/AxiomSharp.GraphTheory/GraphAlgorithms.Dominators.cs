namespace AxiomSharp.GraphTheory;

/// <summary>
/// The dominator tree of a flow graph. A vertex $a$ dominates $b$ if every path from the root to $b$ passes through $a$. Only vertices reachable from the root
/// take part.
/// </summary>
public sealed class DominatorTree<TVertex> where TVertex : IEquatable<TVertex>
{
    private readonly Dictionary<TVertex, TVertex> _idom;
    private readonly Dictionary<TVertex, HashSet<TVertex>> _frontiers;

    internal DominatorTree(TVertex root, Dictionary<TVertex, TVertex> idom, Dictionary<TVertex, HashSet<TVertex>> frontiers) =>
        (Root, _idom, _frontiers) = (root, idom, frontiers);

    /// <summary>The entry vertex.</summary>
    public TVertex Root { get; }

    /// <summary>The immediate dominator of every reachable vertex except the root.</summary>
    public IReadOnlyDictionary<TVertex, TVertex> ImmediateDominators => _idom;

    /// <summary>
    /// The dominance frontier of every reachable vertex $x$: the vertices $y$ such that $x$ dominates a predecessor of $y$ but does not strictly dominate $y$.
    /// </summary>
    public IReadOnlyDictionary<TVertex, HashSet<TVertex>> DominanceFrontiers => _frontiers;

    /// <summary>Whether <paramref name="a"/> dominates <paramref name="b"/> (every reachable vertex dominates itself).</summary>
    /// <exception cref="ArgumentException">A vertex is not reachable from the root.</exception>
    public bool Dominates(TVertex a, TVertex b)
    {
        if (!_frontiers.ContainsKey(a) || !_frontiers.ContainsKey(b))
        {
            throw new ArgumentException("Both vertices must be reachable from the root.");
        }

        while (!b.Equals(a))
        {
            if (!_idom.TryGetValue(b, out var next))
            {
                return false;
            }

            b = next;
        }

        return true;
    }
}

public static partial class GraphAlgorithms
{
    /// <summary>
    /// Dominator tree and dominance frontiers of a directed graph with entry vertex <paramref name="root"/> (iterative data-flow method of Cooper, Harvey and
    /// Kennedy, $O(n m)$ in the worst case, close to linear on control-flow graphs).
    /// </summary>
    /// <exception cref="ArgumentException">The graph is undirected or the root is not one of its vertices.</exception>
    public static DominatorTree<TVertex> Dominators<TVertex>(Graph<TVertex> graph, TVertex root) where TVertex : IEquatable<TVertex>
    {
        RequireDirected(graph);
        if (!graph.Vertices.Contains(root))
        {
            throw new ArgumentException("The root is not a vertex of the graph.", nameof(root));
        }

        // reverse postorder of the reachable part
        var order = new List<TVertex>();
        var seen = new HashSet<TVertex> { root };
        var stack = new Stack<(TVertex Vertex, IEnumerator<Graph<TVertex>.Edge<TVertex>> Next)>();
        stack.Push((root, graph.GetEdges(root).GetEnumerator()));
        while (stack.Count > 0)
        {
            var (v, next) = stack.Peek();
            if (!next.MoveNext())
            {
                stack.Pop();
                order.Add(v);
                continue;
            }

            var w = next.Current.Target;
            if (seen.Add(w))
            {
                stack.Push((w, graph.GetEdges(w).GetEnumerator()));
            }
        }

        order.Reverse();
        var index = IndexOf(order);
        int n = order.Count;
        var predecessors = order.Select(_ => new List<int>()).ToArray();
        for (int u = 0; u < n; u++)
        {
            foreach (var edge in graph.GetEdges(order[u]))
            {
                predecessors[index[edge.Target]].Add(u);
            }
        }

        var idom = new int[n];
        Array.Fill(idom, -1);
        idom[0] = 0;
        for (bool changed = true; changed;)
        {
            changed = false;
            for (int v = 1; v < n; v++)
            {
                int best = -1;
                foreach (int p in predecessors[v])
                {
                    if (idom[p] < 0)
                    {
                        continue;
                    }

                    if (best < 0)
                    {
                        best = p;
                        continue;
                    }

                    for (int q = p; q != best;)
                    {
                        while (q > best)
                        {
                            q = idom[q];
                        }

                        while (best > q)
                        {
                            best = idom[best];
                        }
                    }
                }

                if (idom[v] != best)
                {
                    idom[v] = best;
                    changed = true;
                }
            }
        }

        var frontiers = order.ToDictionary(v => v, _ => new HashSet<TVertex>());
        for (int y = 0; y < n; y++)
        {
            int stop = y == 0 ? -1 : idom[y];
            foreach (int p in predecessors[y])
            {
                for (int x = p; x != stop; x = x == 0 ? -1 : idom[x])
                {
                    frontiers[order[x]].Add(order[y]);
                }
            }
        }

        return new DominatorTree<TVertex>(root, Enumerable.Range(1, n - 1).ToDictionary(v => order[v], v => order[idom[v]]), frontiers);
    }
}
