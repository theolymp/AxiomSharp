using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.GraphTheory.Tests;

/// <summary>The edge-list factories build the same graph as repeated AddEdge calls.</summary>
public class GraphFactoryTests
{
    [Fact]
    public void WeightedUndirected()
    {
        var g = Graph<string>.Undirected(("A", "B", 4), ("B", "C", new Rational(1, 2)));
        Assert.False(g.IsDirected);
        Assert.Equal(3, g.VertexCount);
        Assert.Equal(2, g.EdgeCount);
        Assert.True(g.HasEdge("C", "B"));
        Assert.Equal(new Rational(1, 2), g.GetEdges("C").Single(e => e.Target == "B").Weight);
    }

    [Fact]
    public void UnweightedDirectedHasWeightOne()
    {
        var g = Graph<int>.Directed((1, 2), (2, 3));
        Assert.True(g.IsDirected);
        Assert.True(g.HasEdge(1, 2));
        Assert.False(g.HasEdge(2, 1));
        Assert.Equal(Rational.One, g.GetEdges(1).Single(e => e.Target == 2).Weight);
    }

    [Fact]
    public void LaterEdgeReplacesEarlierWeight()
    {
        // the graph is simple: the last weight wins, as with AddEdge
        var g = Graph<int>.Undirected((1, 2, 5), (2, 1, 7));
        Assert.Equal(1, g.EdgeCount);
        Assert.Equal(new Rational(7), g.GetEdges(1).Single(e => e.Target == 2).Weight);
    }
}
