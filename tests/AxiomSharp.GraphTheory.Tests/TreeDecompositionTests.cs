using Xunit;

namespace AxiomSharp.GraphTheory.Tests;

public class TreeDecompositionTests
{
    private static int ByAllOrders(Graph<int> g) => RandomGraphs.Permutations(g.Vertices.ToList()).Min(order =>
    {
        var adjacent = g.Vertices.ToDictionary(v => v, v => g.GetEdges(v).Select(e => e.Target).Where(w => w != v).ToHashSet());
        int width = -1;
        foreach (var v in order)
        {
            var neighbours = adjacent[v].ToList();
            width = Math.Max(width, neighbours.Count);
            foreach (var a in neighbours)
            {
                adjacent[a].UnionWith(neighbours.Where(b => b != a));
                adjacent[a].Remove(v);
            }
        }

        return width;
    });

    [Fact]
    public void ExactWidthAgreesWithAllEliminationOrders()
    {
        var random = new Random(5);
        for (int round = 0; round < 150; round++)
        {
            var g = RandomGraphs.Next(random, round % 8, 0.45);
            var result = GraphAlgorithms.TreeDecomposition(g);
            Assert.True(result.Decomposition.IsValidFor(g));
            Assert.True(result.IsOptimal);
            Assert.Equal(ByAllOrders(g), result.UpperBound);
            Assert.Equal(result.UpperBound, GraphAlgorithms.Treewidth(g));
        }
    }

    [Fact]
    public void BoundsForLargerGraphs()
    {
        // a 5 x 5 grid has treewidth 5: the heuristic gives bounds around it
        var grid = new Graph<int>();
        for (int i = 0; i < 25; i++)
        {
            if (i % 5 < 4)
            {
                grid.AddEdge(i, i + 1);
            }

            if (i < 20)
            {
                grid.AddEdge(i, i + 5);
            }
        }

        var result = GraphAlgorithms.TreeDecomposition(grid);
        Assert.True(result.Decomposition.IsValidFor(grid));
        Assert.True(result.LowerBound <= 5 && result.UpperBound >= 5);
        Assert.False(result.IsOptimal);
        Assert.Throws<NotSupportedException>(() => GraphAlgorithms.Treewidth(grid));
        var path = Graph<int>.Undirected([.. Enumerable.Range(0, 40).Select(i => (i, i + 1))]);
        Assert.Equal(1, GraphAlgorithms.Treewidth(path));
    }

    [Fact]
    public void InvalidDecompositionsAreRejected()
    {
        var g = Graph<int>.Undirected((1, 2), (2, 3));
        Assert.True(new TreeDecomposition<int>([[1, 2], [2, 3]], [(0, 1)]).IsValidFor(g));
        Assert.False(new TreeDecomposition<int>([[1, 2], [3]], [(0, 1)]).IsValidFor(g));       // edge 2-3 in no bag
        Assert.False(new TreeDecomposition<int>([[1, 2], [2, 3]], []).IsValidFor(g));           // not a tree
        Assert.False(new TreeDecomposition<int>([[1, 2], [3], [2, 3]], [(0, 1), (1, 2)]).IsValidFor(g)); // vertex 2 disconnected
        Assert.Equal(-1, GraphAlgorithms.Treewidth(new Graph<int>()));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.TreeDecomposition(new Graph<int>(true)));
    }
}
