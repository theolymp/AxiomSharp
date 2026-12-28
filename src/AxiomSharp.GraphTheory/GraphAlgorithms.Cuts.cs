using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory;

/// <summary>
/// A Gomory–Hu (cut) tree: a weighted tree on the vertices of a graph. For any two vertices $u \ne v$ the lightest edge on the tree path between them has the weight
/// of a minimum $u$-$v$ cut of the graph, and removing that edge splits the vertices into the two sides of such a cut.
/// </summary>
/// <param name="Tree">The tree, undirected, on the vertices of the graph. Edges of weight 0 join different components.</param>
public sealed record GomoryHuTree<TVertex>(Graph<TVertex> Tree) where TVertex : IEquatable<TVertex>
{
    /// <summary>The weight of a minimum cut between two different vertices and the side of it that contains <paramref name="source"/>, in $O(n^2)$.</summary>
    /// <exception cref="ArgumentException">The vertices are equal or not in the graph.</exception>
    public (Rational Weight, HashSet<TVertex> Side) MinimumCut(TVertex source, TVertex sink)
    {
        if (source.Equals(sink))
        {
            throw new ArgumentException("A cut needs two different vertices.", nameof(sink));
        }

        var parent = new Dictionary<TVertex, TVertex> { [source] = source };
        var stack = new Stack<TVertex>([source]);
        while (stack.Count > 0)
        {
            var u = stack.Pop();
            foreach (var edge in Tree.GetEdges(u))
            {
                if (parent.TryAdd(edge.Target, u))
                {
                    stack.Push(edge.Target);
                }
            }
        }

        if (!parent.ContainsKey(sink))
        {
            throw new ArgumentException("Both vertices must belong to the graph.", nameof(sink));
        }

        (Rational Weight, TVertex A, TVertex B)? best = null;
        for (var v = sink; !v.Equals(source); v = parent[v])
        {
            var weight = Tree.GetEdge(parent[v], v)!.Weight;
            if (best is not { } known || weight < known.Weight)
            {
                best = (weight, parent[v], v);
            }
        }

        var (cut, a, b) = best!.Value;
        var side = new HashSet<TVertex> { source };
        stack.Push(source);
        while (stack.Count > 0)
        {
            var u = stack.Pop();
            foreach (var edge in Tree.GetEdges(u))
            {
                if (!(u.Equals(a) && edge.Target.Equals(b)) && side.Add(edge.Target))
                {
                    stack.Push(edge.Target);
                }
            }
        }

        return (cut, side);
    }
}

public static partial class GraphAlgorithms
{
    /// <summary>
    /// The Gomory–Hu tree of an undirected graph with non-negative weights (Gusfield's method: $n - 1$ maximum flows, $O(n^2 m^2)$ with Edmonds–Karp).
    /// It answers the minimum cut between every pair of vertices. Loops are ignored; the empty graph gives an empty tree.
    /// </summary>
    /// <exception cref="ArgumentException">The graph is directed or has a negative weight.</exception>
    public static GomoryHuTree<TVertex> GomoryHuTree<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        RequireUndirected(graph);
        RequireNonNegative(graph);
        var vertices = graph.Vertices.ToList();
        int n = vertices.Count;
        var parent = new int[n];
        var weight = new Rational[n];
        for (int s = 1; s < n; s++)
        {
            int t = parent[s];
            var flow = MaxFlow(graph, vertices[s], vertices[t]);
            weight[s] = flow.Value;
            for (int i = 0; i < n; i++)
            {
                if (i != s && parent[i] == t && flow.MinCut.Contains(vertices[i]))
                {
                    parent[i] = s;
                }
            }

            // vertex 0 is the root: it has no parent to exchange places with
            if (t != 0 && flow.MinCut.Contains(vertices[parent[t]]))
            {
                parent[s] = parent[t];
                parent[t] = s;
                weight[s] = weight[t];
                weight[t] = flow.Value;
            }
        }

        var tree = new Graph<TVertex>();
        foreach (var v in vertices)
        {
            tree.AddVertex(v);
        }

        for (int i = 1; i < n; i++)
        {
            tree.AddEdge(vertices[i], vertices[parent[i]], weight[i]);
        }

        return new GomoryHuTree<TVertex>(tree);
    }

    private static void RequireNonNegative<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        if (graph.Edges.Any(e => e.Weight.IsNegative))
        {
            throw new ArgumentException("The weights must not be negative.", nameof(graph));
        }
    }

    private static void RequireDirected<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (!graph.IsDirected)
        {
            throw new ArgumentException("The graph must be directed.", nameof(graph));
        }
    }
}
