using System.Runtime.InteropServices;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory;

/// <summary>
/// Graph representation $G = (V, E)$ as an adjacency list with exact <see cref="Rational"/> edge weights.
/// Supports directed and undirected graphs.
/// </summary>
public class Graph<TVertex> where TVertex : IEquatable<TVertex>
{
    private readonly Dictionary<TVertex, HashSet<Edge<TVertex>>> _adjacencyList;
    private readonly bool _isDirected;
    private static readonly HashSet<Edge<TVertex>> s_noEdges = [];     // never written
    // O(1) lookup of the stored edge per ordered pair (the graph is simple) and, for directed graphs, the in-degree per vertex
    private readonly Dictionary<(TVertex, TVertex), Edge<TVertex>> _edgeIndex = new();
    private readonly Dictionary<TVertex, int> _inDegree = new();

    /// <summary>
    /// Edge representation with optional weight
    /// </summary>
    /// <param name="Source">Source vertex (tail) of the edge.</param>
    /// <param name="Target">Target vertex (head) of the edge.</param>
    /// <param name="Weight">Edge weight $w(e)$; <c>AddEdge</c> uses 1 when no weight is given.</param>
    public record Edge<T>(T Source, T Target, Rational Weight = default) where T : IEquatable<T>
    {
        /// <summary>Returns the edge with source and target swapped and the same weight.</summary>
        public Edge<T> Reverse() => new(Target, Source, Weight);
    }

    /// <summary>
    /// Creates a new graph
    /// </summary>
    public Graph(bool isDirected = false)
    {
        _adjacencyList = new Dictionary<TVertex, HashSet<Edge<TVertex>>>();
        _isDirected = isDirected;
    }

    /// <summary>Undirected graph from edges with weights, e.g. <c>Graph&lt;string&gt;.Undirected(("A", "B", 4), ("B", "C", 1))</c>; weights default to 1 in the other overload.</summary>
    public static Graph<TVertex> Undirected(params (TVertex From, TVertex To, Rational Weight)[] edges) => Build(false, edges);

    /// <summary>Undirected graph from unweighted edges (weight 1), e.g. <c>Graph&lt;int&gt;.Undirected((1, 2), (2, 3))</c>.</summary>
    public static Graph<TVertex> Undirected(params (TVertex From, TVertex To)[] edges) => Build(false, edges.Select(e => (e.From, e.To, Rational.One)));

    /// <summary>Directed graph from edges with weights, see <see cref="Undirected(ValueTuple{TVertex, TVertex, Rational}[])"/>.</summary>
    public static Graph<TVertex> Directed(params (TVertex From, TVertex To, Rational Weight)[] edges) => Build(true, edges);

    /// <summary>Directed graph from unweighted edges (weight 1).</summary>
    public static Graph<TVertex> Directed(params (TVertex From, TVertex To)[] edges) => Build(true, edges.Select(e => (e.From, e.To, Rational.One)));

    private static Graph<TVertex> Build(bool directed, IEnumerable<(TVertex From, TVertex To, Rational Weight)> edges)
    {
        var g = new Graph<TVertex>(directed);
        foreach (var (from, to, weight) in edges)
        {
            g.AddEdge(from, to, weight);
        }

        return g;
    }

    /// <summary>Whether the edges are directed arcs.</summary>
    public bool IsDirected => _isDirected;

    /// <summary>
    /// Number of vertices in the graph
    /// </summary>
    public int VertexCount => _adjacencyList.Count;

    /// <summary>
    /// Number of edges in the graph (an undirected edge and a loop count once)
    /// </summary>
    public int EdgeCount
    {
        get
        {
            var count = _adjacencyList.Values.Sum(edges => edges.Count);
            if (_isDirected)
            {
                return count;
            }
            // An undirected edge {u, v} with u != v is stored twice, a loop {u, u} once
            var loops = _adjacencyList.Values.Sum(edges => edges.Count(e => e.Source.Equals(e.Target)));
            return (count - loops) / 2 + loops;
        }
    }

    /// <summary>
    /// Gets all vertices in the graph
    /// </summary>
    public IEnumerable<TVertex> Vertices => _adjacencyList.Keys;

    /// <summary>
    /// Gets all edges in the graph
    /// </summary>
    public IEnumerable<Edge<TVertex>> Edges
    {
        get
        {
            // The arcs are distinct already. An undirected edge is stored at both ends: it is listed at the end
            // that comes first and skipped at the other one (a loop is stored once).
            int arcs = 0;
            foreach (var incident in _adjacencyList.Values)
            {
                arcs += incident.Count;
            }

            var edges = new List<Edge<TVertex>>(_isDirected ? arcs : (arcs + 1) / 2);
            var listed = _isDirected ? null : new HashSet<TVertex>(_adjacencyList.Count);
            foreach (var (vertex, incident) in _adjacencyList)
            {
                foreach (var edge in incident)
                {
                    if (listed is null || !listed.Contains(edge.Target))
                    {
                        edges.Add(edge);
                    }
                }
                listed?.Add(vertex);
            }
            return edges;
        }
    }

    /// <summary>
    /// Adds a vertex to the graph
    /// </summary>
    public void AddVertex(TVertex vertex)
    {
        if (!_adjacencyList.ContainsKey(vertex))
        {
            _adjacencyList[vertex] = new HashSet<Edge<TVertex>>();
        }
    }

    /// <summary>
    /// Adds an edge to the graph, or replaces the weight of an existing edge between the same vertices
    /// </summary>
    /// <remarks>
    /// The graph is simple: there is at most one edge (one arc per direction for directed graphs) between two
    /// vertices, so adding it again with another weight overwrites the weight instead of creating a parallel edge.
    /// Loops $\{v, v\}$ are allowed and contribute $2$ to the degree of $v$ in undirected graphs.
    /// </remarks>
    /// <param name="source">Start vertex.</param>
    /// <param name="target">End vertex.</param>
    /// <param name="weight">Edge weight; omitted means $1$ (an explicit $0$ stays $0$).</param>
    public void AddEdge(TVertex source, TVertex target, Rational? weight = null)
    {
        Rational w = weight ?? Rational.One;

        var outgoing = GetOrAddAdjacency(source);
        var incoming = GetOrAddAdjacency(target);

        // Simple graph: an existing edge between the same endpoints is replaced. Its in-degree contribution
        // stays, so only a new directed edge increments the in-degree counter.
        if (_edgeIndex.Remove((source, target), out var old))
        {
            outgoing.Remove(old);
            if (!_isDirected && _edgeIndex.Remove((target, source), out var oldBack))
            {
                incoming.Remove(oldBack);
            }
        }
        else if (_isDirected)
        {
            _inDegree[target] = _inDegree.GetValueOrDefault(target) + 1;
        }

        var edge = new Edge<TVertex>(source, target, w);
        outgoing.Add(edge);
        _edgeIndex[(source, target)] = edge;

        if (!_isDirected)
        {
            var reverseEdge = edge.Reverse();
            incoming.Add(reverseEdge);
            _edgeIndex[(target, source)] = reverseEdge;
        }
    }

    private HashSet<Edge<TVertex>> GetOrAddAdjacency(TVertex vertex)
    {
        ref var set = ref CollectionsMarshal.GetValueRefOrAddDefault(_adjacencyList, vertex, out _);
        return set ??= new HashSet<Edge<TVertex>>();
    }

    /// <summary>
    /// Removes a vertex and all its incident edges
    /// </summary>
    public bool RemoveVertex(TVertex vertex)
    {
        if (!_adjacencyList.ContainsKey(vertex))
        {
            return false;
        }

        // Remove all edges pointing to this vertex
        foreach (var v in _adjacencyList.Keys)
        {
            _adjacencyList[v].RemoveWhere(e =>
            {
                if (!e.Target.Equals(vertex))
                {
                    return false;
                }

                _edgeIndex.Remove((e.Source, e.Target));
                return true;
            });
        }

        // The remaining edges of the vertex leave it: they are gone with it
        foreach (var e in _adjacencyList[vertex])
        {
            _edgeIndex.Remove((e.Source, e.Target));
            if (_isDirected)
            {
                _inDegree[e.Target]--;
            }
        }
        _inDegree.Remove(vertex);

        // Remove the vertex itself
        _adjacencyList.Remove(vertex);
        return true;
    }

    /// <summary>
    /// Removes an edge from the graph
    /// </summary>
    public bool RemoveEdge(TVertex source, TVertex target)
    {
        if (!_adjacencyList.ContainsKey(source))
        {
            return false;
        }

        var removed = false;
        if (_edgeIndex.Remove((source, target), out var edge))
        {
            _adjacencyList[source].Remove(edge);
            if (_isDirected)
            {
                _inDegree[target]--;
            }

            removed = true;
        }

        if (!_isDirected && _adjacencyList.ContainsKey(target) && _edgeIndex.Remove((target, source), out var back))
        {
            _adjacencyList[target].Remove(back);
        }

        return removed;
    }

    /// <summary>
    /// Checks if an edge exists
    /// </summary>
    public bool HasEdge(TVertex source, TVertex target)
    {
        return _edgeIndex.ContainsKey((source, target));
    }

    /// <summary>
    /// Gets the degree of a vertex
    /// </summary>
    public int GetDegree(TVertex vertex)
    {
        if (!_adjacencyList.ContainsKey(vertex))
        {
            return 0;
        }

        if (_isDirected)
        {
            // For directed graphs, return total degree (in + out)
            var outDegree = _adjacencyList[vertex].Count;
            var inDegree = _inDegree.GetValueOrDefault(vertex);
            return outDegree + inDegree;
        }
        else
        {
            // A loop {v, v} is stored once but counts twice (handshake lemma)
            return _adjacencyList[vertex].Count + _adjacencyList[vertex].Count(e => e.Target.Equals(vertex));
        }
    }

    /// <summary>
    /// Gets the in-degree of a vertex (directed graphs only)
    /// </summary>
    public int GetInDegree(TVertex vertex)
    {
        if (!_isDirected)
        {
            throw new InvalidOperationException("In-degree is only defined for directed graphs");
        }

        return _inDegree.GetValueOrDefault(vertex);
    }

    /// <summary>
    /// Gets the out-degree of a vertex (directed graphs only)
    /// </summary>
    public int GetOutDegree(TVertex vertex)
    {
        if (!_isDirected)
        {
            throw new InvalidOperationException("Out-degree is only defined for directed graphs");
        }

        return _adjacencyList.ContainsKey(vertex) ? _adjacencyList[vertex].Count : 0;
    }

    /// <summary>
    /// Gets neighbors of a vertex
    /// </summary>
    public IEnumerable<TVertex> GetNeighbors(TVertex vertex)
    {
        if (!_adjacencyList.ContainsKey(vertex))
        {
            return Enumerable.Empty<TVertex>();
        }

        var neighbors = new HashSet<TVertex>();

        // Outgoing edges
        foreach (var edge in _adjacencyList[vertex])
        {
            neighbors.Add(edge.Target);
        }

        // For undirected graphs, neighbors are bidirectional
        // For directed graphs, also include incoming edges
        if (_isDirected)
        {
            foreach (var v in _adjacencyList.Keys)
            {
                foreach (var edge in _adjacencyList[v])
                {
                    if (edge.Target.Equals(vertex))
                    {
                        neighbors.Add(v);
                    }
                }
            }
        }

        return neighbors;
    }

    // the set behind GetEdges for the algorithms: its enumerator is a struct, so walking it allocates nothing
    internal HashSet<Edge<TVertex>> Incident(TVertex vertex) => _adjacencyList.TryGetValue(vertex, out var edges) ? edges : s_noEdges;

    /// <summary>
    /// Gets edges from a vertex
    /// </summary>
    public IEnumerable<Edge<TVertex>> GetEdges(TVertex vertex)
    {
        return _adjacencyList.ContainsKey(vertex)
            ? _adjacencyList[vertex]
            : Enumerable.Empty<Edge<TVertex>>();
    }

    /// <summary>
    /// The edge from <paramref name="source"/> to <paramref name="target"/> with its weight, or <c>null</c> if there is none.
    /// In an undirected graph the order of the two vertices does not matter.
    /// </summary>
    public Edge<TVertex>? GetEdge(TVertex source, TVertex target) => GetEdges(source).FirstOrDefault(e => e.Target.Equals(target));

    /// <summary>
    /// Creates the adjacency matrix representation
    /// </summary>
    public Rational[,] GetAdjacencyMatrix()
    {
        var vertices = Vertices.ToList();
        var n = vertices.Count;
        var matrix = new Rational[n, n];

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                matrix[i, j] = Rational.Zero;
            }
        }

        for (int i = 0; i < n; i++)
        {
            var vertex = vertices[i];
            if (_adjacencyList.ContainsKey(vertex))
            {
                foreach (var edge in _adjacencyList[vertex])
                {
                    var j = vertices.IndexOf(edge.Target);
                    if (j >= 0)
                    {
                        matrix[i, j] = edge.Weight;
                    }
                }
            }
        }

        return matrix;
    }

    /// <summary>
    /// Creates the incidence matrix representation
    /// </summary>
    public Rational[,] GetIncidenceMatrix()
    {
        var vertices = Vertices.ToList();
        var edges = Edges.ToList();
        var n = vertices.Count;
        var m = edges.Count;
        var matrix = new Rational[n, m];

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < m; j++)
            {
                var vertex = vertices[i];
                var edge = edges[j];

                if (_isDirected)
                {
                    if (edge.Source.Equals(vertex))
                    {
                        matrix[i, j] = Rational.One;
                    }
                    else if (edge.Target.Equals(vertex))
                    {
                        matrix[i, j] = new Rational(-1);
                    }
                    else
                    {
                        matrix[i, j] = Rational.Zero;
                    }
                }
                else
                {
                    if (edge.Source.Equals(vertex) || edge.Target.Equals(vertex))
                    {
                        matrix[i, j] = Rational.One;
                    }
                    else
                    {
                        matrix[i, j] = Rational.Zero;
                    }
                }
            }
        }

        return matrix;
    }

    /// <summary>
    /// Checks if the graph is connected (or strongly connected for directed graphs)
    /// </summary>
    public bool IsConnected()
    {
        if (VertexCount == 0)
        {
            return true;
        }

        var visited = new HashSet<TVertex>();
        var start = Vertices.First();

        // For undirected graphs, simple DFS
        if (!_isDirected)
        {
            DFS(start, visited);
            return visited.Count == VertexCount;
        }
        else
        {
            // For directed graphs, check strong connectivity
            // Need to reach all vertices from any vertex and vice versa
            DFS(start, visited);
            if (visited.Count != VertexCount)
            {
                return false;
            }

            // Check reverse reachability
            var reverseGraph = GetReverseGraph();
            visited.Clear();
            reverseGraph.DFS(start, visited);
            return visited.Count == VertexCount;
        }
    }

    /// <summary>
    /// Reachability helper (iterative, so deep graphs cannot overflow the call stack)
    /// </summary>
    private void DFS(TVertex vertex, HashSet<TVertex> visited)
    {
        var stack = new Stack<TVertex>();
        visited.Add(vertex);
        stack.Push(vertex);
        while (stack.Count > 0)
        {
            var u = stack.Pop();
            if (!_adjacencyList.TryGetValue(u, out var edges))
            {
                continue;
            }

            foreach (var edge in edges)
            {
                if (visited.Add(edge.Target))
                {
                    stack.Push(edge.Target);
                }
            }
        }
    }

    /// <summary>
    /// Creates a reverse graph (for directed graphs)
    /// </summary>
    private Graph<TVertex> GetReverseGraph()
    {
        var reverse = new Graph<TVertex>(true);

        foreach (var vertex in Vertices)
        {
            reverse.AddVertex(vertex);
        }

        foreach (var edge in Edges)
        {
            reverse.AddEdge(edge.Target, edge.Source, edge.Weight);
        }

        return reverse;
    }

    /// <summary>
    /// Checks if the graph is a tree
    /// </summary>
    public bool IsTree()
    {
        // A tree is a connected acyclic graph with n-1 edges
        if (_isDirected)
        {
            return false; // Trees are typically undirected
        }

        if (EdgeCount != VertexCount - 1)
        {
            return false;
        }

        return IsConnected() && !HasCycle();
    }

    /// <summary>
    /// Checks if the graph has a cycle (a directed cycle for directed graphs; a loop is a cycle)
    /// </summary>
    /// <remarks>
    /// Iterative depth-first search, $O(V + E)$: a directed graph has a cycle iff the search meets an arc back to a
    /// vertex on the current search path; an undirected graph iff it meets an already visited vertex other than the
    /// tree parent.
    /// </remarks>
    public bool HasCycle()
    {
        // 0 = unvisited, 1 = on the current path, 2 = finished
        var state = new Dictionary<TVertex, int>();
        var parent = new Dictionary<TVertex, TVertex>();

        foreach (var root in Vertices)
        {
            if (state.ContainsKey(root))
            {
                continue;
            }

            var stack = new Stack<(TVertex Vertex, IEnumerator<Edge<TVertex>> Next)>();
            state[root] = 1;
            stack.Push((root, _adjacencyList[root].GetEnumerator()));
            while (stack.Count > 0)
            {
                var (u, next) = stack.Peek();
                if (!next.MoveNext())
                {
                    state[u] = 2;
                    stack.Pop();
                    continue;
                }
                var w = next.Current.Target;
                if (!state.TryGetValue(w, out var sw))
                {
                    state[w] = 1;
                    parent[w] = u;
                    stack.Push((w, _adjacencyList[w].GetEnumerator()));
                }
                else if (_isDirected)
                {
                    if (sw == 1)
                    {
                        return true;
                    }
                }
                else
                {
                    // Undirected: any visited vertex other than the tree parent closes a cycle (a loop always does)
                    if (!w.Equals(u) && parent.TryGetValue(u, out var pu) && pu.Equals(w))
                    {
                        continue;
                    }

                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Checks if the graph is bipartite
    /// </summary>
    public bool IsBipartite(out HashSet<TVertex>? partition1, out HashSet<TVertex>? partition2)
    {
        partition1 = new HashSet<TVertex>();
        partition2 = new HashSet<TVertex>();

        if (VertexCount == 0)
        {
            return true;
        }

        var color = new Dictionary<TVertex, int>();
        var queue = new Queue<TVertex>();

        foreach (var start in Vertices)
        {
            if (!color.ContainsKey(start))
            {
                queue.Enqueue(start);
                color[start] = 0;

                while (queue.Count > 0)
                {
                    var vertex = queue.Dequeue();
                    var currentColor = color[vertex];

                    if (currentColor == 0)
                    {
                        partition1.Add(vertex);
                    }
                    else
                    {
                        partition2.Add(vertex);
                    }

                    if (_adjacencyList.ContainsKey(vertex))
                    {
                        foreach (var edge in _adjacencyList[vertex])
                        {
                            if (!color.ContainsKey(edge.Target))
                            {
                                color[edge.Target] = 1 - currentColor;
                                queue.Enqueue(edge.Target);
                            }
                            else if (color[edge.Target] == currentColor)
                            {
                                partition1 = null;
                                partition2 = null;
                                return false;
                            }
                        }
                    }
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Checks if the graph is complete
    /// </summary>
    /// <remarks>
    /// Compares the edge count with $n(n-1)/2$ (undirected) or $n(n-1)$ (directed); assumes a simple graph without loops or parallel edges.
    /// </remarks>
    public bool IsComplete()
    {
        var n = VertexCount;

        if (_isDirected)
        {
            // Complete directed graph has n(n-1) edges
            return EdgeCount == n * (n - 1);
        }
        else
        {
            // Complete undirected graph has n(n-1)/2 edges
            return EdgeCount == n * (n - 1) / 2;
        }
    }

    /// <summary>
    /// Decides exactly whether the graph is planar, i.e. can be drawn in the plane without crossing edges
    /// (for directed graphs the underlying undirected graph is tested; loops are ignored).
    /// </summary>
    /// <remarks>
    /// Quick rejection by Euler's bound $m \le 3n - 6$ (and $m \le 2n - 4$ for bipartite graphs), then the graph is split
    /// into its biconnected components (a graph is planar iff every block is) and each block is embedded face by face
    /// with the path-addition method of <see cref="GraphAlgorithms.IsPlanar{TVertex}(Graph{TVertex})"/>. Polynomial,
    /// $O(n^2 m)$ in this implementation.
    /// </remarks>
    public bool IsPlanar() => GraphAlgorithms.IsPlanar(this);

    /// <summary>
    /// Gets the chromatic number $\chi(G)$: the least number of colours of a proper vertex colouring
    /// (adjacent vertices differ; for directed graphs the underlying undirected graph is coloured).
    /// </summary>
    /// <remarks>
    /// Exact (<see cref="GraphAlgorithms.OptimalColoring{TVertex}(Graph{TVertex})"/>): a greedy colouring gives an upper
    /// bound, then backtracking decides whether fewer colours suffice. The problem is NP-hard, so the running time is
    /// exponential in the worst case.
    /// </remarks>
    public int GetChromaticNumber() =>
        VertexCount == 0 ? 0 : GraphAlgorithms.OptimalColoring(this).Values.Max() + 1;

    /// <summary>
    /// Number of colours used by greedy colouring in vertex order: an upper bound for $\chi(G)$.
    /// </summary>
    public int GetGreedyColoringNumber()
    {
        if (VertexCount == 0)
        {
            return 0;
        }

        var colors = new Dictionary<TVertex, int>();

        foreach (var vertex in Vertices)
        {
            var usedColors = new HashSet<int>();
            foreach (var neighbor in GetNeighbors(vertex))
            {
                if (colors.TryGetValue(neighbor, out var c) && !neighbor.Equals(vertex))
                {
                    usedColors.Add(c);
                }
            }

            int color = 0;
            while (usedColors.Contains(color))
            {
                color++;
            }

            colors[vertex] = color;
        }

        return colors.Values.Max() + 1;
    }

    /// <summary>
    /// Creates a copy of the graph
    /// </summary>
    public Graph<TVertex> Clone()
    {
        var clone = new Graph<TVertex>(_isDirected);

        foreach (var vertex in Vertices)
        {
            clone.AddVertex(vertex);
        }

        foreach (var edge in Edges)
        {
            clone.AddEdge(edge.Source, edge.Target, edge.Weight);
        }

        return clone;
    }
}
