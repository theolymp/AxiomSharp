using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.GraphTheory.Tests;

/// <summary>Regression tests for formerly wrong behaviour and new algorithms; values derived by hand.</summary>
public class GraphRegressionTests
{
    [Fact]
    public void BellmanFord_UsesBothDirectionsOfUndirectedEdges()
    {
        var g = new Graph<string>(isDirected: false);
        g.AddEdge("a", "b", 2);
        g.AddEdge("b", "c", 3);
        var r = GraphAlgorithms.BellmanFord(g, "c");
        Assert.Equal(new Rational(3), r.Distances["b"]);
        Assert.Equal(new Rational(5), r.Distances["a"]);
        Assert.False(r.HasNegativeCycle);
        Assert.Equal("b", r.Predecessors["a"]);
    }

    [Fact]
    public void BellmanFord_NegativeUndirectedEdgeIsNegativeCycle()
    {
        var g = new Graph<int>(isDirected: false);
        g.AddEdge(1, 2, -1);
        Assert.True(GraphAlgorithms.BellmanFord(g, 1).HasNegativeCycle);
    }

    [Fact]
    public void BellmanFordAndDijkstra_AgreeOnUndirectedGraphs()
    {
        var rng = new Random(3);
        for (int t = 0; t < 20; t++)
        {
            var g = new Graph<int>(isDirected: false);
            for (int i = 0; i < 8; i++)
            {
                g.AddVertex(i);
            }

            for (int k = 0; k < 14; k++)
            {
                int a = rng.Next(8), b = rng.Next(8);
                if (a != b && !g.HasEdge(a, b))
                {
                    g.AddEdge(a, b, rng.Next(1, 9));
                }
            }
            var d = GraphAlgorithms.Dijkstra(g, 0).Distances;
            var b2 = GraphAlgorithms.BellmanFord(g, 0).Distances;
            foreach (var v in g.Vertices)
            {
                Assert.Equal(d[v], b2[v]);
            }
        }
    }

    [Fact]
    public void FloydWarshall_UndirectedBothDirections()
    {
        var g = new Graph<int>(isDirected: false);
        g.AddEdge(1, 2, 4);
        g.AddEdge(2, 3, 1);
        var d = GraphAlgorithms.FloydWarshall(g);
        var v = g.Vertices.ToList();
        Assert.Equal(new Rational(5), d[v.IndexOf(3), v.IndexOf(1)]);
        Assert.Equal(new Rational(5), d[v.IndexOf(1), v.IndexOf(3)]);
    }

    [Fact]
    public void ArticulationPoints_IntVerticesIncludingZeroRoot()
    {
        var g = new Graph<int>(isDirected: false);
        g.AddEdge(0, 1); g.AddEdge(1, 2); g.AddEdge(2, 0); g.AddEdge(2, 3);
        Assert.Equal(new HashSet<int> { 2 }, GraphAlgorithms.FindArticulationPoints(g));

        var path = new Graph<int>(isDirected: false);
        path.AddEdge(0, 1); path.AddEdge(1, 2);
        Assert.Equal(new HashSet<int> { 1 }, GraphAlgorithms.FindArticulationPoints(path));
    }

    [Fact]
    public void Bridges_ZeroVertexRootWithCycle()
    {
        var g = new Graph<int>(isDirected: false);
        g.AddEdge(0, 1); g.AddEdge(1, 2); g.AddEdge(2, 0); g.AddEdge(2, 3);
        var bridges = GraphAlgorithms.FindBridges(g);
        var e = Assert.Single(bridges);
        Assert.Equal(new HashSet<int> { 2, 3 }, new HashSet<int> { e.Source, e.Target });
    }

    [Fact]
    public void Euler_DirectedUsesInAndOutDegree()
    {
        var cycle = new Graph<int>(isDirected: true);
        cycle.AddEdge(1, 2); cycle.AddEdge(2, 3); cycle.AddEdge(3, 1);
        Assert.True(GraphAlgorithms.HasEulerianCircuit(cycle));
        Assert.True(GraphAlgorithms.HasEulerianPath(cycle));

        var path = new Graph<int>(isDirected: true);
        path.AddEdge(1, 2); path.AddEdge(2, 3);
        Assert.False(GraphAlgorithms.HasEulerianCircuit(path));
        Assert.True(GraphAlgorithms.HasEulerianPath(path));

        // all total degrees even, but not balanced: 1 -> 2, 1 -> 3, 2 -> 3? out(1)=2 in(1)=0
        var fan = new Graph<int>(isDirected: true);
        fan.AddEdge(1, 2); fan.AddEdge(1, 3); fan.AddEdge(2, 3);
        Assert.False(GraphAlgorithms.HasEulerianPath(fan));
    }

    [Fact]
    public void Euler_IgnoresIsolatedVertices()
    {
        var g = new Graph<int>(isDirected: false);
        g.AddEdge(1, 2); g.AddEdge(2, 3); g.AddEdge(3, 1);
        g.AddVertex(9);
        Assert.True(GraphAlgorithms.HasEulerianCircuit(g));
    }

    [Fact]
    public void ChromaticNumber_IsExact()
    {
        // Greedy colouring in insertion order colours this bipartite graph with 3 colours, but chi = 2
        var g = new Graph<int>(isDirected: false);
        g.AddEdge(1, 4); g.AddEdge(2, 3); g.AddEdge(3, 4); g.AddEdge(2, 5); g.AddEdge(1, 6);
        Assert.Equal(2, g.GetChromaticNumber());
        Assert.True(g.GetGreedyColoringNumber() >= 2);

        // Crown graph on 6 vertices: bipartite; greedy in the order a1,b1,a2,b2,a3,b3 needs 3 colours
        var crown = new Graph<string>(isDirected: false);
        foreach (var (a, b) in new[] { ("a1", "b2"), ("a1", "b3"), ("a2", "b1"), ("a2", "b3"), ("a3", "b1"), ("a3", "b2") })
        {
            crown.AddEdge(a, b);
        }

        Assert.Equal(2, crown.GetChromaticNumber());

        // Odd cycle C5 needs 3, K4 needs 4, the empty graph on 3 vertices needs 1
        var c5 = new Graph<int>(isDirected: false);
        for (int i = 0; i < 5; i++)
        {
            c5.AddEdge(i, (i + 1) % 5);
        }

        Assert.Equal(3, c5.GetChromaticNumber());
        var k4 = new Graph<int>(isDirected: false);
        for (int i = 0; i < 4; i++)
        {
            for (int j = i + 1; j < 4; j++)
            {
                k4.AddEdge(i, j);
            }
        }

        Assert.Equal(4, k4.GetChromaticNumber());
        var empty = new Graph<int>(isDirected: false);
        empty.AddVertex(1); empty.AddVertex(2); empty.AddVertex(3);
        Assert.Equal(1, empty.GetChromaticNumber());
    }

    [Fact]
    public void MaxFlow_ClassicNetwork()
    {
        // s->a 10, s->b 10, a->b 2, a->c 4, a->d 8, b->d 9, c->t 10, d->c 6, d->t 10  (maximum flow 19)
        var g = new Graph<string>(isDirected: true);
        g.AddEdge("s", "a", 10); g.AddEdge("s", "b", 10); g.AddEdge("a", "b", 2);
        g.AddEdge("a", "c", 4); g.AddEdge("a", "d", 8); g.AddEdge("b", "d", 9);
        g.AddEdge("c", "t", 10); g.AddEdge("d", "c", 6); g.AddEdge("d", "t", 10);
        var r = GraphAlgorithms.MaxFlow(g, "s", "t");
        Assert.Equal(new Rational(19), r.Value);
        Assert.True(r.MinCut.Contains("s") && !r.MinCut.Contains("t"));

        // capacity of the cut equals the flow value; flow conservation at inner vertices
        var cut = g.Edges.Where(e => r.MinCut.Contains(e.Source) && !r.MinCut.Contains(e.Target))
            .Aggregate(Rational.Zero, (s, e) => s + e.Weight);
        Assert.Equal(r.Value, cut);
        foreach (var v in new[] { "a", "b", "c", "d" })
        {
            var inflow = r.Flow.Where(kv => kv.Key.To == v).Aggregate(Rational.Zero, (s, kv) => s + kv.Value);
            var outflow = r.Flow.Where(kv => kv.Key.From == v).Aggregate(Rational.Zero, (s, kv) => s + kv.Value);
            Assert.Equal(inflow, outflow);
        }
    }

    [Fact]
    public void MaxFlow_RationalCapacitiesAndUndirected()
    {
        var g = new Graph<int>(isDirected: false);
        g.AddEdge(1, 2, new Rational(1, 2));
        g.AddEdge(2, 3, new Rational(1, 3));
        Assert.Equal(new Rational(1, 3), GraphAlgorithms.MaxFlow(g, 1, 3).Value);
        Assert.Equal(new Rational(1, 3), GraphAlgorithms.MaxFlow(g, 3, 1).Value);
    }

    [Fact]
    public void Dijkstra_RecordsSettleSections()
    {
        var g = new Graph<int>(isDirected: false);
        g.AddEdge(1, 2, 1); g.AddEdge(2, 3, 1);
        var s = Steps.Capture(() => GraphAlgorithms.Dijkstra(g, 1));
        Assert.Contains(s.Steps, st => st.Description.StartsWith("Settle 1"));
        Assert.Contains(s.Steps, st => st.Description.StartsWith("Relax"));
    }

    [Fact]
    public void PrimMst_AcceptsEqualWeights()
    {
        // triangle with three edges of weight 1: any two form a minimum spanning tree of weight 2
        var g = Graph<int>.Undirected((1, 2), (1, 3), (2, 3));
        var mst = GraphAlgorithms.PrimMST(g, 1);
        Assert.Equal(2, mst.Count);
        Assert.Equal(new HashSet<int> { 2, 3 }, mst.Select(e => e.Target).ToHashSet());
    }

    [Fact]
    public void Edges_ListEachUndirectedEdgeAndLoopOnce()
    {
        var g = Graph<int>.Undirected((1, 2), (2, 3), (3, 3), (3, 1));
        Assert.Equal(4, g.Edges.Count());
        Assert.Equal(4, g.Edges.Select(e => (Math.Min(e.Source, e.Target), Math.Max(e.Source, e.Target))).Distinct().Count());
    }

    /// <summary>A vertex type that is equatable but not comparable.</summary>
    private sealed class OpaqueVertex(string name) : IEquatable<OpaqueVertex>
    {
        public string Name { get; } = name;
        public bool Equals(OpaqueVertex? other) => other is not null && other.Name == Name;
        public override bool Equals(object? obj) => obj is OpaqueVertex v && Equals(v);
        public override int GetHashCode() => Name.GetHashCode();
    }

    [Fact]
    public void Dijkstra_AcceptsEqualDistancesForNonComparableVertices()
    {
        // two vertices at equal distance 1 from the source: ties must not compare the vertices themselves
        var s = new OpaqueVertex("s");
        var a = new OpaqueVertex("a");
        var b = new OpaqueVertex("b");
        var g = new Graph<OpaqueVertex>(isDirected: false);
        g.AddEdge(s, a, 1);
        g.AddEdge(s, b, 1);
        var r = GraphAlgorithms.Dijkstra(g, s);
        Assert.Equal(new Rational(1), r.Distances[a]);
        Assert.Equal(new Rational(1), r.Distances[b]);
    }
}
