using Xunit;

namespace AxiomSharp.GraphTheory.Tests;

public class DominatorTests
{
    [Fact]
    public void AgreesWithVertexDeletion()
    {
        var random = new Random(2);
        for (int round = 0; round < 300; round++)
        {
            var g = RandomGraphs.Next(random, 1 + round % 7, 0.3, directed: true);
            if (round % 3 == 0)
            {
                g.AddEdge(0, 0);
            }

            var tree = GraphAlgorithms.Dominators(g, 0);
            var reachable = g.Vertices.Where(v => RandomGraphs.Reaches(g, 0, v)).ToList();
            bool Dom(int a, int b) => a == b || a == 0 || !RandomGraphs.Reaches(g, 0, b, without: a);
            Assert.Equal(reachable.Count - 1, tree.ImmediateDominators.Count);
            foreach (var a in reachable)
            {
                Assert.All(reachable, b => Assert.Equal(Dom(a, b), tree.Dominates(a, b)));
                var frontier = reachable.Where(y => reachable.Any(p => g.HasEdge(p, y) && Dom(a, p)) && !(a != y && Dom(a, y)));
                Assert.Equal(frontier.Order(), tree.DominanceFrontiers[a].Order());
                if (a != 0)
                {
                    // the immediate dominator is the strict dominator that all other strict dominators dominate
                    var strict = reachable.Where(d => d != a && Dom(d, a)).ToList();
                    Assert.Equal(strict.Single(d => strict.All(other => Dom(other, d))), tree.ImmediateDominators[a]);
                }
            }
        }
    }

    [Fact]
    public void EdgeCases()
    {
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.Dominators(Graph<int>.Undirected((1, 2)), 1));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.Dominators(new Graph<int>(true), 1));
        var tree = GraphAlgorithms.Dominators(Graph<int>.Directed((1, 2), (3, 2)), 1);
        Assert.Throws<ArgumentException>(() => tree.Dominates(1, 3));
    }
}
