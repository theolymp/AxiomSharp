using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.GraphTheory;

namespace AxiomSharp.GraphTheory.Tests;

public class MultigraphTests
{
    // Königsberg: island A, banks B and C, east part D; bridges A-B (2), A-C (2), A-D, B-D, C-D
    private static Multigraph<char> Koenigsberg()
    {
        var g = new Multigraph<char>();
        g.AddEdges('A', 'B', 2);
        g.AddEdges('A', 'C', 2);
        g.AddEdge('A', 'D'); g.AddEdge('B', 'D'); g.AddEdge('C', 'D');
        return g;
    }

    [Fact]
    public void AddEdge_CreatesParallelEdgesWithDistinctIds()
    {
        var g = new Multigraph<int>();
        var a = g.AddEdge(1, 2, new Rational(5));
        var b = g.AddEdge(1, 2, new Rational(3));
        var c = g.AddEdge(2, 1);
        Assert.Equal([0, 1, 2], new[] { a, b, c });
        Assert.Equal(3, g.EdgeCount);
        Assert.Equal(3, g.Multiplicity(1, 2));   // undirected: all three join 1 and 2
        Assert.Equal(c, g.CheapestEdge(2, 1)!.Id);          // weights 5, 3, 1: the third edge
        Assert.Equal(Rational.One, g.GetEdge(c).Weight);  // default weight 1
    }

    [Fact]
    public void Koenigsberg_DegreesHandshakeAndNoEulerPath()
    {
        var g = Koenigsberg();
        // deg A = 2 + 2 + 1 = 5, deg B = 2 + 1, deg C = 2 + 1, deg D = 3; sum 14 = 2 * 7
        Assert.Equal([5, 3, 3, 3], new[] { 'A', 'B', 'C', 'D' }.Select(g.GetDegree));
        Assert.Equal(7, g.EdgeCount);
        Assert.True(g.SatisfiesHandshakeLemma());
        Assert.True(g.IsConnected());
        // Four odd vertices: neither an Euler path nor a circuit
        Assert.False(GraphAlgorithms.HasEulerianPath(g));
        Assert.Null(GraphAlgorithms.FindEulerianPath(g));
        Assert.Null(GraphAlgorithms.FindEulerianCircuit(g));
        // The collapsed simple graph has degrees 3, 2, 2, 3: two odd vertices, so it would wrongly admit a trail
        Assert.True(GraphAlgorithms.HasEulerianPath(g.ToGraph()));
    }

    private static void AssertIsTrail<T>(Multigraph<T> g, List<Multigraph<T>.MultiEdge> tour) where T : IEquatable<T>
    {
        Assert.Equal(g.EdgeCount, tour.Count);
        Assert.Equal(g.EdgeCount, tour.Select(e => e.Id).Distinct().Count());
        for (int i = 0; i + 1 < tour.Count; i++)
        {
            Assert.Equal(tour[i].Target, tour[i + 1].Source);
        }

        foreach (var e in tour)
        {
            var stored = g.GetEdge(e.Id);
            Assert.True(stored == e || (!g.IsDirected && stored == e.Reverse()));
        }
    }

    [Fact]
    public void Koenigsberg_WithEighthBridge_HasEulerPathFromAToD()
    {
        // An extra bridge B-C makes B and C even: odd vertices A (5) and D (3), so a trail from A to D exists
        var g = Koenigsberg();
        g.AddEdge('B', 'C');
        var trail = GraphAlgorithms.FindEulerianPath(g)!;
        AssertIsTrail(g, trail);
        Assert.Equal(new[] { 'A', 'D' }, new[] { trail[0].Source, trail[^1].Target }.Order());
        Assert.False(GraphAlgorithms.HasEulerianCircuit(g));
    }

    [Fact]
    public void Koenigsberg_WithNinthBridge_HasEulerCircuit()
    {
        // B-C and a second A-D bridge: degrees 6, 4, 4, 4, all even
        var g = Koenigsberg();
        g.AddEdge('B', 'C');
        g.AddEdge('A', 'D');
        var circuit = GraphAlgorithms.FindEulerianCircuit(g)!;
        AssertIsTrail(g, circuit);
        Assert.Equal(9, circuit.Count);
        Assert.Equal(circuit[0].Source, circuit[^1].Target);
    }

    [Fact]
    public void Loops_CountTwiceAndAreTraversedOnce()
    {
        var g = new Multigraph<int>();
        g.AddEdge(1, 1); g.AddEdge(1, 1);     // two loops at 1
        g.AddEdges(1, 2, 2);                  // double edge 1-2
        Assert.Equal(6, g.GetDegree(1));      // 2 * 2 + 2
        Assert.Equal(2, g.LoopCount(1));
        Assert.True(g.SatisfiesHandshakeLemma());   // 6 + 2 = 2 * 4
        var circuit = GraphAlgorithms.FindEulerianCircuit(g)!;
        AssertIsTrail(g, circuit);
        Assert.Equal(4, circuit.Count);
    }

    [Fact]
    public void Directed_EulerCircuitWithParallelArcsAndLoop()
    {
        var g = new Multigraph<string>(isDirected: true);
        g.AddEdges("a", "b", 2); g.AddEdges("b", "a", 2); g.AddEdge("a", "a");
        Assert.Equal(3, g.GetOutDegree("a"));  // two arcs to b and the loop
        Assert.Equal(3, g.GetInDegree("a"));
        Assert.True(g.SatisfiesHandshakeLemma());
        var circuit = GraphAlgorithms.FindEulerianCircuit(g)!;
        AssertIsTrail(g, circuit);
        Assert.Equal("a", circuit[0].Source);

        g.AddEdge("a", "b");                   // out(a) = in(a) + 1, in(b) = out(b) + 1
        var path = GraphAlgorithms.FindEulerianPath(g)!;
        AssertIsTrail(g, path);
        Assert.Equal(("a", "b"), (path[0].Source, path[^1].Target));
        Assert.Null(GraphAlgorithms.FindEulerianCircuit(g));
    }

    [Fact]
    public void Euler_DisconnectedEdgesHaveNoTour()
    {
        var g = new Multigraph<int>();
        g.AddEdges(1, 2, 2); g.AddEdges(3, 4, 2);   // all degrees even, but two components
        Assert.False(GraphAlgorithms.HasEulerianCircuit(g));
        Assert.Empty(GraphAlgorithms.FindEulerianCircuit(new Multigraph<int>())!);
    }

    [Fact]
    public void AdjacencyMatrix_CountsWalks()
    {
        var g = Koenigsberg();   // order A, B, C, D
        var a = g.GetAdjacencyMatrix();
        Assert.Equal(new Rational(2), a[0, 1]);
        Assert.Equal(new Rational(1), a[3, 2]);
        Assert.Equal(Rational.Zero, a[0, 0]);
        // Closed walks of length 2 at A: out and back over 2*2 (B) + 2*2 (C) + 1*1 (D) bridge pairs = 9
        Assert.Equal(new BigInteger(9), g.CountWalks('A', 'A', 2));
        // A to D in two steps: via B (2 * 1) or via C (2 * 1) = 4
        Assert.Equal(new BigInteger(4), g.CountWalks('A', 'D', 2));
        // Length 3 from B to B: (A^3)_BB = sum_j (A^2)_Bj a_jB; A^2 row B = (1, 5, 5, 2), column B = (2, 0, 0, 1): 2 + 2 = 4
        Assert.Equal(new BigInteger(4), g.CountWalks('B', 'B', 3));
        Assert.Equal(BigInteger.One, g.CountWalks('B', 'B', 0));
    }

    [Fact]
    public void AdjacencyMatrix_LoopAddsOneToDiagonal()
    {
        var g = new Multigraph<int>();
        g.AddEdge(1, 1);
        g.AddEdge(1, 2);
        Assert.Equal(Rational.One, g.GetAdjacencyMatrix()[0, 0]);
        // Walks 1 -> 1 of length 2: loop-loop, or 1-2-1: 2
        Assert.Equal(new BigInteger(2), g.CountWalks(1, 1, 2));
    }

    [Fact]
    public void Dijkstra_UsesCheapestParallelEdge()
    {
        var g = new Multigraph<char>();
        g.AddEdge('u', 'v', new Rational(5));
        var cheap = g.AddEdge('u', 'v', new Rational(2));
        g.AddEdge('v', 'w', new Rational(1));
        g.AddEdge('u', 'w', new Rational(4));
        g.AddEdge('w', 'w', Rational.Zero);
        var r = GraphAlgorithms.Dijkstra(g, 'u');
        // u-w directly 4, via v: 2 + 1 = 3
        Assert.Equal(new Rational(3), r.DistanceTo('w'));
        var edges = GraphAlgorithms.ShortestPathEdges(g, r, 'w')!;
        Assert.Equal(cheap, edges[0].Id);
        Assert.Equal(('v', 'w'), (edges[1].Source, edges[1].Target));
    }

    [Fact]
    public void BellmanFord_NegativeParallelArc()
    {
        var g = new Multigraph<int>(isDirected: true);
        g.AddEdge(1, 2, new Rational(3));
        g.AddEdge(1, 2, new Rational(-1));
        g.AddEdge(2, 3, new Rational(2));
        var r = GraphAlgorithms.BellmanFord(g, 1);
        Assert.False(r.HasNegativeCycle);
        Assert.Equal(new Rational(1), r.DistanceTo(3));   // -1 + 2

        g.AddEdge(3, 3, new Rational(-1, 2));             // negative loop
        Assert.True(GraphAlgorithms.BellmanFord(g, 1).HasNegativeCycle);
    }

    [Fact]
    public void MaxFlow_ParallelCapacitiesAdd()
    {
        var g = new Multigraph<string>(isDirected: true);
        var p1 = g.AddEdge("s", "a", new Rational(3));
        var p2 = g.AddEdge("s", "a", new Rational(2));
        g.AddEdge("a", "t", new Rational(4));
        g.AddEdge("s", "t", new Rational(1));
        var f = GraphAlgorithms.MaxFlow(g, "s", "t");
        // s->a carries min(3 + 2, 4) = 4, plus 1 directly: 5
        Assert.Equal(new Rational(5), f.Value);
        Assert.Equal(new Rational(4), f.EdgeFlow[p1] + f.EdgeFlow[p2]);
        Assert.True(f.EdgeFlow[p1] <= new Rational(3));
        // Minimum cut {s, a}: arcs a->t (4) and s->t (1)
        Assert.Equal(f.Value, f.CutEdges.Aggregate(Rational.Zero, (acc, e) => acc + e.Weight));
        // Conservation at a
        var into = g.Edges.Where(e => e.Target == "a").Aggregate(Rational.Zero, (acc, e) => acc + f.EdgeFlow.GetValueOrDefault(e.Id, Rational.Zero));
        var outOf = g.Edges.Where(e => e.Source == "a").Aggregate(Rational.Zero, (acc, e) => acc + f.EdgeFlow.GetValueOrDefault(e.Id, Rational.Zero));
        Assert.Equal(into, outOf);
    }

    [Fact]
    public void MaxFlow_UndirectedParallelEdges()
    {
        // Edges stored as a-s (against the flow direction) and s-a, then a-t twice
        var g = new Multigraph<char>();
        var back = g.AddEdge('a', 's', new Rational(2));
        g.AddEdge('s', 'a', new Rational(1));
        g.AddEdges('a', 't', 2, new Rational(1));
        var f = GraphAlgorithms.MaxFlow(g, 's', 't');
        Assert.Equal(new Rational(2), f.Value);           // limited by a-t: 1 + 1
        Assert.True(f.EdgeFlow.GetValueOrDefault(back, Rational.Zero) <= Rational.Zero);  // flows a <- s: negative sign
        Assert.Equal(f.Value, f.CutEdges.Aggregate(Rational.Zero, (acc, e) => acc + e.Weight));
    }

    [Fact]
    public void Bridges_ParallelEdgeIsNeverABridge()
    {
        var g = new Multigraph<int>();
        g.AddEdges(1, 2, 2);
        var bridge = g.AddEdge(2, 3);
        g.AddEdge(3, 3);
        var bridges = GraphAlgorithms.FindBridges(g);
        Assert.Equal([bridge], bridges.Select(e => e.Id));
    }

    [Fact]
    public void ToGraph_CombinesParallelEdges()
    {
        var g = new Multigraph<int>();
        g.AddEdge(1, 2, new Rational(3));
        g.AddEdge(2, 1, new Rational(5));
        g.AddEdge(2, 3, Rational.Zero);
        var min = g.ToGraph();
        var sum = g.ToGraph(Multigraph<int>.SumWeights);
        var max = g.ToGraph(Multigraph<int>.MaxWeight);
        Assert.Equal(2, min.EdgeCount);
        Assert.Equal(new Rational(3), min.GetEdges(1).Single().Weight);
        Assert.Equal(new Rational(8), sum.GetEdges(2).Single(e => e.Target == 1).Weight);
        Assert.Equal(new Rational(5), max.GetEdges(1).Single().Weight);
        Assert.Equal(Rational.Zero, min.GetEdges(3).Single().Weight);   // zero weight survives the round trip

        var back = Multigraph<int>.FromGraph(min);
        Assert.Equal(2, back.EdgeCount);
        Assert.Equal(3, back.VertexCount);
    }

    [Fact]
    public void RemoveEdge_And_Connectivity()
    {
        var g = new Multigraph<int>(isDirected: true);
        var a = g.AddEdge(1, 2);
        g.AddEdge(1, 2);
        g.AddEdge(2, 1);
        Assert.True(g.IsConnected());
        Assert.True(g.RemoveEdge(a));
        Assert.False(g.RemoveEdge(a));
        Assert.Equal(2, g.EdgeCount);
        Assert.Equal(1, g.Multiplicity(1, 2));
        Assert.Equal(0, g.Multiplicity(3, 1));
        Assert.Throws<KeyNotFoundException>(() => g.GetEdge(a));
        Assert.Equal(3, g.AddEdge(2, 3));     // ids are not reused
        Assert.False(g.IsConnected());        // 3 has no way back
    }
}
