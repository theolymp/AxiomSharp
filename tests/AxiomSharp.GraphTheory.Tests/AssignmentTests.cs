using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.GraphTheory;

namespace AxiomSharp.GraphTheory.Tests;

/// <summary>Hungarian method (assignment problem), weighted bipartite matching and distances without sentinel.</summary>
public class AssignmentTests
{
    private static Rational R(long n, long d = 1) => new(n, d);

    private static Rational[,] M(long[,] a)
    {
        var r = new Rational[a.GetLength(0), a.GetLength(1)];
        for (int i = 0; i < a.GetLength(0); i++)
        {
            for (int j = 0; j < a.GetLength(1); j++)
            {
                r[i, j] = a[i, j];
            }
        }

        return r;
    }

    // Independent reference: enumerate all injective maps rows -> columns (n <= m).
    private static Rational BruteForce(Rational[,] c, bool maximize)
    {
        int n = c.GetLength(0), m = c.GetLength(1);
        Rational? best = null;
        void Rec(int i, bool[] used, Rational sum)
        {
            if (i == n)
            {
                if (best is not { } b || (maximize ? sum > b : sum < b))
                {
                    best = sum;
                }

                return;
            }
            for (int j = 0; j < m; j++)
            {
                if (used[j])
                {
                    continue;
                }

                used[j] = true;
                Rec(i + 1, used, sum + c[i, j]);
                used[j] = false;
            }
        }
        Rec(0, new bool[m], Rational.Zero);
        return best!.Value;
    }

    [Fact]
    public void Assignment_ThreeByThree_MinAndMax()
    {
        // The 6 permutations (column of rows 0, 1, 2) cost: 012: 4+0+2 = 6, 021: 4+5+2 = 11, 102: 1+2+2 = 5,
        // 120: 1+5+3 = 9, 201: 3+2+2 = 7, 210: 3+0+3 = 6. Minimum 5 (unique), maximum 11 (unique).
        var c = M(new long[,] { { 4, 1, 3 }, { 2, 0, 5 }, { 3, 2, 2 } });
        var min = GraphAlgorithms.Assignment(c);
        Assert.Equal(new[] { 1, 0, 2 }, min.RowToColumn);
        Assert.Equal(R(5), min.Total);

        var max = GraphAlgorithms.Assignment(c, maximize: true);
        Assert.Equal(new[] { 0, 2, 1 }, max.RowToColumn);
        Assert.Equal(R(11), max.Total);
    }

    [Fact]
    public void Assignment_Rectangular()
    {
        // 2 x 3: rows take columns 0 and 1 (1 + 1 = 2); every other choice costs at least 3.
        var wide = GraphAlgorithms.Assignment(M(new long[,] { { 1, 2, 3 }, { 3, 1, 2 } }));
        Assert.Equal(new[] { 0, 1 }, wide.RowToColumn);
        Assert.Equal(R(2), wide.Total);

        // 3 x 2: both columns are used, one row stays free: column 0 -> row 0 (1), column 1 -> row 1 (1).
        var tall = GraphAlgorithms.Assignment(M(new long[,] { { 1, 3 }, { 2, 1 }, { 3, 2 } }));
        Assert.Equal(new[] { 0, 1, -1 }, tall.RowToColumn);
        Assert.Equal(R(2), tall.Total);
    }

    [Fact]
    public void Assignment_ExactFractionsAgainstEnumeration()
    {
        var rng = new Random(12345);
        for (int trial = 0; trial < 40; trial++)
        {
            int n = rng.Next(1, 6), m = rng.Next(n, 7);
            var c = new Rational[n, m];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < m; j++)
                {
                    c[i, j] = new Rational(rng.Next(-20, 21), rng.Next(1, 7));
                }
            }

            foreach (bool maximize in new[] { false, true })
            {
                var result = GraphAlgorithms.Assignment(c, maximize);
                Assert.Equal(BruteForce(c, maximize), result.Total);
                Assert.Equal(n, result.RowToColumn.Distinct().Count());   // a valid assignment
                Rational recomputed = Rational.Zero;
                for (int i = 0; i < n; i++)
                {
                    recomputed += c[i, result.RowToColumn[i]];
                }

                Assert.Equal(result.Total, recomputed);
            }
        }
    }

    [Fact]
    public void Assignment_ReportsHungarianSteps()
    {
        var solution = Steps.Capture(() => GraphAlgorithms.Assignment(M(new long[,] { { 4, 1, 3 }, { 2, 0, 5 }, { 3, 2, 2 } })));
        Assert.Equal(R(5), solution.Value.Total);
        Assert.NotEmpty(solution.Steps);
    }

    [Fact]
    public void MinimumWeightPerfectMatching_WithMissingEdges()
    {
        // Workers a, b, c and jobs x, y, z; a cannot do z, c can only do y or z.
        // Perfect matchings: a-x b-y c-z = 2+4+3 = 9; a-x b-z c-y = 2+1+5 = 8; a-y b-x c-z = 3+6+3 = 12;
        // a-y b-z: c needs x (no edge). Minimum 8.
        var g = new Graph<string>();
        g.AddEdge("a", "x", 2); g.AddEdge("a", "y", 3);
        g.AddEdge("b", "x", 6); g.AddEdge("b", "y", 4); g.AddEdge("b", "z", 1);
        g.AddEdge("c", "y", 5); g.AddEdge("c", "z", 3);
        var m = GraphAlgorithms.MinimumWeightPerfectMatching(g, ["a", "b", "c"])!;
        Assert.Equal(R(8), m.TotalWeight);
        Assert.Equal(3, m.Size);
        Assert.Contains(new GraphAlgorithms.WeightedPair<string>("c", "y", 5), m.Pairs);

        // Both a and b only know x (y is isolated): no matching covers {a, b} (Hall: |N({a, b})| = 1 < 2).
        var h = new Graph<string>();
        h.AddEdge("a", "x", 1); h.AddEdge("b", "x", 1); h.AddVertex("y");
        Assert.Null(GraphAlgorithms.MinimumWeightPerfectMatching(h, ["a", "b"]));
    }

    [Fact]
    public void MaximumWeightBipartiteMatching_PrefersWeightOverSize()
    {
        // a-x (5) alone beats a-y + b-x (2 + 2 = 4); the edge c-z of negative weight is never used.
        var g = new Graph<string>();
        g.AddEdge("a", "x", 5); g.AddEdge("a", "y", 2); g.AddEdge("b", "x", 2); g.AddEdge("c", "z", -1);
        var m = GraphAlgorithms.MaximumWeightBipartiteMatching(g, ["a", "b", "c"]);
        Assert.Equal(R(5), m.TotalWeight);
        Assert.Equal([new GraphAlgorithms.WeightedPair<string>("a", "x", 5)], m.Pairs);

        // with a-x of weight 3, a-y + b-x (4) wins
        g.AddEdge("a", "x", 3);
        var m2 = GraphAlgorithms.MaximumWeightBipartiteMatching(g, ["a", "b", "c"]);
        Assert.Equal(R(4), m2.TotalWeight);
        Assert.Equal(2, m2.Size);
    }

    [Fact]
    public void Matching_RejectsEdgeInsideOneSide()
    {
        var g = new Graph<int>();
        g.AddEdge(1, 2, 1);
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.MaximumWeightBipartiteMatching(g, [1, 2]));
    }

    [Fact]
    public void Distances_GenuineValueOfTheOldSentinel()
    {
        // A path of length exactly 2^31 - 1 used to be indistinguishable from "unreachable" (and was not even relaxed).
        var g = new Graph<string>(isDirected: true);
        g.AddEdge("s", "a", int.MaxValue - 1L);
        g.AddEdge("a", "t", 1);
        g.AddVertex("island");
        foreach (var r in new[] { GraphAlgorithms.Dijkstra(g, "s"), GraphAlgorithms.BellmanFord(g, "s") })
        {
            Assert.Equal(R(int.MaxValue), r.DistanceTo("t"));
            Assert.Equal(new[] { "s", "a", "t" }, r.PathTo("t"));
            Assert.Null(r.DistanceTo("island"));
            Assert.Equal(R(0), r.DistanceTo("s"));
        }

        var all = GraphAlgorithms.AllPairsShortestPaths(g);
        var v = g.Vertices.ToList();
        Assert.Equal(R(int.MaxValue), all[v.IndexOf("s"), v.IndexOf("t")]);
        Assert.Null(all[v.IndexOf("s"), v.IndexOf("island")]);
        Assert.Null(all[v.IndexOf("t"), v.IndexOf("s")]);
        Assert.Equal(R(0), all[v.IndexOf("island"), v.IndexOf("island")]);
        // FloydWarshall keeps the sentinel for compatibility
        Assert.Equal(GraphAlgorithms.Infinity, GraphAlgorithms.FloydWarshall(g)[v.IndexOf("s"), v.IndexOf("island")]);
    }
}
