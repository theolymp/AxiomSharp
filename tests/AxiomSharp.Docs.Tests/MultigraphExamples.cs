using System.Numerics;
using AxiomSharp.GraphTheory;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the multigraph section of docs/modules/graph-theory.md.</summary>
public class MultigraphExamples
{
    [Fact]
    public void Koenigsberg()
    {
        #region Multigraph
        // The seven bridges: island A, banks B and C, east part D
        var city = new Multigraph<char>();
        city.AddEdges('A', 'B', 2);
        city.AddEdges('A', 'C', 2);
        city.AddEdge('A', 'D'); city.AddEdge('B', 'D'); city.AddEdge('C', 'D');

        int degreeA = city.GetDegree('A');                     // 5
        bool handshake = city.SatisfiesHandshakeLemma();       // 5 + 3 + 3 + 3 = 2 * 7
        bool walkable = GraphAlgorithms.HasEulerianPath(city); // false: four odd vertices
        BigInteger walks = city.CountWalks('A', 'D', 2);       // 4: (A^2)_AD = 2*1 + 2*1

        // Two more bridges (B-C, A-D) make every degree even: a closed walk over all 9 bridges
        city.AddEdge('B', 'C');
        city.AddEdge('A', 'D');
        var tour = GraphAlgorithms.FindEulerianCircuit(city)!; // 9 edges, each id once

        // Parallel edges with different weights: shortest paths use the cheapest one,
        // flows add the parallel capacities
        var roads = new Multigraph<string>(isDirected: true);
        roads.AddEdge("s", "a", 3);
        roads.AddEdge("s", "a", 2);
        roads.AddEdge("a", "t", 4);
        roads.AddEdge("s", "t", 1);
        Rational? distance = GraphAlgorithms.Dijkstra(roads, "s").DistanceTo("t");   // 1
        Rational maxFlow = GraphAlgorithms.MaxFlow(roads, "s", "t").Value;            // min(3 + 2, 4) + 1 = 5
        Graph<string> capacities = roads.ToGraph(Multigraph<string>.SumWeights);       // s->a with capacity 5
        #endregion

        Assert.Equal(5, degreeA);
        Assert.True(handshake);
        Assert.False(walkable);
        Assert.Equal(new BigInteger(4), walks);
        Assert.Equal(9, tour.Count);
        Assert.Equal(9, tour.Select(e => e.Id).Distinct().Count());
        Assert.Equal(tour[0].Source, tour[^1].Target);
        Assert.Equal(Rational.One, distance);
        Assert.Equal(new Rational(5), maxFlow);
        Assert.Equal(new Rational(5), capacities.GetEdges("s").Single(e => e.Target == "a").Weight);
    }
}
