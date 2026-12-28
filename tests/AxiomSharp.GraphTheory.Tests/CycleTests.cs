using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.GraphTheory.Tests;

public class CycleTests
{
    // all simple cycles as edge sets: connected edge sets with every degree 2 (or a single loop)
    private static List<List<Graph<int>.Edge<int>>> Cycles(Graph<int> g) => [.. RandomGraphs.Subsets(g.Edges.ToList()).Where(set =>
    {
        if (set.Count == 0 || set.SelectMany(e => new[] { e.Source, e.Target }).CountBy(v => v).Any(p => p.Value != 2))
        {
            return false;
        }

        var seen = new HashSet<int> { set[0].Source };
        for (int i = 0; i < set.Count; i++)
        {
            foreach (var e in set.Where(e => seen.Contains(e.Source) || seen.Contains(e.Target)))
            {
                seen.Add(e.Source);
                seen.Add(e.Target);
            }
        }

        return set.All(e => seen.Contains(e.Source));
    })];

    [Fact]
    public void GirthAndMinimumBasisAgreeWithAllCycles()
    {
        var random = new Random(6);
        for (int round = 0; round < 150; round++)
        {
            var g = RandomGraphs.Next(random, 1 + round % 6, 0.6, minWeight: 0, maxWeight: 4);
            if (round % 4 == 0)
            {
                g.AddEdge(0, 0, 2);
            }

            var cycles = Cycles(g);
            Assert.Equal(cycles.Count == 0 ? null : cycles.Min(c => c.Count), GraphAlgorithms.Girth(g));

            // the cheapest basis by the matroid greedy over all cycles
            var edges = g.Edges.ToList();
            long Mask(IEnumerable<Graph<int>.Edge<int>> c) => c.Aggregate(0L, (m, e) => m | 1L << edges.FindIndex(f =>
                (f.Source, f.Target) == (e.Source, e.Target) || (f.Target, f.Source) == (e.Source, e.Target)));
            var pivots = new Dictionary<int, long>();
            bool Add(long v)
            {
                while (v != 0)
                {
                    int top = System.Numerics.BitOperations.Log2((ulong)v);
                    if (!pivots.TryGetValue(top, out var p))
                    {
                        pivots[top] = v;
                        return true;
                    }

                    v ^= p;
                }

                return false;
            }

            var best = cycles.OrderBy(c => RandomGraphs.Total(c)).Where(c => Add(Mask(c))).ToList();
            var basis = GraphAlgorithms.MinimumCycleBasis(g);
            Assert.Equal(best.Count, basis.Cycles.Count);
            Assert.Equal(best.Aggregate(Rational.Zero, (s, c) => s + RandomGraphs.Total(c)), basis.TotalWeight);
            pivots.Clear();
            Assert.All(basis.Cycles, c =>
            {
                Assert.Contains(cycles, other => Mask(other) == Mask(c));
                Assert.True(Add(Mask(c)));
            });
        }
    }

    [Fact]
    public void EarDecompositionsAreChecked()
    {
        var random = new Random(7);
        int with = 0;
        for (int round = 0; round < 300; round++)
        {
            var g = RandomGraphs.Next(random, 1 + round % 7, 0.55);
            foreach (var v in g.Vertices.Where(_ => random.Next(6) == 0).ToList())
            {
                g.AddEdge(v, v);
            }

            var result = GraphAlgorithms.EarDecomposition(g);
            bool expected = g.IsConnected() && g.Edges.All(e =>
            {
                var h = g.Clone();
                h.RemoveEdge(e.Source, e.Target);
                return h.IsConnected();
            });
            Assert.Equal(expected, result.IsTwoEdgeConnected);
            if (!expected)
            {
                Assert.True(!result.IsConnected || result.Bridges.Count > 0);
                continue;
            }

            with++;
            var used = new HashSet<(int, int)>();
            var seen = new HashSet<int>();
            foreach (var ear in result.Ears!)
            {
                for (int i = 0; i + 1 < ear.Count; i++)
                {
                    Assert.True(g.HasEdge(ear[i], ear[i + 1]));
                    Assert.True(used.Add((Math.Min(ear[i], ear[i + 1]), Math.Max(ear[i], ear[i + 1]))));
                }

                Assert.Equal(ear.Count - 1, ear.Skip(1).Distinct().Count());
                if (ear.Count == 2 && ear[0] == ear[1])
                {
                    Assert.True(seen.Count == 0 || seen.Contains(ear[0])); // loops come last, at vertices already seen
                }
                else if (seen.Count == 0)
                {
                    Assert.Equal(ear[0], ear[^1]);
                }
                else
                {
                    Assert.True(seen.Contains(ear[0]) && seen.Contains(ear[^1]));
                    Assert.DoesNotContain(ear.Skip(1).SkipLast(1), seen.Contains);
                }

                seen.UnionWith(ear);
            }

            Assert.Equal(g.EdgeCount, used.Count);
            if (g.VertexCount > 2)
            {
                // open ears exist exactly when no vertex separates the graph
                Assert.Equal(GraphAlgorithms.FindArticulationPoints(g).Count == 0, result.IsOpen);
            }
        }

        Assert.True(with > 40);
    }

    [Fact]
    public void EdgeCases()
    {
        Assert.False(GraphAlgorithms.EarDecomposition(new Graph<int>()).IsTwoEdgeConnected);
        Assert.Equal(2, GraphAlgorithms.Girth(Graph<int>.Directed((1, 2), (2, 1))));
        Assert.Null(GraphAlgorithms.Girth(Graph<int>.Directed((1, 2), (2, 3), (1, 3))));
        Assert.Equal(1, GraphAlgorithms.Girth(Graph<int>.Undirected((1, 1))));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.MinimumCycleBasis(new Graph<int>(true)));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.MinimumCycleBasis(Graph<int>.Undirected((1, 2, -1))));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.EarDecomposition(new Graph<int>(true)));
    }
}
