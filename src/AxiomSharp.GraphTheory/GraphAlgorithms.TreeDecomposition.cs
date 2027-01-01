using System.Numerics;

namespace AxiomSharp.GraphTheory;

/// <summary>A tree decomposition: bags of vertices and the edges of a tree on the bag indices.</summary>
public sealed partial record TreeDecomposition<TVertex>(IReadOnlyList<HashSet<TVertex>> Bags, IReadOnlyList<(int First, int Second)> Edges) where TVertex : IEquatable<TVertex>
{
    /// <summary>The size of a largest bag minus 1 ($-1$ without bags).</summary>
    public int Width => Bags.Count == 0 ? -1 : Bags.Max(b => b.Count) - 1;

    /// <summary>
    /// Checks the definition for <paramref name="graph"/>: the bags form a tree, they cover every vertex and both ends of every edge together, and the bags
    /// containing any one vertex are connected in the tree.
    /// </summary>
    public bool IsValidFor(Graph<TVertex> graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        int k = Bags.Count;
        if (k == 0)
        {
            return graph.VertexCount == 0 && Edges.Count == 0;
        }

        if (Edges.Count != k - 1 || Edges.Any(e => e.First < 0 || e.First >= k || e.Second < 0 || e.Second >= k))
        {
            return false;
        }

        int Connected(Func<int, bool> member, int start)
        {
            var seen = new HashSet<int> { start };
            var stack = new Stack<int>([start]);
            while (stack.Count > 0)
            {
                int u = stack.Pop();
                foreach (var (a, b) in Edges)
                {
                    int w = a == u ? b : b == u ? a : -1;
                    if (w >= 0 && member(w) && seen.Add(w))
                    {
                        stack.Push(w);
                    }
                }
            }

            return seen.Count;
        }

        var vertices = graph.Vertices.ToHashSet();
        return Connected(_ => true, 0) == k
            && Bags.All(b => b.IsSubsetOf(vertices))
            && graph.Edges.All(e => Bags.Any(b => b.Contains(e.Source) && b.Contains(e.Target)))
            && vertices.All(v =>
            {
                var holding = Enumerable.Range(0, k).Where(i => Bags[i].Contains(v)).ToList();
                return holding.Count > 0 && Connected(i => Bags[i].Contains(v), holding[0]) == holding.Count;
            });
    }
}

/// <summary>A tree decomposition with proven bounds $\text{LowerBound} \le \mathrm{tw}(G) \le \text{Decomposition.Width}$.</summary>
public sealed record TreeDecompositionResult<TVertex>(TreeDecomposition<TVertex> Decomposition, int LowerBound) where TVertex : IEquatable<TVertex>
{
    /// <summary>The width of the decomposition, an upper bound of the treewidth.</summary>
    public int UpperBound => Decomposition.Width;

    /// <summary>Whether the bounds meet, so the decomposition is optimal.</summary>
    public bool IsOptimal => LowerBound == UpperBound;
}

public static partial class GraphAlgorithms
{
    /// <summary>The largest number of vertices for which the treewidth is always computed exactly.</summary>
    public const int ExactTreewidthLimit = 20;

    /// <summary>
    /// A tree decomposition of an undirected graph (loops are ignored). Up to <see cref="ExactTreewidthLimit"/> vertices it is optimal (dynamic programming over
    /// vertex subsets, $O(2^n n^2)$). Larger graphs get the min-fill heuristic as an upper bound and the minor-min-width bound from below, both polynomial;
    /// <see cref="TreeDecompositionResult{TVertex}.IsOptimal"/> tells whether they meet.
    /// </summary>
    /// <exception cref="ArgumentException">The graph is directed.</exception>
    public static TreeDecompositionResult<TVertex> TreeDecomposition<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        RequireUndirected(graph);
        var vertices = graph.Vertices.ToList();
        var adjacent = UndirectedNeighbours(vertices, graph, out _);
        bool exact = vertices.Count <= ExactTreewidthLimit;
        var order = exact ? OptimalEliminationOrder(adjacent) : MinimumFillOrder(adjacent);
        var decomposition = FromEliminationOrder(vertices, adjacent, order);
        return new TreeDecompositionResult<TVertex>(decomposition, exact ? decomposition.Width : MinorMinimumWidth(adjacent));
    }

    /// <summary>The treewidth, only when it is proven: see <see cref="TreeDecomposition{TVertex}"/>. The empty graph has treewidth $-1$.</summary>
    /// <exception cref="ArgumentException">The graph is directed.</exception>
    /// <exception cref="NotSupportedException">The graph has more than <see cref="ExactTreewidthLimit"/> vertices and the bounds do not meet.</exception>
    public static int Treewidth<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var result = TreeDecomposition(graph);
        return result.IsOptimal
            ? result.UpperBound
            : throw new NotSupportedException($"Exact treewidth is limited to {ExactTreewidthLimit} vertices; here it lies between {result.LowerBound} and {result.UpperBound}.");
    }

    // best[S] is the least possible largest degree when the vertices of S are eliminated first
    private static List<int> OptimalEliminationOrder(HashSet<int>[] adjacent)
    {
        int n = adjacent.Length;
        var mask = adjacent.Select(a => a.Aggregate(0, (m, w) => m | (1 << w))).ToArray();
        var best = new sbyte[1 << n];
        var last = new sbyte[1 << n];
        best[0] = -1;
        for (int s = 1; s < 1 << n; s++)
        {
            best[s] = sbyte.MaxValue;
            for (int rest = s; rest != 0; rest &= rest - 1)
            {
                int v = BitOperations.TrailingZeroCount(rest), before = s & ~(1 << v);
                if (best[before] >= best[s])
                {
                    continue;
                }

                // the vertices outside s that v reaches through eliminated vertices are its neighbours when it is eliminated
                int reached = 1 << v, frontier = mask[v] & ~reached, outside = 0;
                while (frontier != 0)
                {
                    int w = BitOperations.TrailingZeroCount(frontier);
                    frontier &= frontier - 1;
                    reached |= 1 << w;
                    if ((before >> w & 1) != 0)
                    {
                        frontier |= mask[w] & ~reached;
                    }
                    else
                    {
                        outside++;
                    }
                }

                int width = Math.Max(best[before], outside);
                if (width < best[s])
                {
                    (best[s], last[s]) = ((sbyte)width, (sbyte)v);
                }
            }
        }

        var order = new List<int>(n);
        for (int s = (1 << n) - 1; s != 0; s &= ~(1 << last[s]))
        {
            order.Add(last[s]);
        }

        order.Reverse();
        return order;
    }

    private static List<int> MinimumFillOrder(HashSet<int>[] adjacent)
    {
        var graph = adjacent.Select(a => new HashSet<int>(a)).ToArray();
        var left = Enumerable.Range(0, graph.Length).ToHashSet();
        var order = new List<int>(graph.Length);
        while (left.Count > 0)
        {
            int Fill(int v) => graph[v].Sum(a => graph[v].Count(b => a < b && !graph[a].Contains(b)));
            int v = left.MinBy(u => (Fill(u), graph[u].Count));
            order.Add(v);
            left.Remove(v);
            Eliminate(graph, v);
        }

        return order;
    }

    private static void Eliminate(HashSet<int>[] graph, int v)
    {
        foreach (int a in graph[v])
        {
            graph[a].UnionWith(graph[v]);
            graph[a].Remove(a);
            graph[a].Remove(v);
        }
    }

    // treewidth is at least the minimum degree of every minor: contract a vertex of least degree into its neighbour of least degree
    private static int MinorMinimumWidth(HashSet<int>[] adjacent)
    {
        var graph = adjacent.Select(a => new HashSet<int>(a)).ToArray();
        var left = Enumerable.Range(0, graph.Length).ToHashSet();
        int bound = -1;
        while (left.Count > 0)
        {
            int v = left.MinBy(u => graph[u].Count);
            bound = Math.Max(bound, graph[v].Count);
            if (graph[v].Count > 0)
            {
                int u = graph[v].MinBy(w => graph[w].Count);
                foreach (int w in graph[v])
                {
                    graph[w].Remove(v);
                    if (w != u)
                    {
                        graph[w].Add(u);
                        graph[u].Add(w);
                    }
                }
            }

            left.Remove(v);
        }

        return bound;
    }

    private static TreeDecomposition<TVertex> FromEliminationOrder<TVertex>(List<TVertex> vertices, HashSet<int>[] adjacent, List<int> order)
        where TVertex : IEquatable<TVertex>
    {
        var graph = adjacent.Select(a => new HashSet<int>(a)).ToArray();
        var position = new int[order.Count];
        for (int i = 0; i < order.Count; i++)
        {
            position[order[i]] = i;
        }

        var bags = new List<HashSet<TVertex>>();
        var edges = new List<(int, int)>();
        for (int i = 0; i < order.Count; i++)
        {
            int v = order[i];
            bags.Add([vertices[v], .. graph[v].Select(w => vertices[w])]);

            // the parent is the bag of the first later neighbour; a component's last bag hangs on the next bag
            if (i + 1 < order.Count)
            {
                edges.Add((i, graph[v].Count > 0 ? graph[v].Min(w => position[w]) : i + 1));
            }

            Eliminate(graph, v);
        }

        return new TreeDecomposition<TVertex>(bags, edges);
    }
}
