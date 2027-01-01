using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory;

public static partial class GraphAlgorithms
{
    // up to this number of vertices a tour is found over all subsets, above by branch and bound
    private const int SubsetTourLimit = 12;

    /// <summary>A closed walk with its length.</summary>
    /// <param name="Walk">The visited vertices; the first one is repeated at the end.</param>
    /// <param name="Length">The sum of the weights of its edges.</param>
    public sealed partial record TourResult<TVertex>(List<TVertex> Walk, Rational Length) where TVertex : IEquatable<TVertex>;

    /// <summary>A flow of least cost.</summary>
    /// <param name="Value">The amount that leaves the source.</param>
    /// <param name="Cost">The sum of flow times cost over all arcs.</param>
    /// <param name="Flow">The flow on every arc, in the order of the arcs given.</param>
    public sealed partial record CostFlowResult(Rational Value, Rational Cost, List<Rational> Flow);

    // ------------------------------------------------------------------ Minimum-cost flow

    /// <summary>
    /// A flow of the given amount (or, without it, a maximum flow) whose total cost is minimal, exact over the rational numbers. Costs may be negative.
    /// Whole-number capacities and amounts give a whole-number flow.
    /// </summary>
    /// <remarks>Successive shortest paths: every augmentation follows a cheapest path of the residual network, so the flow is a cheapest one of its amount throughout.</remarks>
    /// <param name="arcs">The arcs with capacity and cost per unit; parallel arcs are allowed.</param>
    /// <param name="source">The source.</param>
    /// <param name="sink">The sink.</param>
    /// <param name="amount">The amount to send, or <c>null</c> for as much as possible.</param>
    /// <returns>The flow, or <c>null</c> if the network cannot carry the amount.</returns>
    /// <exception cref="ArgumentException">A capacity or the amount is negative, source and sink coincide, or a cycle of negative cost exists.</exception>
    public static CostFlowResult? MinimumCostFlow<TVertex>(
        IEnumerable<(TVertex From, TVertex To, Rational Capacity, Rational Cost)> arcs, TVertex source, TVertex sink, Rational? amount = null)
        where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(arcs);
        var list = arcs.ToList();
        if (source.Equals(sink))
        {
            throw new ArgumentException("Source and sink must differ.", nameof(sink));
        }

        if (amount is { IsNegative: true } || list.Exists(a => a.Capacity.IsNegative))
        {
            throw new ArgumentException("Capacities and the amount must not be negative.", nameof(arcs));
        }

        var vertices = list.SelectMany(a => new[] { a.From, a.To }).Append(source).Append(sink).Distinct().ToList();
        var index = IndexOf(vertices);

        // arc 2i is the given one, 2i + 1 its reverse in the residual network
        var ends = list.SelectMany(a => new[] { (From: index[a.From], To: index[a.To]), (From: index[a.To], To: index[a.From]) }).ToArray();
        var cost = list.SelectMany(a => new[] { a.Cost, -a.Cost }).ToArray();
        var rest = list.SelectMany(a => new[] { a.Capacity, Rational.Zero }).ToArray();
        int s = index[source], t = index[sink];
        var (value, total) = (Rational.Zero, Rational.Zero);

        // a cycle of negative cost anywhere makes the empty flow a wrong start
        CheapestPaths(null);
        while (amount is null || value < amount)
        {
            var (distance, last) = CheapestPaths(s);
            if (distance[t] is not { } price)
            {
                break;
            }

            var step = amount - value;
            for (int v = t; v != s; v = ends[last[v]].From)
            {
                step = step is { } bound && bound <= rest[last[v]] ? bound : rest[last[v]];
            }

            for (int v = t; v != s; v = ends[last[v]].From)
            {
                rest[last[v]] -= step!.Value;
                rest[last[v] ^ 1] += step.Value;
            }

            value += step!.Value;
            total += step.Value * price;
            Steps.Add($"Send {step} along a cheapest path at cost {price} per unit: value {value}, cost {total}");
        }

        return amount is { } wanted && value < wanted ? null : new(value, total, [.. list.Select((_, i) => rest[(2 * i) + 1])]);

        // Bellman-Ford over the residual arcs, from one vertex or from all at once
        (Rational?[] Distance, int[] Last) CheapestPaths(int? start)
        {
            var distance = new Rational?[vertices.Count];
            var last = new int[vertices.Count];
            for (int v = 0; v < distance.Length; v++)
            {
                distance[v] = start is null || start == v ? Rational.Zero : null;
            }

            for (int round = 0; ; round++)
            {
                bool changed = false;
                for (int e = 0; e < ends.Length; e++)
                {
                    if (rest[e] > Rational.Zero && distance[ends[e].From] is { } d && (distance[ends[e].To] is not { } old || d + cost[e] < old))
                    {
                        distance[ends[e].To] = d + cost[e];
                        last[ends[e].To] = e;
                        changed = true;
                    }
                }

                if (!changed)
                {
                    return (distance, last);
                }

                if (round >= vertices.Count)
                {
                    throw new ArgumentException("The network has a cycle of negative cost.", nameof(arcs));
                }
            }
        }
    }

    // ------------------------------------------------------------------ Tours

    /// <summary>
    /// A shortest tour that visits every vertex exactly once and returns to the start, or <c>null</c> if there is no Hamiltonian cycle. Weights
    /// may be negative, directed graphs are allowed. The result is proved to be the shortest.
    /// </summary>
    /// <remarks>
    /// Up to 12 vertices by the shortest paths through every subset (Held–Karp, $O(2^n n^2)$). Above that by branch and bound: a spanning tree without the first vertex
    /// plus two edges at that vertex is never longer than the shortest tour, and multipliers at the vertices raise this bound until few edges are left to decide. All
    /// bounds are whole numbers, so nothing is rounded. The problem is NP-hard: the time depends on the weights and can grow exponentially.
    /// </remarks>
    /// <param name="graph">The graph.</param>
    /// <param name="cancellationToken">Stops a search that takes too long.</param>
    public static TourResult<TVertex>? TravellingSalesman<TVertex>(Graph<TVertex> graph, CancellationToken cancellationToken = default) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        var vertices = graph.Vertices.ToList();
        int n = vertices.Count;
        if (n < (graph.IsDirected ? 2 : 3))
        {
            return null;
        }

        var index = IndexOf(vertices);
        var weight = new Rational?[n, n];
        foreach (var edge in graph.Vertices.SelectMany(graph.GetEdges))
        {
            weight[index[edge.Source], index[edge.Target]] = edge.Weight;
        }

        if (n > SubsetTourLimit)
        {
            return TourByBranchAndBound(weight, graph.IsDirected, cancellationToken) is not { } order
                ? null
                : new([.. order.Select(v => vertices[v]), vertices[order[0]]],
                    order.Select((v, k) => weight[v, order[(k + 1) % n]]!.Value).Aggregate(Rational.Zero, (sum, w) => sum + w));
        }

        // best[S, v]: the shortest path from the last vertex through all of S to v in S; S over the other vertices
        int m = n - 1;
        var best = new Rational?[1 << m, m];
        var before = new sbyte[1 << m, m];
        for (int v = 0; v < m; v++)
        {
            best[1 << v, v] = weight[m, v];
        }

        for (int set = 1; set < 1 << m; set++)
        {
            for (int v = 0; v < m; v++)
            {
                if ((set >> v & 1) == 0 || best[set, v] is not { } length)
                {
                    continue;
                }

                for (int w = 0; w < m; w++)
                {
                    int larger = set | 1 << w;
                    if (larger != set && weight[v, w] is { } arc && (best[larger, w] is not { } old || length + arc < old))
                    {
                        best[larger, w] = length + arc;
                        before[larger, w] = (sbyte)v;
                    }
                }
            }
        }

        int all = (1 << m) - 1, end = -1;
        Rational? shortest = null;
        for (int v = 0; v < m; v++)
        {
            if (best[all, v] is { } length && weight[v, m] is { } back && (shortest is null || length + back < shortest))
            {
                (shortest, end) = (length + back, v);
            }
        }

        if (shortest is not { } total)
        {
            return null;
        }

        var walk = new List<TVertex> { vertices[m] };
        for (int set = all, v = end; set != 0;)
        {
            walk.Add(vertices[v]);
            int previous = before[set, v];
            set &= ~(1 << v);
            v = previous;
        }

        walk.Add(vertices[m]);
        walk.Reverse();
        return new(walk, total);
    }

    /// <summary>
    /// A shortest closed walk that uses every edge at least once (route inspection, "Chinese postman"), or <c>null</c> if there is none: the edges are not
    /// connected or, in a directed graph, not strongly connected.
    /// </summary>
    /// <remarks>
    /// The walk must repeat edges exactly where the number of edges at a vertex is odd. The odd vertices are paired by a perfect matching of minimal weight on their
    /// distances; the graph with the doubled paths has an Eulerian circuit. In a directed graph
    /// every vertex must be left as often as it is entered; the arcs to repeat are a <see cref="MinimumCostFlow{TVertex}"/> from the vertices with too few outgoing arcs to
    /// those with too few incoming ones. Polynomial time. Vertices without edges are not visited.
    /// </remarks>
    /// <exception cref="ArgumentException">The graph has a negative weight.</exception>
    public static TourResult<TVertex>? RouteInspection<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        var edges = graph.Edges.ToList();
        if (edges.Exists(e => e.Weight.IsNegative))
        {
            throw new ArgumentException("Weights must not be negative.", nameof(graph));
        }

        var doubled = new Multigraph<TVertex>(graph.IsDirected);
        foreach (var edge in edges)
        {
            doubled.AddEdge(edge.Source, edge.Target, edge.Weight);
        }

        if (graph.IsDirected && !Balance(edges, doubled))
        {
            return null;
        }

        var odd = graph.IsDirected ? [] : graph.Vertices.Where(v => graph.GetDegree(v) % 2 != 0).ToList();
        if (odd.Count > 0)
        {
            var paths = odd.ToDictionary(v => v, v => Dijkstra(graph, v));
            var pairs = new Graph<TVertex>();
            for (int i = 0; i < odd.Count; i++)
            {
                for (int j = 0; j < i; j++)
                {
                    if (paths[odd[i]].DistanceTo(odd[j]) is { } distance)
                    {
                        pairs.AddEdge(odd[i], odd[j], distance);
                    }
                }
            }

            foreach (var pair in MinimumWeightPerfectMatching(pairs)!.Pairs)
            {
                var path = paths[pair.Left].PathTo(pair.Right)!;
                for (int i = 1; i < path.Count; i++)
                {
                    doubled.AddEdge(path[i - 1], path[i], graph.GetEdge(path[i - 1], path[i])!.Weight);
                }
            }
        }

        if (edges.Count == 0)
        {
            return new([.. graph.Vertices.Take(1)], Rational.Zero);
        }

        if (FindEulerianCircuit(doubled) is not { } circuit)
        {
            return null;
        }

        return new([circuit[0].Source, .. circuit.Select(e => e.Target)], circuit.Aggregate(Rational.Zero, (sum, e) => sum + e.Weight));
    }

    // repeats arcs at least cost until every vertex is left as often as it is entered; false if that is impossible
    private static bool Balance<TVertex>(List<Graph<TVertex>.Edge<TVertex>> edges, Multigraph<TVertex> doubled) where TVertex : IEquatable<TVertex>
    {
        var index = IndexOf([.. edges.SelectMany(e => new[] { e.Source, e.Target }).Distinct()]);
        var surplus = new int[index.Count];
        foreach (var edge in edges)
        {
            surplus[index[edge.Source]]--;
            surplus[index[edge.Target]]++;
        }

        int needed = surplus.Where(x => x > 0).Sum();
        if (needed == 0)
        {
            return true;
        }

        const int Source = -1, Sink = -2;
        var arcs = edges.Select(e => (index[e.Source], index[e.Target], (Rational)needed, e.Weight)).ToList();
        for (int v = 0; v < surplus.Length; v++)
        {
            if (surplus[v] != 0)
            {
                arcs.Add(surplus[v] > 0 ? (Source, v, surplus[v], Rational.Zero) : (v, Sink, -surplus[v], Rational.Zero));
            }
        }

        if (MinimumCostFlow(arcs, Source, Sink, needed) is not { } flow)
        {
            return false;
        }

        for (int i = 0; i < edges.Count; i++)
        {
            for (var copies = flow.Flow[i]; copies > Rational.Zero; copies -= Rational.One)
            {
                doubled.AddEdge(edges[i].Source, edges[i].Target, edges[i].Weight);
            }
        }

        return true;
    }

    // ------------------------------------------------------------------ Global minimum cut

    /// <summary>
    /// A cheapest set of edges whose removal disconnects the graph (Stoer–Wagner, $O(n^3)$), as its weight and one side of the cut. A disconnected graph has the weight
    /// 0. With all weights 1 the weight is the edge connectivity.
    /// </summary>
    /// <exception cref="ArgumentException">The graph is directed, has fewer than two vertices or a negative weight.</exception>
    public static (Rational Weight, HashSet<TVertex> Side) GlobalMinimumCut<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        RequireUndirected(graph);
        var vertices = graph.Vertices.ToList();
        int n = vertices.Count;
        if (n < 2 || graph.Edges.Any(e => e.Weight.IsNegative))
        {
            throw new ArgumentException("A cut needs at least two vertices and weights that are not negative.", nameof(graph));
        }

        var index = IndexOf(vertices);
        var w = new Rational[n, n];
        foreach (var edge in graph.Edges.Where(e => !e.Source.Equals(e.Target)))
        {
            int u = index[edge.Source], v = index[edge.Target];
            w[u, v] = w[v, u] = edge.Weight;
        }

        var merged = Enumerable.Range(0, n).Select(i => new List<int> { i }).ToArray();
        var active = Enumerable.Range(0, n).ToList();
        (Rational Weight, List<int> Side)? best = null;
        while (active.Count > 1)
        {
            // maximum adjacency order: the last vertex against the rest is a minimum cut between the last two
            var gain = new Rational[n];
            var left = new List<int>(active);
            int last = -1, previous = -1;
            while (left.Count > 0)
            {
                int next = left[0];
                foreach (int v in left)
                {
                    next = gain[v] > gain[next] ? v : next;
                }

                left.Remove(next);
                (previous, last) = (last, next);
                foreach (int v in left)
                {
                    gain[v] += w[next, v];
                }
            }

            if (best is not { } known || gain[last] < known.Weight)
            {
                best = (gain[last], [.. merged[last]]);
            }

            merged[previous].AddRange(merged[last]);
            active.Remove(last);
            foreach (int v in active.Where(v => v != previous))
            {
                w[previous, v] = w[v, previous] = w[previous, v] + w[last, v];
            }
        }

        return (best!.Value.Weight, [.. best.Value.Side.Select(i => vertices[i])]);
    }

    // ------------------------------------------------------------------ Centrality

    /// <summary>
    /// The betweenness centrality of every vertex, exact: $\sum_{s \ne v \ne t} \sigma_{st}(v)/\sigma_{st}$ with the number $\sigma_{st}$ of shortest paths from $s$ to $t$ and
    /// the number $\sigma_{st}(v)$ of those through $v$ (Brandes). In an undirected graph every pair counts once.
    /// </summary>
    /// <param name="graph">The graph.</param>
    /// <param name="weighted">Whether path lengths use the weights (which must then be positive) instead of the number of edges.</param>
    /// <exception cref="ArgumentException">A weight is not positive.</exception>
    public static Dictionary<TVertex, Rational> BetweennessCentrality<TVertex>(Graph<TVertex> graph, bool weighted = false) where TVertex : IEquatable<TVertex>
    {
        var (vertices, arcs) = CentralityArcs(graph, weighted);
        int n = vertices.Count;
        var result = new Rational[n];
        for (int s = 0; s < n; s++)
        {
            var (order, distance) = ByDistance(arcs, s);
            var paths = new BigInteger[n];
            paths[s] = BigInteger.One;
            foreach (int v in order)
            {
                foreach (var (w, length) in arcs[v])
                {
                    if (distance[v] + length == distance[w])
                    {
                        paths[w] += paths[v];
                    }
                }
            }

            var share = new Rational[n];
            foreach (int v in Enumerable.Reverse(order))
            {
                foreach (var (w, length) in arcs[v])
                {
                    if (distance[v] + length == distance[w])
                    {
                        share[v] += new Rational(paths[v], paths[w]) * (Rational.One + share[w]);
                    }
                }

                if (v != s)
                {
                    result[v] += share[v];
                }
            }
        }

        var scale = graph.IsDirected ? Rational.One : new Rational(1, 2);
        return Enumerable.Range(0, n).ToDictionary(i => vertices[i], i => result[i] * scale);
    }

    /// <summary>
    /// The closeness centrality of every vertex, exact: with $r$ vertices reachable from $v$ at the total distance $d$ it is $\frac{r}{d}\cdot\frac{r}{n-1}$, which is the
    /// inverse mean distance in a connected graph; 0 for a vertex that reaches nothing.
    /// </summary>
    /// <param name="graph">The graph.</param>
    /// <param name="weighted">Whether path lengths use the weights (which must then be positive) instead of the number of edges.</param>
    /// <exception cref="ArgumentException">A weight is not positive.</exception>
    public static Dictionary<TVertex, Rational> ClosenessCentrality<TVertex>(Graph<TVertex> graph, bool weighted = false) where TVertex : IEquatable<TVertex>
    {
        var (vertices, arcs) = CentralityArcs(graph, weighted);
        var result = new Dictionary<TVertex, Rational>();
        for (int s = 0; s < vertices.Count; s++)
        {
            var (order, distance) = ByDistance(arcs, s);
            var total = order.Aggregate(Rational.Zero, (sum, v) => sum + distance[v]!.Value);
            Rational reached = order.Count - 1;
            result[vertices[s]] = total.IsZero ? Rational.Zero : reached * reached / (total * (vertices.Count - 1));
        }

        return result;
    }

    /// <summary>
    /// The PageRank of every vertex as an exact fraction: the stationary distribution of a walk that follows an arc with the probability <paramref name="damping"/> (in
    /// proportion to the weights) and otherwise jumps to any vertex. From a vertex without outgoing arcs it always jumps.
    /// </summary>
    /// <param name="graph">The graph; an undirected edge counts in both directions.</param>
    /// <param name="damping">The damping factor in $[0, 1)$, by default $\frac{17}{20}$.</param>
    /// <exception cref="ArgumentOutOfRangeException">The damping factor is outside $[0, 1)$.</exception>
    /// <exception cref="ArgumentException">A weight is negative.</exception>
    public static Dictionary<TVertex, Rational> PageRank<TVertex>(Graph<TVertex> graph, Rational? damping = null) where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        var d = damping ?? new Rational(17, 20);
        if (d.IsNegative || d >= Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(damping), "The damping factor must lie in [0, 1).");
        }

        var vertices = graph.Vertices.ToList();
        int n = vertices.Count;
        var index = IndexOf(vertices);
        var m = new Rational[n][];
        for (int i = 0; i < n; i++)
        {
            m[i] = new Rational[n + 1];
            m[i][i] = Rational.One;
            m[i][n] = (Rational.One - d) / n;
        }

        // (I - d P^T) x = (1 - d)/n
        for (int u = 0; u < n; u++)
        {
            var arcs = graph.GetEdges(vertices[u]).ToList();
            if (arcs.Exists(e => e.Weight.IsNegative))
            {
                throw new ArgumentException("Weights must not be negative.", nameof(graph));
            }

            var total = arcs.Aggregate(Rational.Zero, (sum, e) => sum + e.Weight);
            if (total.IsZero)
            {
                for (int v = 0; v < n; v++)
                {
                    m[v][u] -= d / n;
                }

                continue;
            }

            foreach (var arc in arcs)
            {
                m[index[arc.Target]][u] -= d * arc.Weight / total;
            }
        }

        EliminateRows(m, n);
        var x = new Rational[n];
        for (int i = n - 1; i >= 0; i--)
        {
            x[i] = m[i][n];
            for (int j = i + 1; j < n; j++)
            {
                x[i] -= m[i][j] * x[j];
            }

            x[i] /= m[i][i];
        }

        return Enumerable.Range(0, n).ToDictionary(i => vertices[i], i => x[i]);
    }

    private static (List<TVertex> Vertices, List<(int Target, Rational Length)>[] Arcs) CentralityArcs<TVertex>(Graph<TVertex> graph, bool weighted)
        where TVertex : IEquatable<TVertex>
    {
        ArgumentNullException.ThrowIfNull(graph);
        var vertices = graph.Vertices.ToList();
        var index = IndexOf(vertices);
        if (weighted && graph.Edges.Any(e => e.Weight <= Rational.Zero))
        {
            throw new ArgumentException("Weights must be positive.", nameof(graph));
        }

        return (vertices, [.. vertices.Select(v => graph.GetEdges(v).Where(e => !e.Target.Equals(v))
            .Select(e => (index[e.Target], weighted ? e.Weight : Rational.One)).ToList())]);
    }

    // the reachable vertices by increasing distance (Dijkstra)
    private static (List<int> Order, Rational?[] Distance) ByDistance(List<(int Target, Rational Length)>[] arcs, int start)
    {
        var distance = new Rational?[arcs.Length];
        distance[start] = Rational.Zero;
        var settled = new bool[arcs.Length];
        var order = new List<int>();
        var queue = new PriorityQueue<int, Rational>();
        queue.Enqueue(start, Rational.Zero);
        while (queue.TryDequeue(out int v, out _))
        {
            if (settled[v])
            {
                continue;
            }

            settled[v] = true;
            order.Add(v);
            foreach (var (w, length) in arcs[v])
            {
                var candidate = distance[v]!.Value + length;
                if (distance[w] is not { } old || candidate < old)
                {
                    distance[w] = candidate;
                    queue.Enqueue(w, candidate);
                }
            }
        }

        return (order, distance);
    }
}
