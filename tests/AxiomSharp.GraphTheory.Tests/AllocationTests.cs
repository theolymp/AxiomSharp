using AxiomSharp.TestSupport;

namespace AxiomSharp.GraphTheory.Tests;

/// <summary>Upper bounds for the graph algorithms on a 30 by 30 grid: collections get their size at once.</summary>
public class AllocationTests
{
    // before: 206 KB
    [Fact]
    public void DijkstraSizesItsCollections()
    {
        var g = Grid(30);
        _ = GraphAlgorithms.Dijkstra(g, 0);
        Assert.InRange(Allocated.Bytes(() => _ = GraphAlgorithms.Dijkstra(g, 0)), 0, 160_000);
    }

    // before: 73 KB
    [Fact]
    public void BreadthFirstSearchWalksTheEdgesWithoutBoxing()
    {
        var g = Grid(30);
        _ = GraphAlgorithms.BreadthFirstSearch(g, 0);
        Assert.InRange(Allocated.Bytes(() => _ = GraphAlgorithms.BreadthFirstSearch(g, 0)), 0, 50_000);
    }

    // before: 139 KB
    [Fact]
    public void KruskalSizesItsCollections()
    {
        var g = Grid(30);
        _ = GraphAlgorithms.KruskalMST(g);
        Assert.InRange(Allocated.Bytes(() => _ = GraphAlgorithms.KruskalMST(g)), 0, 115_000);
    }

    // before: 162 KB
    [Fact]
    public void PrimWalksTheEdgesWithoutBoxing()
    {
        var g = Grid(30);
        _ = GraphAlgorithms.PrimMST(g, 0);
        Assert.InRange(Allocated.Bytes(() => _ = GraphAlgorithms.PrimMST(g, 0)), 0, 80_000);
    }

    private static Graph<int> Grid(int w)
    {
        var g = new Graph<int>();
        for (int i = 0; i < w * w; i++)
        {
            if (i % w + 1 < w)
            {
                g.AddEdge(i, i + 1, 1 + i % 5);
            }

            if (i + w < w * w)
            {
                g.AddEdge(i, i + w, 1 + i % 7);
            }
        }

        return g;
    }
}
