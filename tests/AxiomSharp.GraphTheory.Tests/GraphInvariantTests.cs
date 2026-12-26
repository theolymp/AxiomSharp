using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.GraphTheory;

namespace AxiomSharp.GraphTheory.Tests;

public class GraphInvariantTests
{
    private static Graph<int> Complete(int n) => Graph<int>.Undirected([.. from i in Enumerable.Range(0, n) from j in Enumerable.Range(0, i) select (i, j)]);

    private static Graph<int> Cycle(int n) => Graph<int>.Undirected([.. Enumerable.Range(0, n).Select(i => (i, (i + 1) % n))]);

    // outer cycle 0..4, inner star 5..9
    private static Graph<int> Petersen() => Graph<int>.Undirected(
        [.. Enumerable.Range(0, 5).SelectMany(i => new[] { (i, (i + 1) % 5), (i, i + 5), (i + 5, ((i + 2) % 5) + 5) })]);

    private static Graph<int> Random(int n, double density, Random random, int weights = 1)
    {
        var g = new Graph<int>();
        for (int i = 0; i < n; i++)
        {
            g.AddVertex(i);
            for (int j = 0; j < i; j++)
            {
                if (random.NextDouble() < density)
                {
                    g.AddEdge(i, j, random.Next(1, weights + 1));
                }
            }
        }

        return g;
    }

    [Fact]
    public void SpanningTrees()
    {
        Assert.Equal(BigInteger.Pow(12, 10), GraphAlgorithms.SpanningTreeCount(Complete(12)));   // n^(n-2)
        Assert.Equal(7, GraphAlgorithms.SpanningTreeCount(Cycle(7)));
        Assert.Equal(2000, GraphAlgorithms.SpanningTreeCount(Petersen()));                       // eigenvalues: 2^5 * 5^4 / 10

        var split = Graph<int>.Undirected((1, 2), (3, 4));
        Assert.Equal(0, GraphAlgorithms.SpanningTreeCount(split));

        // triangle with the weights 1/2, 3, 5: 3/2 + 5/2 + 15 = 19
        var triangle = Graph<string>.Undirected(("a", "b", new Rational(1, 2)), ("b", "c", 3), ("c", "a", 5));
        Assert.Equal(new Rational(19), GraphAlgorithms.SpanningTreeWeightSum(triangle));

        // 2 has the parent 1 or 3, 3 the parent 1 or 2, but not each other: 3 trees from 1; nothing reaches 1 from 2
        var directed = Graph<int>.Directed((1, 2), (1, 3), (2, 3), (3, 2));
        Assert.Equal(3, GraphAlgorithms.ArborescenceCount(directed, 1));
        Assert.Equal(0, GraphAlgorithms.ArborescenceCount(directed, 2));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.SpanningTreeCount(directed));
    }

    [Fact]
    public void EdgeLookup()
    {
        var g = Graph<string>.Undirected(("a", "b", 3));
        Assert.Equal(new Rational(3), g.GetEdge("b", "a")!.Weight);
        Assert.Null(g.GetEdge("a", "c"));
        Assert.Null(Graph<int>.Directed((1, 2)).GetEdge(2, 1));
    }

    [Fact]
    public void ChromaticPolynomials()
    {
        // triangle: k(k-1)(k-2); cycle: (k-1)^n + (-1)^n (k-1)
        Assert.Equal(Polynomial.Of(0, 2, -3, 1), GraphAlgorithms.ChromaticPolynomial(Cycle(3)));
        Assert.Equal((Rational)(BigInteger.Pow(4, 9) - 4), GraphAlgorithms.ChromaticPolynomial(Cycle(9)).Evaluate(5));

        // the Petersen graph has 120 colourings with three colours and 12960 with four
        var petersen = GraphAlgorithms.ChromaticPolynomial(Petersen());
        Assert.Equal([0, 0, 0, 120, 12960], Enumerable.Range(0, 5).Select(k => (int)petersen.Evaluate(k).Numerator));

        // a ladder of 100 rungs: k(k-1)(k^2-3k+3)^99
        var ladder = new Graph<int>();
        for (int i = 0; i < 100; i++)
        {
            ladder.AddEdge(2 * i, (2 * i) + 1);
            if (i > 0)
            {
                ladder.AddEdge(2 * i, (2 * i) - 2);
                ladder.AddEdge((2 * i) + 1, (2 * i) - 1);
            }
        }

        Assert.Equal((Rational)(6 * BigInteger.Pow(3, 99)), GraphAlgorithms.ChromaticPolynomial(ladder).Evaluate(3));

        var loop = Graph<int>.Undirected((1, 1), (1, 2));
        Assert.True(GraphAlgorithms.ChromaticPolynomial(loop).IsZero);
        Assert.Equal(Polynomial.Of(1), GraphAlgorithms.ChromaticPolynomial(new Graph<int>()));
    }

    [Fact]
    public void ChromaticPolynomialCountsColouringsByBruteForce()
    {
        var random = new Random(5);
        for (int run = 0; run < 25; run++)
        {
            var g = Random(6, 0.5, random);
            var edges = g.Edges.ToList();
            int proper = Enumerable.Range(0, 729).Count(code => edges.TrueForAll(e => Digit(code, e.Source) != Digit(code, e.Target)));
            Assert.Equal((Rational)proper, GraphAlgorithms.ChromaticPolynomial(g).Evaluate(3));
        }

        static int Digit(int code, int place) => code / (int)Math.Pow(3, place) % 3;
    }

    [Fact]
    public void CliquesIndependentSetsAndCovers()
    {
        Assert.Equal(2, GraphAlgorithms.MaximumClique(Petersen()).Count);
        Assert.Equal(4, GraphAlgorithms.MaximumIndependentSet(Petersen()).Count);
        Assert.Equal(6, GraphAlgorithms.MinimumVertexCover(Petersen()).Count);
        Assert.Equal(15, GraphAlgorithms.MaximalCliques(Petersen()).Count());                    // its edges
        Assert.Equal([5], GraphAlgorithms.MaximalCliques(Complete(5)).Select(c => c.Count));
        Assert.Empty(GraphAlgorithms.MaximumClique(new Graph<int>()));

        // a vertex with a loop must be in every cover
        Assert.Equal([1], GraphAlgorithms.MinimumVertexCover(Graph<int>.Undirected((1, 1), (1, 2))));

        var random = new Random(7);
        for (int run = 0; run < 25; run++)
        {
            var g = Random(9, 0.5, random);
            int[] sizes = [.. Enumerable.Range(0, 512).Where(s => Members(s).All(u => Members(s).All(v => u == v || g.HasEdge(u, v)))).Select(s => BitOperations.PopCount((uint)s))];
            Assert.Equal(sizes.Max(), GraphAlgorithms.MaximumClique(g).Count);
            Assert.Equal(sizes.Max(), GraphAlgorithms.MaximalCliques(g).Max(c => c.Count));
            var cover = GraphAlgorithms.MinimumVertexCover(g).ToHashSet();
            Assert.All(g.Edges, e => Assert.True(cover.Contains(e.Source) || cover.Contains(e.Target)));
        }

        static int[] Members(int set) => [.. Enumerable.Range(0, 9).Where(i => (set >> i & 1) != 0)];
    }

    [Fact]
    public void Isomorphisms()
    {
        var random = new Random(3);
        for (int run = 0; run < 20; run++)
        {
            var g = Random(12, 0.4, random, weights: 3);
            int[] names = [.. Enumerable.Range(100, 12)];
            random.Shuffle(names);
            var h = new Graph<string>();
            foreach (int v in g.Vertices.Reverse())
            {
                h.AddVertex($"v{names[v]}");
            }

            foreach (var e in g.Edges)
            {
                h.AddEdge($"v{names[e.Source]}", $"v{names[e.Target]}", e.Weight);
            }

            var map = GraphAlgorithms.FindIsomorphism(g, h, compareWeights: true)!;
            Assert.Equal(12, map.Values.Distinct().Count());
            Assert.All(g.Edges, e => Assert.Equal(e.Weight, h.GetEdge(map[e.Source], map[e.Target])!.Weight));
        }

        // both are 2-regular with six vertices, so colour refinement alone cannot tell them apart
        var twoTriangles = Graph<int>.Undirected((0, 1), (1, 2), (2, 0), (3, 4), (4, 5), (5, 3));
        Assert.False(GraphAlgorithms.AreIsomorphic(Cycle(6), twoTriangles));

        // the direction and the weight matter
        Assert.False(GraphAlgorithms.AreIsomorphic(Graph<int>.Directed((1, 2), (1, 3)), Graph<int>.Directed((2, 1), (3, 1))));
        var light = Graph<int>.Undirected((1, 2, 1));
        var heavy = Graph<int>.Undirected((1, 2, 2));
        Assert.True(GraphAlgorithms.AreIsomorphic(light, heavy));
        Assert.False(GraphAlgorithms.AreIsomorphic(light, heavy, compareWeights: true));
        Assert.Empty(GraphAlgorithms.FindIsomorphism(new Graph<int>(), new Graph<int>())!);
    }

    [Fact]
    public void Automorphisms()
    {
        Assert.Equal(120, GraphAlgorithms.AutomorphismCount(Petersen()));                        // the symmetric group S5
        Assert.Equal(14, GraphAlgorithms.AutomorphismCount(Cycle(7)));                           // dihedral group
        Assert.Equal(7, GraphAlgorithms.AutomorphismCount(Graph<int>.Directed([.. Enumerable.Range(0, 7).Select(i => (i, (i + 1) % 7))])));
        Assert.Equal(Enumerable.Range(1, 15).Aggregate(BigInteger.One, (p, k) => p * k), GraphAlgorithms.AutomorphismCount(Complete(15)));
        Assert.Equal(1, GraphAlgorithms.AutomorphismCount(Graph<int>.Undirected((1, 2, 1), (2, 3, 2)), compareWeights: true));
    }
}
