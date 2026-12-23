using AxiomSharp.Core.NumberSystems;
using AxiomSharp.GraphTheory;

namespace AxiomSharp.GraphTheory.Tests;

/// <summary>Blossom algorithm: maximum-weight, maximum-cardinality and minimum-weight perfect matchings of general graphs,
/// checked against exhaustive enumeration of all matchings.</summary>
public class GeneralMatchingTests
{
    private static Rational R(long n, long d = 1) => new(n, d);

    /// <summary>Best (size, weight) by exhaustive search: every edge set without common vertices.</summary>
    private static (int Size, Rational Weight) BruteForce(int n, List<(int I, int J, Rational W)> edges, bool maximumCardinality, bool minimise = false)
    {
        (int Size, Rational Weight)? best = null;
        var used = new bool[n];
        void Visit(int k, int size, Rational weight)
        {
            if (k == edges.Count)
            {
                bool better = best is not { } b
                    || (maximumCardinality
                        ? size > b.Size || (size == b.Size && (minimise ? weight < b.Weight : weight > b.Weight))
                        : weight > b.Weight);
                if (better)
                {
                    best = (size, weight);
                }

                return;
            }
            Visit(k + 1, size, weight);
            var (i, j, w) = edges[k];
            if (!used[i] && !used[j])
            {
                used[i] = used[j] = true;
                Visit(k + 1, size + 1, weight + w);
                used[i] = used[j] = false;
            }
        }
        Visit(0, 0, Rational.Zero);
        return best!.Value;
    }

    private static Graph<int> Build(int n, List<(int I, int J, Rational W)> edges)
    {
        var g = new Graph<int>();
        for (int v = 0; v < n; v++)
        {
            g.AddVertex(v);
        }

        foreach (var (i, j, w) in edges)
        {
            g.AddEdge(i, j, w);
        }

        return g;
    }

    private static void AssertIsMatching(GraphAlgorithms.WeightedMatchingResult<int> m, List<(int I, int J, Rational W)> edges)
    {
        var seen = new HashSet<int>();
        foreach (var p in m.Pairs)
        {
            Assert.True(seen.Add(p.Left) && seen.Add(p.Right), "vertex used twice");
            Assert.Contains(edges, e => ((e.I == p.Left && e.J == p.Right) || (e.I == p.Right && e.J == p.Left)) && e.W == p.Weight);
        }
    }

    [Fact]
    public void Odd_cycle_needs_a_blossom()
    {
        // triangle 0-1-2 (w01 = 6, w12 = 5, w02 = 4) with pendant edges 2-3 (3) and 0-4 (2). The matchings with two edges are
        // {01, 23} = 9, {12, 04} = 7 and {23, 04} = 5; the single edges weigh at most 6, so the optimum is 9. The search
        // from the free vertices 3 and 4 meets the odd cycle 0-1-2, which must be shrunk to a blossom.
        List<(int, int, Rational)> edges = [(0, 1, 6), (1, 2, 5), (0, 2, 4), (2, 3, 3), (0, 4, 2)];
        var m = GraphAlgorithms.MaximumWeightMatching(Build(5, edges));
        Assert.Equal(R(9), m.TotalWeight);
        Assert.Equal(2, m.Size);
    }

    [Fact]
    public void Petersen_graph_has_a_perfect_matching()
    {
        // outer 5-cycle 0..4, inner pentagram 5..9, spokes i - i+5: 15 edges, unit weights; a perfect matching has 5 edges
        var g = new Graph<int>();
        for (int i = 0; i < 5; i++)
        {
            g.AddEdge(i, (i + 1) % 5, 1);
            g.AddEdge(5 + i, 5 + (i + 2) % 5, 1);
            g.AddEdge(i, i + 5, 1);
        }
        var m = GraphAlgorithms.MaximumCardinalityMatching(g);
        Assert.Equal(5, m.Size);
        var perfect = GraphAlgorithms.MinimumWeightPerfectMatching(g);
        Assert.NotNull(perfect);
        Assert.Equal(R(5), perfect!.TotalWeight);
    }

    [Fact]
    public void No_perfect_matching_in_a_star()
    {
        // K_{1,3}: only one edge can be matched
        var g = new Graph<int>();
        g.AddEdge(0, 1, 1); g.AddEdge(0, 2, 1); g.AddEdge(0, 3, 1);
        Assert.Null(GraphAlgorithms.MinimumWeightPerfectMatching(g));
        Assert.Equal(1, GraphAlgorithms.MaximumCardinalityMatching(g).Size);
    }

    [Fact]
    public void Random_graphs_agree_with_exhaustive_search()
    {
        var random = new Random(20261122);
        for (int trial = 0; trial < 300; trial++)
        {
            int n = 2 + random.Next(8);                       // 2 .. 9 vertices
            var edges = new List<(int I, int J, Rational W)>();
            for (int i = 0; i < n; i++)
            {
                for (int j = i + 1; j < n; j++)
                {
                    if (random.NextDouble() < 0.5)
                    {
                        long w = random.Next(-3, 20);
                        edges.Add((i, j, R(w == 0 ? 1 : w, 1 + random.Next(3))));      // rational, also negative
                    }
                }
            }

            var g = Build(n, edges);

            var m = GraphAlgorithms.MaximumWeightMatching(g);
            AssertIsMatching(m, edges);
            Assert.Equal(BruteForce(n, edges, maximumCardinality: false).Weight, m.TotalWeight);

            var mc = GraphAlgorithms.MaximumWeightMatching(g, maximumCardinality: true);
            AssertIsMatching(mc, edges);
            var bestMc = BruteForce(n, edges, maximumCardinality: true);
            Assert.Equal(bestMc.Size, mc.Size);
            Assert.Equal(bestMc.Weight, mc.TotalWeight);

            var perfect = GraphAlgorithms.MinimumWeightPerfectMatching(g);
            var bestMin = BruteForce(n, edges, maximumCardinality: true, minimise: true);
            if (2 * bestMin.Size == n)
            {
                Assert.NotNull(perfect);
                AssertIsMatching(perfect!, edges);
                Assert.Equal(bestMin.Weight, perfect!.TotalWeight);
            }
            else
            {
                Assert.Null(perfect);
            }
        }
    }

    [Fact]
    public void Bipartite_graphs_agree_with_the_hungarian_method()
    {
        var random = new Random(7);
        for (int trial = 0; trial < 50; trial++)
        {
            var g = new Graph<int>();
            var left = Enumerable.Range(0, 4).ToList();
            for (int i = 0; i < 4; i++)
            {
                for (int j = 4; j < 9; j++)
                {
                    if (random.NextDouble() < 0.6)
                    {
                        g.AddEdge(i, j, R(1 + random.Next(30)));
                    }
                }
            }

            foreach (var v in Enumerable.Range(0, 9))
            {
                g.AddVertex(v);
            }

            Assert.Equal(GraphAlgorithms.MaximumWeightBipartiteMatching(g, left).TotalWeight, GraphAlgorithms.MaximumWeightMatching(g).TotalWeight);
        }
    }
}
