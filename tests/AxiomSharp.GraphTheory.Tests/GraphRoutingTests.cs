using AxiomSharp.Core.NumberSystems;
using AxiomSharp.GraphTheory;

namespace AxiomSharp.GraphTheory.Tests;

public class GraphRoutingTests
{
    [Fact]
    public void MinimumCostFlows()
    {
        // s-a-t costs 2 for two units, s-b-t costs 5 for three units, a-b joins them
        (string, string, Rational, Rational)[] arcs = [("s", "a", 2, 1), ("a", "t", 2, 1), ("s", "b", 3, 2), ("b", "t", 3, 3), ("a", "b", 1, 0)];
        var three = GraphAlgorithms.MinimumCostFlow(arcs, "s", "t", 3)!;
        Assert.Equal(new Rational(9), three.Cost);                                               // 2*2 + 1*5
        Assert.Equal([2, 2, 1, 1, 0], three.Flow);
        var most = GraphAlgorithms.MinimumCostFlow(arcs, "s", "t")!;
        Assert.Equal((new Rational(5), new Rational(19)), (most.Value, most.Cost));
        Assert.Null(GraphAlgorithms.MinimumCostFlow(arcs, "s", "t", 6));
        Assert.Equal(new Rational(7, 3), GraphAlgorithms.MinimumCostFlow(arcs, "s", "t", new Rational(7, 6))!.Cost);

        // a negative cost is fine, a negative cycle is not
        Assert.Equal(new Rational(-3), GraphAlgorithms.MinimumCostFlow([("s", "t", 1, -3)], "s", "t")!.Cost);
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.MinimumCostFlow([("s", "t", 1, 1), ("a", "b", 1, -3), ("b", "a", 1, 1)], "s", "t"));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.MinimumCostFlow([("s", "t", -1, 1)], "s", "t"));
    }

    [Fact]
    public void MinimumCostFlowSolvesAssignmentProblems()
    {
        var random = new Random(11);
        for (int run = 0; run < 20; run++)
        {
            var costs = new Rational[5, 5];
            var arcs = new List<(string, string, Rational, Rational)>();
            for (int i = 0; i < 5; i++)
            {
                arcs.Add(("s", $"r{i}", 1, 0));
                arcs.Add(($"c{i}", "t", 1, 0));
                for (int j = 0; j < 5; j++)
                {
                    costs[i, j] = new Rational(random.Next(-20, 20), random.Next(1, 5));
                    arcs.Add(($"r{i}", $"c{j}", 1, costs[i, j]));
                }
            }

            Assert.Equal(GraphAlgorithms.Assignment(costs).Total, GraphAlgorithms.MinimumCostFlow(arcs, "s", "t")!.Cost);
        }
    }

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 4)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    public void LargerToursMatchTheSearchOverAllSubsets(bool isDirected, int density)
    {
        // 13 and 14 vertices use branch and bound; the reference is the recursion over all subsets, written here independently.
        // Few edges (density 1) also give graphs without a tour; every third run has large weights with different denominators.
        var random = new Random(5);
        int without = 0;
        for (int run = 0; run < 24; run++)
        {
            int n = 13 + run % 2;
            var g = new Graph<int>(isDirected);
            for (int i = 0; i < n; i++)
            {
                g.AddVertex(i);
                for (int j = isDirected ? 0 : i + 1; j < n; j++)
                {
                    if (i != j && random.Next(5 + 5 * (4 - density) / 3) < density + 1)
                    {
                        g.AddEdge(i, j, run % 3 == 0 ? new Rational(random.NextInt64(1L << 60), random.Next(1, 50)) : new Rational(random.Next(-5, 30), 2));
                    }
                }
            }

            var expected = Reference(g, n);
            var tour = GraphAlgorithms.TravellingSalesman(g);
            Assert.Equal(expected, tour?.Length);
            without += tour is null ? 1 : 0;
            if (tour is not null)
            {
                Assert.Equal((n + 1, n, tour.Walk[0]), (tour.Walk.Count, tour.Walk.Distinct().Count(), tour.Walk[^1]));
                Assert.Equal(tour.Length, Length(g, tour.Walk));
            }
        }

        Assert.True(density > 1 || without > 0);

        static Rational? Reference(Graph<int> g, int n)
        {
            var weight = new Rational?[n, n];
            foreach (var e in g.Vertices.SelectMany(g.GetEdges))
            {
                weight[e.Source, e.Target] = e.Weight;
            }

            var paths = new Rational?[1 << n, n];
            paths[1, 0] = Rational.Zero;
            for (int set = 1; set < 1 << n; set += 2)
            {
                for (int v = 0; v < n; v++)
                {
                    for (int w = 1; paths[set, v] is { } length && w < n; w++)
                    {
                        if ((set >> w & 1) == 0 && weight[v, w] is { } arc && (paths[set | 1 << w, w] is not { } old || length + arc < old))
                        {
                            paths[set | 1 << w, w] = length + arc;
                        }
                    }
                }
            }

            return Enumerable.Range(1, n - 1).Select(v => paths[(1 << n) - 1, v] + weight[v, 0]).Min();
        }
    }

    [Fact]
    public void ToursThroughManyVertices()
    {
        // a 6 x 8 grid with squared distances: a tour of unit steps exists and every step costs at least 1, so 48 is optimal
        var grid = new Graph<(int X, int Y)>();
        (int X, int Y)[] points = [.. Enumerable.Range(0, 48).Select(k => (k % 6, k / 6))];
        for (int i = 0; i < points.Length; i++)
        {
            for (int j = 0; j < i; j++)
            {
                var (dx, dy) = (points[i].X - points[j].X, points[i].Y - points[j].Y);
                grid.AddEdge(points[i], points[j], dx * dx + dy * dy);
            }
        }

        Assert.Equal(48, GraphAlgorithms.TravellingSalesman(grid)!.Length);

        // a directed ring of 30 vertices with chords that only go back: the ring is the only tour
        var ring = new Graph<int>(isDirected: true);
        for (int i = 0; i < 30; i++)
        {
            ring.AddEdge(i, (i + 1) % 30, 7);
            for (int j = 1; j < i; j++)
            {
                ring.AddEdge(i, j, 1);
            }
        }

        Assert.Equal(210, GraphAlgorithms.TravellingSalesman(ring)!.Length);

        // two complete graphs that share one vertex have no tour
        var pair = new Graph<int>();
        for (int i = 0; i <= 10; i++)
        {
            for (int j = 0; j < i; j++)
            {
                pair.AddEdge(i, j, 1);
                pair.AddEdge(i + 10, j + 10, 1);
            }
        }

        Assert.Null(GraphAlgorithms.TravellingSalesman(pair));

        using var stop = new CancellationTokenSource();
        stop.Cancel();
        Assert.Throws<OperationCanceledException>(() => GraphAlgorithms.TravellingSalesman(grid, stop.Token));
    }

    [Fact]
    public void TravellingSalesmanMatchesBruteForce()
    {
        var random = new Random(2);
        for (int run = 0; run < 10; run++)
        {
            var g = new Graph<int>(isDirected: run % 2 == 0);
            for (int i = 0; i < 6; i++)
            {
                for (int j = 0; j < 6; j++)
                {
                    if (i != j && random.Next(4) > 0)
                    {
                        g.AddEdge(i, j, new Rational(random.Next(1, 30), 2));
                    }
                }
            }

            Rational? best = null;
            foreach (var order in Orders([1, 2, 3, 4, 5]))
            {
                int[] walk = [0, .. order, 0];
                if (walk.Zip(walk.Skip(1)).All(p => g.HasEdge(p.First, p.Second)))
                {
                    var length = Length(g, walk);
                    best = best is { } b && b <= length ? b : length;
                }
            }

            var tour = GraphAlgorithms.TravellingSalesman(g);
            Assert.Equal(best, tour?.Length);
            if (tour is not null)
            {
                Assert.Equal((7, 6), (tour.Walk.Count, tour.Walk.Distinct().Count()));
                Assert.Equal(tour.Length, Length(g, tour.Walk));
            }
        }

        Assert.Null(GraphAlgorithms.TravellingSalesman(Graph<int>.Undirected((1, 2), (2, 3))));
        Assert.Equal(3, GraphAlgorithms.TravellingSalesman(Graph<string>.Directed(("a", "b"), ("b", "a")))!.Walk.Count);

        static IEnumerable<int[]> Orders(int[] items) => items.Length == 0
            ? [[]]
            : items.SelectMany(x => Orders([.. items.Where(y => y != x)]).Select(rest => (int[])[x, .. rest]));
    }

    [Fact]
    public void RouteInspectionOfDirectedGraphs()
    {
        // vertex 1 is left twice and entered once, vertex 3 the other way round: the arc 3 -> 1 (4) is the only way back and is repeated
        var g = Graph<int>.Directed((1, 2, 1), (2, 3, 1), (1, 3, 5), (3, 1, 4));
        var walk = GraphAlgorithms.RouteInspection(g)!;
        Assert.Equal(new Rational(15), walk.Length);
        Assert.Equal(walk.Length, Length(g, walk.Walk));
        Assert.Equal(walk.Walk[0], walk.Walk[^1]);
        Assert.Equal(4, walk.Walk.Zip(walk.Walk.Skip(1)).ToHashSet().Count);

        // with the detour vertex 1 is entered by both arcs, so nothing is repeated
        Assert.Equal(new Rational(14), GraphAlgorithms.RouteInspection(Graph<int>.Directed((1, 2, 1), (2, 3, 1), (1, 3, 5), (3, 1, 4), (3, 4, 1), (4, 1, 2)))!.Length);

        // three arcs leave 1 and one returns to it: the return is used three times
        Assert.Equal(new Rational(3 + 3 + (3 * 7)), GraphAlgorithms.RouteInspection(
            Graph<int>.Directed((1, 2, 1), (1, 3, 1), (1, 4, 1), (2, 5, 1), (3, 5, 1), (4, 5, 1), (5, 1, 7)))!.Length);

        Assert.Null(GraphAlgorithms.RouteInspection(Graph<int>.Directed((1, 2), (2, 3))));                                          // no way back
        Assert.Null(GraphAlgorithms.RouteInspection(Graph<int>.Directed((1, 2), (2, 1), (3, 4), (4, 3))));                          // two parts
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.RouteInspection(Graph<int>.Directed((1, 2, -1), (2, 1, 1))));
    }

    [Fact]
    public void RouteInspectionRepeatsAsLittleAsPossible()
    {
        // a square with one diagonal: the two ends of the diagonal are odd, the diagonal (3) is cheaper than two sides (4)
        var g = Graph<int>.Undirected((1, 2, 2), (2, 3, 2), (3, 4, 2), (4, 1, 2), (1, 3, 3));
        var walk = GraphAlgorithms.RouteInspection(g)!;
        Assert.Equal(new Rational(14), walk.Length);
        Assert.Equal(walk.Length, Length(g, walk.Walk));
        Assert.Equal(walk.Walk[0], walk.Walk[^1]);
        var used = walk.Walk.Zip(walk.Walk.Skip(1)).Select(p => (Math.Min(p.First, p.Second), Math.Max(p.First, p.Second))).ToHashSet();
        Assert.Equal(5, used.Count);

        Assert.Equal(new Rational(6), GraphAlgorithms.RouteInspection(Graph<int>.Undirected((1, 2), (1, 3), (1, 4)))!.Length);   // a star: everything twice
        Assert.Equal(new Rational(3), GraphAlgorithms.RouteInspection(Graph<int>.Undirected((1, 1), (1, 2)))!.Length);           // a loop is walked once
        Assert.Null(GraphAlgorithms.RouteInspection(Graph<int>.Undirected((1, 2), (3, 4))));
        Assert.Null(GraphAlgorithms.RouteInspection(Graph<int>.Undirected((1, 2), (2, 3), (3, 1), (4, 5), (5, 6), (6, 4))));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.RouteInspection(Graph<int>.Undirected((1, 2, -1))));
    }

    [Fact]
    public void GlobalMinimumCutMatchesTheFlows()
    {
        var random = new Random(4);
        for (int run = 0; run < 20; run++)
        {
            var g = new Graph<int>();
            for (int i = 0; i < 7; i++)
            {
                g.AddVertex(i);
                for (int j = 0; j < i; j++)
                {
                    if (random.Next(2) == 0)
                    {
                        g.AddEdge(i, j, new Rational(random.Next(1, 9), 3));
                    }
                }
            }

            var (weight, side) = GraphAlgorithms.GlobalMinimumCut(g);
            Assert.Equal(Enumerable.Range(1, 6).Min(t => GraphAlgorithms.MaxFlow(g, 0, t).Value), weight);
            Assert.InRange(side.Count, 1, 6);
            Assert.Equal(weight, g.Edges.Where(e => side.Contains(e.Source) != side.Contains(e.Target)).Aggregate(Rational.Zero, (s, e) => s + e.Weight));
        }
    }

    [Fact]
    public void Centralities()
    {
        // the path 1-2-3-4: 2 lies between (1,3) and (1,4)
        var path = Graph<int>.Undirected((1, 2), (2, 3), (3, 4));
        Assert.Equal([0, 2, 2, 0], Enumerable.Range(1, 4).Select(v => GraphAlgorithms.BetweennessCentrality(path)[v]));
        Assert.Equal(new Rational(3, 4), GraphAlgorithms.ClosenessCentrality(path)[2]);          // distances 1, 1, 2

        // the square: each pair of opposite corners has two shortest paths
        var square = Graph<int>.Undirected((1, 2), (2, 3), (3, 4), (4, 1));
        Assert.All(GraphAlgorithms.BetweennessCentrality(square).Values, b => Assert.Equal(new Rational(1, 2), b));

        // with weights the detour over 2 is shorter than the direct edge
        var detour = Graph<int>.Undirected((1, 2, 1), (2, 3, 1), (1, 3, 5));
        Assert.Equal(Rational.Zero, GraphAlgorithms.BetweennessCentrality(detour)[2]);
        Assert.Equal(Rational.One, GraphAlgorithms.BetweennessCentrality(detour, weighted: true)[2]);
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.BetweennessCentrality(Graph<int>.Undirected((1, 2, 0)), weighted: true));
    }

    [Fact]
    public void PageRankIsAnExactDistribution()
    {
        // 1 -> 2 with d = 1/2, vertex 2 always jumps: x1 = 1/4 + x2/4 and x1 + x2 = 1
        var rank = GraphAlgorithms.PageRank(Graph<int>.Directed((1, 2)), new Rational(1, 2));
        Assert.Equal((new Rational(2, 5), new Rational(3, 5)), (rank[1], rank[2]));

        var web = Graph<string>.Directed(("a", "b"), ("a", "c"), ("b", "c"), ("c", "a"), ("d", "c"));
        var ranks = GraphAlgorithms.PageRank(web);
        Assert.Equal(Rational.One, ranks.Values.Aggregate(Rational.Zero, (s, r) => s + r));
        Assert.Equal("c", ranks.MaxBy(r => r.Value).Key);
        Assert.Equal(new Rational(3, 80), ranks["d"]);                                           // (1 - d)/n, nothing links to it
        Assert.Throws<ArgumentOutOfRangeException>(() => GraphAlgorithms.PageRank(web, 1));
    }

    private static Rational Length(Graph<int> g, IReadOnlyList<int> walk) =>
        walk.Zip(walk.Skip(1)).Aggregate(Rational.Zero, (sum, p) => sum + g.GetEdge(p.First, p.Second)!.Weight);
}
