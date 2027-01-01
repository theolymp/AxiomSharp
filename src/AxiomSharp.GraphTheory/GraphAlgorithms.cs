using System.Runtime.InteropServices;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.GraphTheory;

/// <summary>
/// Graph algorithms: shortest paths (Dijkstra, Bellman&#8211;Ford, Floyd&#8211;Warshall), traversal (BFS, DFS),
/// minimum spanning trees (Kruskal, Prim), topological order, strongly connected components, cut vertices,
/// bridges, Euler tours and Hamilton paths, colourings, bipartite matchings, planarity and maximum flows.
/// </summary>
public static partial class GraphAlgorithms
{
    /// <summary>
    /// The finite sentinel $2^{31} - 1$ that the shortest-path algorithms store as the distance of unreachable
    /// vertices. Use <see cref="PathResult{TVertex}.IsReachable(TVertex)"/> to tell unreachable vertices apart.
    /// </summary>
    public static Rational Infinity { get; } = new(int.MaxValue);

    /// <summary>
    /// Result of a shortest path computation
    /// </summary>
    /// <param name="Distances">Shortest distance from the source to every vertex (<c>int.MaxValue</c> marks unreachable vertices).</param>
    /// <param name="Predecessors">Predecessor of every vertex on a shortest path (<c>default</c> for the source and unreachable vertices).</param>
    /// <param name="HasNegativeCycle"><c>true</c> if a negative cycle is reachable from the source (Bellman&#8211;Ford only).</param>
    /// <param name="Source">The start vertex (<c>default</c> if the result was created without one).</param>
    /// <param name="Reached">The vertices reachable from the source (<c>null</c>: decided by the sentinel distance).</param>
    public partial record PathResult<TVertex>(
        Dictionary<TVertex, Rational> Distances,
        Dictionary<TVertex, TVertex?> Predecessors,
        bool HasNegativeCycle = false,
        TVertex? Source = default,
        HashSet<TVertex>? Reached = null) where TVertex : IEquatable<TVertex>
    {
        /// <summary>Whether a path from the source to <paramref name="vertex"/> exists.</summary>
        public bool IsReachable(TVertex vertex) =>
            Reached?.Contains(vertex) ?? (Distances.TryGetValue(vertex, out var d) && d != Infinity);

        /// <summary>
        /// The shortest distance from the source to <paramref name="vertex"/>, or <c>null</c> if the vertex is unreachable
        /// (unlike <see cref="Distances"/>, no sentinel value; also correct for a genuine distance of $2^{31} - 1$).
        /// </summary>
        public Rational? DistanceTo(TVertex vertex) => IsReachable(vertex) ? Distances[vertex] : null;

        /// <summary>
        /// The vertices of a shortest path from the source to <paramref name="target"/> (both included), recovered by
        /// following <see cref="Predecessors"/>; <c>null</c> if the target is unreachable or a negative cycle was found.
        /// </summary>
        public List<TVertex>? PathTo(TVertex target)
        {
            if (HasNegativeCycle || Source is null || !IsReachable(target))
            {
                return null;
            }

            var path = new List<TVertex> { target };
            var v = target;
            while (!v.Equals(Source))
            {
                v = Predecessors[v]!;
                path.Add(v);
                if (path.Count > Distances.Count)
                {
                    return null; // defensive: no cycles in the predecessor graph
                }
            }
            path.Reverse();
            return path;
        }
    }

    /// <summary>
    /// Dijkstra's algorithm for shortest paths
    /// </summary>
    /// <remarks>
    /// Complexity $O((V + E)\log V)$ with a priority queue; requires non-negative weights. Unreachable vertices keep the sentinel distance <c>int.MaxValue</c>.
    /// </remarks>
    public static PathResult<TVertex> Dijkstra<TVertex>(
        Graph<TVertex> graph,
        TVertex source) where TVertex : IEquatable<TVertex>
    {
        int n = graph.VertexCount;
        var distances = new Dictionary<TVertex, Rational>(n);
        var predecessors = new Dictionary<TVertex, TVertex?>(n);
        var visited = new HashSet<TVertex>(n);
        // ordered by (distance, insertion order): vertices are never compared, so TVertex need not be IComparable.
        // Settled duplicates are skipped on dequeue (lazy deletion)
        var queue = new PriorityQueue<TVertex, (Rational Distance, int TieBreaker)>(n);
        var tieBreaker = 0;
        var labelled = new HashSet<TVertex>(n) { source };   // vertices with a finite tentative distance (no sentinel test)

        // Initialize distances
        foreach (var vertex in graph.Vertices)
        {
            distances[vertex] = vertex.Equals(source) ? Rational.Zero : new Rational(int.MaxValue);
            predecessors[vertex] = default;
        }

        queue.Enqueue(source, (Rational.Zero, tieBreaker++));

        while (queue.Count > 0)
        {
            var currentVertex = queue.Dequeue();

            if (visited.Contains(currentVertex))
            {
                continue;
            }

            visited.Add(currentVertex);

            using var section = Steps.IsRecording ? Steps.Section($"Settle {currentVertex} (distance {distances[currentVertex]})") : null;
            foreach (var edge in graph.Incident(currentVertex))
            {
                if (edge.Weight < Rational.Zero)
                {
                    throw new InvalidOperationException("Dijkstra's algorithm doesn't work with negative weights");
                }

                var altDistance = distances[currentVertex] + edge.Weight;

                if (labelled.Add(edge.Target) || altDistance < distances[edge.Target])
                {
                    distances[edge.Target] = altDistance;
                    predecessors[edge.Target] = currentVertex;
                    queue.Enqueue(edge.Target, (altDistance, tieBreaker++));
                    if (Steps.IsRecording)
                    {
                        Steps.AddFormula($"Relax {currentVertex} to {edge.Target}",
                            $@"d({edge.Target}) = d({currentVertex}) + w = {LatexFormatter.Format(altDistance)}", rule: "relaxation");
                    }
                }
            }
        }

        return new PathResult<TVertex>(distances, predecessors, false, source, visited);
    }

    /// <summary>
    /// Bellman-Ford algorithm for shortest paths (handles negative weights)
    /// </summary>
    /// <remarks>
    /// Complexity $O(V \cdot E)$. Unreachable vertices keep the sentinel distance <c>int.MaxValue</c>.
    /// An undirected edge is relaxed in both directions, so a negative undirected edge is a negative cycle.
    /// One <see cref="Steps"/> section is recorded per pass.
    /// </remarks>
    public static PathResult<TVertex> BellmanFord<TVertex>(
        Graph<TVertex> graph,
        TVertex source) where TVertex : IEquatable<TVertex>
    {
        var distances = new Dictionary<TVertex, Rational>();
        var predecessors = new Dictionary<TVertex, TVertex?>();
        var infinity = Infinity;
        var labelled = new HashSet<TVertex> { source };   // vertices with a finite tentative distance (no sentinel test)

        // Initialize distances
        foreach (var vertex in graph.Vertices)
        {
            distances[vertex] = vertex.Equals(source) ? Rational.Zero : infinity;
            predecessors[vertex] = default;
        }

        // Every arc once: for undirected graphs the adjacency lists hold both orientations
        var arcs = graph.Vertices.SelectMany(graph.GetEdges).ToList();

        // Relax edges V-1 times (stop early when a pass changes nothing)
        var vertexCount = graph.VertexCount;
        for (int i = 0; i < vertexCount - 1; i++)
        {
            bool changed = false;
            using var section = Steps.Section($"Pass {i + 1}");
            foreach (var edge in arcs)
            {
                if (labelled.Contains(edge.Source))
                {
                    var altDistance = distances[edge.Source] + edge.Weight;
                    if (labelled.Add(edge.Target) || altDistance < distances[edge.Target])
                    {
                        distances[edge.Target] = altDistance;
                        predecessors[edge.Target] = edge.Source;
                        changed = true;
                        if (Steps.IsRecording)
                        {
                            Steps.AddFormula($"Relax {edge.Source} to {edge.Target}",
                                $@"d({edge.Target}) = d({edge.Source}) + w = {LatexFormatter.Format(altDistance)}", rule: "relaxation");
                        }
                    }
                }
            }
            if (!changed)
            {
                break;
            }
        }

        // Check for negative cycles
        bool hasNegativeCycle = false;
        foreach (var edge in arcs)
        {
            if (labelled.Contains(edge.Source) && distances[edge.Source] + edge.Weight < distances[edge.Target])
            {
                hasNegativeCycle = true;
                break;
            }
        }
        if (hasNegativeCycle)
        {
            Steps.Add("A further pass still shortens a path: a negative cycle is reachable", rule: "negative cycle test");
        }

        var reached = new HashSet<TVertex>(BreadthFirstSearch(graph, source));
        return new PathResult<TVertex>(distances, predecessors, hasNegativeCycle, source, reached);
    }

    /// <summary>
    /// Floyd-Warshall algorithm for all-pairs shortest paths, with the sentinel <see cref="Infinity"/> for unreachable pairs.
    /// </summary>
    /// <remarks>
    /// Complexity $O(V^3)$; entry $(i,j)$ follows the order of <see cref="Graph{TVertex}.Vertices"/>; unreachable pairs hold
    /// the sentinel <see cref="Infinity"/>, which cannot be told apart from a genuine distance $2^{31} - 1$; use
    /// <see cref="AllPairsShortestPaths{TVertex}(Graph{TVertex})"/> (<c>null</c> for unreachable pairs) instead.
    /// Undirected edges are used in both directions. A negative diagonal entry $d_{ii} &lt; 0$ means that
    /// vertex $i$ lies on a negative cycle.
    /// </remarks>
    public static Rational[,] FloydWarshall<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var nullable = AllPairsShortestPaths(graph);
        int n = nullable.GetLength(0);
        var distances = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                distances[i, j] = nullable[i, j] ?? Infinity;
            }
        }

        return distances;
    }

    /// <summary>
    /// All-pairs shortest path lengths by the Floyd–Warshall algorithm; <c>null</c> marks a pair $(i, j)$ without a
    /// path from vertex $i$ to vertex $j$ (no sentinel value).
    /// </summary>
    /// <remarks>
    /// With $d^{(0)}_{ij}$ the weight of the edge $i \to j$ ($0$ on the diagonal, undefined without an edge), the
    /// recursion $d^{(k)}_{ij} = \min\bigl(d^{(k-1)}_{ij},\ d^{(k-1)}_{ik} + d^{(k-1)}_{kj}\bigr)$ allows vertex $k$ as an
    /// intermediate vertex; a sum with an undefined term is undefined. Complexity $O(V^3)$; indices follow the
    /// order of <see cref="Graph{TVertex}.Vertices"/>; undirected edges are used in both directions. A negative diagonal
    /// entry $d_{ii} &lt; 0$ means that vertex $i$ lies on a negative cycle.
    /// </remarks>
    public static Rational?[,] AllPairsShortestPaths<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var vertices = graph.Vertices.ToList();
        var n = vertices.Count;
        var distances = new Rational?[n, n];
        for (int i = 0; i < n; i++)
        {
            distances[i, i] = Rational.Zero;
        }

        var index = new Dictionary<TVertex, int>();
        for (int v = 0; v < n; v++)
        {
            index[vertices[v]] = v;
        }

        foreach (var edge in vertices.SelectMany(graph.GetEdges))
        {
            var i = index[edge.Source];
            var j = index[edge.Target];
            if (distances[i, j] is not { } current || edge.Weight < current)
            {
                distances[i, j] = edge.Weight;
            }
        }

        for (int k = 0; k < n; k++)
        {
            using var section = Steps.Section($"Allow {vertices[k]} as intermediate vertex");
            for (int i = 0; i < n; i++)
            {
                if (distances[i, k] is not { } dik)
                {
                    continue;
                }

                for (int j = 0; j < n; j++)
                {
                    if (distances[k, j] is not { } dkj)
                    {
                        continue;
                    }

                    var altDistance = dik + dkj;
                    if (distances[i, j] is not { } dij || altDistance < dij)
                    {
                        distances[i, j] = altDistance;
                        if (Steps.IsRecording)
                        {
                            Steps.AddFormula($"Shorten {vertices[i]} to {vertices[j]} via {vertices[k]}",
                                $@"d = {LatexFormatter.Format(altDistance)}", rule: "Floyd-Warshall update");
                        }
                    }
                }
            }
        }

        return distances;
    }

    /// <summary>
    /// Breadth-first search
    /// </summary>
    public static List<TVertex> BreadthFirstSearch<TVertex>(
        Graph<TVertex> graph,
        TVertex start) where TVertex : IEquatable<TVertex>
    {
        var visited = new HashSet<TVertex>();
        var result = new List<TVertex>();
        var queue = new Queue<TVertex>();

        queue.Enqueue(start);
        visited.Add(start);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            result.Add(current);

            foreach (var edge in graph.Incident(current))
            {
                if (!visited.Contains(edge.Target))
                {
                    visited.Add(edge.Target);
                    queue.Enqueue(edge.Target);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Depth-first search (preorder of an iterative search, so deep graphs cannot overflow the call stack)
    /// </summary>
    public static List<TVertex> DepthFirstSearch<TVertex>(
        Graph<TVertex> graph,
        TVertex start) where TVertex : IEquatable<TVertex>
    {
        var visited = new HashSet<TVertex>();
        var result = new List<TVertex>();
        var stack = new Stack<IEnumerator<Graph<TVertex>.Edge<TVertex>>>();

        visited.Add(start);
        result.Add(start);
        stack.Push(graph.GetEdges(start).GetEnumerator());
        while (stack.Count > 0)
        {
            var next = stack.Peek();
            if (!next.MoveNext()) { stack.Pop(); continue; }
            var w = next.Current.Target;
            if (visited.Add(w))
            {
                result.Add(w);
                stack.Push(graph.GetEdges(w).GetEnumerator());
            }
        }

        return result;
    }

    /// <summary>
    /// Reachability matrix (transitive closure): entry $(i, j)$ is <c>true</c> iff a path from vertex $i$ to vertex
    /// $j$ exists (every vertex reaches itself); indices follow <see cref="Graph{TVertex}.Vertices"/>.
    /// </summary>
    /// <remarks>One breadth-first search per vertex, $O(V(V + E))$.</remarks>
    public static bool[,] TransitiveClosure<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var vertices = graph.Vertices.ToList();
        var index = new Dictionary<TVertex, int>();
        for (int i = 0; i < vertices.Count; i++)
        {
            index[vertices[i]] = i;
        }

        var reach = new bool[vertices.Count, vertices.Count];
        for (int i = 0; i < vertices.Count; i++)
        {
            foreach (var w in BreadthFirstSearch(graph, vertices[i]))
            {
                reach[i, index[w]] = true;
            }
        }

        return reach;
    }

    /// <summary>
    /// Kruskal's algorithm for minimum spanning tree
    /// </summary>
    /// <remarks>
    /// Sorts the edges by weight and joins components with union-find: $O(E \log E)$. Directed edges are treated as undirected.
    /// </remarks>
    public static List<Graph<TVertex>.Edge<TVertex>> KruskalMST<TVertex>(
        Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var mst = new List<Graph<TVertex>.Edge<TVertex>>(Math.Max(graph.VertexCount - 1, 0));
        var edges = graph.Edges.ToArray();
        var index = new Dictionary<TVertex, int>(graph.VertexCount);
        foreach (var vertex in graph.Vertices)
        {
            index[vertex] = index.Count;
        }

        var from = new int[edges.Length];
        var to = new int[edges.Length];
        var order = new int[edges.Length];
        for (int i = 0; i < edges.Length; i++)
        {
            from[i] = index[edges[i].Source];
            to[i] = index[edges[i].Target];
            order[i] = i;
        }
        // by weight, ties in the original edge order (the same order as a stable sort)
        Array.Sort(order, (a, b) =>
        {
            int c = edges[a].Weight.CompareTo(edges[b].Weight);
            return c != 0 ? c : a.CompareTo(b);
        });

        // disjoint sets over vertex numbers: union by rank, path halving
        var parent = new int[index.Count];
        var rank = new byte[index.Count];
        for (int i = 0; i < parent.Length; i++)
        {
            parent[i] = i;
        }

        int Find(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }
            return x;
        }

        foreach (var e in order)
        {
            int rootSource = Find(from[e]);
            int rootTarget = Find(to[e]);
            if (rootSource == rootTarget)
            {
                continue;
            }

            mst.Add(edges[e]);
            if (rank[rootSource] < rank[rootTarget])
            {
                parent[rootSource] = rootTarget;
            }
            else if (rank[rootSource] > rank[rootTarget])
            {
                parent[rootTarget] = rootSource;
            }
            else { parent[rootTarget] = rootSource; rank[rootSource]++; }

            if (mst.Count == graph.VertexCount - 1)
            {
                break;
            }
        }

        return mst;
    }

    /// <summary>
    /// Prim's algorithm for minimum spanning tree
    /// </summary>
    /// <remarks>
    /// Grows a tree from <paramref name="start"/> with a priority queue: $O(E \log V)$. Only the component of <paramref name="start"/> is spanned.
    /// </remarks>
    public static List<Graph<TVertex>.Edge<TVertex>> PrimMST<TVertex>(
        Graph<TVertex> graph,
        TVertex start) where TVertex : IEquatable<TVertex>
    {
        int n = graph.VertexCount;
        var mst = new List<Graph<TVertex>.Edge<TVertex>>(Math.Max(n - 1, 0));
        var visited = new HashSet<TVertex>(n);
        // ties in the order in which the edges were met
        var minHeap = new PriorityQueue<Graph<TVertex>.Edge<TVertex>, (Rational Weight, int TieBreaker)>(n);
        var tieBreaker = 0;

        visited.Add(start);

        // Add all edges from start vertex
        foreach (var edge in graph.Incident(start))
        {
            minHeap.Enqueue(edge, (edge.Weight, tieBreaker++));
        }

        while (minHeap.Count > 0 && mst.Count < graph.VertexCount - 1)
        {
            var edge = minHeap.Dequeue();

            if (!visited.Contains(edge.Target))
            {
                visited.Add(edge.Target);
                mst.Add(edge);

                // Add all edges from newly visited vertex
                foreach (var nextEdge in graph.Incident(edge.Target))
                {
                    if (!visited.Contains(nextEdge.Target))
                    {
                        minHeap.Enqueue(nextEdge, (nextEdge.Weight, tieBreaker++));
                    }
                }
            }
        }

        return mst;
    }

    /// <summary>
    /// Topological sort for directed acyclic graphs
    /// </summary>
    /// <remarks>
    /// Kahn's algorithm, $O(V + E)$. Requires a directed graph (<see cref="Graph{TVertex}.GetInDegree(TVertex)"/> throws otherwise). Returns <c>null</c> if the graph contains a cycle.
    /// </remarks>
    public static List<TVertex>? TopologicalSort<TVertex>(
        Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var inDegree = new Dictionary<TVertex, int>();
        var result = new List<TVertex>();
        var queue = new Queue<TVertex>();

        // Calculate in-degrees
        foreach (var vertex in graph.Vertices)
        {
            inDegree[vertex] = graph.GetInDegree(vertex);
            if (inDegree[vertex] == 0)
            {
                queue.Enqueue(vertex);
            }
        }

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            result.Add(current);

            foreach (var edge in graph.GetEdges(current))
            {
                inDegree[edge.Target]--;
                if (inDegree[edge.Target] == 0)
                {
                    queue.Enqueue(edge.Target);
                }
            }
        }

        // If all vertices are included, we have a valid topological order
        return result.Count == graph.VertexCount ? result : null;
    }

    /// <summary>
    /// Find strongly connected components using Kosaraju's algorithm
    /// </summary>
    /// <remarks>
    /// A depth-first search yields the finishing order, a second search on the reversed graph in decreasing finishing
    /// order collects one component per tree, $O(V + E)$. Both searches are iterative.
    /// </remarks>
    public static List<List<TVertex>> StronglyConnectedComponents<TVertex>(
        Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var components = new List<List<TVertex>>();
        int n = graph.VertexCount;
        var visited = new HashSet<TVertex>(n);
        var finished = new Stack<TVertex>(n);

        // First DFS: push every vertex when it is finished
        // one stack for all roots; its enumerators are structs and advance in place
        var open = new List<(TVertex Vertex, HashSet<Graph<TVertex>.Edge<TVertex>>.Enumerator Next)>();
        foreach (var root in graph.Vertices)
        {
            if (!visited.Add(root))
            {
                continue;
            }

            open.Add((root, graph.Incident(root).GetEnumerator()));
            while (open.Count > 0)
            {
                ref var top = ref CollectionsMarshal.AsSpan(open)[^1];
                if (!top.Next.MoveNext())
                {
                    finished.Push(top.Vertex);
                    open.RemoveAt(open.Count - 1);
                    continue;
                }

                var w = top.Next.Current.Target;
                if (visited.Add(w))
                {
                    open.Add((w, graph.Incident(w).GetEnumerator()));      // after the last use of top
                }
            }
        }

        // Transpose graph: predecessor lists, in the order of the edges
        var predecessors = new Dictionary<TVertex, List<TVertex>>(n);
        foreach (var vertex in graph.Vertices)
        {
            predecessors[vertex] = [];
        }

        foreach (var edge in graph.Edges)
        {
            predecessors[edge.Target].Add(edge.Source);
        }

        // Second search on the transpose in decreasing finishing time
        visited.Clear();
        while (finished.Count > 0)
        {
            var vertex = finished.Pop();
            if (!visited.Add(vertex))
            {
                continue;
            }

            var component = new List<TVertex>();
            var stack = new Stack<TVertex>();
            stack.Push(vertex);
            while (stack.Count > 0)
            {
                var u = stack.Pop();
                component.Add(u);
                foreach (var w in predecessors[u])
                {
                    if (visited.Add(w))
                    {
                        stack.Push(w);
                    }
                }
            }
            components.Add(component);
        }

        return components;
    }

    /// <summary>
    /// Find articulation points (cut vertices)
    /// </summary>
    /// <remarks>
    /// Lowpoint algorithm, $O(V + E)$, with an iterative depth-first search.
    /// The DFS root is tracked explicitly, so value-type vertices such as <see cref="int"/> work, including the value <c>default(TVertex)</c>.
    /// </remarks>
    public static HashSet<TVertex> FindArticulationPoints<TVertex>(
        Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var articulationPoints = new HashSet<TVertex>();
        Lowpoint(graph, (u, v, isRoot, rootChildren, low, disc) =>
        {
            if ((isRoot && rootChildren > 1) || (!isRoot && low[v] >= disc[u]))
            {
                articulationPoints.Add(u);
            }
        }, null);
        return articulationPoints;
    }

    /// <summary>
    /// Find bridges (cut edges)
    /// </summary>
    /// <remarks>
    /// Lowpoint algorithm, $O(V + E)$, with an iterative depth-first search; the DFS root is tracked explicitly.
    /// </remarks>
    public static List<Graph<TVertex>.Edge<TVertex>> FindBridges<TVertex>(
        Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var bridges = new List<Graph<TVertex>.Edge<TVertex>>();
        Lowpoint(graph, null, (edge, low, disc) =>
        {
            if (low[edge.Target] > disc[edge.Source])
            {
                bridges.Add(edge);
            }
        });
        return bridges;
    }

    /// <summary>
    /// Iterative depth-first search computing discovery times and lowpoints. <paramref name="onChildFinished"/> is
    /// called for every tree edge (u, v) once v is finished (with whether u is the root and the root's child count so
    /// far); <paramref name="onTreeEdgeFinished"/> receives the tree edge itself.
    /// </summary>
    private static void Lowpoint<TVertex>(
        Graph<TVertex> graph,
        Action<TVertex, TVertex, bool, int, Dictionary<TVertex, int>, Dictionary<TVertex, int>>? onChildFinished,
        Action<Graph<TVertex>.Edge<TVertex>, Dictionary<TVertex, int>, Dictionary<TVertex, int>>? onTreeEdgeFinished)
        where TVertex : IEquatable<TVertex>
    {
        var discovery = new Dictionary<TVertex, int>();
        var low = new Dictionary<TVertex, int>();
        var time = 0;

        foreach (var root in graph.Vertices)
        {
            if (discovery.ContainsKey(root))
            {
                continue;
            }

            int rootChildren = 0;
            discovery[root] = low[root] = ++time;
            // Frame: vertex, its tree edge from the parent (null for the root), neighbour enumerator
            var stack = new Stack<(TVertex Vertex, Graph<TVertex>.Edge<TVertex>? TreeEdge, IEnumerator<Graph<TVertex>.Edge<TVertex>> Next)>();
            stack.Push((root, null, graph.GetEdges(root).GetEnumerator()));
            while (stack.Count > 0)
            {
                var (u, treeEdge, next) = stack.Peek();
                if (next.MoveNext())
                {
                    var edge = next.Current;
                    var v = edge.Target;
                    if (!discovery.ContainsKey(v))
                    {
                        discovery[v] = low[v] = ++time;
                        stack.Push((v, edge, graph.GetEdges(v).GetEnumerator()));
                    }
                    else if (treeEdge is null || !v.Equals(treeEdge.Source))
                    {
                        low[u] = Math.Min(low[u], discovery[v]);
                    }
                    continue;
                }

                stack.Pop();
                if (treeEdge is null)
                {
                    continue;
                }

                var parent = treeEdge.Source;
                low[parent] = Math.Min(low[parent], low[u]);
                bool parentIsRoot = stack.Count == 1; // the root frame is the bottom of the stack
                if (parentIsRoot)
                {
                    rootChildren++;
                }

                onChildFinished?.Invoke(parent, u, parentIsRoot, rootChildren, low, discovery);
                onTreeEdgeFinished?.Invoke(treeEdge, low, discovery);
            }
        }
    }

    /// <summary>
    /// Check if an Eulerian path exists
    /// </summary>
    /// <remarks>
    /// Undirected: all edges lie in one component and at most two vertices have odd degree. Directed: all arcs lie
    /// in one weakly connected component, every vertex has in-degree equal to out-degree except at most one start
    /// vertex (out = in + 1) and one end vertex (in = out + 1). Isolated vertices are ignored.
    /// </remarks>
    public static bool HasEulerianPath<TVertex>(
        Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        if (!EdgesInOneComponent(graph))
        {
            return false;
        }

        if (!graph.IsDirected)
        {
            var oddDegreeCount = graph.Vertices.Count(v => graph.GetDegree(v) % 2 == 1);
            return oddDegreeCount == 0 || oddDegreeCount == 2;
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
    /// Check if an Eulerian circuit exists
    /// </summary>
    /// <remarks>
    /// Undirected: all edges lie in one component and every degree is even. Directed: all arcs lie in one weakly
    /// connected component and in-degree equals out-degree at every vertex. Isolated vertices are ignored.
    /// </remarks>
    public static bool HasEulerianCircuit<TVertex>(
        Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        if (!EdgesInOneComponent(graph))
        {
            return false;
        }

        return graph.IsDirected
            ? graph.Vertices.All(v => graph.GetOutDegree(v) == graph.GetInDegree(v))
            : graph.Vertices.All(v => graph.GetDegree(v) % 2 == 0);
    }

    /// <summary>Result of a maximum-flow computation.</summary>
    /// <param name="Value">The value of a maximum flow, equal to the capacity of a minimum cut.</param>
    /// <param name="Flow">The flow on every arc with positive flow, keyed by (tail, head).</param>
    /// <param name="MinCut">Vertices reachable from the source in the final residual graph (the source side of a minimum cut).</param>
    public partial record FlowResult<TVertex>(
        Rational Value,
        Dictionary<(TVertex From, TVertex To), Rational> Flow,
        HashSet<TVertex> MinCut) where TVertex : IEquatable<TVertex>;

    /// <summary>
    /// Maximum flow by the Edmonds-Karp method: repeatedly augment along a shortest (fewest arcs) path of the
    /// residual graph; the edge weights are the capacities (non-negative). Undirected edges carry capacity in both
    /// directions. At most $O(VE)$ augmentations; one <see cref="Steps"/> section is recorded per augmentation.
    /// By the max-flow min-cut theorem the value equals the capacity of the cut returned in <see cref="FlowResult{TVertex}.MinCut"/>.
    /// </summary>
    public static FlowResult<TVertex> MaxFlow<TVertex>(
        Graph<TVertex> graph, TVertex source, TVertex sink) where TVertex : IEquatable<TVertex>
    {
        if (source.Equals(sink))
        {
            throw new ArgumentException("Source and sink must differ");
        }

        // Arcs are numbered in order of creation (an edge's arc, then its reverse arc with capacity 0 unless it exists);
        // the residual graph is searched on int indices with reused buffers. Exact Rational residuals.
        var verts = graph.Vertices.ToArray();
        int n = verts.Length;
        var vindex = new Dictionary<TVertex, int>(n);
        for (int i = 0; i < n; i++)
        {
            vindex[verts[i]] = i;
        }

        var arcOf = new Dictionary<(int, int), int>();
        var arcFrom = new List<int>();
        var arcTo = new List<int>();
        var residual = new List<Rational>();
        var capacity = new List<Rational>();
        var adjacency = new List<int>[n];
        for (int i = 0; i < n; i++)
        {
            adjacency[i] = [];
        }

        int Arc(int u, int v)
        {
            if (arcOf.TryGetValue((u, v), out var id))
            {
                return id;
            }

            id = arcFrom.Count;
            arcOf[(u, v)] = id;
            arcFrom.Add(u); arcTo.Add(v);
            residual.Add(Rational.Zero);
            adjacency[u].Add(id);
            return id;
        }

        foreach (var e in verts.SelectMany(graph.GetEdges))
        {
            if (e.Weight < Rational.Zero)
            {
                throw new ArgumentException("Capacities must not be negative");
            }

            int u = vindex[e.Source], v = vindex[e.Target];
            int forward = Arc(u, v);
            residual[forward] += e.Weight;
            Arc(v, u);
        }
        capacity.AddRange(residual);
        int src = vindex[source], snk = vindex[sink];

        var total = Rational.Zero;
        int round = 0;
        var parentArc = new int[n];
        var seen = new bool[n];
        var queue = new int[n];
        while (true)
        {
            // Breadth-first search for a shortest augmenting path
            Array.Clear(seen);
            int head = 0, tail = 0;
            queue[tail++] = src;
            seen[src] = true;
            while (head < tail && !seen[snk])
            {
                int u = queue[head++];
                foreach (var a in adjacency[u])
                {
                    int w = arcTo[a];
                    if (!seen[w] && residual[a].IsPositive)
                    {
                        seen[w] = true;
                        parentArc[w] = a;
                        queue[tail++] = w;
                    }
                }
            }

            if (!seen[snk])
            {
                var flow = new Dictionary<(TVertex, TVertex), Rational>();
                for (int a = 0; a < arcFrom.Count; a++)
                {
                    var f = capacity[a] - residual[a];
                    if (f.IsPositive)
                    {
                        flow[(verts[arcFrom[a]], verts[arcTo[a]])] = f;
                    }
                }
                // The cancelling arcs of opposite flow cancel out
                foreach (var arc in flow.Keys.ToList())
                {
                    var back = (arc.Item2, arc.Item1);
                    if (flow.TryGetValue(arc, out var fw) && flow.TryGetValue(back, out var bw))
                    {
                        var net = fw - bw;
                        flow.Remove(arc); flow.Remove(back);
                        if (net.IsPositive)
                        {
                            flow[arc] = net;
                        }
                        else if (net.IsNegative)
                        {
                            flow[back] = -net;
                        }
                    }
                }
                Steps.AddFormula("No augmenting path remains", $@"|f| = {LatexFormatter.Format(total)}", rule: "max-flow min-cut theorem");
                var cut = new HashSet<TVertex>();
                for (int i = 0; i < tail; i++)
                {
                    cut.Add(verts[queue[i]]);
                }

                return new FlowResult<TVertex>(total, flow, cut);
            }

            // Bottleneck capacity along the path, then augment
            var bottleneck = (Rational?)null;
            for (int v = snk; v != src; v = arcFrom[parentArc[v]])
            {
                var r = residual[parentArc[v]];
                if (bottleneck is null || r < bottleneck.Value)
                {
                    bottleneck = r;
                }
            }
            for (int v = snk; v != src; v = arcFrom[parentArc[v]])
            {
                int a = parentArc[v];
                residual[a] -= bottleneck!.Value;
                residual[arcOf[(arcTo[a], arcFrom[a])]] += bottleneck.Value;
            }
            total += bottleneck!.Value;
            round++;
            if (Steps.IsRecording)
            {
                using (Steps.Section($"Augmentation {round}"))
                {
                    var path = new List<TVertex>();
                    for (int v = snk; ; v = arcFrom[parentArc[v]])
                    {
                        path.Add(verts[v]); if (v == src)
                        {
                            break;
                        }
                    }
                    path.Reverse();
                    Steps.AddFormula($"Path {string.Join(" - ", path)}", $@"\delta = {LatexFormatter.Format(bottleneck.Value)}, \; |f| = {LatexFormatter.Format(total)}", rule: "augmenting path");
                }
            }
        }
    }

    /// <summary>True if all vertices of non-zero degree lie in one (weakly) connected component.</summary>
    private static bool EdgesInOneComponent<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var active = graph.Vertices.Where(v => graph.GetDegree(v) > 0).ToList();
        if (active.Count == 0)
        {
            return true;
        }

        var seen = new HashSet<TVertex> { active[0] };
        var stack = new Stack<TVertex>();
        stack.Push(active[0]);
        while (stack.Count > 0)
        {
            foreach (var w in graph.GetNeighbors(stack.Pop()))
            {
                if (seen.Add(w))
                {
                    stack.Push(w);
                }
            }
        }
        return active.All(seen.Contains);
    }
}
