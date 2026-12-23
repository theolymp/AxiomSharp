using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory;

/// <summary>
/// A finite multigraph (directed or undirected): any number of parallel edges between two vertices and any number of
/// loops, each edge with its own integer id and exact <see cref="Rational"/> weight (length, cost or capacity).
/// </summary>
/// <remarks>
/// Unlike <see cref="Graph{TVertex}"/>, <see cref="AddEdge"/> never replaces an edge: every call creates a new edge and
/// returns its id. Ids are $0, 1, 2, \dots$ in insertion order and are not reused after <see cref="RemoveEdge"/>.
/// In an undirected multigraph a loop contributes $2$ to the degree of its vertex, so the handshake lemma
/// $\sum_v \deg(v) = 2\lvert E\rvert$ holds; in a directed multigraph a loop adds $1$ to the in- and to the out-degree.
/// </remarks>
public class Multigraph<TVertex> where TVertex : IEquatable<TVertex>
{
    /// <summary>An edge of a multigraph.</summary>
    /// <param name="Id">The edge id returned by <see cref="AddEdge"/>; tells parallel edges apart.</param>
    /// <param name="Source">Tail (directed) or first endpoint (undirected); for an edge returned by a traversal the
    /// vertex it is left from.</param>
    /// <param name="Target">Head (directed) or second endpoint; for a traversed edge the vertex it leads to.</param>
    /// <param name="Weight">Edge weight $w(e)$ (length, cost or capacity).</param>
    public record MultiEdge(int Id, TVertex Source, TVertex Target, Rational Weight)
    {
        /// <summary>Whether the edge is a loop (both endpoints coincide).</summary>
        public bool IsLoop => Source.Equals(Target);

        /// <summary>The same edge (same id and weight) with its endpoints swapped.</summary>
        public MultiEdge Reverse() => this with { Source = Target, Target = Source };
    }

    private readonly List<MultiEdge?> _edges = [];
    // Directed: outgoing / incoming edge ids. Undirected: _out holds the incident edge ids (a loop once), _in is unused.
    private readonly Dictionary<TVertex, List<int>> _out = new();
    private readonly Dictionary<TVertex, List<int>> _in = new();
    private int _edgeCount;

    /// <summary>Creates an empty multigraph.</summary>
    public Multigraph(bool isDirected = false) => IsDirected = isDirected;

    /// <summary>Whether the edges are directed arcs.</summary>
    public bool IsDirected { get; }

    /// <summary>Number of vertices.</summary>
    public int VertexCount => _out.Count;

    /// <summary>Number of edges $\lvert E\rvert$ (every parallel edge and every loop counts once).</summary>
    public int EdgeCount => _edgeCount;

    /// <summary>The vertices in insertion order.</summary>
    public IEnumerable<TVertex> Vertices => _out.Keys;

    /// <summary>All edges in id order, with their stored orientation.</summary>
    public IEnumerable<MultiEdge> Edges => _edges.Where(e => e is not null)!;

    /// <summary>Adds a vertex (no effect if it exists).</summary>
    public void AddVertex(TVertex vertex)
    {
        if (_out.ContainsKey(vertex))
        {
            return;
        }

        _out[vertex] = [];
        _in[vertex] = [];
    }

    /// <summary>
    /// Adds a new edge (never replaces one) and returns its id; missing vertices are added. Without a weight the edge
    /// gets weight $1$.
    /// </summary>
    public int AddEdge(TVertex source, TVertex target, Rational? weight = null)
    {
        AddVertex(source);
        AddVertex(target);
        var id = _edges.Count;
        _edges.Add(new MultiEdge(id, source, target, weight ?? Rational.One));
        _out[source].Add(id);
        if (IsDirected)
        {
            _in[target].Add(id);
        }
        else if (!source.Equals(target))
        {
            _out[target].Add(id);
        }

        _edgeCount++;
        return id;
    }

    /// <summary>Adds <paramref name="count"/> parallel edges of the same weight and returns their ids.</summary>
    public int[] AddEdges(TVertex source, TVertex target, int count, Rational? weight = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var ids = new int[count];
        for (int i = 0; i < count; i++)
        {
            ids[i] = AddEdge(source, target, weight);
        }

        return ids;
    }

    /// <summary>Removes the edge with the given id; <c>false</c> if there is none.</summary>
    public bool RemoveEdge(int id)
    {
        if (id < 0 || id >= _edges.Count || _edges[id] is not { } e)
        {
            return false;
        }

        _edges[id] = null;
        _out[e.Source].Remove(id);
        if (IsDirected)
        {
            _in[e.Target].Remove(id);
        }
        else if (!e.IsLoop)
        {
            _out[e.Target].Remove(id);
        }

        _edgeCount--;
        return true;
    }

    /// <summary>The edge with the given id.</summary>
    /// <exception cref="KeyNotFoundException">No edge has this id.</exception>
    public MultiEdge GetEdge(int id) =>
        id >= 0 && id < _edges.Count && _edges[id] is { } e ? e : throw new KeyNotFoundException($"No edge with id {id}");

    /// <summary>Whether <paramref name="vertex"/> is a vertex of the multigraph.</summary>
    public bool ContainsVertex(TVertex vertex) => _out.ContainsKey(vertex);

    /// <summary>
    /// The edges leaving <paramref name="vertex"/>: the outgoing arcs (directed) or all incident edges oriented away
    /// from the vertex (undirected; a loop appears once).
    /// </summary>
    public IEnumerable<MultiEdge> GetEdges(TVertex vertex)
    {
        foreach (var id in _out[vertex])
        {
            var e = _edges[id]!;
            yield return IsDirected || e.Source.Equals(vertex) ? e : e.Reverse();
        }
    }

    /// <summary>
    /// The edges from <paramref name="source"/> to <paramref name="target"/> (undirected: between them), oriented from
    /// <paramref name="source"/>.
    /// </summary>
    public IEnumerable<MultiEdge> EdgesBetween(TVertex source, TVertex target) =>
        ContainsVertex(source) ? GetEdges(source).Where(e => e.Target.Equals(target)) : [];

    /// <summary>The multiplicity $\mu(u, v)$: the number of edges from <paramref name="source"/> to <paramref name="target"/>.</summary>
    public int Multiplicity(TVertex source, TVertex target) => EdgesBetween(source, target).Count();

    /// <summary>
    /// The cheapest edge from <paramref name="source"/> to <paramref name="target"/> (smallest weight, smallest id on
    /// ties), or <c>null</c> if there is none. Shortest paths only ever use such an edge.
    /// </summary>
    public MultiEdge? CheapestEdge(TVertex source, TVertex target) =>
        EdgesBetween(source, target).OrderBy(e => e.Weight).ThenBy(e => e.Id).FirstOrDefault();

    /// <summary>The distinct neighbours (directed: successors) of <paramref name="vertex"/>.</summary>
    public IEnumerable<TVertex> GetNeighbors(TVertex vertex) => GetEdges(vertex).Select(e => e.Target).Distinct();

    /// <summary>
    /// The degree: undirected, the number of incident edges with every loop counted twice; directed,
    /// $\deg^+(v) + \deg^-(v)$.
    /// </summary>
    public int GetDegree(TVertex vertex)
    {
        if (IsDirected)
        {
            return _out[vertex].Count + _in[vertex].Count;
        }

        int degree = 0;
        foreach (var id in _out[vertex])
        {
            degree += _edges[id]!.IsLoop ? 2 : 1;
        }

        return degree;
    }

    /// <summary>The out-degree $\deg^+(v)$ (undirected: the degree).</summary>
    public int GetOutDegree(TVertex vertex) => IsDirected ? _out[vertex].Count : GetDegree(vertex);

    /// <summary>The in-degree $\deg^-(v)$ (undirected: the degree).</summary>
    public int GetInDegree(TVertex vertex) => IsDirected ? _in[vertex].Count : GetDegree(vertex);

    /// <summary>The number of loops at <paramref name="vertex"/>.</summary>
    public int LoopCount(TVertex vertex) => _out[vertex].Count(id => _edges[id]!.IsLoop);

    /// <summary>
    /// Checks the handshake lemma: $\sum_v \deg(v) = 2\lvert E\rvert$ (undirected) or
    /// $\sum_v \deg^+(v) = \sum_v \deg^-(v) = \lvert E\rvert$ (directed). Always true; records the sums as a step.
    /// </summary>
    public bool SatisfiesHandshakeLemma()
    {
        if (IsDirected)
        {
            int outSum = Vertices.Sum(GetOutDegree), inSum = Vertices.Sum(GetInDegree);
            Steps.AddFormula("Handshake lemma (directed)", $@"\sum \deg^+ = {outSum}, \; \sum \deg^- = {inSum}, \; |E| = {EdgeCount}", rule: "handshake lemma");
            return outSum == EdgeCount && inSum == EdgeCount;
        }
        int sum = Vertices.Sum(GetDegree);
        Steps.AddFormula("Handshake lemma", $@"\sum \deg(v) = {sum}, \; 2|E| = {2 * EdgeCount}", rule: "handshake lemma");
        return sum == 2 * EdgeCount;
    }

    /// <summary>
    /// The adjacency matrix with multiplicities: $A_{ij} = \mu(v_i, v_j)$, the number of edges from $v_i$ to $v_j$;
    /// a loop adds $1$ to the diagonal. Rows and columns follow <see cref="Vertices"/>. The entry $(A^k)_{ij}$ counts
    /// the walks of length $k$ from $v_i$ to $v_j$, where a walk is a sequence of edges (parallel edges are different
    /// walks); see <see cref="CountWalks"/>.
    /// </summary>
    public Rational[,] GetAdjacencyMatrix()
    {
        var index = VertexIndex();
        var n = index.Count;
        var a = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                a[i, j] = Rational.Zero;
            }
        }

        foreach (var v in Vertices)
        {
            foreach (var e in GetEdges(v))
            {
                a[index[v], index[e.Target]] += Rational.One;
            }
        }

        return a;
    }

    /// <summary>
    /// The number of walks of length <paramref name="length"/> (sequences of <paramref name="length"/> edges, parallel
    /// edges counted separately) from <paramref name="source"/> to <paramref name="target"/>: the entry
    /// $(A^k)_{st}$ of the power of the adjacency matrix with multiplicities. Computed exactly as
    /// $e_s^{\mathsf T} A^k$ by $k$ vector-matrix products, $O(k \lvert E\rvert)$.
    /// </summary>
    public BigInteger CountWalks(TVertex source, TVertex target, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        var index = VertexIndex();
        var row = new BigInteger[index.Count];
        row[index[source]] = BigInteger.One;
        for (int step = 0; step < length; step++)
        {
            var next = new BigInteger[index.Count];
            foreach (var v in Vertices)
            {
                var w = row[index[v]];
                if (w.IsZero)
                {
                    continue;
                }

                foreach (var e in GetEdges(v))
                {
                    next[index[e.Target]] += w;
                }
            }
            row = next;
        }
        var count = row[index[target]];
        Steps.AddFormula($"Walks of length {length} from {source} to {target}", $@"(A^{{{length}}})_{{st}} = {count}", rule: "powers of the adjacency matrix");
        return count;
    }

    /// <summary>
    /// Whether the multigraph is connected (directed: strongly connected). Parallel edges and loops do not affect
    /// connectivity, so this is the test of the collapsed simple graph.
    /// </summary>
    public bool IsConnected() => ToGraph().IsConnected();

    /// <summary>
    /// Collapses the multigraph into a simple <see cref="Graph{TVertex}"/>: parallel edges between the same endpoints
    /// (same direction for directed graphs) become one edge whose weight is folded with <paramref name="combine"/>;
    /// loops are folded into one loop. The default combiner is the minimum (right for shortest paths); use
    /// <see cref="SumWeights"/> for capacities.
    /// </summary>
    public Graph<TVertex> ToGraph(Func<Rational, Rational, Rational>? combine = null)
    {
        combine ??= MinWeight;
        var weights = new Dictionary<(TVertex, TVertex), Rational>();
        var order = new List<(TVertex, TVertex)>();
        foreach (var e in Edges)
        {
            var key = (e.Source, e.Target);
            if (!IsDirected && !weights.ContainsKey(key) && weights.ContainsKey((e.Target, e.Source)))
            {
                key = (e.Target, e.Source);
            }

            if (weights.TryGetValue(key, out var w))
            {
                weights[key] = combine(w, e.Weight);
            }
            else { weights[key] = e.Weight; order.Add(key); }
        }
        var graph = new Graph<TVertex>(IsDirected);
        foreach (var v in Vertices)
        {
            graph.AddVertex(v);
        }

        foreach (var key in order)
        {
            graph.AddEdge(key.Item1, key.Item2, weights[key]);
        }

        Steps.Add($"Collapse {EdgeCount} edges into {order.Count} edges of a simple graph", rule: "parallel edges combined");
        return graph;
    }

    /// <summary>The multigraph with the vertices and edges of a simple graph (every edge becomes one edge, in the order of <see cref="Graph{TVertex}.Edges"/>).</summary>
    public static Multigraph<TVertex> FromGraph(Graph<TVertex> graph)
    {
        var m = new Multigraph<TVertex>(graph.IsDirected);
        foreach (var v in graph.Vertices)
        {
            m.AddVertex(v);
        }

        foreach (var e in graph.Edges)
        {
            m.AddEdge(e.Source, e.Target, e.Weight);
        }

        return m;
    }

    /// <summary>Combiner for <see cref="ToGraph"/>: the smaller weight (cheapest parallel edge).</summary>
    public static Rational MinWeight(Rational a, Rational b) => a <= b ? a : b;

    /// <summary>Combiner for <see cref="ToGraph"/>: the larger weight.</summary>
    public static Rational MaxWeight(Rational a, Rational b) => a >= b ? a : b;

    /// <summary>Combiner for <see cref="ToGraph"/>: the sum (parallel capacities add up).</summary>
    public static Rational SumWeights(Rational a, Rational b) => a + b;

    private Dictionary<TVertex, int> VertexIndex()
    {
        var index = new Dictionary<TVertex, int>();
        foreach (var v in Vertices)
        {
            index[v] = index.Count;
        }

        return index;
    }
}
