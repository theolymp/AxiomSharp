using AxiomSharp.Core.Expressions;

namespace AxiomSharp.GraphTheory;

public static partial class GraphAlgorithms
{
    // ------------------------------------------------------------------ Euler tours

    /// <summary>
    /// An Eulerian circuit: a closed walk that uses every edge exactly once, as the sequence of visited vertices
    /// (first and last vertex coincide); <c>null</c> if none exists (see <see cref="HasEulerianCircuit{TVertex}"/>).
    /// </summary>
    /// <remarks>
    /// Hierholzer's algorithm, $O(V + E)$: walk along unused edges until the walk returns to a vertex without unused
    /// edges, then splice in further closed walks from vertices of the tour that still have unused edges. Iterative.
    /// A graph without edges yields the one-vertex walk (or an empty list for the empty graph).
    /// </remarks>
    public static List<TVertex>? FindEulerianCircuit<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        if (!HasEulerianCircuit(graph))
        {
            return null;
        }

        var start = graph.Vertices.Where(v => graph.GetEdges(v).Any()).Take(1).ToList();
        if (start.Count == 0)
        {
            return graph.Vertices.Take(1).ToList();
        }

        return Hierholzer(graph, start[0]);
    }

    /// <summary>
    /// An Eulerian path (trail): a walk that uses every edge exactly once, as the sequence of visited vertices;
    /// <c>null</c> if none exists (see <see cref="HasEulerianPath{TVertex}"/>).
    /// </summary>
    /// <remarks>
    /// Hierholzer's algorithm started at a vertex of odd degree (undirected) or at the vertex with
    /// $\deg^+(v) = \deg^-(v) + 1$ (directed), if there is one; otherwise the result is an Eulerian circuit.
    /// </remarks>
    public static List<TVertex>? FindEulerianPath<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        if (!HasEulerianPath(graph))
        {
            return null;
        }

        var withEdges = graph.Vertices.Where(v => graph.GetEdges(v).Any()).ToList();
        if (withEdges.Count == 0)
        {
            return graph.Vertices.Take(1).ToList();
        }

        var start = graph.IsDirected
            ? graph.Vertices.Where(v => graph.GetOutDegree(v) == graph.GetInDegree(v) + 1).DefaultIfEmpty(withEdges[0]).First()
            : graph.Vertices.Where(v => graph.GetDegree(v) % 2 == 1).DefaultIfEmpty(withEdges[0]).First();
        return Hierholzer(graph, start);
    }

    private static List<TVertex> Hierholzer<TVertex>(Graph<TVertex> graph, TVertex start) where TVertex : IEquatable<TVertex>
    {
        // Every edge gets an id; undirected edges appear in the incidence lists of both endpoints
        var edges = graph.Edges.ToList();
        var incident = new Dictionary<TVertex, List<(TVertex Other, int Id)>>();
        foreach (var v in graph.Vertices)
        {
            incident[v] = [];
        }

        for (int id = 0; id < edges.Count; id++)
        {
            var e = edges[id];
            incident[e.Source].Add((e.Target, id));
            if (!graph.IsDirected && !e.Source.Equals(e.Target))
            {
                incident[e.Target].Add((e.Source, id));
            }
        }

        var used = new bool[edges.Count];
        var pointer = new Dictionary<TVertex, int>();
        foreach (var v in graph.Vertices)
        {
            pointer[v] = 0;
        }

        var stack = new Stack<TVertex>();
        var tour = new List<TVertex>();
        stack.Push(start);
        while (stack.Count > 0)
        {
            var v = stack.Peek();
            var list = incident[v];
            while (pointer[v] < list.Count && used[list[pointer[v]].Id])
            {
                pointer[v]++;
            }

            if (pointer[v] == list.Count)
            {
                tour.Add(stack.Pop());
                continue;
            }
            var (other, edgeId) = list[pointer[v]];
            used[edgeId] = true;
            stack.Push(other);
        }
        tour.Reverse();
        Steps.Add($"Euler tour by Hierholzer's algorithm: {string.Join(" - ", tour)}", rule: "Hierholzer");
        return tour;
    }

    // ------------------------------------------------------------------ Hamilton paths and cycles

    /// <summary>
    /// Check if a Hamiltonian path (a path visiting every vertex exactly once) exists; NP-complete.
    /// </summary>
    /// <remarks>Backtracking search, worst case $O(n!)$; see <see cref="FindHamiltonianPath{TVertex}"/>.</remarks>
    public static bool HasHamiltonianPath<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex> =>
        FindHamiltonianPath(graph) is not null;

    /// <summary>
    /// Check if a Hamiltonian cycle (a cycle through every vertex exactly once) exists; NP-complete.
    /// </summary>
    /// <remarks>Backtracking search, worst case $O(n!)$; see <see cref="FindHamiltonianCycle{TVertex}"/>.</remarks>
    public static bool HasHamiltonianCycle<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex> =>
        FindHamiltonianCycle(graph) is not null;

    /// <summary>
    /// A Hamiltonian path as the list of its vertices, or <c>null</c> if the graph has none (or no vertices).
    /// Directed graphs follow the arc directions.
    /// </summary>
    /// <remarks>
    /// Backtracking: extend the current path by an unvisited out-neighbour, undo the last vertex when it cannot be
    /// extended; every vertex is tried as start. Exponential in the worst case (the decision problem is NP-complete).
    /// </remarks>
    public static List<TVertex>? FindHamiltonianPath<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var (vertices, successors) = IndexedSuccessors(graph);
        int n = vertices.Count;
        if (n == 0)
        {
            return null;
        }

        var path = new List<int>(n);
        var onPath = new bool[n];

        bool Extend(int v)
        {
            if (path.Count == n)
            {
                return true;
            }

            foreach (var w in successors[v])
            {
                if (onPath[w])
                {
                    continue;
                }

                onPath[w] = true; path.Add(w);
                if (Extend(w))
                {
                    return true;
                }

                onPath[w] = false; path.RemoveAt(path.Count - 1);
            }
            return false;
        }

        for (int s = 0; s < n; s++)
        {
            path.Clear(); Array.Clear(onPath);
            onPath[s] = true; path.Add(s);
            if (Extend(s))
            {
                var result = path.Select(i => vertices[i]).ToList();
                Steps.Add($"Hamiltonian path found by backtracking: {string.Join(" - ", result)}", rule: "backtracking");
                return result;
            }
        }
        Steps.Add("Backtracking exhausted all start vertices: no Hamiltonian path", rule: "backtracking");
        return null;
    }

    /// <summary>
    /// A Hamiltonian cycle as the list of its vertices with the start vertex repeated at the end, or <c>null</c>
    /// if there is none. Undirected graphs need at least 3 vertices, directed graphs at least 2.
    /// </summary>
    /// <remarks>
    /// Backtracking from a fixed start vertex (every Hamiltonian cycle passes through it); an undirected graph with a
    /// vertex of degree below 2 is rejected at once. Exponential in the worst case.
    /// </remarks>
    public static List<TVertex>? FindHamiltonianCycle<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var (vertices, successors) = IndexedSuccessors(graph);
        int n = vertices.Count;
        if (n < (graph.IsDirected ? 2 : 3))
        {
            return null;
        }

        if (successors.Any(s => s.Length == 0) || (!graph.IsDirected && successors.Any(s => s.Length < 2)))
        {
            Steps.Add("A vertex has too few neighbours to lie on a cycle: no Hamiltonian cycle", rule: "degree condition");
            return null;
        }

        var path = new List<int>(n) { 0 };
        var onPath = new bool[n];
        onPath[0] = true;

        bool Extend(int v)
        {
            if (path.Count == n)
            {
                return successors[v].Contains(0);
            }

            foreach (var w in successors[v])
            {
                if (onPath[w])
                {
                    continue;
                }

                onPath[w] = true; path.Add(w);
                if (Extend(w))
                {
                    return true;
                }

                onPath[w] = false; path.RemoveAt(path.Count - 1);
            }
            return false;
        }

        if (!Extend(0))
        {
            Steps.Add("Backtracking exhausted all extensions: no Hamiltonian cycle", rule: "backtracking");
            return null;
        }
        var cycle = path.Select(i => vertices[i]).Append(vertices[0]).ToList();
        Steps.Add($"Hamiltonian cycle found by backtracking: {string.Join(" - ", cycle)}", rule: "backtracking");
        return cycle;
    }

    /// <summary>Vertex list and, per vertex index, the indices of its out-neighbours (loops dropped).</summary>
    private static (List<TVertex> Vertices, int[][] Successors) IndexedSuccessors<TVertex>(Graph<TVertex> graph)
        where TVertex : IEquatable<TVertex>
    {
        var vertices = graph.Vertices.ToList();
        var index = new Dictionary<TVertex, int>();
        for (int i = 0; i < vertices.Count; i++)
        {
            index[vertices[i]] = i;
        }

        var successors = vertices
            .Select(v => graph.GetEdges(v).Select(e => index[e.Target]).Where(w => !w.Equals(index[v])).Distinct().ToArray())
            .ToArray();
        return (vertices, successors);
    }

    // ------------------------------------------------------------------ colouring

    /// <summary>
    /// Greedy (sequential) vertex colouring: the vertices are coloured in the given order (default: the order of
    /// <see cref="Graph{TVertex}.Vertices"/>), each with the smallest colour $0, 1, 2, \dots$ not used by an already
    /// coloured neighbour. Uses at most $\Delta(G) + 1$ colours. Directed graphs are coloured as undirected graphs;
    /// loops are ignored.
    /// </summary>
    public static Dictionary<TVertex, int> GreedyColoring<TVertex>(Graph<TVertex> graph, IEnumerable<TVertex>? order = null)
        where TVertex : IEquatable<TVertex>
    {
        var colours = new Dictionary<TVertex, int>();
        foreach (var vertex in order ?? graph.Vertices)
        {
            var used = new HashSet<int>();
            foreach (var w in graph.GetNeighbors(vertex))
            {
                if (!w.Equals(vertex) && colours.TryGetValue(w, out var c))
                {
                    used.Add(c);
                }
            }

            int colour = 0;
            while (used.Contains(colour))
            {
                colour++;
            }

            colours[vertex] = colour;
        }
        if (colours.Count > 0)
        {
            Steps.Add($"Greedy colouring uses {colours.Values.Max() + 1} colours", rule: "greedy colouring");
        }

        return colours;
    }

    /// <summary>
    /// Welsh–Powell colouring: greedy colouring in order of non-increasing degree. If the degrees are
    /// $d_1 \ge d_2 \ge \dots \ge d_n$, at most $\max_i \min(d_i + 1, i)$ colours are used.
    /// </summary>
    public static Dictionary<TVertex, int> WelshPowellColoring<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex> =>
        GreedyColoring(graph, graph.Vertices.OrderByDescending(v => UndirectedDegree(graph, v)).ToList());

    /// <summary>
    /// A proper colouring with the least possible number of colours $\chi(G)$ (the chromatic number); colours are
    /// $0, \dots, \chi(G) - 1$. Directed graphs are coloured as undirected graphs; loops are ignored.
    /// </summary>
    /// <remarks>
    /// The Welsh–Powell colouring gives an upper bound $k$; backtracking (vertices by decreasing degree, a new colour is
    /// always the next unused one, which removes symmetric solutions) then searches a colouring with $k - 1$ colours,
    /// and so on, until no colouring with fewer colours exists. NP-hard, exponential in the worst case.
    /// </remarks>
    public static Dictionary<TVertex, int> OptimalColoring<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var best = WelshPowellColoring(graph);
        if (best.Count == 0)
        {
            return best;
        }

        var vertices = graph.Vertices.OrderByDescending(v => UndirectedDegree(graph, v)).ToList();
        var index = new Dictionary<TVertex, int>();
        for (int i = 0; i < vertices.Count; i++)
        {
            index[vertices[i]] = i;
        }

        var adjacent = vertices.Select(v => graph.GetNeighbors(v).Where(w => !w.Equals(v)).Select(w => index[w]).ToArray()).ToArray();
        var colour = new int[vertices.Count];

        bool Colour(int position, int used, int limit)
        {
            if (position == colour.Length)
            {
                return true;
            }

            for (int c = 0; c < Math.Min(used + 1, limit); c++)
            {
                bool clash = false;
                foreach (var w in adjacent[position])
                {
                    if (w < position && colour[w] == c) { clash = true; break; }
                }

                if (clash)
                {
                    continue;
                }

                colour[position] = c;
                if (Colour(position + 1, Math.Max(used, c + 1), limit))
                {
                    return true;
                }
            }
            return false;
        }

        int k = best.Values.Max() + 1;
        while (k > 1)
        {
            Array.Fill(colour, -1);
            if (!Colour(0, 0, k - 1))
            {
                Steps.Add($"Backtracking: no proper colouring with {k - 1} colours, so chi(G) = {k}", rule: "exact colouring");
                break;
            }
            k--;
            best = vertices.Select((v, i) => (v, colour[i])).ToDictionary(t => t.v, t => t.Item2);
            Steps.Add($"Backtracking found a proper colouring with {k} colours", rule: "exact colouring");
        }
        return best;
    }

    private static int UndirectedDegree<TVertex>(Graph<TVertex> graph, TVertex v) where TVertex : IEquatable<TVertex> =>
        graph.GetNeighbors(v).Count(w => !w.Equals(v));

    // ------------------------------------------------------------------ bipartite matching

    /// <summary>Result of a maximum bipartite matching.</summary>
    /// <param name="Pairs">The matching edges as (left vertex, right vertex).</param>
    /// <param name="VertexCover">A minimum vertex cover; by König's theorem it has exactly as many vertices as the matching has edges.</param>
    public partial record MatchingResult<TVertex>(List<(TVertex Left, TVertex Right)> Pairs, HashSet<TVertex> VertexCover)
        where TVertex : IEquatable<TVertex>
    {
        /// <summary>Number of matching edges $\nu(G)$.</summary>
        public int Size => Pairs.Count;
    }

    /// <summary>
    /// Maximum matching of a bipartite graph whose sides are found by 2-colouring
    /// (<see cref="Graph{TVertex}.IsBipartite"/>); throws <see cref="ArgumentException"/> if the graph is not bipartite.
    /// </summary>
    public static MatchingResult<TVertex> MaximumBipartiteMatching<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var undirected = graph.IsDirected ? Undirected(graph) : graph;
        if (!undirected.IsBipartite(out var left, out _))
        {
            throw new ArgumentException("The graph is not bipartite", nameof(graph));
        }

        return MaximumBipartiteMatching(undirected, left!);
    }

    /// <summary>
    /// Maximum matching of a bipartite graph with the given left side (all other vertices form the right side; every
    /// edge must join the two sides). Directed graphs are treated as undirected.
    /// </summary>
    /// <remarks>
    /// Augmenting-path method: for every left vertex a breadth-first search over alternating paths (non-matching edge
    /// left to right, matching edge right to left) looks for a free right vertex; flipping the path enlarges the matching
    /// by one (Berge: a matching is maximum iff no augmenting path exists). $O(V \cdot E)$.
    /// The minimum vertex cover follows from König's theorem: with $Z$ the vertices reachable from free left vertices by
    /// alternating paths, $C = (L \setminus Z) \cup (R \cap Z)$ and $\lvert C \rvert = \lvert M \rvert$.
    /// </remarks>
    public static MatchingResult<TVertex> MaximumBipartiteMatching<TVertex>(Graph<TVertex> graph, IEnumerable<TVertex> leftSide)
        where TVertex : IEquatable<TVertex>
    {
        var left = new HashSet<TVertex>(leftSide);
        var adjacency = new Dictionary<TVertex, List<TVertex>>();
        foreach (var u in left)
        {
            var list = new List<TVertex>();
            foreach (var w in graph.GetNeighbors(u))
            {
                if (left.Contains(w))
                {
                    throw new ArgumentException($"Edge {u} - {w} joins two left vertices", nameof(leftSide));
                }

                list.Add(w);
            }
            adjacency[u] = list;
        }

        var matchLeft = new Dictionary<TVertex, TVertex>();
        var matchRight = new Dictionary<TVertex, TVertex>();
        foreach (var u in left)
        {
            var cameFrom = new Dictionary<TVertex, TVertex>(); // right vertex -> left vertex it was reached from
            var queue = new Queue<TVertex>();
            queue.Enqueue(u);
            bool found = false;
            TVertex end = default!;
            while (queue.Count > 0 && !found)
            {
                var x = queue.Dequeue();
                foreach (var y in adjacency[x])
                {
                    if (cameFrom.ContainsKey(y))
                    {
                        continue;
                    }

                    cameFrom[y] = x;
                    if (!matchRight.TryGetValue(y, out var next)) { found = true; end = y; break; }
                    queue.Enqueue(next);
                }
            }
            if (!found)
            {
                continue;
            }

            // Flip the augmenting path from the free right vertex back to u
            var path = new List<TVertex>();
            var yy = end;
            while (true)
            {
                var xx = cameFrom[yy];
                bool hadMatch = matchLeft.TryGetValue(xx, out var previous);
                matchLeft[xx] = yy;
                matchRight[yy] = xx;
                path.Add(yy); path.Add(xx);
                if (!hadMatch)
                {
                    break;
                }

                yy = previous!;
            }
            if (Steps.IsRecording)
            {
                path.Reverse();
                Steps.Add($"Augmenting path {string.Join(" - ", path)}: matching size {matchLeft.Count}", rule: "augmenting path");
            }
        }

        // König: alternating reachability from the free left vertices
        var reachable = new HashSet<TVertex>();
        var work = new Queue<TVertex>();
        foreach (var u in left)
        {
            if (!matchLeft.ContainsKey(u)) { reachable.Add(u); work.Enqueue(u); }
        }

        while (work.Count > 0)
        {
            var x = work.Dequeue();
            foreach (var y in adjacency[x])
            {
                if (matchLeft.TryGetValue(x, out var mx) && mx.Equals(y))
                {
                    continue;
                }

                if (!reachable.Add(y))
                {
                    continue;
                }

                if (matchRight.TryGetValue(y, out var back) && reachable.Add(back))
                {
                    work.Enqueue(back);
                }
            }
        }
        var cover = new HashSet<TVertex>(left.Where(u => !reachable.Contains(u)));
        foreach (var y in matchRight.Keys)
        {
            if (reachable.Contains(y))
            {
                cover.Add(y);
            }
        }

        var pairs = matchLeft.Select(p => (p.Key, p.Value)).ToList();
        Steps.Add($"No augmenting path remains: maximum matching with {pairs.Count} edges, minimum vertex cover of the same size",
            rule: "König's theorem");
        return new MatchingResult<TVertex>(pairs, cover);
    }

    private static Graph<TVertex> Undirected<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var g = new Graph<TVertex>(isDirected: false);
        foreach (var v in graph.Vertices)
        {
            g.AddVertex(v);
        }

        foreach (var e in graph.Edges)
        {
            g.AddEdge(e.Source, e.Target, e.Weight);
        }

        return g;
    }

    // ------------------------------------------------------------------ planarity

    /// <summary>
    /// Decides exactly whether the graph is planar (for directed graphs the underlying undirected graph; loops and
    /// edge directions are ignored).
    /// </summary>
    /// <remarks>
    /// <list type="number">
    /// <item>Graphs with $n \le 4$ vertices are planar. Otherwise Euler's formula $n - m + f = 2$ gives the necessary
    /// conditions $m \le 3n - 6$ and, without triangles (e.g. bipartite), $m \le 2n - 4$.</item>
    /// <item>A graph is planar iff each of its blocks (biconnected components, found with the lowpoint function) is.</item>
    /// <item>Each block is embedded by path addition: start with a cycle $H$ (two faces). Repeatedly form the fragments of
    /// the block relative to $H$ (an edge not in $H$ joining two vertices of $H$, or a component of the rest together with
    /// its edges to $H$) and, for each, the faces containing all its attachment vertices. A fragment without such a face
    /// proves non-planarity; otherwise a fragment with only one admissible face (if any) is chosen, and a path through it
    /// between two attachment vertices is drawn into that face, splitting it in two. If all edges get embedded the
    /// block is planar. Choosing forced fragments first makes the procedure exact for biconnected graphs.</item>
    /// </list>
    /// </remarks>
    public static bool IsPlanar<TVertex>(Graph<TVertex> graph) where TVertex : IEquatable<TVertex>
    {
        var vertices = graph.Vertices.ToList();
        var index = new Dictionary<TVertex, int>();
        for (int i = 0; i < vertices.Count; i++)
        {
            index[vertices[i]] = i;
        }

        var sets = vertices.Select(_ => new HashSet<int>()).ToArray();
        foreach (var e in graph.Edges)
        {
            int a = index[e.Source], b = index[e.Target];
            if (a == b)
            {
                continue;
            }

            sets[a].Add(b); sets[b].Add(a);
        }
        var adj = sets.Select(s => s.ToArray()).ToArray();
        int n = vertices.Count, m = sets.Sum(s => s.Count) / 2;

        if (n <= 4)
        {
            Steps.Add("At most four vertices: planar", rule: "planarity");
            return true;
        }
        if (m > 3 * n - 6)
        {
            Steps.AddFormula("Euler's bound violated", $@"m = {m} > 3n - 6 = {3 * n - 6}", rule: "Euler's formula");
            return false;
        }
        if (IsBipartiteIndexed(adj) && m > 2 * n - 4)
        {
            Steps.AddFormula("Euler's bound for bipartite graphs violated", $@"m = {m} > 2n - 4 = {2 * n - 4}", rule: "Euler's formula");
            return false;
        }

        foreach (var block in Blocks(adj))
        {
            var blockVertices = block.SelectMany(e => new[] { e.U, e.V }).Distinct().ToList();
            int nb = blockVertices.Count, mb = block.Count;
            if (nb <= 4 || mb == nb)
            {
                continue; // small blocks and cycles are planar
            }

            if (mb > 3 * nb - 6)
            {
                Steps.AddFormula("A block violates Euler's bound", $@"m = {mb} > 3n - 6 = {3 * nb - 6}", rule: "Euler's formula");
                return false;
            }
            var local = new Dictionary<int, int>();
            for (int i = 0; i < nb; i++)
            {
                local[blockVertices[i]] = i;
            }

            var blockAdj = new List<int>[nb];
            for (int i = 0; i < nb; i++)
            {
                blockAdj[i] = [];
            }

            foreach (var (u, v) in block)
            {
                blockAdj[local[u]].Add(local[v]);
                blockAdj[local[v]].Add(local[u]);
            }
            if (!PlanarBiconnected(blockAdj, mb))
            {
                Steps.Add($"Block with {nb} vertices and {mb} edges has a fragment that fits into no face: not planar",
                    rule: "path addition");
                return false;
            }
        }
        Steps.Add("Every block was embedded without crossings: planar", rule: "path addition");
        return true;
    }

    private static bool IsBipartiteIndexed(int[][] adj)
    {
        var colour = new int[adj.Length];
        Array.Fill(colour, -1);
        var queue = new Queue<int>();
        for (int s = 0; s < adj.Length; s++)
        {
            if (colour[s] >= 0)
            {
                continue;
            }

            colour[s] = 0; queue.Enqueue(s);
            while (queue.Count > 0)
            {
                int u = queue.Dequeue();
                foreach (var w in adj[u])
                {
                    if (colour[w] < 0) { colour[w] = 1 - colour[u]; queue.Enqueue(w); }
                    else if (colour[w] == colour[u])
                    {
                        return false;
                    }
                }
            }
        }
        return true;
    }

    /// <summary>Edge sets of the biconnected components (iterative lowpoint search with an edge stack).</summary>
    private static List<List<(int U, int V)>> Blocks(int[][] adj)
    {
        int n = adj.Length;
        var disc = new int[n];
        var low = new int[n];
        var parent = new int[n];
        var next = new int[n];
        Array.Fill(disc, -1);
        var blocks = new List<List<(int, int)>>();
        var edgeStack = new Stack<(int, int)>();
        int time = 0;

        for (int r = 0; r < n; r++)
        {
            if (disc[r] >= 0)
            {
                continue;
            }

            disc[r] = low[r] = time++;
            parent[r] = -1;
            var stack = new Stack<int>();
            stack.Push(r);
            while (stack.Count > 0)
            {
                int v = stack.Peek();
                if (next[v] < adj[v].Length)
                {
                    int w = adj[v][next[v]++];
                    if (disc[w] < 0)
                    {
                        parent[w] = v;
                        disc[w] = low[w] = time++;
                        edgeStack.Push((v, w));
                        stack.Push(w);
                    }
                    else if (w != parent[v] && disc[w] < disc[v])
                    {
                        edgeStack.Push((v, w));
                        low[v] = Math.Min(low[v], disc[w]);
                    }
                    continue;
                }
                stack.Pop();
                int p = parent[v];
                if (p < 0)
                {
                    continue;
                }

                low[p] = Math.Min(low[p], low[v]);
                if (low[v] >= disc[p])
                {
                    var block = new List<(int, int)>();
                    while (true)
                    {
                        var e = edgeStack.Pop();
                        block.Add(e);
                        if (e == (p, v))
                        {
                            break;
                        }
                    }
                    blocks.Add(block);
                }
            }
        }
        return blocks;
    }

    /// <summary>Path-addition embedding of a biconnected graph; true iff it is planar.</summary>
    private static bool PlanarBiconnected(List<int>[] adj, int edgeCount, List<List<int>>? embedding = null)
    {
        int n = adj.Length;
        static long Key(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        // Initial cycle: the edge 0 - a closed by a shortest path from a back to 0 that avoids this edge
        int a0 = adj[0][0];
        var prev = new int[n];
        Array.Fill(prev, -2);
        prev[a0] = -1;
        var q = new Queue<int>();
        q.Enqueue(a0);
        while (q.Count > 0 && prev[0] == -2)
        {
            int u = q.Dequeue();
            foreach (var w in adj[u])
            {
                if (prev[w] != -2 || (u == a0 && w == 0))
                {
                    continue;
                }

                prev[w] = u;
                q.Enqueue(w);
            }
        }
        var cycle = new List<int>();
        for (int v = prev[0]; v != -1; v = prev[v])
        {
            cycle.Add(v); // ends with a0
        }

        cycle.Reverse();                                              // a0 ... (neighbour of 0)
        cycle.Insert(0, 0);

        var inH = new bool[n];
        var hEdges = new HashSet<long>();
        for (int i = 0; i < cycle.Count; i++)
        {
            inH[cycle[i]] = true;
            hEdges.Add(Key(cycle[i], cycle[(i + 1) % cycle.Count]));
        }
        // the two sides of the initial cycle run in opposite directions, and splitting a face keeps its direction
        var faces = new List<List<int>> { new(cycle), Enumerable.Reverse(cycle).ToList() };

        while (hEdges.Count < edgeCount)
        {
            // Fragments: attachment vertices plus a way to find a path through the fragment
            var fragments = new List<(HashSet<int> Attach, int ChordU, int ChordV, HashSet<int>? Component)>();
            for (int u = 0; u < n; u++)
            {
                if (!inH[u])
                {
                    continue;
                }

                foreach (var w in adj[u])
                {
                    if (w > u && inH[w] && !hEdges.Contains(Key(u, w)))
                    {
                        fragments.Add((new HashSet<int> { u, w }, u, w, null));
                    }
                }
            }
            var seen = new bool[n];
            for (int s = 0; s < n; s++)
            {
                if (inH[s] || seen[s])
                {
                    continue;
                }

                var component = new HashSet<int>();
                var attach = new HashSet<int>();
                var st = new Stack<int>();
                st.Push(s); seen[s] = true;
                while (st.Count > 0)
                {
                    int u = st.Pop();
                    component.Add(u);
                    foreach (var w in adj[u])
                    {
                        if (inH[w])
                        {
                            attach.Add(w);
                        }
                        else if (!seen[w]) { seen[w] = true; st.Push(w); }
                    }
                }
                fragments.Add((attach, -1, -1, component));
            }

            // Admissible faces per fragment
            var faceSets = faces.Select(f => new HashSet<int>(f)).ToList();
            int chosen = -1, chosenFace = -1, chosenCount = int.MaxValue;
            for (int i = 0; i < fragments.Count; i++)
            {
                int count = 0, first = -1;
                for (int f = 0; f < faces.Count; f++)
                {
                    if (!fragments[i].Attach.IsSubsetOf(faceSets[f]))
                    {
                        continue;
                    }

                    if (count++ == 0)
                    {
                        first = f;
                    }
                }
                if (count == 0)
                {
                    return false;
                }

                if (count < chosenCount) { chosen = i; chosenFace = first; chosenCount = count; }
                if (count == 1)
                {
                    break;
                }
            }

            // Path through the chosen fragment between two attachment vertices
            var frag = fragments[chosen];
            List<int> path;
            if (frag.Component is null)
            {
                path = [frag.ChordU, frag.ChordV];
            }
            else
            {
                int start = frag.Attach.First();
                var from = new Dictionary<int, int> { [start] = -1 };
                var bq = new Queue<int>();
                bq.Enqueue(start);
                int end = -1;
                while (bq.Count > 0 && end < 0)
                {
                    int u = bq.Dequeue();
                    foreach (var w in adj[u])
                    {
                        if (from.ContainsKey(w))
                        {
                            continue;
                        }

                        if (frag.Component.Contains(w)) { from[w] = u; bq.Enqueue(w); }
                        else if (u != start && inH[w] && w != start) { from[w] = u; end = w; break; }
                    }
                }
                path = [];
                for (int v = end; v != -1; v = from[v])
                {
                    path.Add(v);
                }

                path.Reverse();
            }

            // Split the face along the path a = path[0] ... b = path[^1]
            var face = faces[chosenFace];
            int ia = face.IndexOf(path[0]), ib = face.IndexOf(path[^1]);
            var interior = path.GetRange(1, path.Count - 2);
            var face1 = new List<int>();
            for (int k = ia; ; k = (k + 1) % face.Count)
            {
                face1.Add(face[k]); if (k == ib)
                {
                    break;
                }
            }
            for (int k = interior.Count - 1; k >= 0; k--)
            {
                face1.Add(interior[k]);
            }

            var face2 = new List<int>();
            for (int k = ib; ; k = (k + 1) % face.Count)
            {
                face2.Add(face[k]); if (k == ia)
                {
                    break;
                }
            }
            face2.AddRange(interior);
            faces[chosenFace] = face1;
            faces.Add(face2);

            for (int i = 0; i + 1 < path.Count; i++)
            {
                hEdges.Add(Key(path[i], path[i + 1]));
            }

            foreach (var v in path)
            {
                inH[v] = true;
            }
        }
        embedding?.AddRange(faces);
        return true;
    }
}
