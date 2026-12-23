using AxiomSharp.Core.NumberSystems;
using AxiomSharp.GraphTheory;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/graph-theory.md: assignment problem, weighted matching, distances without sentinel.</summary>
public class GraphAssignmentExamples
{
    [Fact]
    public void Assignment()
    {
        #region Assignment
        // three workers, three jobs: the six assignments cost 6, 11, 5, 9, 7, 6
        Rational[,] costs = { { 4, 1, 3 }, { 2, 0, 5 }, { 3, 2, 2 } };
        var best = GraphAlgorithms.Assignment(costs);                    // rows -> columns 1, 0, 2; total 5
        var most = GraphAlgorithms.Assignment(costs, maximize: true);    // 0, 2, 1; total 11

        // as a graph: a-x (5) alone beats a-y + b-x (2 + 2)
        var g = new Graph<string>();
        g.AddEdge("a", "x", 5); g.AddEdge("a", "y", 2); g.AddEdge("b", "x", 2);
        var heavy = GraphAlgorithms.MaximumWeightBipartiteMatching(g, ["a", "b"]);  // {a-x}, weight 5
        var cheap = GraphAlgorithms.MinimumWeightPerfectMatching(g, ["a", "b"]);    // {a-y, b-x}, weight 4

        // distances without sentinel
        var d = new Graph<string>(isDirected: true);
        d.AddEdge("s", "t", 3);
        d.AddVertex("island");
        Rational? toT = GraphAlgorithms.Dijkstra(d, "s").DistanceTo("t");             // 3
        Rational? toIsland = GraphAlgorithms.Dijkstra(d, "s").DistanceTo("island");   // null
        #endregion

        Assert.Equal(new[] { 1, 0, 2 }, best.RowToColumn);
        Assert.Equal(new Rational(5), best.Total);
        Assert.Equal(new[] { 0, 2, 1 }, most.RowToColumn);
        Assert.Equal(new Rational(11), most.Total);
        Assert.Equal(new Rational(5), heavy.TotalWeight);
        Assert.Equal(1, heavy.Size);
        Assert.Equal(new Rational(4), cheap!.TotalWeight);
        Assert.Equal(2, cheap.Size);
        Assert.Equal(new Rational(3), toT);
        Assert.Null(toIsland);
    }

    [Fact]
    public void GeneralMatching()
    {
        #region GeneralMatching
        // a triangle a-b-c (6, 5, 4) with pendant edges c-d (3) and a-e (2) is not bipartite:
        // the two-edge matchings weigh {a-b, c-d} = 9, {b-c, a-e} = 7, {c-d, a-e} = 5
        var g = new Graph<string>();
        g.AddEdge("a", "b", 6); g.AddEdge("b", "c", 5); g.AddEdge("a", "c", 4);
        g.AddEdge("c", "d", 3); g.AddEdge("a", "e", 2);
        var heavy = GraphAlgorithms.MaximumWeightMatching(g);                       // {a-b, c-d}, weight 9

        // a perfect matching of minimum weight in K4 with w(u, v) = u + v:
        // {1-2, 3-4} = 10, {1-3, 2-4} = 10, {1-4, 2-3} = 10 -- every one weighs 10
        var k4 = new Graph<int>();
        for (int u = 1; u <= 4; u++)
        {
            for (int v = u + 1; v <= 4; v++)
            {
                k4.AddEdge(u, v, u + v);
            }
        }

        var perfect = GraphAlgorithms.MinimumWeightPerfectMatching(k4);             // two edges, weight 10

        // the 5-cycle has no perfect matching; a maximum matching has 2 edges
        var c5 = new Graph<int>();
        for (int i = 0; i < 5; i++)
        {
            c5.AddEdge(i, (i + 1) % 5, 1);
        }

        var none = GraphAlgorithms.MinimumWeightPerfectMatching(c5);                // null
        int nu = GraphAlgorithms.MaximumCardinalityMatching(c5).Size;               // 2
        #endregion

        Assert.Equal(new Rational(9), heavy.TotalWeight);
        Assert.Equal(2, heavy.Size);
        Assert.Equal(new Rational(10), perfect!.TotalWeight);
        Assert.Equal(2, perfect.Size);
        Assert.Null(none);
        Assert.Equal(2, nu);
    }
}
