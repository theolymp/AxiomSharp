using Xunit;

namespace AxiomSharp.GraphTheory.Tests;

public class TransitiveReductionTests
{
    private static List<bool> Closure(Graph<int> g) => [.. g.Vertices.Order().SelectMany(u => g.Vertices.Order().Select(v => RandomGraphs.Reaches(g, u, v)))];

    [Fact]
    public void KeepsReachabilityAndNothingIsSuperfluous()
    {
        var random = new Random(3);
        for (int round = 0; round < 300; round++)
        {
            var g = RandomGraphs.Next(random, 1 + round % 6, 0.35, directed: true);
            if (round % 2 == 0)
            {
                // make it acyclic: the reduction is then a subgraph
                foreach (var e in g.Edges.Where(e => e.Source > e.Target).ToList())
                {
                    g.RemoveEdge(e.Source, e.Target);
                }
            }

            var reduced = GraphAlgorithms.TransitiveReduction(g);
            Assert.Equal(Closure(g), Closure(reduced));
            if (round % 2 == 0)
            {
                Assert.All(reduced.Edges, e => Assert.True(g.HasEdge(e.Source, e.Target)));
            }

            // fewest arcs: no graph on the same vertices with fewer arcs has the same reachability
            if (g.VertexCount <= 4)
            {
                var arcs = g.Vertices.SelectMany(u => g.Vertices.Where(v => v != u).Select(v => (u, v))).ToList();
                var wanted = Closure(g);
                Assert.Equal(reduced.EdgeCount, RandomGraphs.Subsets(arcs).Where(set =>
                {
                    var h = Graph<int>.Directed([.. set]);
                    foreach (var v in g.Vertices)
                    {
                        h.AddVertex(v);
                    }

                    return Closure(h).SequenceEqual(wanted);
                }).Min(set => set.Count));
            }
        }
    }

    [Fact]
    public void EdgeCases()
    {
        Assert.Equal(0, GraphAlgorithms.TransitiveReduction(new Graph<int>(true)).VertexCount);
        Assert.Equal(0, GraphAlgorithms.TransitiveReduction(Graph<int>.Directed((1, 1))).EdgeCount);
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.TransitiveReduction(new Graph<int>()));
    }
}
