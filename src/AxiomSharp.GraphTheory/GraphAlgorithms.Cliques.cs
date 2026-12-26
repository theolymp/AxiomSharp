namespace AxiomSharp.GraphTheory;

public static partial class GraphAlgorithms
{
    // ------------------------------------------------------------------ Cliques, independent sets, covers

    /// <summary>
    /// All maximal cliques: the sets of pairwise adjacent vertices that no further vertex extends (Bron–Kerbosch with pivoting). There can be $3^{n/3}$ of them;
    /// they are found one at a time. Edge directions and loops are ignored.
    /// </summary>
    public static IEnumerable<List<TVertex>> MaximalCliques<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        var vertices = graph.Vertices.ToList();
        var neighbours = UndirectedNeighbours(vertices, graph, out _);
        return vertices.Count == 0
            ? []
            : Extend([], Enumerable.Range(0, vertices.Count).ToHashSet(), [], neighbours).Select(c => c.Select(i => vertices[i]).ToList());
    }

    private static IEnumerable<List<int>> Extend(List<int> clique, HashSet<int> candidates, HashSet<int> excluded, HashSet<int>[] neighbours)
    {
        if (candidates.Count == 0)
        {
            if (excluded.Count == 0)
            {
                yield return [.. clique];
            }

            yield break;
        }

        int pivot = candidates.Concat(excluded).MaxBy(u => candidates.Count(neighbours[u].Contains));
        foreach (int v in candidates.Where(u => !neighbours[pivot].Contains(u)).ToList())
        {
            clique.Add(v);
            foreach (var found in Extend(clique, [.. candidates.Where(neighbours[v].Contains)], [.. excluded.Where(neighbours[v].Contains)], neighbours))
            {
                yield return found;
            }

            clique.RemoveAt(clique.Count - 1);
            candidates.Remove(v);
            excluded.Add(v);
        }
    }

    /// <summary>
    /// A largest clique, by branch and bound: a set that can be coloured with $k$ colours contains no clique of more than $k$ vertices. Exact, so exponential in the
    /// worst case. Edge directions and loops are ignored.
    /// </summary>
    public static List<TVertex> MaximumClique<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        var vertices = graph.Vertices.ToList();
        return [.. LargestClique(UndirectedNeighbours(vertices, graph, out _)).Select(i => vertices[i])];
    }

    /// <summary>A largest set of pairwise non-adjacent vertices, a largest clique of the complement graph. A vertex with a loop is in no such set.</summary>
    public static List<TVertex> MaximumIndependentSet<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        var vertices = graph.Vertices.Where(v => !graph.HasEdge(v, v)).ToList();
        var part = new Graph<TVertex>();
        foreach (var edge in graph.Edges.Where(e => !graph.HasEdge(e.Source, e.Source) && !graph.HasEdge(e.Target, e.Target)))
        {
            part.AddEdge(edge.Source, edge.Target);
        }

        var neighbours = UndirectedNeighbours(vertices, part, out _);
        var complement = neighbours.Select((set, i) => Enumerable.Range(0, vertices.Count).Where(j => j != i && !set.Contains(j)).ToHashSet()).ToArray();
        return [.. LargestClique(complement).Select(i => vertices[i])];
    }

    /// <summary>A smallest set of vertices that touches every edge: the complement of <see cref="MaximumIndependentSet{TVertex}"/>.</summary>
    public static List<TVertex> MinimumVertexCover<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var independent = MaximumIndependentSet(graph).ToHashSet();
        return [.. graph.Vertices.Where(v => !independent.Contains(v))];
    }

    private static List<int> LargestClique(HashSet<int>[] neighbours)
    {
        List<int> best = [], current = [];
        Branch([.. Enumerable.Range(0, neighbours.Length).OrderByDescending(i => neighbours[i].Count)]);
        return best;

        void Branch(List<int> candidates)
        {
            // greedy colour classes; the candidates are listed by class
            var classes = new List<List<int>>();
            foreach (int v in candidates)
            {
                var free = classes.Find(c => !c.Exists(neighbours[v].Contains));
                if (free is null)
                {
                    classes.Add(free = []);
                }

                free.Add(v);
            }

            var order = classes.SelectMany((c, i) => c.Select(v => (Vertex: v, Bound: i + 1))).ToList();
            for (int i = order.Count - 1; i >= 0; i--)
            {
                var (v, bound) = order[i];
                if (current.Count + bound <= best.Count)
                {
                    return;
                }

                current.Add(v);
                var rest = candidates.Where(neighbours[v].Contains).ToList();
                if (rest.Count > 0)
                {
                    Branch(rest);
                }
                else if (current.Count > best.Count)
                {
                    best = [.. current];
                }

                current.RemoveAt(current.Count - 1);
                candidates.Remove(v);
            }
        }
    }
}
