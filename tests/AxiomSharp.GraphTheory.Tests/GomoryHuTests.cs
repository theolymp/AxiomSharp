using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.GraphTheory.Tests;

public class GomoryHuTests
{
    [Fact]
    public void EveryPairAgreesWithAllCuts()
    {
        var random = new Random(1);
        for (int round = 0; round < 150; round++)
        {
            var g = RandomGraphs.Next(random, 2 + round % 6, 0.6, minWeight: 0, maxWeight: 6);
            var tree = GraphAlgorithms.GomoryHuTree(g);
            Assert.True(tree.Tree.IsTree());
            var vertices = g.Vertices.ToList();
            var sides = RandomGraphs.Subsets(vertices).ToList();
            Rational Cut(ICollection<int> side) => RandomGraphs.Total(g.Edges.Where(e => side.Contains(e.Source) != side.Contains(e.Target)));
            foreach (var u in vertices)
            {
                foreach (var v in vertices.Where(v => v != u))
                {
                    var (weight, side) = tree.MinimumCut(u, v);
                    Assert.Equal(sides.Where(s => s.Contains(u) && !s.Contains(v)).Min(s => Cut(s)), weight);
                    Assert.True(side.Contains(u) && !side.Contains(v));
                    Assert.Equal(weight, Cut(side));
                }
            }
        }
    }

    [Fact]
    public void EdgeCases()
    {
        Assert.Equal(0, GraphAlgorithms.GomoryHuTree(new Graph<int>()).Tree.VertexCount);
        var single = new Graph<int>();
        single.AddEdge(1, 1, 5); // a loop crosses no cut
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.GomoryHuTree(single).MinimumCut(1, 1));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.GomoryHuTree(Graph<int>.Directed((1, 2))));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.GomoryHuTree(Graph<int>.Undirected((1, 2, -1))));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.GomoryHuTree(Graph<int>.Undirected((1, 2))).MinimumCut(1, 7));
    }
}
