using System.Diagnostics;
using AxiomSharp.Core;
using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.GraphTheory.Tests;

public class ReviewRegressionTests
{
    [Fact]
    public void LongRingDoesNotOverflow()
    {
        const int n = 1_000_000;
        var ring = new Graph<int>();
        for (int i = 0; i < n; i++)
        {
            ring.AddEdge(i, (i + 1) % n);
        }

        Assert.Equal(n, GraphAlgorithms.MinimumCycleBasis(ring).TotalWeight);
    }

    [Fact]
    public void DeepPathsDoNotOverflow()
    {
        const int n = 100_000;
        var path = new Graph<int>(true);
        var ring = new Graph<int>();
        for (int i = 0; i < n; i++)
        {
            ring.AddEdge(i, (i + 1) % n);
            if (i > 0)
            {
                path.AddEdge(i - 1, i);
            }
        }

        Assert.Equal(n - 2, GraphAlgorithms.Dominators(path, 0).ImmediateDominators[n - 1]);
        Assert.Single(GraphAlgorithms.EarDecomposition(ring).Ears!);
        Assert.Equal(2, GraphAlgorithms.Planarity(ring).Faces!.Count);
    }

    [Fact]
    public void LoopEarsKeepTheDecompositionOpen()
    {
        var result = GraphAlgorithms.EarDecomposition(Graph<int>.Undirected((1, 1), (1, 2), (2, 3), (3, 1)));
        Assert.True(result.IsOpen);
    }

    [Fact]
    public void KuratowskiStepsEndWithTheResult()
    {
        var k5 = Graph<int>.Undirected([.. Enumerable.Range(0, 5).SelectMany(i => Enumerable.Range(i + 1, 4 - i).Select(j => (i, j)))]);
        var solution = Steps.Capture(() => GraphAlgorithms.Planarity(k5));
        var text = solution.ToString();
        Assert.DoesNotContain("planar: planar", text);
        Assert.DoesNotContain("At most four", text);
        Assert.Contains("K5", solution.Steps[^1].Description);
    }

    [Fact]
    public void SteinerTerminalLimitIsTheStatedOne()
    {
        var star = Graph<int>.Undirected([.. Enumerable.Range(1, 13).Select(i => (0, i))]);
        var error = Assert.Throws<NotSupportedException>(() => GraphAlgorithms.SteinerTree(star, Enumerable.Range(0, 14)));
        Assert.Contains("13 terminals", error.Message);
        Assert.Equal(12, GraphAlgorithms.SteinerTree(star, Enumerable.Range(0, 13))!.Weight);
    }

    [Fact]
    public void LargeCapacityIsNotQuadratic()
    {
        const int n = 1_000_000; // the quadratic version needed minutes here
        var proposers = Enumerable.Range(0, n).ToDictionary(i => i, _ => (IReadOnlyList<int>)[0]);
        var acceptors = new Dictionary<int, IReadOnlyList<int>> { [0] = [.. Enumerable.Range(0, n).Reverse()] };
        var capacities = new Dictionary<int, int> { [0] = n };
        var watch = Stopwatch.StartNew();
        var matching = GraphAlgorithms.StableMatching(proposers, acceptors, capacities);
        var first = watch.Elapsed;
        Assert.Empty(GraphAlgorithms.BlockingPairs(proposers, acceptors, matching, capacities));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(90), $"matching {first}, with check {watch.Elapsed}");
    }

    [Fact]
    public void VerticesThatCompareEqualAreNotMerged()
    {
        string composed = "\u00e9", decomposed = "e\u0301";
        Assert.NotEqual(composed, decomposed);
        Assert.Equal(0, composed.CompareTo(decomposed));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.PruferCode(Graph<string>.Undirected(("a", composed), ("a", decomposed))));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.TreeFromPruferCode(["a"], ["a", composed, decomposed]));
    }

    [Fact]
    public void PrunedSearchesAgreeWithBruteForce()
    {
        // larger than the random graphs of CoveringTests, so that the lower bounds of both searches really cut
        var random = new Random(39);
        for (int round = 0; round < 40; round++)
        {
            const int n = 13;
            bool directed = round % 2 == 1;
            double density = 0.05 + 0.02 * (round % 15);
            var edges = new List<(int, int)>();
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    if (i != j && (directed || i < j) && random.NextDouble() < density)
                    {
                        edges.Add((i, j));
                    }
                }
            }

            var graph = directed ? Graph<int>.Directed([.. edges]) : Graph<int>.Undirected([.. edges]);
            for (int v = 0; v < n; v++)
            {
                graph.AddVertex(v);
            }

            var subsets = Enumerable.Range(0, 1 << n).ToArray();
            bool Acyclic(int removed)
            {
                // peel vertices without an incoming arc (directed) or with at most one neighbour (undirected)
                int left = ((1 << n) - 1) & ~removed;
                for (bool peeled = true; peeled;)
                {
                    peeled = false;
                    for (int v = 0; v < n; v++)
                    {
                        if ((left >> v & 1) != 0 && edges.Count(e => (left >> e.Item1 & 1) != 0 && (left >> e.Item2 & 1) != 0
                            && (e.Item2 == v || (!directed && e.Item1 == v))) <= (directed ? 0 : 1))
                        {
                            left &= ~(1 << v);
                            peeled = true;
                        }
                    }
                }

                return left == 0;
            }

            int feedback = subsets.OrderBy(int.PopCount).Where(Acyclic).Select(int.PopCount).First();
            Assert.Equal(feedback, GraphAlgorithms.MinimumFeedbackVertexSet(graph).Count);
            if (!directed)
            {
                int dominating = subsets.OrderBy(int.PopCount)
                    .Where(s => Enumerable.Range(0, n).All(v => (s >> v & 1) != 0 || edges.Any(e => (e.Item1 == v && (s >> e.Item2 & 1) != 0) || (e.Item2 == v && (s >> e.Item1 & 1) != 0))))
                    .Select(int.PopCount).First();
                Assert.Equal(dominating, GraphAlgorithms.MinimumDominatingSet(graph).Count);
            }
        }
    }
}
