namespace AxiomSharp.GraphTheory;

/// <summary>A clique tree: the maximal cliques of a chordal graph and tree edges between their indices (a forest, one tree per component).</summary>
public sealed partial record CliqueTree<TVertex>(IReadOnlyList<List<TVertex>> Cliques, IReadOnlyList<(int First, int Second)> Edges) where TVertex : IEquatable<TVertex>;

/// <summary>
/// The result of the chordality test: a perfect elimination ordering (every vertex is, together with its later neighbours, a clique), or a chordless cycle of
/// length at least 4. The optimisation methods need a chordal graph and are polynomial.
/// </summary>
public sealed class ChordalityResult<TVertex> where TVertex : IEquatable<TVertex>
{
    private readonly List<TVertex> _vertices;
    private readonly List<int>[] _later;
    private readonly int[] _order;
    private readonly bool[] _loop;

    internal ChordalityResult(List<TVertex> vertices, int[] order, List<int>[] later, bool[] loop, List<TVertex>? cycle)
    {
        (_vertices, _order, _later, _loop, ChordlessCycle) = (vertices, order, later, loop, cycle);
        PerfectEliminationOrdering = cycle is null ? [.. order.Select(i => vertices[i])] : null;
    }

    /// <summary>Whether every cycle of length at least 4 has a chord.</summary>
    public bool IsChordal => ChordlessCycle is null;

    /// <summary>A perfect elimination ordering if the graph is chordal.</summary>
    public List<TVertex>? PerfectEliminationOrdering { get; }

    /// <summary>If the graph is not chordal: the vertices, in cyclic order, of an induced cycle of length at least 4.</summary>
    public List<TVertex>? ChordlessCycle { get; }

    /// <summary>All maximal cliques (at most $n$), $O(n^3)$.</summary>
    /// <exception cref="InvalidOperationException">The graph is not chordal.</exception>
    public List<List<TVertex>> MaximalCliques() => [.. Cliques().Select(c => c.Select(i => _vertices[i]).ToList())];

    private List<HashSet<int>> Cliques()
    {
        Require();
        var result = new List<HashSet<int>>();
        foreach (var clique in _order.Select(v => new HashSet<int>(_later[v]) { v }).OrderByDescending(c => c.Count))
        {
            if (!result.Exists(clique.IsSubsetOf))
            {
                result.Add(clique);
            }
        }

        return result;
    }

    /// <summary>A colouring with the fewest colours (the size of a largest clique): greedy along the reversed elimination ordering. Loops are ignored.</summary>
    /// <exception cref="InvalidOperationException">The graph is not chordal.</exception>
    public Dictionary<TVertex, int> OptimalColoring()
    {
        Require();
        var colour = new int[_vertices.Count];
        for (int i = _order.Length - 1; i >= 0; i--)
        {
            int v = _order[i];
            var used = _later[v].Select(w => colour[w]).ToHashSet();
            while (used.Contains(colour[v]))
            {
                colour[v]++;
            }
        }

        return Enumerable.Range(0, _vertices.Count).ToDictionary(i => _vertices[i], i => colour[i]);
    }

    /// <summary>A largest set of pairwise non-adjacent vertices: greedy along the elimination ordering. A vertex with a loop is in no such set.</summary>
    /// <exception cref="InvalidOperationException">The graph is not chordal.</exception>
    public List<TVertex> MaximumIndependentSet()
    {
        Require();
        var blocked = (bool[])_loop.Clone();
        var result = new List<TVertex>();
        foreach (int v in _order)
        {
            if (blocked[v])
            {
                continue;
            }

            result.Add(_vertices[v]);
            foreach (int w in _later[v])
            {
                blocked[w] = true;
            }
        }

        return result;
    }

    /// <summary>
    /// A clique tree (junction tree): a maximum weight spanning forest of the clique intersection graph. For every vertex the cliques containing it form a subtree.
    /// </summary>
    /// <exception cref="InvalidOperationException">The graph is not chordal.</exception>
    public CliqueTree<TVertex> CliqueTree()
    {
        var cliques = Cliques();
        var pairs = new List<(int Size, int A, int B)>();
        for (int a = 0; a < cliques.Count; a++)
        {
            for (int b = a + 1; b < cliques.Count; b++)
            {
                int size = cliques[a].Count(cliques[b].Contains);
                if (size > 0)
                {
                    pairs.Add((size, a, b));
                }
            }
        }

        var forest = new GraphAlgorithms.DisjointSets(cliques.Count);
        var edges = new List<(int, int)>();
        foreach (var (_, a, b) in pairs.OrderByDescending(p => p.Size))
        {
            if (forest.Union(a, b))
            {
                edges.Add((a, b));
            }
        }

        return new CliqueTree<TVertex>([.. cliques.Select(c => c.Select(i => _vertices[i]).ToList())], edges);
    }

    private void Require()
    {
        if (!IsChordal)
        {
            throw new InvalidOperationException("The graph is not chordal.");
        }
    }
}

public static partial class GraphAlgorithms
{
    /// <summary>
    /// Tests an undirected graph for chordality with a maximum cardinality search (Tarjan–Yannakakis). The result carries a perfect elimination ordering or a
    /// chordless cycle, $O(n^3)$ here for the test and $O(n^3 m)$ at most for the cycle. Loops are ignored for the test.
    /// </summary>
    /// <exception cref="ArgumentException">The graph is directed.</exception>
    public static ChordalityResult<TVertex> Chordality<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        RequireUndirected(graph);
        var vertices = graph.Vertices.ToList();
        int n = vertices.Count;
        var adjacent = UndirectedNeighbours(vertices, graph, out _);
        var order = new int[n];
        var position = new int[n];
        var weight = new int[n];
        var done = new bool[n];
        for (int i = n - 1; i >= 0; i--)
        {
            int next = -1;
            for (int v = 0; v < n; v++)
            {
                if (!done[v] && (next < 0 || weight[v] > weight[next]))
                {
                    next = v;
                }
            }

            done[next] = true;
            (order[i], position[next]) = (next, i);
            foreach (int w in adjacent[next])
            {
                weight[w]++;
            }
        }

        var later = Enumerable.Range(0, n).Select(v => adjacent[v].Where(w => position[w] > position[v]).ToList()).ToArray();
        bool perfect = true;
        for (int v = 0; v < n && perfect; v++)
        {
            if (later[v].Count > 1)
            {
                int parent = later[v].MinBy(w => position[w]);
                perfect = later[v].TrueForAll(w => w == parent || adjacent[parent].Contains(w));
            }
        }

        var loop = vertices.Select(v => graph.HasEdge(v, v)).ToArray();
        return new ChordalityResult<TVertex>(vertices, order, later, loop, perfect ? null : [.. ChordlessCycle(adjacent).Select(i => vertices[i])]);
    }

    // v with non-adjacent neighbours a, b joined by a shortest path that avoids the rest of N[v]: that path closes an induced cycle through v
    private static List<int> ChordlessCycle(HashSet<int>[] adjacent)
    {
        for (int v = 0; v < adjacent.Length; v++)
        {
            foreach (int a in adjacent[v])
            {
                foreach (int b in adjacent[v])
                {
                    if (a == b || adjacent[a].Contains(b))
                    {
                        continue;
                    }

                    var from = new Dictionary<int, int> { [a] = a };
                    var queue = new Queue<int>([a]);
                    while (queue.Count > 0 && !from.ContainsKey(b))
                    {
                        int u = queue.Dequeue();
                        foreach (int w in adjacent[u])
                        {
                            if (w != v && (w == b || !adjacent[v].Contains(w)) && from.TryAdd(w, u))
                            {
                                queue.Enqueue(w);
                            }
                        }
                    }

                    if (!from.ContainsKey(b))
                    {
                        continue;
                    }

                    var cycle = new List<int> { v };
                    for (int u = b; u != a; u = from[u])
                    {
                        cycle.Add(u);
                    }

                    cycle.Add(a);
                    return cycle;
                }
            }
        }

        throw new InvalidOperationException("A graph without a perfect elimination ordering has a chordless cycle.");
    }
}
