using Xunit;

namespace AxiomSharp.GraphTheory.Tests;

public class DegreeSequenceTests
{
    [Fact]
    public void GraphicalSequencesAreThoseOfAllGraphs()
    {
        for (int n = 0; n <= 5; n++)
        {
            var pairs = Enumerable.Range(0, n).SelectMany(i => Enumerable.Range(i + 1, n - i - 1).Select(j => (i, j))).ToList();
            var real = RandomGraphs.Subsets(pairs)
                .Select(s => string.Join(",", Enumerable.Range(0, n).Select(v => s.Count(e => e.i == v || e.j == v)))).ToHashSet();
            IEnumerable<int[]> all = [[]];
            for (int i = 0; i < n; i++)
            {
                all = all.SelectMany(head => Enumerable.Range(0, n + 1).Select(d => head.Append(d).ToArray()));
            }

            foreach (var degrees in all)
            {
                bool expected = real.Contains(string.Join(",", degrees));
                Assert.Equal(expected, GraphAlgorithms.IsGraphicalDegreeSequence(degrees));
                var g = GraphAlgorithms.HavelHakimi(degrees);
                Assert.Equal(expected, g is not null);
                if (g is not null)
                {
                    Assert.Equal(degrees, Enumerable.Range(0, n).Select(g.GetDegree));
                    Assert.All(g.Edges, e => Assert.NotEqual(e.Source, e.Target));
                }
            }
        }

        Assert.False(GraphAlgorithms.IsGraphicalDegreeSequence([-1, 1]));
    }

    [Fact]
    public void PruferCodeIsABijection()
    {
        var trees = new HashSet<string>();
        for (int code = 0; code < 125; code++)
        {
            int[] word = [code / 25, code / 5 % 5, code % 5];
            var tree = GraphAlgorithms.TreeFromPruferCode(word);
            Assert.True(tree.IsTree());
            Assert.Equal(word, GraphAlgorithms.PruferCode(tree));
            trees.Add(string.Join(" ", tree.Edges.Select(e => $"{Math.Min(e.Source, e.Target)}{Math.Max(e.Source, e.Target)}").Order()));
        }

        Assert.Equal(125, trees.Count); // Cayley: 5^3 labelled trees
        Assert.Empty(GraphAlgorithms.PruferCode(Graph<int>.Undirected((1, 2))));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.PruferCode(Graph<int>.Undirected((1, 2), (2, 3), (3, 1))));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.TreeFromPruferCode([5]));
    }

    [Fact]
    public void LineGraphsFollowTheDefinition()
    {
        var random = new Random(9);
        for (int round = 0; round < 100; round++)
        {
            bool directed = round % 2 == 0;
            var g = RandomGraphs.Next(random, round % 6, 0.5, directed);
            var line = GraphAlgorithms.LineGraph(g);
            Assert.Equal(g.EdgeCount, line.VertexCount);
            foreach (var e in line.Vertices)
            {
                foreach (var f in line.Vertices)
                {
                    bool expected = directed
                        ? e.Target == f.Source
                        : e != f && new[] { e.Source, e.Target }.Intersect([f.Source, f.Target]).Any();
                    Assert.Equal(expected, line.HasEdge(e, f));
                }
            }
        }
    }
}
