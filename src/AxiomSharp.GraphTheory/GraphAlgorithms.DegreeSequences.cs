namespace AxiomSharp.GraphTheory;

public static partial class GraphAlgorithms
{
    /// <summary>
    /// Whether a simple undirected graph with these vertex degrees exists (Erdős–Gallai): the sum is even and for the degrees $d_1 \ge \dots \ge d_n$ and every $k$,
    /// $\sum_{i \le k} d_i \le k(k-1) + \sum_{i > k} \min(d_i, k)$. $O(n^2)$; negative degrees give <c>false</c>.
    /// </summary>
    public static bool IsGraphicalDegreeSequence(IReadOnlyList<int> degrees)
    {
        ArgumentNullException.ThrowIfNull(degrees);
        var d = degrees.OrderDescending().ToArray();
        int n = d.Length;
        if (d.Any(x => x < 0 || x >= n) || d.Sum(x => (long)x) % 2 != 0)
        {
            return false;
        }

        long left = 0;
        for (int k = 1; k <= n; k++)
        {
            left += d[k - 1];
            long right = (long)k * (k - 1);
            for (int i = k; i < n; i++)
            {
                right += Math.Min(d[i], k);
            }

            if (left > right)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// A simple graph on $0, \dots, n-1$ in which vertex $i$ has degree <c>degrees[i]</c> (Havel–Hakimi: join a vertex of largest remaining degree to the next
    /// largest ones), or <c>null</c> if there is none. $O(n^2 \log n)$.
    /// </summary>
    public static Graph<int>? HavelHakimi(IReadOnlyList<int> degrees)
    {
        ArgumentNullException.ThrowIfNull(degrees);
        int n = degrees.Count;
        if (degrees.Any(x => x < 0 || x >= n))
        {
            return null;
        }

        var graph = new Graph<int>();
        for (int i = 0; i < n; i++)
        {
            graph.AddVertex(i);
        }

        var left = degrees.Select((d, i) => (Degree: d, Vertex: i)).ToList();
        while (left.Count > 0)
        {
            left.Sort((a, b) => b.Degree.CompareTo(a.Degree));
            var (degree, v) = left[0];
            left.RemoveAt(0);
            if (degree > left.Count)
            {
                return null;
            }

            for (int i = 0; i < degree; i++)
            {
                if (left[i].Degree == 0)
                {
                    return null;
                }

                graph.AddEdge(v, left[i].Vertex);
                left[i] = (left[i].Degree - 1, left[i].Vertex);
            }
        }

        return graph;
    }

    /// <summary>
    /// The Prüfer code of a labelled tree with $n \ge 2$ vertices: $n - 2$ times the smallest leaf is removed and its neighbour noted. $O(n \log n)$.
    /// </summary>
    /// <exception cref="ArgumentException">The graph is not an undirected tree with at least two vertices, or two different vertices compare as equal.</exception>
    public static List<TVertex> PruferCode<TVertex>(Graph<TVertex> tree) where TVertex : IEquatable<TVertex>, IComparable<TVertex>
    {
        RequireUndirected(tree);
        if (tree.VertexCount < 2 || tree.EdgeCount != tree.VertexCount - 1 || !tree.IsConnected())
        {
            throw new ArgumentException("The graph must be a tree with at least two vertices.", nameof(tree));
        }

        var neighbours = tree.Vertices.ToDictionary(v => v, v => tree.GetEdges(v).Select(e => e.Target).ToHashSet());
        RequireStrictOrder(neighbours.Keys, nameof(tree));
        var leaves = new SortedSet<TVertex>(neighbours.Where(p => p.Value.Count == 1).Select(p => p.Key));
        var code = new List<TVertex>();
        for (int i = 0; i < tree.VertexCount - 2; i++)
        {
            var leaf = leaves.Min!;
            leaves.Remove(leaf);
            var next = neighbours[leaf].Single();
            code.Add(next);
            neighbours[next].Remove(leaf);
            if (neighbours[next].Count == 1)
            {
                leaves.Add(next);
            }
        }

        return code;
    }

    /// <summary>The tree on the given vertices (at least two) with this Prüfer code of length $n - 2$, $O(n \log n)$.</summary>
    /// <exception cref="ArgumentException">A vertex is listed twice, two vertices compare as equal, the length does not fit or the code names another vertex.</exception>
    public static Graph<TVertex> TreeFromPruferCode<TVertex>(IReadOnlyList<TVertex> code, IEnumerable<TVertex> vertices)
        where TVertex : IEquatable<TVertex>, IComparable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(vertices);
        var all = vertices.ToList();
        var degree = all.Distinct().ToDictionary(v => v, _ => 1);
        if (degree.Count != all.Count || all.Count < 2 || code.Count != all.Count - 2 || !code.All(degree.ContainsKey))
        {
            throw new ArgumentException("A code of length n - 2 over n >= 2 different vertices is needed.", nameof(code));
        }

        RequireStrictOrder(all, nameof(vertices));
        foreach (var v in code)
        {
            degree[v]++;
        }

        var tree = new Graph<TVertex>();
        var leaves = new SortedSet<TVertex>(all.Where(v => degree[v] == 1));
        foreach (var v in code)
        {
            var leaf = leaves.Min!;
            leaves.Remove(leaf);
            tree.AddEdge(leaf, v);
            if (--degree[v] == 1)
            {
                leaves.Add(v);
            }
        }

        tree.AddEdge(leaves.Min!, leaves.Max!);
        return tree;
    }

    /// <summary>The tree on $0, \dots, n-1$ with this Prüfer code, where $n$ is the code length plus 2.</summary>
    /// <exception cref="ArgumentException">An entry is outside $0, \dots, n-1$.</exception>
    public static Graph<int> TreeFromPruferCode(IReadOnlyList<int> code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return TreeFromPruferCode(code, Enumerable.Range(0, code.Count + 2));
    }

    /// <summary>
    /// The line graph: its vertices are the edges of <paramref name="graph"/>. Undirected edges are joined if they share an end; in the directed case there is an arc
    /// from $e$ to $f$ if $f$ starts where $e$ ends (so a loop gets a loop). $O(\sum_v \deg(v)^2)$.
    /// </summary>
    public static Graph<Graph<TVertex>.Edge<TVertex>> LineGraph<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        var line = new Graph<Graph<TVertex>.Edge<TVertex>>(graph.IsDirected);
        var starting = graph.Vertices.ToDictionary(v => v, _ => new List<Graph<TVertex>.Edge<TVertex>>());
        var edges = graph.Edges.ToList();
        foreach (var edge in edges)
        {
            line.AddVertex(edge);
            starting[edge.Source].Add(edge);
            if (!graph.IsDirected && !edge.Source.Equals(edge.Target))
            {
                starting[edge.Target].Add(edge);
            }
        }

        if (graph.IsDirected)
        {
            foreach (var e in edges)
            {
                foreach (var f in starting[e.Target])
                {
                    line.AddEdge(e, f);
                }
            }
        }
        else
        {
            foreach (var at in starting.Values)
            {
                for (int i = 0; i < at.Count; i++)
                {
                    for (int j = i + 1; j < at.Count; j++)
                    {
                        line.AddEdge(at[i], at[j]);
                    }
                }
            }
        }

        return line;
    }

    // the code depends on an order that tells all vertices apart; a sorted set would silently merge those that compare as equal
    private static void RequireStrictOrder<TVertex>(IEnumerable<TVertex> vertices, string parameter) where TVertex : IComparable<TVertex>
    {
        var all = vertices.ToList();
        if (new SortedSet<TVertex>(all).Count != all.Count)
        {
            throw new ArgumentException("Different vertices must not compare as equal.", parameter);
        }
    }
}
