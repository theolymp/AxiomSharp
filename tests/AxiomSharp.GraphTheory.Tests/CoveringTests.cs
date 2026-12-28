using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.GraphTheory.Tests;

public class CoveringTests
{
    [Fact]
    public void SteinerTreeAgreesWithAllEdgeSets()
    {
        var random = new Random(10);
        for (int round = 0; round < 120; round++)
        {
            var g = RandomGraphs.Next(random, 1 + round % 6, 0.6, minWeight: 0, maxWeight: 5);
            var terminals = g.Vertices.Where(_ => random.Next(2) == 0).ToList();
            bool Connects(IEnumerable<Graph<int>.Edge<int>> edges)
            {
                var h = new Graph<int>();
                terminals.ForEach(h.AddVertex);
                foreach (var e in edges)
                {
                    h.AddEdge(e.Source, e.Target);
                }

                return terminals.All(t => RandomGraphs.Reaches(h, terminals[0], t));
            }

            var costs = RandomGraphs.Subsets(g.Edges.ToList()).Where(Connects).Select(RandomGraphs.Total).ToList();
            var result = GraphAlgorithms.SteinerTree(g, terminals);
            Assert.Equal(costs.Count == 0, result is null);
            if (result is not null)
            {
                Assert.Equal(costs.Min(), result.Weight);
                Assert.Equal(result.Weight, RandomGraphs.Total(result.Edges));
                Assert.True(Connects(result.Edges));
                Assert.Equal(result.Edges.Count == 0 ? 0 : result.Edges.SelectMany(e => new[] { e.Source, e.Target }).Distinct().Count() - 1, result.Edges.Count);
            }
        }

        Assert.Throws<ArgumentException>(() => GraphAlgorithms.SteinerTree(Graph<int>.Undirected((1, 2)), [3]));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.SteinerTree(new Graph<int>(true), []));
        var star = Graph<int>.Undirected([.. Enumerable.Range(1, 15).Select(i => (0, i))]);
        Assert.Throws<NotSupportedException>(() => GraphAlgorithms.SteinerTree(star, Enumerable.Range(1, 15)));
    }

    private static bool Acyclic(Graph<int> g, ICollection<int> removed)
    {
        var h = g.Clone();
        foreach (var v in removed)
        {
            h.RemoveVertex(v);
        }

        if (h.IsDirected)
        {
            return GraphAlgorithms.TopologicalSort(h) is not null;
        }

        var root = h.Vertices.ToDictionary(v => v, v => v);
        int Find(int x) => root[x] == x ? x : Find(root[x]);
        foreach (var e in h.Edges)
        {
            int a = Find(e.Source), b = Find(e.Target);
            if (a == b)
            {
                return false;
            }

            root[a] = b;
        }

        return true;
    }

    [Fact]
    public void DominatingAndFeedbackSetsAgreeWithAllSubsets()
    {
        var random = new Random(11);
        for (int round = 0; round < 250; round++)
        {
            bool directed = round % 2 == 0;
            var g = RandomGraphs.Next(random, round % 8, 0.4, directed);
            if (round % 5 == 0 && g.VertexCount > 0)
            {
                g.AddEdge(0, 0);
            }

            var subsets = RandomGraphs.Subsets(g.Vertices.ToList()).ToList();
            var feedback = GraphAlgorithms.MinimumFeedbackVertexSet(g);
            Assert.True(Acyclic(g, feedback));
            Assert.Equal(subsets.Where(s => Acyclic(g, s)).Min(s => s.Count), feedback.Count);
            if (!directed)
            {
                bool Dominates(List<int> s) => g.Vertices.All(v => s.Contains(v) || s.Exists(u => g.HasEdge(u, v)));
                var set = GraphAlgorithms.MinimumDominatingSet(g);
                Assert.True(Dominates(set));
                Assert.Equal(subsets.Where(Dominates).Min(s => s.Count), set.Count);
            }
        }

        Assert.Throws<ArgumentException>(() => GraphAlgorithms.MinimumDominatingSet(new Graph<int>(true)));
        var large = Graph<int>.Undirected([.. Enumerable.Range(0, 51).Select(i => (i, i + 1))]);
        Assert.Throws<NotSupportedException>(() => GraphAlgorithms.MinimumDominatingSet(large));
        Assert.Throws<NotSupportedException>(() => GraphAlgorithms.MinimumFeedbackVertexSet(large));
        Assert.Throws<NotSupportedException>(() => GraphAlgorithms.MinimumFeedbackVertexSet(Graph<int>.Undirected([.. Enumerable.Range(0, 30).Select(i => (i, i + 1))])));

        // 12 separate squares: without solving component by component this search would not end
        var squares = Graph<int>.Undirected([.. Enumerable.Range(0, 48).Select(i => (i, i % 4 == 3 ? i - 3 : i + 1))]);
        Assert.Equal(24, GraphAlgorithms.MinimumDominatingSet(squares).Count);
    }
}
