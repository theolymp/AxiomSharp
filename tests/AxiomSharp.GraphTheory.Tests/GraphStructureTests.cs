using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.GraphTheory.Tests;

/// <summary>
/// Planarity, Euler tours, Hamilton paths, colourings, matchings, simple-graph semantics and deep graphs.
/// Expected values are classical facts about the named graphs or are derived by hand in the comments.
/// </summary>
public class GraphStructureTests
{
    private static Graph<int> Complete(int n)
    {
        var g = new Graph<int>();
        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                g.AddEdge(i, j);
            }
        }

        return g;
    }

    private static Graph<int> CompleteBipartite(int a, int b)
    {
        var g = new Graph<int>();
        for (int i = 0; i < a; i++)
        {
            for (int j = 0; j < b; j++)
            {
                g.AddEdge(i, a + j);
            }
        }

        return g;
    }

    private static Graph<int> Cycle(int n)
    {
        var g = new Graph<int>();
        for (int i = 0; i < n; i++)
        {
            g.AddEdge(i, (i + 1) % n);
        }

        return g;
    }

    /// <summary>Petersen graph: outer 5-cycle 0..4, spokes i - i+5, inner pentagram 5,7,9,6,8.</summary>
    private static Graph<int> Petersen()
    {
        var g = new Graph<int>();
        for (int i = 0; i < 5; i++)
        {
            g.AddEdge(i, (i + 1) % 5);
            g.AddEdge(i, i + 5);
            g.AddEdge(i + 5, (i + 2) % 5 + 5);
        }
        return g;
    }

    /// <summary>Cube graph Q3: vertices 0..7, edges between numbers differing in one bit.</summary>
    private static Graph<int> Cube()
    {
        var g = new Graph<int>();
        for (int v = 0; v < 8; v++)
        {
            for (int bit = 1; bit < 8; bit <<= 1)
            {
                if ((v ^ bit) > v)
                {
                    g.AddEdge(v, v ^ bit);
                }
            }
        }

        return g;
    }

    private static void AssertProperColouring(Graph<int> g, Dictionary<int, int> colouring)
    {
        Assert.Equal(g.VertexCount, colouring.Count);
        foreach (var e in g.Edges)
        {
            if (e.Source != e.Target)
            {
                Assert.NotEqual(colouring[e.Source], colouring[e.Target]);
            }
        }
    }

    // ---------------------------------------------------------------- planarity

    [Fact]
    public void Planarity_KuratowskiGraphsAreNotPlanar()
    {
        Assert.False(Complete(5).IsPlanar());          // m = 10 > 3n - 6 = 9
        Assert.False(CompleteBipartite(3, 3).IsPlanar()); // bipartite, m = 9 > 2n - 4 = 8
    }

    [Fact]
    public void Planarity_PetersenGraphIsNotPlanar()
    {
        // n = 10, m = 15 passes both Euler bounds (15 <= 24; not bipartite), so only the embedding test can reject it
        Assert.False(Petersen().IsPlanar());

        // Petersen minus a vertex (n = 9, m = 12) is a subdivision of K_{3,3}, still non-planar
        var g = Petersen();
        g.RemoveVertex(0);
        Assert.Equal(12, g.EdgeCount);
        Assert.False(g.IsPlanar());
    }

    [Fact]
    public void Planarity_SubdividedK33IsNotPlanar()
    {
        // Subdividing an edge of K_{3,3} creates odd cycles (not bipartite) with m = 10 <= 3n - 6 = 15
        var g = CompleteBipartite(3, 3);
        g.RemoveEdge(0, 3);
        g.AddEdge(0, 100);
        g.AddEdge(100, 3);
        Assert.False(g.IsBipartite(out _, out _));
        Assert.False(g.IsPlanar());
    }

    [Fact]
    public void Planarity_PlatonicAndOtherPlanarGraphs()
    {
        Assert.True(Complete(4).IsPlanar());
        Assert.True(Cube().IsPlanar());                  // bipartite with m = 12 = 2n - 4: extremal but planar

        // Octahedron K_{2,2,2}: n = 6, m = 12 = 3n - 6 (a maximal planar graph)
        var octahedron = Complete(6);
        octahedron.RemoveEdge(0, 1); octahedron.RemoveEdge(2, 3); octahedron.RemoveEdge(4, 5);
        Assert.Equal(12, octahedron.EdgeCount);
        Assert.True(octahedron.IsPlanar());

        // K5 minus one edge is planar
        var k5e = Complete(5);
        k5e.RemoveEdge(0, 1);
        Assert.True(k5e.IsPlanar());

        // Wheel W_8: hub 0 joined to the cycle 1..8
        var wheel = new Graph<int>();
        for (int i = 1; i <= 8; i++) { wheel.AddEdge(0, i); wheel.AddEdge(i, i % 8 + 1); }
        Assert.True(wheel.IsPlanar());

        // 5 x 5 grid
        var grid = new Graph<int>();
        for (int r = 0; r < 5; r++)
        {
            for (int c = 0; c < 5; c++)
            {
                if (c < 4)
                {
                    grid.AddEdge(5 * r + c, 5 * r + c + 1);
                }

                if (r < 4)
                {
                    grid.AddEdge(5 * r + c, 5 * (r + 1) + c);
                }
            }
        }

        Assert.True(grid.IsPlanar());
    }

    [Fact]
    public void Planarity_Icosahedron()
    {
        // Icosahedron: poles 0 and 11, upper ring 1..5, lower ring 6..10; n = 12, m = 30 = 3n - 6
        var g = new Graph<int>();
        for (int i = 0; i < 5; i++)
        {
            int u = 1 + i, un = 1 + (i + 1) % 5, l = 6 + i, ln = 6 + (i + 1) % 5;
            g.AddEdge(0, u); g.AddEdge(u, un);
            g.AddEdge(11, l); g.AddEdge(l, ln);
            g.AddEdge(u, l); g.AddEdge(un, l);
        }
        Assert.Equal(30, g.EdgeCount);
        Assert.True(g.IsPlanar());

        // One more edge exceeds 3n - 6
        g.AddEdge(0, 11);
        Assert.False(g.IsPlanar());
    }

    [Fact]
    public void Planarity_BlocksAreTestedSeparately()
    {
        // Two K4 sharing a cut vertex: planar
        var g = Complete(4);
        for (int i = 3; i < 7; i++)
        {
            for (int j = i + 1; j < 7; j++)
            {
                g.AddEdge(i, j);
            }
        }

        Assert.True(g.IsPlanar());

        // A Petersen graph hanging at a cut vertex off a long path: not planar
        var h = Petersen();
        for (int i = 0; i < 20; i++)
        {
            h.AddEdge(100 + i, i == 0 ? 0 : 100 + i - 1);
        }

        Assert.False(h.IsPlanar());
    }

    [Fact]
    public void Planarity_RandomStackedTriangulationsArePlanar()
    {
        // Inserting a new vertex into a triangular face and joining it to the three corners keeps a drawing
        // crossing-free, so these graphs are planar by construction (maximal: m = 3n - 6). Deleting edges keeps
        // planarity; relabelling the vertices randomly hides the construction order from the algorithm.
        var rng = new Random(7);
        for (int t = 0; t < 30; t++)
        {
            int n = rng.Next(6, 25);
            var faces = new List<(int, int, int)> { (0, 1, 2), (0, 1, 2) };
            var edges = new List<(int, int)> { (0, 1), (1, 2), (0, 2) };
            for (int v = 3; v < n; v++)
            {
                int f = rng.Next(faces.Count);
                var (a, b, c) = faces[f];
                faces[f] = (a, b, v); faces.Add((b, c, v)); faces.Add((a, c, v));
                edges.Add((a, v)); edges.Add((b, v)); edges.Add((c, v));
            }
            var label = Enumerable.Range(0, n).OrderBy(_ => rng.Next()).ToArray();
            var g = new Graph<int>();
            foreach (var (a, b) in edges)
            {
                if (rng.Next(4) > 0 || t % 3 == 0)
                {
                    g.AddEdge(label[a], label[b]);
                }
            }

            Assert.True(g.IsPlanar());
            if (t % 3 == 0)
            {
                Assert.Equal(3 * n - 6, g.EdgeCount);
                // Any additional edge violates m <= 3n - 6
                var (x, y) = Enumerable.Range(0, n).SelectMany(i => Enumerable.Range(0, n), (i, j) => (i, j))
                    .First(p => p.i != p.j && !g.HasEdge(p.i, p.j));
                g.AddEdge(x, y);
                Assert.False(g.IsPlanar());
            }
        }
    }

    [Fact]
    public void Planarity_K33SubdivisionInsideAPlanarGraph()
    {
        // A triangulated hexagon (planar) plus a K_{3,3} on six of its vertices realised by subdivided extra paths
        // through new vertices: contains a K_{3,3} subdivision, hence not planar, although m is small.
        var g = Cycle(6);
        int next = 100;
        foreach (var (a, b) in new[] { (0, 3), (1, 4), (2, 5) })
        {
            g.AddEdge(a, next); g.AddEdge(next, next + 1); g.AddEdge(next + 1, b);
            next += 2;
        }
        // C6 with the three long diagonals is K_{3,3} (sides {0,2,4} and {1,3,5}) subdivided
        Assert.True(g.EdgeCount <= 3 * g.VertexCount - 6);
        Assert.False(g.IsPlanar());
        // Two of the three diagonals alone can be drawn inside and outside the hexagon
        g.RemoveVertex(104); g.RemoveVertex(105);
        Assert.True(g.IsPlanar());
    }

    [Fact]
    public void Planarity_DirectedGraphsUseTheUnderlyingGraph()
    {
        var g = new Graph<int>(isDirected: true);
        for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 4; j++)
            {
                if (i != j)
                {
                    g.AddEdge(i, j);   // 12 arcs, underlying K4
                }
            }
        }

        Assert.True(g.IsPlanar());
    }

    // ---------------------------------------------------------------- Euler

    [Fact]
    public void EulerianCircuit_K5UsesEveryEdgeOnce()
    {
        var g = Complete(5); // all degrees 4 (even)
        var tour = GraphAlgorithms.FindEulerianCircuit(g)!;
        Assert.Equal(11, tour.Count);              // 10 edges, closed walk
        Assert.Equal(tour[0], tour[^1]);
        var used = new HashSet<(int, int)>();
        for (int i = 0; i + 1 < tour.Count; i++)
        {
            var (a, b) = (Math.Min(tour[i], tour[i + 1]), Math.Max(tour[i], tour[i + 1]));
            Assert.True(g.HasEdge(a, b));
            Assert.True(used.Add((a, b)));
        }
        Assert.Equal(10, used.Count);
    }

    [Fact]
    public void EulerianPath_HouseGraphStartsAtOddVertex()
    {
        // Square 1-2-3-4 with roof 3-5-4: degrees 2,2,3,3,2, so the trail runs between 3 and 4
        var g = new Graph<int>();
        g.AddEdge(1, 2); g.AddEdge(2, 3); g.AddEdge(3, 4); g.AddEdge(4, 1); g.AddEdge(3, 5); g.AddEdge(5, 4);
        Assert.Null(GraphAlgorithms.FindEulerianCircuit(g));
        var path = GraphAlgorithms.FindEulerianPath(g)!;
        Assert.Equal(7, path.Count);
        Assert.Contains(path[0], new[] { 3, 4 });
        Assert.Contains(path[^1], new[] { 3, 4 });
        Assert.NotEqual(path[0], path[^1]);
        var used = new HashSet<(int, int)>();
        for (int i = 0; i + 1 < path.Count; i++)
        {
            Assert.True(used.Add((Math.Min(path[i], path[i + 1]), Math.Max(path[i], path[i + 1]))));
        }
    }

    [Fact]
    public void EulerianPath_DirectedFollowsArcs()
    {
        // a->b->c->a plus c->d: out-in = +1 at c, -1 at d, so the trail runs from c to d
        var g = new Graph<string>(isDirected: true);
        g.AddEdge("a", "b"); g.AddEdge("b", "c"); g.AddEdge("c", "a"); g.AddEdge("c", "d");
        Assert.Equal(new[] { "c", "a", "b", "c", "d" }, GraphAlgorithms.FindEulerianPath(g));
        Assert.Null(GraphAlgorithms.FindEulerianPath(Complete(4))); // four odd vertices
    }

    // ---------------------------------------------------------------- Hamilton

    [Fact]
    public void Hamilton_PetersenHasPathButNoCycle()
    {
        var g = Petersen();
        var path = GraphAlgorithms.FindHamiltonianPath(g)!;
        Assert.Equal(10, path.Distinct().Count());
        for (int i = 0; i + 1 < path.Count; i++)
        {
            Assert.True(g.HasEdge(path[i], path[i + 1]));
        }

        Assert.False(GraphAlgorithms.HasHamiltonianCycle(g));
    }

    [Fact]
    public void Hamilton_CubeHasCycle()
    {
        var g = Cube();
        var cycle = GraphAlgorithms.FindHamiltonianCycle(g)!; // e.g. the Gray code 0,1,3,2,6,7,5,4
        Assert.Equal(9, cycle.Count);
        Assert.Equal(cycle[0], cycle[^1]);
        Assert.Equal(8, cycle.Take(8).Distinct().Count());
        for (int i = 0; i + 1 < cycle.Count; i++)
        {
            Assert.True(g.HasEdge(cycle[i], cycle[i + 1]));
        }
    }

    [Fact]
    public void Hamilton_UnbalancedBipartiteGraphs()
    {
        // A cycle in a bipartite graph alternates sides, so K_{2,3} has none; a path r l r l r exists
        var k23 = CompleteBipartite(2, 3);
        Assert.False(GraphAlgorithms.HasHamiltonianCycle(k23));
        Assert.True(GraphAlgorithms.HasHamiltonianPath(k23));
        // The star K_{1,3} has no Hamiltonian path (the centre would need three path neighbours)
        Assert.False(GraphAlgorithms.HasHamiltonianPath(CompleteBipartite(1, 3)));
    }

    [Fact]
    public void Hamilton_DirectedCycleRespectsDirections()
    {
        var g = new Graph<int>(isDirected: true);
        g.AddEdge(0, 1); g.AddEdge(1, 2); g.AddEdge(2, 0);
        Assert.Equal(new[] { 0, 1, 2, 0 }, GraphAlgorithms.FindHamiltonianCycle(g));
        g.RemoveEdge(2, 0);
        Assert.Null(GraphAlgorithms.FindHamiltonianCycle(g));
        Assert.Equal(new[] { 0, 1, 2 }, GraphAlgorithms.FindHamiltonianPath(g));
    }

    // ---------------------------------------------------------------- colouring

    [Fact]
    public void Colouring_ChromaticNumbersOfClassicalGraphs()
    {
        Assert.Equal(3, Petersen().GetChromaticNumber());  // contains a 5-cycle, and a 3-colouring exists
        Assert.Equal(3, Cycle(5).GetChromaticNumber());    // odd cycle
        Assert.Equal(2, Cycle(6).GetChromaticNumber());    // even cycle
        Assert.Equal(4, Complete(4).GetChromaticNumber()); // complete graph: chi(K_n) = n
        Assert.Equal(2, Cube().GetChromaticNumber());      // bipartite

        var optimal = GraphAlgorithms.OptimalColoring(Petersen());
        AssertProperColouring(Petersen(), optimal);
        Assert.Equal(3, optimal.Values.Distinct().Count());
    }

    [Fact]
    public void Colouring_GreedyDependsOnOrder()
    {
        // Crown graph: u_i adjacent to v_j for i != j (i, j = 0..3). In the order u0, v0, u1, v1, ... greedy colours
        // the pair (u_i, v_i) with colour i, so it needs 4 colours although the graph is bipartite (chi = 2).
        var g = new Graph<int>();
        for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 4; j++)
            {
                if (i != j)
                {
                    g.AddEdge(i, 10 + j);
                }
            }
        }

        var order = new[] { 0, 10, 1, 11, 2, 12, 3, 13 };
        var greedy = GraphAlgorithms.GreedyColoring(g, order);
        AssertProperColouring(g, greedy);
        Assert.Equal(4, greedy.Values.Max() + 1);
        var optimal = GraphAlgorithms.OptimalColoring(g);
        AssertProperColouring(g, optimal);
        Assert.Equal(2, optimal.Values.Max() + 1);
        AssertProperColouring(g, GraphAlgorithms.WelshPowellColoring(g));
    }

    // ---------------------------------------------------------------- matching

    [Fact]
    public void Matching_CompleteBipartiteHasPerfectMatching()
    {
        var g = CompleteBipartite(3, 3);
        var m = GraphAlgorithms.MaximumBipartiteMatching(g);
        Assert.Equal(3, m.Size);
        Assert.Equal(6, m.Pairs.SelectMany(p => new[] { p.Left, p.Right }).Distinct().Count());
        Assert.Equal(3, m.VertexCover.Count);
    }

    [Fact]
    public void Matching_HallViolationAndKoenigCover()
    {
        // a, b, c all adjacent to x, c also to y: {a, b} has only one neighbour (Hall fails), so nu = 2,
        // and {x, c} covers every edge (Koenig: minimum cover size 2)
        var g = new Graph<string>();
        g.AddEdge("a", "x"); g.AddEdge("b", "x"); g.AddEdge("c", "x"); g.AddEdge("c", "y");
        var m = GraphAlgorithms.MaximumBipartiteMatching(g, ["a", "b", "c"]);
        Assert.Equal(2, m.Size);
        foreach (var (l, r) in m.Pairs)
        {
            Assert.True(g.HasEdge(l, r));
        }

        Assert.Equal(new HashSet<string> { "x", "c" }, m.VertexCover);
        foreach (var e in g.Edges)
        {
            Assert.True(m.VertexCover.Contains(e.Source) || m.VertexCover.Contains(e.Target));
        }
    }

    [Fact]
    public void Matching_RequiresBipartiteGraph()
    {
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.MaximumBipartiteMatching(Cycle(3)));
        var g = CompleteBipartite(2, 2);
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.MaximumBipartiteMatching(g, [0, 2, 3]));
    }

    [Fact]
    public void Matching_NeedsAugmentingPathThroughMatchedVertices()
    {
        // Left 1,2,3; right a,b,c; edges 1-a 1-b 2-a 3-b 3-c. If 1-a is taken first, 2 must reroute via 2-a, 1-b, ...
        // A perfect matching exists: 1-b? then 3-c, 2-a. So nu = 3.
        var g = new Graph<string>();
        g.AddEdge("1", "a"); g.AddEdge("1", "b"); g.AddEdge("2", "a"); g.AddEdge("3", "b"); g.AddEdge("3", "c");
        var m = GraphAlgorithms.MaximumBipartiteMatching(g, ["1", "2", "3"]);
        Assert.Equal(3, m.Size);
        Assert.Contains(("2", "a"), m.Pairs);
        Assert.Contains(("3", "c"), m.Pairs);
    }

    // ---------------------------------------------------------------- simple graphs, loops, reachability

    [Fact]
    public void AddEdge_ReplacesWeightInsteadOfParallelEdge()
    {
        var g = new Graph<string>();
        g.AddEdge("a", "b", 5);
        g.AddEdge("b", "a", 2);
        Assert.Equal(1, g.EdgeCount);
        Assert.Equal(new Rational(2), GraphAlgorithms.Dijkstra(g, "a").Distances["b"]);

        var d = new Graph<string>(isDirected: true);
        d.AddEdge("a", "b", 5);
        d.AddEdge("a", "b", 3);
        d.AddEdge("b", "a", 4);   // the opposite arc is a different edge
        Assert.Equal(2, d.EdgeCount);
        Assert.Equal(new Rational(3), GraphAlgorithms.Dijkstra(d, "a").Distances["b"]);
    }

    [Fact]
    public void Loops_CountOnceAsEdgeAndTwiceInDegree()
    {
        var g = new Graph<int>();
        g.AddEdge(1, 2);
        g.AddEdge(2, 2);
        Assert.Equal(2, g.EdgeCount);
        Assert.Equal(3, g.GetDegree(2));                 // handshake: 1 + 3 = 2 * 2
        Assert.True(g.HasCycle());                       // a loop is a cycle
        Assert.True(GraphAlgorithms.HasEulerianPath(g)); // odd degrees at 1 and 2 only
        Assert.Equal(3, GraphAlgorithms.FindEulerianPath(g)!.Count);
    }

    [Fact]
    public void HasCycle_TreesDagsAndCycles()
    {
        var tree = new Graph<int>();
        tree.AddEdge(1, 2); tree.AddEdge(1, 3); tree.AddEdge(3, 4);
        Assert.False(tree.HasCycle());
        Assert.True(Cycle(3).HasCycle());

        var dag = new Graph<int>(isDirected: true);
        dag.AddEdge(1, 2); dag.AddEdge(1, 3); dag.AddEdge(2, 3);  // a triangle without a directed cycle
        Assert.False(dag.HasCycle());
        dag.AddEdge(3, 1);
        Assert.True(dag.HasCycle());
    }

    [Fact]
    public void PathResult_ReachabilityAndPaths()
    {
        var g = new Graph<string>(isDirected: true);
        g.AddEdge("s", "a", 1); g.AddEdge("a", "t", 2); g.AddEdge("s", "t", 4);
        g.AddVertex("island");
        var r = GraphAlgorithms.Dijkstra(g, "s");
        Assert.Equal(new[] { "s", "a", "t" }, r.PathTo("t"));    // 1 + 2 = 3 < 4
        Assert.False(r.IsReachable("island"));
        Assert.Null(r.PathTo("island"));
        Assert.Equal(GraphAlgorithms.Infinity, r.Distances["island"]);

        var bf = GraphAlgorithms.BellmanFord(g, "s");
        Assert.True(bf.IsReachable("t"));
        Assert.False(bf.IsReachable("island"));
        Assert.Equal(new[] { "s", "a", "t" }, bf.PathTo("t"));

        var reach = GraphAlgorithms.TransitiveClosure(g);
        var v = g.Vertices.ToList();
        Assert.True(reach[v.IndexOf("s"), v.IndexOf("t")]);
        Assert.False(reach[v.IndexOf("t"), v.IndexOf("s")]);
        Assert.True(reach[v.IndexOf("island"), v.IndexOf("island")]);
    }

    [Fact]
    public void DeepGraphs_DoNotOverflowTheStack()
    {
        // A path with 200 000 vertices: recursive DFS would need 200 000 nested calls
        const int n = 200_000;
        var path = new Graph<int>();
        for (int i = 0; i + 1 < n; i++)
        {
            path.AddEdge(i, i + 1);
        }

        Assert.Equal(n, GraphAlgorithms.DepthFirstSearch(path, 0).Count);
        Assert.True(path.IsConnected());
        Assert.False(path.HasCycle());
        Assert.Equal(n - 2, GraphAlgorithms.FindArticulationPoints(path).Count); // every inner vertex
        Assert.Equal(n - 1, GraphAlgorithms.FindBridges(path).Count);          // every edge

        var ring = new Graph<int>(isDirected: true);
        for (int i = 0; i < n; i++)
        {
            ring.AddEdge(i, (i + 1) % n);
        }

        Assert.Single(GraphAlgorithms.StronglyConnectedComponents(ring));
    }
}
