using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory;

public static partial class GraphAlgorithms
{
    // ------------------------------------------------------------------ Euler tours in multigraphs

    /// <summary>
    /// Whether the multigraph has an Eulerian path (a walk using every edge exactly once). Undirected: all edges lie
    /// in one component and at most two vertices have odd degree (loops count $2$). Directed: all arcs lie in one
    /// weakly connected component and $\deg^+(v) = \deg^-(v)$ except for at most one start
    /// ($\deg^+ = \deg^- + 1$) and one end vertex ($\deg^- = \deg^+ + 1$).
    /// </summary>
    public static bool HasEulerianPath<TVertex>(Multigraph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        if (!EdgesInOneComponent(graph))
        {
            return false;
        }

        if (!graph.IsDirected)
        {
            var odd = graph.Vertices.Count(v => graph.GetDegree(v) % 2 == 1);
            Steps.Add($"{odd} vertices of odd degree", rule: "Euler's theorem");
            return odd == 0 || odd == 2;
        }
        int starts = 0, ends = 0;
        foreach (var v in graph.Vertices)
        {
            var diff = graph.GetOutDegree(v) - graph.GetInDegree(v);
            if (diff == 1)
            {
                starts++;
            }
            else if (diff == -1)
            {
                ends++;
            }
            else if (diff != 0)
            {
                return false;
            }
        }
        return (starts == 0 && ends == 0) || (starts == 1 && ends == 1);
    }

    /// <summary>
    /// Whether the multigraph has an Eulerian circuit: all edges in one (weakly) connected component and every degree
    /// even (undirected) or $\deg^+(v) = \deg^-(v)$ everywhere (directed).
    /// </summary>
    public static bool HasEulerianCircuit<TVertex>(Multigraph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        if (!EdgesInOneComponent(graph))
        {
            return false;
        }

        return graph.IsDirected
            ? graph.Vertices.All(v => graph.GetOutDegree(v) == graph.GetInDegree(v))
            : graph.Vertices.All(v => graph.GetDegree(v) % 2 == 0);
    }

    /// <summary>
    /// An Eulerian circuit of the multigraph as the sequence of traversed edges (each edge oriented in the direction of
    /// travel, so <c>tour[i].Target == tour[i + 1].Source</c> and the last edge returns to the first source); <c>null</c>
    /// if none exists. A multigraph without edges yields an empty list.
    /// </summary>
    /// <remarks>Hierholzer's algorithm over the edge ids, $O(V + E)$; parallel edges and loops are separate edges.</remarks>
    public static List<Multigraph<TVertex>.MultiEdge>? FindEulerianCircuit<TVertex>(Multigraph<TVertex> graph)
        where TVertex : IEquatable<TVertex>
    {
        if (!HasEulerianCircuit(graph))
        {
            return null;
        }

        var start = graph.Edges.Select(e => e.Source).Take(1).ToList();
        return start.Count == 0 ? [] : Hierholzer(graph, start[0]);
    }

    /// <summary>
    /// An Eulerian path (trail) of the multigraph as the sequence of traversed edges, oriented in the direction of
    /// travel; <c>null</c> if none exists. It starts at a vertex of odd degree (undirected) or with
    /// $\deg^+ = \deg^- + 1$ (directed) if there is one, otherwise it is a circuit.
    /// </summary>
    public static List<Multigraph<TVertex>.MultiEdge>? FindEulerianPath<TVertex>(Multigraph<TVertex> graph)
        where TVertex : IEquatable<TVertex>
    {
        if (!HasEulerianPath(graph))
        {
            return null;
        }

        var withEdges = graph.Edges.Select(e => e.Source).Take(1).ToList();
        if (withEdges.Count == 0)
        {
            return [];
        }

        var start = graph.IsDirected
            ? graph.Vertices.Where(v => graph.GetOutDegree(v) == graph.GetInDegree(v) + 1).DefaultIfEmpty(withEdges[0]).First()
            : graph.Vertices.Where(v => graph.GetDegree(v) % 2 == 1).DefaultIfEmpty(withEdges[0]).First();
        return Hierholzer(graph, start);
    }

    private static List<Multigraph<TVertex>.MultiEdge> Hierholzer<TVertex>(Multigraph<TVertex> graph, TVertex start)
        where TVertex : IEquatable<TVertex>
    {
        var incident = new Dictionary<TVertex, List<Multigraph<TVertex>.MultiEdge>>();
        foreach (var v in graph.Vertices)
        {
            incident[v] = graph.GetEdges(v).ToList();
        }

        var used = new HashSet<int>();
        var pointer = new Dictionary<TVertex, int>();
        foreach (var v in graph.Vertices)
        {
            pointer[v] = 0;
        }

        // Stack frames: the current vertex and the edge by which it was reached (null for the start)
        var stack = new Stack<(TVertex Vertex, Multigraph<TVertex>.MultiEdge? Via)>();
        var tour = new List<Multigraph<TVertex>.MultiEdge>();
        stack.Push((start, null));
        while (stack.Count > 0)
        {
            var (v, via) = stack.Peek();
            var list = incident[v];
            while (pointer[v] < list.Count && used.Contains(list[pointer[v]].Id))
            {
                pointer[v]++;
            }

            if (pointer[v] == list.Count)
            {
                stack.Pop();
                if (via is not null)
                {
                    tour.Add(via);
                }

                continue;
            }
            var edge = list[pointer[v]];
            used.Add(edge.Id);
            stack.Push((edge.Target, edge));
        }
        tour.Reverse();
        if (Steps.IsRecording)
        {
            Steps.Add($"Euler tour by Hierholzer's algorithm, edges {string.Join(", ", tour.Select(e => e.Id))}", rule: "Hierholzer");
        }

        return tour;
    }

    /// <summary>True if all vertices of non-zero degree lie in one weakly connected component.</summary>
    private static bool EdgesInOneComponent<TVertex>(Multigraph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var adjacency = new Dictionary<TVertex, List<TVertex>>();
        foreach (var v in graph.Vertices)
        {
            adjacency[v] = [];
        }

        foreach (var e in graph.Edges)
        {
            adjacency[e.Source].Add(e.Target);
            adjacency[e.Target].Add(e.Source);
        }
        var active = graph.Vertices.Where(v => adjacency[v].Count > 0).ToList();
        if (active.Count == 0)
        {
            return true;
        }

        var seen = new HashSet<TVertex> { active[0] };
        var stack = new Stack<TVertex>();
        stack.Push(active[0]);
        while (stack.Count > 0)
        {
            foreach (var w in adjacency[stack.Pop()])
            {
                if (seen.Add(w))
                {
                    stack.Push(w);
                }
            }
        }

        return active.All(seen.Contains);
    }

    // ------------------------------------------------------------------ Shortest paths, flows, bridges

    /// <summary>
    /// Dijkstra's algorithm on a multigraph (non-negative weights). A shortest path only uses the cheapest of parallel
    /// edges, so this runs <see cref="Dijkstra{TVertex}(Graph{TVertex}, TVertex)"/> on the graph collapsed with the
    /// minimum (<see cref="Multigraph{TVertex}.ToGraph"/>); loops never shorten a path. The edges of a path are
    /// recovered with <see cref="ShortestPathEdges{TVertex}"/>.
    /// </summary>
    public static PathResult<TVertex> Dijkstra<TVertex>(Multigraph<TVertex> graph, TVertex source)
        where TVertex : IEquatable<TVertex> =>
        Dijkstra(graph.ToGraph(Multigraph<TVertex>.MinWeight), source);

    /// <summary>
    /// The Bellman–Ford algorithm on a multigraph (negative weights allowed): runs
    /// <see cref="BellmanFord{TVertex}(Graph{TVertex}, TVertex)"/> on the graph collapsed with the minimum. A negative
    /// loop, a negative undirected edge or a negative cycle reachable from the source sets
    /// <see cref="PathResult{TVertex}.HasNegativeCycle"/>.
    /// </summary>
    public static PathResult<TVertex> BellmanFord<TVertex>(Multigraph<TVertex> graph, TVertex source)
        where TVertex : IEquatable<TVertex> =>
        BellmanFord(graph.ToGraph(Multigraph<TVertex>.MinWeight), source);

    /// <summary>
    /// The edges of a shortest path from the source of <paramref name="result"/> to <paramref name="target"/>: between
    /// consecutive vertices of <see cref="PathResult{TVertex}.PathTo"/> the cheapest parallel edge, oriented in the
    /// direction of travel; <c>null</c> if there is no path.
    /// </summary>
    public static List<Multigraph<TVertex>.MultiEdge>? ShortestPathEdges<TVertex>(
        Multigraph<TVertex> graph, PathResult<TVertex> result, TVertex target) where TVertex : IEquatable<TVertex>
    {
        var path = result.PathTo(target);
        if (path is null)
        {
            return null;
        }

        var edges = new List<Multigraph<TVertex>.MultiEdge>(path.Count - 1);
        for (int i = 0; i + 1 < path.Count; i++)
        {
            edges.Add(graph.CheapestEdge(path[i], path[i + 1])!);
        }

        return edges;
    }

    /// <summary>Result of a maximum-flow computation on a multigraph.</summary>
    /// <param name="Value">The value $\lvert f\rvert$ of a maximum flow (= capacity of a minimum cut).</param>
    /// <param name="EdgeFlow">The flow on every edge id with non-zero flow; for an undirected edge a positive value flows
    /// from its <c>Source</c> to its <c>Target</c>, a negative value the other way.</param>
    /// <param name="MinCut">The source side $S$ of a minimum cut.</param>
    /// <param name="CutEdges">The edges from $S$ to its complement (undirected: between them); their capacities sum to <paramref name="Value"/>.</param>
    public partial record MultigraphFlowResult<TVertex>(
        Rational Value,
        Dictionary<int, Rational> EdgeFlow,
        HashSet<TVertex> MinCut,
        List<Multigraph<TVertex>.MultiEdge> CutEdges) where TVertex : IEquatable<TVertex>;

    /// <summary>
    /// Maximum flow in a multigraph whose edge weights are capacities. Parallel edges in the same direction act like one
    /// edge with the summed capacity, so the flow is computed by <see cref="MaxFlow{TVertex}(Graph{TVertex}, TVertex, TVertex)"/>
    /// on the graph collapsed with <see cref="Multigraph{TVertex}.SumWeights"/>; the flow on each arc is then split over
    /// its parallel edges in id order, filling every edge up to its capacity. Loops carry no flow.
    /// </summary>
    public static MultigraphFlowResult<TVertex> MaxFlow<TVertex>(Multigraph<TVertex> graph, TVertex source, TVertex sink)
        where TVertex : IEquatable<TVertex>
    {
        if (graph.Edges.Any(e => e.Weight.IsNegative))
        {
            throw new ArgumentException("Capacities must not be negative");
        }

        var collapsed = MaxFlow(graph.ToGraph(Multigraph<TVertex>.SumWeights), source, sink);

        var edgeFlow = new Dictionary<int, Rational>();
        foreach (var ((from, to), amount) in collapsed.Flow)
        {
            if (from.Equals(to))
            {
                continue;
            }

            var remaining = amount;
            foreach (var e in graph.EdgesBetween(from, to).OrderBy(e => e.Id))
            {
                if (!remaining.IsPositive)
                {
                    break;
                }

                var f = remaining < e.Weight ? remaining : e.Weight;
                if (f.IsZero)
                {
                    continue;
                }
                // EdgesBetween orients the edge from 'from'; the stored orientation decides the sign
                edgeFlow[e.Id] = graph.GetEdge(e.Id).Source.Equals(from) ? f : -f;
                remaining -= f;
            }
        }

        var cut = collapsed.MinCut;
        var cutEdges = graph.Edges
            .Where(e => graph.IsDirected
                ? cut.Contains(e.Source) && !cut.Contains(e.Target)
                : cut.Contains(e.Source) != cut.Contains(e.Target))
            .ToList();
        Steps.AddFormula("Minimum cut", $@"c(S, \bar S) = {LatexFormatter.Format(collapsed.Value)} \text{{ over {cutEdges.Count} edges}}", rule: "max-flow min-cut theorem");
        return new MultigraphFlowResult<TVertex>(collapsed.Value, edgeFlow, cut, cutEdges);
    }

    /// <summary>
    /// The bridges of an undirected multigraph: edges whose removal disconnects their endpoints. An edge with a
    /// parallel edge is never a bridge, and a loop never is; so these are the bridges of the collapsed simple graph
    /// (<see cref="FindBridges{TVertex}(Graph{TVertex})"/>) whose multiplicity is $1$.
    /// </summary>
    /// <exception cref="ArgumentException">The multigraph is directed.</exception>
    public static List<Multigraph<TVertex>.MultiEdge> FindBridges<TVertex>(Multigraph<TVertex> graph)
        where TVertex : IEquatable<TVertex>
    {
        if (graph.IsDirected)
        {
            throw new ArgumentException("Bridges are defined for undirected multigraphs");
        }

        var result = new List<Multigraph<TVertex>.MultiEdge>();
        foreach (var b in FindBridges(graph.ToGraph()))
        {
            if (b.Source.Equals(b.Target))
            {
                continue;
            }

            var parallel = graph.EdgesBetween(b.Source, b.Target).ToList();
            if (parallel.Count == 1)
            {
                result.Add(graph.GetEdge(parallel[0].Id));
            }
        }
        return result;
    }
}
