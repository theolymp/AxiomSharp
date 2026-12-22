using AxiomSharp.Core.NumberSystems;
using AxiomSharp.GraphTheory;

namespace AxiomSharp.GraphTheory.Tests;

public class GraphTests
{
    [Fact]
    public void Graph_Creation_Works()
    {
        var graph = new Graph<int>(isDirected: false);
        graph.AddVertex(1);
        graph.AddVertex(2);
        graph.AddEdge(1, 2);

        Assert.Equal(2, graph.VertexCount);
        Assert.Equal(1, graph.EdgeCount);
        Assert.True(graph.HasEdge(1, 2));
        Assert.True(graph.HasEdge(2, 1)); // Undirected
    }

    [Fact]
    public void DirectedGraph_Creation_Works()
    {
        var graph = new Graph<int>(isDirected: true);
        graph.AddVertex(1);
        graph.AddVertex(2);
        graph.AddEdge(1, 2);

        Assert.Equal(2, graph.VertexCount);
        Assert.Equal(1, graph.EdgeCount);
        Assert.True(graph.HasEdge(1, 2));
        Assert.False(graph.HasEdge(2, 1)); // Directed
    }

    [Fact]
    public void Graph_Degree_Calculations()
    {
        var graph = new Graph<int>(isDirected: false);
        graph.AddEdge(1, 2);
        graph.AddEdge(1, 3);
        graph.AddEdge(2, 3);

        Assert.Equal(2, graph.GetDegree(1));
        Assert.Equal(2, graph.GetDegree(2));
        Assert.Equal(2, graph.GetDegree(3));
    }

    [Fact]
    public void DirectedGraph_InOutDegree()
    {
        var graph = new Graph<int>(isDirected: true);
        graph.AddEdge(1, 2);
        graph.AddEdge(1, 3);
        graph.AddEdge(2, 3);

        Assert.Equal(2, graph.GetOutDegree(1));
        Assert.Equal(0, graph.GetInDegree(1));
        Assert.Equal(1, graph.GetOutDegree(2));
        Assert.Equal(1, graph.GetInDegree(2));
        Assert.Equal(0, graph.GetOutDegree(3));
        Assert.Equal(2, graph.GetInDegree(3));
    }

    [Fact]
    public void Replacing_an_edge_keeps_the_degrees_and_index_consistent()
    {
        // Simple graph: a second AddEdge between the same endpoints replaces the first one. The in-degree of 3 stays 2
        // (edges 1->3 and 2->3), the out-degree of 1 stays 1, and the replaced weight is the new one.
        var directed = new Graph<int>(isDirected: true);
        directed.AddEdge(1, 3, 5);
        directed.AddEdge(2, 3);
        directed.AddEdge(1, 3, 7);
        Assert.Equal(2, directed.GetInDegree(3));
        Assert.Equal(1, directed.GetOutDegree(1));
        Assert.Equal(7, directed.GetEdges(1).Single(e => e.Target == 3).Weight.ToDouble());
        Assert.True(directed.RemoveEdge(1, 3));
        Assert.Equal(1, directed.GetInDegree(3));
        Assert.False(directed.HasEdge(1, 3));

        // Undirected: the replacement covers both stored directions, so the neighbour set has one entry per pair
        var undirected = new Graph<int>(isDirected: false);
        undirected.AddEdge(1, 2, 1);
        undirected.AddEdge(2, 1, 4);
        Assert.Equal(1, undirected.GetDegree(1));
        Assert.True(undirected.HasEdge(1, 2) && undirected.HasEdge(2, 1));
        Assert.Equal(4, undirected.GetEdges(1).Single().Weight.ToDouble());
    }

    [Fact]
    public void Graph_IsConnected()
    {
        var connected = new Graph<int>(isDirected: false);
        connected.AddEdge(1, 2);
        connected.AddEdge(2, 3);
        connected.AddEdge(3, 4);

        Assert.True(connected.IsConnected());

        var disconnected = new Graph<int>(isDirected: false);
        disconnected.AddEdge(1, 2);
        disconnected.AddEdge(3, 4);

        Assert.False(disconnected.IsConnected());
    }

    [Fact]
    public void Graph_IsTree()
    {
        var tree = new Graph<int>(isDirected: false);
        tree.AddEdge(1, 2);
        tree.AddEdge(1, 3);
        tree.AddEdge(2, 4);
        tree.AddEdge(2, 5);

        Assert.True(tree.IsTree());

        var notTree = new Graph<int>(isDirected: false);
        notTree.AddEdge(1, 2);
        notTree.AddEdge(2, 3);
        notTree.AddEdge(3, 1); // Creates cycle

        Assert.False(notTree.IsTree());
    }

    [Fact]
    public void Graph_HasCycle()
    {
        var acyclic = new Graph<int>(isDirected: false);
        acyclic.AddEdge(1, 2);
        acyclic.AddEdge(2, 3);
        acyclic.AddEdge(3, 4);

        Assert.False(acyclic.HasCycle());

        var cyclic = new Graph<int>(isDirected: false);
        cyclic.AddEdge(1, 2);
        cyclic.AddEdge(2, 3);
        cyclic.AddEdge(3, 1);

        Assert.True(cyclic.HasCycle());
    }

    [Fact]
    public void Graph_IsBipartite()
    {
        var bipartite = new Graph<int>(isDirected: false);
        bipartite.AddEdge(1, 2);
        bipartite.AddEdge(2, 3);
        bipartite.AddEdge(3, 4);
        bipartite.AddEdge(4, 1);

        Assert.True(bipartite.IsBipartite(out var p1, out var p2));
        Assert.NotNull(p1);
        Assert.NotNull(p2);
        Assert.Equal(2, p1!.Count);
        Assert.Equal(2, p2!.Count);

        var notBipartite = new Graph<int>(isDirected: false);
        notBipartite.AddEdge(1, 2);
        notBipartite.AddEdge(2, 3);
        notBipartite.AddEdge(3, 1); // Odd cycle

        Assert.False(notBipartite.IsBipartite(out _, out _));
    }

    [Fact]
    public void Graph_IsComplete()
    {
        var complete = new Graph<int>(isDirected: false);
        complete.AddEdge(1, 2);
        complete.AddEdge(1, 3);
        complete.AddEdge(2, 3);

        Assert.True(complete.IsComplete());

        var notComplete = new Graph<int>(isDirected: false);
        notComplete.AddEdge(1, 2);
        notComplete.AddEdge(1, 3);
        notComplete.AddVertex(4);

        Assert.False(notComplete.IsComplete());
    }

    [Fact]
    public void Graph_IsPlanar()
    {
        var planar = new Graph<int>(isDirected: false);
        planar.AddEdge(1, 2);
        planar.AddEdge(2, 3);
        planar.AddEdge(3, 4);
        planar.AddEdge(4, 1);
        planar.AddEdge(1, 3);

        Assert.True(planar.IsPlanar());

        // K5 - complete graph on 5 vertices (non-planar)
        var k5 = new Graph<int>(isDirected: false);
        for (int i = 1; i <= 5; i++)
        {
            for (int j = i + 1; j <= 5; j++)
            {
                k5.AddEdge(i, j);
            }
        }

        Assert.False(k5.IsPlanar());
    }

    [Fact]
    public void Graph_ChromaticNumber()
    {
        var graph = new Graph<int>(isDirected: false);
        graph.AddEdge(1, 2);
        graph.AddEdge(2, 3);
        graph.AddEdge(3, 4);
        graph.AddEdge(4, 1);

        var chromaticNumber = graph.GetChromaticNumber();
        Assert.Equal(2, chromaticNumber); // Bipartite graph needs 2 colors

        var triangle = new Graph<int>(isDirected: false);
        triangle.AddEdge(1, 2);
        triangle.AddEdge(2, 3);
        triangle.AddEdge(3, 1);

        Assert.Equal(3, triangle.GetChromaticNumber()); // Triangle needs 3 colors
    }

    [Fact]
    public void Graph_AdjacencyMatrix()
    {
        var graph = new Graph<int>(isDirected: false);
        graph.AddEdge(1, 2, new Rational(5));
        graph.AddEdge(2, 3, new Rational(3));

        var matrix = graph.GetAdjacencyMatrix();

        Assert.Equal(3, matrix.GetLength(0));
        Assert.Equal(3, matrix.GetLength(1));
        Assert.Equal(new Rational(5), matrix[0, 1]);
        Assert.Equal(new Rational(5), matrix[1, 0]); // Undirected
        Assert.Equal(new Rational(3), matrix[1, 2]);
        Assert.Equal(Rational.Zero, matrix[0, 2]);
    }

    [Fact]
    public void Graph_RemoveVertex()
    {
        var graph = new Graph<int>(isDirected: false);
        graph.AddEdge(1, 2);
        graph.AddEdge(2, 3);
        graph.AddEdge(3, 4);

        Assert.True(graph.RemoveVertex(2));
        Assert.Equal(3, graph.VertexCount);
        Assert.Equal(1, graph.EdgeCount); // Only 3-4 edge remains
        Assert.False(graph.HasEdge(1, 2));
        Assert.False(graph.HasEdge(2, 3));
        Assert.True(graph.HasEdge(3, 4));
    }

    [Fact]
    public void Graph_GetNeighbors()
    {
        var graph = new Graph<int>(isDirected: false);
        graph.AddEdge(1, 2);
        graph.AddEdge(1, 3);
        graph.AddEdge(1, 4);

        var neighbors = graph.GetNeighbors(1).ToList();
        Assert.Equal(3, neighbors.Count);
        Assert.Contains(2, neighbors);
        Assert.Contains(3, neighbors);
        Assert.Contains(4, neighbors);
    }
}
