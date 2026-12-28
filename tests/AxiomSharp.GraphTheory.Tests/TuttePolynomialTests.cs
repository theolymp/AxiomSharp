using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.GraphTheory.Tests;

public class TuttePolynomialTests
{
    private static Multigraph<int> Build(int n, IEnumerable<(int U, int V)> edges)
    {
        var graph = new Multigraph<int>();
        for (var i = 0; i < n; i++)
        {
            graph.AddVertex(i);
        }

        foreach (var (u, v) in edges)
        {
            graph.AddEdge(u, v);
        }

        return graph;
    }

    // the defining sum over all subsets, evaluated at a point
    private static Rational SubsetSum(int n, (int U, int V)[] edges, Rational x, Rational y)
    {
        int Components(int mask)
        {
            var root = Enumerable.Range(0, n).ToArray();
            int Find(int i) => root[i] == i ? i : root[i] = Find(root[i]);
            for (var e = 0; e < edges.Length; e++)
            {
                if ((mask >> e & 1) != 0)
                {
                    root[Find(edges[e].U)] = Find(edges[e].V);
                }
            }

            return Enumerable.Range(0, n).Count(i => Find(i) == i);
        }

        var all = Components((1 << edges.Length) - 1);
        var sum = Rational.Zero;
        for (var mask = 0; mask < 1 << edges.Length; mask++)
        {
            var c = Components(mask);
            var term = Rational.One;
            for (var i = 0; i < c - all; i++)
            {
                term *= x - 1;
            }

            for (var i = 0; i < c + int.PopCount(mask) - n; i++)
            {
                term *= y - 1;
            }

            sum += term;
        }

        return sum;
    }

    [Fact]
    public void AgreesWithTheSubsetSum()
    {
        var random = new Random(36);
        for (var trial = 0; trial < 60; trial++)
        {
            var n = random.Next(1, 7);
            var edges = Enumerable.Range(0, random.Next(0, 10)).Select(_ => (random.Next(n), random.Next(n))).ToArray();
            var t = GraphAlgorithms.TuttePolynomial(Build(n, edges));
            foreach (var (x, y) in new (Rational, Rational)[] { (3, 5), (-2, 7), (new(1, 2), -3) })
            {
                Assert.Equal(SubsetSum(n, edges, x, y), t.Evaluate(x, y));
            }
        }
    }

    [Fact]
    public void KnownPolynomials()
    {
        var triangle = Graph<int>.Undirected((0, 1), (1, 2), (2, 0));
        Assert.Equal("x^2 + x + y", GraphAlgorithms.TuttePolynomial(triangle).ToString());
        Assert.Equal("y^2 + x + y", GraphAlgorithms.TuttePolynomial(Build(2, [(0, 1), (0, 1), (0, 1)])).ToString());
        Assert.Equal("1", GraphAlgorithms.TuttePolynomial(Build(3, [])).ToString());
    }

    [Fact]
    public void AgreesWithSpanningTreesAndColourings()
    {
        // 4 x 5 grid and K6
        var grid = new Graph<int>();
        for (var i = 0; i < 20; i++)
        {
            if (i % 5 < 4)
            {
                grid.AddEdge(i, i + 1);
            }

            if (i < 15)
            {
                grid.AddEdge(i, i + 5);
            }
        }

        var complete = new Graph<int>();
        for (var i = 0; i < 6; i++)
        {
            for (var j = i + 1; j < 6; j++)
            {
                complete.AddEdge(i, j);
            }
        }

        foreach (var graph in new[] { grid, complete })
        {
            var t = GraphAlgorithms.TuttePolynomial(graph);
            Assert.Equal(GraphAlgorithms.SpanningTreeCount(graph), t.SpanningTreeCount);
            Assert.Equal(GraphAlgorithms.ChromaticPolynomial(graph), t.ChromaticPolynomial());
        }

        // acyclic orientations of K_n are the n! orders; spanning trees of K_n are n^(n-2)
        var k6 = GraphAlgorithms.TuttePolynomial(complete);
        Assert.Equal(new BigInteger(720), k6.AcyclicOrientationCount);
        Assert.Equal(new BigInteger(1296), k6.SpanningTreeCount);
        // T(2,2) = 2^m
        Assert.Equal((Rational)32768, k6.Evaluate(2, 2));
        // nowhere-zero flows of K4 over a group of order k: (k-1)(k-2)(k-3)
        var k4 = GraphAlgorithms.TuttePolynomial(Build(4, [(0, 1), (0, 2), (0, 3), (1, 2), (1, 3), (2, 3)])).FlowPolynomial();
        Assert.Equal((Rational)24, k4.Evaluate(5));
    }

    [Fact]
    public void LargestDocumentedGraphs()
    {
        var k9 = Build(9, from i in Enumerable.Range(0, 9) from j in Enumerable.Range(i + 1, 8 - i) select (i, j));
        Assert.Equal(BigInteger.Pow(9, 7), GraphAlgorithms.TuttePolynomial(k9).SpanningTreeCount);

        var grid = new Graph<int>();
        for (var i = 0; i < 64; i++)
        {
            if (i % 8 < 7)
            {
                grid.AddEdge(i, i + 1);
            }

            if (i < 56)
            {
                grid.AddEdge(i, i + 8);
            }
        }

        Assert.Equal(GraphAlgorithms.SpanningTreeCount(grid), GraphAlgorithms.TuttePolynomial(grid).SpanningTreeCount);
    }

    [Fact]
    public void Limits()
    {
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.TuttePolynomial(new Graph<int>(isDirected: true)));
        Assert.Throws<NotSupportedException>(() => GraphAlgorithms.TuttePolynomial(Build(2, Enumerable.Repeat((0, 1), 201))));
    }
}
