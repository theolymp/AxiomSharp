using AxiomSharp.Core.NumberSystems;
using AxiomSharp.GraphTheory;

namespace AxiomSharp.GraphTheory.Tests;

public class GraphAlgorithmsTests
{
    [Fact]
    public void Dijkstra_FindsShortestPath()
    {
        var graph = new Graph<string>(isDirected: false);
        graph.AddEdge("A", "B", new Rational(4));
        graph.AddEdge("A", "C", new Rational(2));
        graph.AddEdge("B", "C", new Rational(1));
        graph.AddEdge("B", "D", new Rational(5));
        graph.AddEdge("C", "D", new Rational(8));
        graph.AddEdge("C", "E", new Rational(10));
        graph.AddEdge("D", "E", new Rational(2));

        var result = GraphAlgorithms.Dijkstra(graph, "A");

        Assert.Equal(Rational.Zero, result.Distances["A"]);
        Assert.Equal(new Rational(3), result.Distances["B"]); // A->C->B
        Assert.Equal(new Rational(2), result.Distances["C"]); // A->C
        Assert.Equal(new Rational(8), result.Distances["D"]); // A->C->B->D
        Assert.Equal(new Rational(10), result.Distances["E"]); // A->C->B->D->E
    }

    [Fact]
    public void BellmanFord_HandlesNegativeWeights()
    {
        var graph = new Graph<int>(isDirected: true);
        graph.AddEdge(1, 2, new Rational(4));
        graph.AddEdge(1, 3, new Rational(3));
        graph.AddEdge(2, 3, new Rational(-2));
        graph.AddEdge(3, 4, new Rational(1));

        var result = GraphAlgorithms.BellmanFord(graph, 1);

        Assert.False(result.HasNegativeCycle);
        Assert.Equal(Rational.Zero, result.Distances[1]);
        Assert.Equal(new Rational(4), result.Distances[2]);
        Assert.Equal(new Rational(2), result.Distances[3]); // Via 2 with negative edge
        Assert.Equal(new Rational(3), result.Distances[4]);
    }

    [Fact]
    public void BellmanFord_DetectsNegativeCycle()
    {
        var graph = new Graph<int>(isDirected: true);
        graph.AddEdge(1, 2, new Rational(1));
        graph.AddEdge(2, 3, new Rational(-3));
        graph.AddEdge(3, 1, new Rational(1)); // Creates negative cycle

        var result = GraphAlgorithms.BellmanFord(graph, 1);

        Assert.True(result.HasNegativeCycle);
    }

    [Fact]
    public void FloydWarshall_AllPairsShortestPaths()
    {
        var graph = new Graph<int>(isDirected: true);
        graph.AddEdge(1, 2, new Rational(3));
        graph.AddEdge(1, 3, new Rational(8));
        graph.AddEdge(2, 3, new Rational(2));
        graph.AddEdge(3, 4, new Rational(1));
        graph.AddEdge(2, 4, new Rational(5));

        var distances = GraphAlgorithms.FloydWarshall(graph);

        Assert.Equal(Rational.Zero, distances[0, 0]);
        Assert.Equal(new Rational(3), distances[0, 1]); // 1->2
        Assert.Equal(new Rational(5), distances[0, 2]); // 1->2->3
        Assert.Equal(new Rational(6), distances[0, 3]); // 1->2->3->4
    }

    [Fact]
    public void BreadthFirstSearch_VisitsInOrder()
    {
        var graph = new Graph<int>(isDirected: false);
        graph.AddEdge(1, 2);
        graph.AddEdge(1, 3);
        graph.AddEdge(2, 4);
        graph.AddEdge(3, 5);

        var bfsOrder = GraphAlgorithms.BreadthFirstSearch(graph, 1);

        Assert.Equal(5, bfsOrder.Count);
        Assert.Equal(1, bfsOrder[0]);
        // 2 and 3 should come before 4 and 5
        Assert.Contains(2, bfsOrder.Take(3));
        Assert.Contains(3, bfsOrder.Take(3));
    }

    [Fact]
    public void DepthFirstSearch_VisitsAllReachable()
    {
        var graph = new Graph<int>(isDirected: false);
        graph.AddEdge(1, 2);
        graph.AddEdge(2, 3);
        graph.AddEdge(3, 4);
        graph.AddEdge(2, 5);

        var dfsOrder = GraphAlgorithms.DepthFirstSearch(graph, 1);

        Assert.Equal(5, dfsOrder.Count);
        Assert.Equal(1, dfsOrder[0]);
        Assert.Contains(2, dfsOrder);
        Assert.Contains(3, dfsOrder);
        Assert.Contains(4, dfsOrder);
        Assert.Contains(5, dfsOrder);
    }

    [Fact]
    public void KruskalMST_FindsMinimumSpanningTree()
    {
        var graph = new Graph<int>(isDirected: false);
        graph.AddEdge(1, 2, new Rational(4));
        graph.AddEdge(1, 3, new Rational(3));
        graph.AddEdge(2, 3, new Rational(2));
        graph.AddEdge(2, 4, new Rational(5));
        graph.AddEdge(3, 4, new Rational(1));

        var mst = GraphAlgorithms.KruskalMST(graph);

        Assert.Equal(3, mst.Count); // n-1 edges for n vertices
        var totalWeight = mst.Sum(e => e.Weight.ToDouble());
        Assert.Equal(6.0, totalWeight, 1e-10); // 1 + 2 + 3
    }

    [Fact]
    public void PrimMST_FindsMinimumSpanningTree()
    {
        var graph = new Graph<int>(isDirected: false);
        graph.AddEdge(1, 2, new Rational(4));
        graph.AddEdge(1, 3, new Rational(3));
        graph.AddEdge(2, 3, new Rational(2));
        graph.AddEdge(2, 4, new Rational(5));
        graph.AddEdge(3, 4, new Rational(1));

        var mst = GraphAlgorithms.PrimMST(graph, 1);

        Assert.Equal(3, mst.Count); // n-1 edges for n vertices
        var totalWeight = mst.Sum(e => e.Weight.ToDouble());
        Assert.Equal(6.0, totalWeight, 1e-10); // 1 + 2 + 3
    }

    [Fact]
    public void TopologicalSort_DAG()
    {
        var graph = new Graph<string>(isDirected: true);
        graph.AddEdge("A", "B");
        graph.AddEdge("A", "C");
        graph.AddEdge("B", "D");
        graph.AddEdge("C", "D");

        var sorted = GraphAlgorithms.TopologicalSort(graph);

        Assert.NotNull(sorted);
        Assert.Equal(4, sorted!.Count);

        // A should come before B and C
        Assert.True(sorted.IndexOf("A") < sorted.IndexOf("B"));
        Assert.True(sorted.IndexOf("A") < sorted.IndexOf("C"));

        // B and C should come before D
        Assert.True(sorted.IndexOf("B") < sorted.IndexOf("D"));
        Assert.True(sorted.IndexOf("C") < sorted.IndexOf("D"));
    }

    [Fact]
    public void TopologicalSort_DetectsCycle()
    {
        var graph = new Graph<int>(isDirected: true);
        graph.AddEdge(1, 2);
        graph.AddEdge(2, 3);
        graph.AddEdge(3, 1); // Cycle

        var sorted = GraphAlgorithms.TopologicalSort(graph);

        Assert.Null(sorted); // Cannot topologically sort a graph with cycles
    }

    [Fact]
    public void StronglyConnectedComponents_FindsSCCs()
    {
        var graph = new Graph<int>(isDirected: true);
        // First SCC: 1, 2, 3
        graph.AddEdge(1, 2);
        graph.AddEdge(2, 3);
        graph.AddEdge(3, 1);
        // Second SCC: 4, 5
        graph.AddEdge(4, 5);
        graph.AddEdge(5, 4);
        // Connection between SCCs
        graph.AddEdge(3, 4);

        var sccs = GraphAlgorithms.StronglyConnectedComponents(graph);

        Assert.Equal(2, sccs.Count);

        var scc1 = sccs.FirstOrDefault(s => s.Contains(1));
        Assert.NotNull(scc1);
        Assert.Equal(3, scc1!.Count);
        Assert.Contains(2, scc1);
        Assert.Contains(3, scc1);

        var scc2 = sccs.FirstOrDefault(s => s.Contains(4));
        Assert.NotNull(scc2);
        Assert.Equal(2, scc2!.Count);
        Assert.Contains(5, scc2);
    }

    [Fact]
    public void FindArticulationPoints()
    {
        var graph = new Graph<int>(isDirected: false);
        graph.AddEdge(1, 2);
        graph.AddEdge(2, 3);
        graph.AddEdge(3, 4); // 3 is articulation point
        graph.AddEdge(1, 3);

        var articulationPoints = GraphAlgorithms.FindArticulationPoints(graph);

        Assert.Single(articulationPoints);
        Assert.Contains(3, articulationPoints);
    }

    [Fact]
    public void FindBridges()
    {
        var graph = new Graph<int>(isDirected: false);
        graph.AddEdge(1, 2);
        graph.AddEdge(2, 3);
        graph.AddEdge(3, 1);
        graph.AddEdge(3, 4); // 3-4 is a bridge

        var bridges = GraphAlgorithms.FindBridges(graph);

        Assert.Single(bridges);
        var bridge = bridges[0];
        Assert.True((bridge.Source == 3 && bridge.Target == 4) ||
                   (bridge.Source == 4 && bridge.Target == 3));
    }

    [Fact]
    public void HasHamiltonianPath_DetectsPath()
    {
        var graph = new Graph<int>(isDirected: false);
        graph.AddEdge(1, 2);
        graph.AddEdge(2, 3);
        graph.AddEdge(3, 4);

        Assert.True(GraphAlgorithms.HasHamiltonianPath(graph));

        var noPath = new Graph<int>(isDirected: false);
        noPath.AddVertex(1);
        noPath.AddVertex(2);
        noPath.AddVertex(3);
        noPath.AddEdge(1, 2);
        // 3 is isolated

        Assert.False(GraphAlgorithms.HasHamiltonianPath(noPath));
    }

    [Fact]
    public void HasEulerianPath_DetectsPath()
    {
        var graph = new Graph<int>(isDirected: false);
        graph.AddEdge(1, 2);
        graph.AddEdge(2, 3);
        graph.AddEdge(3, 4);
        graph.AddEdge(4, 1);
        graph.AddEdge(1, 3);

        // Has exactly 2 vertices with odd degree
        Assert.True(GraphAlgorithms.HasEulerianPath(graph));
    }

    [Fact]
    public void HasEulerianCircuit_DetectsCircuit()
    {
        var graph = new Graph<int>(isDirected: false);
        graph.AddEdge(1, 2);
        graph.AddEdge(2, 3);
        graph.AddEdge(3, 1);

        // All vertices have even degree
        Assert.True(GraphAlgorithms.HasEulerianCircuit(graph));

        graph.AddEdge(3, 4);
        // Now 3 and 4 have odd degree
        Assert.False(GraphAlgorithms.HasEulerianCircuit(graph));
    }
}
