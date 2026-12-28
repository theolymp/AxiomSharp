namespace AxiomSharp.GraphTheory;

public static partial class GraphAlgorithms
{
    /// <summary>
    /// A transitive reduction of a directed graph: a graph with the same vertices and the same reachability relation with as few arcs as possible, $O(n(n + m))$.
    /// </summary>
    /// <remarks>
    /// For an acyclic graph the result is unique and is a subgraph (weights are kept). Otherwise it is built from the condensation: every strongly connected
    /// component with more than one vertex becomes one directed cycle through its vertices (these arcs have weight 1 and need not be arcs of the input), and every
    /// arc of the reduced condensation is represented by one arc of the input between the two components. That choice of cycle and representatives is not unique.
    /// Loops are dropped, since every vertex reaches itself.
    /// </remarks>
    /// <exception cref="ArgumentException">The graph is undirected.</exception>
    public static Graph<TVertex> TransitiveReduction<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        RequireDirected(graph);
        var components = StronglyConnectedComponents(graph);
        var component = new Dictionary<TVertex, int>();
        for (int i = 0; i < components.Count; i++)
        {
            foreach (var v in components[i])
            {
                component[v] = i;
            }
        }

        var successors = components.Select(_ => new Dictionary<int, Graph<TVertex>.Edge<TVertex>>()).ToArray();
        foreach (var edge in graph.Edges)
        {
            int a = component[edge.Source], b = component[edge.Target];
            if (a != b)
            {
                successors[a].TryAdd(b, edge);
            }
        }

        var reduced = new Graph<TVertex>(true);
        foreach (var v in graph.Vertices)
        {
            reduced.AddVertex(v);
        }

        foreach (var members in components.Where(c => c.Count > 1))
        {
            for (int i = 0; i < members.Count; i++)
            {
                reduced.AddEdge(members[i], members[(i + 1) % members.Count]);
            }
        }

        for (int a = 0; a < components.Count; a++)
        {
            // everything reachable from a by a path of at least two arcs
            var far = new HashSet<int>();
            var stack = new Stack<int>(successors[a].Keys);
            while (stack.Count > 0)
            {
                foreach (int next in successors[stack.Pop()].Keys)
                {
                    if (far.Add(next))
                    {
                        stack.Push(next);
                    }
                }
            }

            foreach (var (b, edge) in successors[a])
            {
                if (!far.Contains(b))
                {
                    reduced.AddEdge(edge.Source, edge.Target, edge.Weight);
                }
            }
        }

        return reduced;
    }
}
