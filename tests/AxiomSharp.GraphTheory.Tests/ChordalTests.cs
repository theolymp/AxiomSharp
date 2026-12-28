using Xunit;

namespace AxiomSharp.GraphTheory.Tests;

public class ChordalTests
{
    private static bool HasChordlessCycle(Graph<int> g) => RandomGraphs.Subsets(g.Vertices.ToList()).Any(s =>
    {
        // the induced subgraph is a single cycle of length >= 4
        if (s.Count < 4 || s.Any(v => s.Count(w => w != v && g.HasEdge(v, w)) != 2))
        {
            return false;
        }

        var seen = new HashSet<int> { s[0] };
        for (int i = 0; i < s.Count; i++)
        {
            seen.UnionWith(s.Where(w => seen.Any(v => v != w && g.HasEdge(v, w))).ToList());
        }

        return seen.Count == s.Count;
    });

    [Fact]
    public void CertificatesAndOptimaAgreeWithBruteForce()
    {
        var random = new Random(4);
        int chordal = 0, other = 0;
        for (int round = 0; round < 500; round++)
        {
            var g = RandomGraphs.Next(random, round % 8, 0.5);
            var result = GraphAlgorithms.Chordality(g);
            Assert.Equal(!HasChordlessCycle(g), result.IsChordal);
            if (!result.IsChordal)
            {
                other++;
                var cycle = result.ChordlessCycle!;
                Assert.True(cycle.Count >= 4 && cycle.Distinct().Count() == cycle.Count);
                for (int i = 0; i < cycle.Count; i++)
                {
                    for (int j = i + 1; j < cycle.Count; j++)
                    {
                        Assert.Equal(j == i + 1 || (i == 0 && j == cycle.Count - 1), g.HasEdge(cycle[i], cycle[j]));
                    }
                }

                Assert.Throws<InvalidOperationException>(() => result.MaximalCliques());
                continue;
            }

            chordal++;
            var order = result.PerfectEliminationOrdering!;
            Assert.Equal(g.Vertices.Order(), order.Order());
            for (int i = 0; i < order.Count; i++)
            {
                var later = order.Skip(i + 1).Where(w => g.HasEdge(order[i], w)).ToList();
                Assert.All(later, a => Assert.All(later, b => Assert.True(a == b || g.HasEdge(a, b))));
            }

            static string Key(IEnumerable<int> c) => string.Join(",", c.Order());
            Assert.Equal(GraphAlgorithms.MaximalCliques(g).Select(Key).Order(), result.MaximalCliques().Select(Key).Order());
            var colours = result.OptimalColoring();
            Assert.All(g.Edges, e => Assert.NotEqual(colours[e.Source], colours[e.Target]));
            Assert.Equal(g.GetChromaticNumber(), colours.Values.Distinct().Count());
            var independent = result.MaximumIndependentSet();
            Assert.All(independent, a => Assert.All(independent, b => Assert.False(g.HasEdge(a, b))));
            Assert.Equal(GraphAlgorithms.MaximumIndependentSet(g).Count, independent.Count);
            var tree = result.CliqueTree();
            var edges = tree.Edges.ToList();
            // join the components to one tree, then a clique tree is a tree decomposition
            var component = Enumerable.Range(0, tree.Cliques.Count).ToArray();
            int Find(int x) => component[x] == x ? x : Find(component[x]);
            edges.ForEach(e => component[Find(e.First)] = Find(e.Second));
            for (int i = 1; i < tree.Cliques.Count; i++)
            {
                if (Find(i) != Find(0))
                {
                    component[Find(i)] = Find(0);
                    edges.Add((0, i));
                }
            }

            Assert.True(new TreeDecomposition<int>([.. tree.Cliques.Select(c => c.ToHashSet())], edges).IsValidFor(g));
        }

        Assert.True(chordal > 50 && other > 50);
    }

    [Fact]
    public void LoopsDirectionsAndEmptyGraph()
    {
        var empty = GraphAlgorithms.Chordality(new Graph<int>());
        Assert.True(empty.IsChordal);
        Assert.Empty(empty.MaximalCliques());
        Assert.Equal([2], GraphAlgorithms.Chordality(Graph<int>.Undirected((1, 1), (1, 2))).MaximumIndependentSet());
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.Chordality(new Graph<int>(true)));
    }
}
