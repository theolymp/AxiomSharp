using AxiomSharp.Core.NumberSystems;
using AxiomSharp.GraphTheory;

namespace AxiomSharp.GraphTheory.Tests;

public class MixedRouteInspectionTests
{
    private static readonly Graph<int> NoStreets = new();
    private static readonly Graph<int> NoArcs = new(isDirected: true);

    [Fact]
    public void OneWayTriangleWithATwoWayChord()
    {
        // arcs 1->2->3->1 of length 1 and an edge 1-3 of length 5: the edge can only be added as a second round, 1->3 then 3->1 along the arc:
        // 3 (round) + 5 (edge 1->3) + 1 (arc 3->1) = 9. Using it 3->1 needs 1->2->3 first and gives 3 + 5 + 2 = 10.
        var streets = Graph<int>.Undirected((1, 3, 5));
        var arcs = Graph<int>.Directed((1, 2, 1), (2, 3, 1), (3, 1, 1));
        Check(streets, arcs, 9);
    }

    [Fact]
    public void AnEdgeClosesAOneWayPath()
    {
        // 1->2->3 and the edge 3-1: the walk 1, 2, 3, 1 uses everything once; the edge 1-2 of the second case has to be used twice
        Check(Graph<int>.Undirected((3, 1, 4)), Graph<int>.Directed((1, 2, 2), (2, 3, 3)), 9);
        Check(Graph<int>.Undirected((1, 2, 7)), NoArcs, 14);
    }

    [Fact]
    public void AnEdgeAndArcsBetweenTheSameVerticesAreStreetsOfTheirOwn()
    {
        // edge and arc 1->2: the walk goes along the arc and back along the edge, 2 + 3
        Check(Graph<int>.Undirected((1, 2, 3)), Graph<int>.Directed((1, 2, 2)), 5);

        // two opposite arcs and an edge: both arcs once, then the edge and one arc again to return, 1 + 1 + 10 + 1 (using the edge twice costs 22)
        Check(Graph<int>.Undirected((1, 2, 10)), Graph<int>.Directed((1, 2, 1), (2, 1, 1)), 13);
    }

    [Fact]
    public void LoopsZeroWeightsIsolatedVerticesAndNoStreets()
    {
        var streets = Graph<int>.Undirected((1, 1, 4), (1, 2, 0));
        streets.AddVertex(9);
        var arcs = Graph<int>.Directed((2, 2, new Rational(1, 3)));
        arcs.AddVertex(8);
        Check(streets, arcs, new Rational(13, 3)); // both loops once, the free edge there and back

        var empty = GraphAlgorithms.RouteInspection(NoStreets, NoArcs)!;
        Assert.Empty(empty.Walk);
        Assert.Equal(Rational.Zero, empty.Length);

        var lonely = new Graph<int>();
        lonely.AddVertex(5);
        Assert.Equal([5], GraphAlgorithms.RouteInspection(lonely, NoArcs)!.Walk);
    }

    [Fact]
    public void NoWalkWithoutStrongConnectivity()
    {
        // one-way into a dead end; two parts; a part that is only a loop
        Assert.Null(GraphAlgorithms.RouteInspection(Graph<int>.Undirected((1, 2)), Graph<int>.Directed((2, 3))));
        Assert.Null(GraphAlgorithms.RouteInspection(Graph<int>.Undirected((1, 2)), Graph<int>.Directed((3, 4), (4, 3))));
        Assert.Null(GraphAlgorithms.RouteInspection(Graph<int>.Undirected((1, 2), (3, 3)), NoArcs));
    }

    [Fact]
    public void WrongGraphsAndCancellation()
    {
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.RouteInspection(NoArcs, NoArcs));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.RouteInspection(NoStreets, NoStreets));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.RouteInspection(Graph<int>.Undirected((1, 2, -1)), NoArcs));
        Assert.Throws<ArgumentException>(() => GraphAlgorithms.RouteInspection(NoStreets, Graph<int>.Directed((1, 2, -1))));
        Assert.Throws<ArgumentNullException>(() => GraphAlgorithms.RouteInspection(null!, NoArcs));
        Assert.Throws<OperationCanceledException>(
            () => GraphAlgorithms.RouteInspection(Graph<int>.Undirected((1, 2)), NoArcs, new CancellationToken(canceled: true)));
    }

    [Fact]
    public void AgreesWithTheMethodForOneKindOfGraph()
    {
        var random = new Random(3);
        for (int run = 0; run < 150; run++)
        {
            bool directed = run % 2 == 0;
            var graph = new Graph<int>(directed);
            for (int k = random.Next(2, 14); k > 0; k--)
            {
                graph.AddEdge(random.Next(6), random.Next(6), random.Next(0, 8));
            }

            var expected = GraphAlgorithms.RouteInspection(graph);
            var actual = directed ? GraphAlgorithms.RouteInspection(NoStreets, graph) : GraphAlgorithms.RouteInspection(graph, NoArcs);
            Assert.Equal(expected?.Length, actual?.Length);
        }
    }

    [Theory]
    [InlineData(1, 500, 5, 6, 4)]
    [InlineData(2, 300, 6, 10, 2)]
    [InlineData(3, 300, 7, 9, 5)]
    [InlineData(4, 100, 8, 14, 1)]
    public void RandomMixedGraphsMatchASearchOverWalks(int seed, int runs, int n, int edges, int arcs)
    {
        // reference: the shortest path in the states (position, streets used so far), which uses no flows and no matchings
        var random = new Random(seed);
        int found = 0;
        for (int run = 0; run < runs; run++)
        {
            var streets = new Graph<int>();
            var oneWay = new Graph<int>(isDirected: true);
            for (int k = random.Next(1, edges + 1); k > 0; k--)
            {
                streets.AddEdge(random.Next(n), random.Next(n), Weight(random));
            }

            for (int k = random.Next(0, arcs + 1); k > 0; k--)
            {
                oneWay.AddEdge(random.Next(n), random.Next(n), Weight(random));
            }

            var expected = SearchOverWalks(streets, oneWay);
            if (expected is null)
            {
                Assert.Null(GraphAlgorithms.RouteInspection(streets, oneWay));
                continue;
            }

            found++;
            Check(streets, oneWay, expected.Value);
        }

        Assert.True(found > runs / 3, $"only {found} graphs with a walk");

        static Rational Weight(Random random) => random.Next(5) == 0 ? Rational.Zero : new Rational(random.Next(1, 20), random.Next(1, 4));
    }

    [Fact]
    public void ALargerGridWithSomeOneWayStreets()
    {
        // 5 x 5 grid, 40 streets of length 1, every third one one-way, alternating in direction. The walk is checked; its length is at least 40.
        var (streets, arcs) = Grid(5);
        var tour = GraphAlgorithms.RouteInspection(streets, arcs)!;
        Verify(streets, arcs, tour);
        Assert.True(tour.Length >= 40);
    }

    [Fact]
    public void ALargeGraphWithEvenDegreesNeedsNoSearch()
    {
        // a one-way cycle through 100 vertices and a two-way cycle with steps of 7: four streets at every vertex, the polynomial case
        var random = new Random(9);
        var streets = new Graph<int>();
        var arcs = new Graph<int>(isDirected: true);
        for (int v = 0; v < 100; v++)
        {
            arcs.AddEdge(v, (v + 1) % 100, random.Next(1, 10));
            streets.AddEdge(v, (v + 7) % 100, random.Next(1, 10));
        }

        var tour = GraphAlgorithms.RouteInspection(streets, arcs)!;
        Verify(streets, arcs, tour);
        Assert.True(tour.Length >= streets.Edges.Concat(arcs.Edges).Aggregate(Rational.Zero, (sum, e) => sum + e.Weight));
    }

    private static (Graph<int>, Graph<int>) Grid(int side)
    {
        var streets = new Graph<int>();
        var arcs = new Graph<int>(isDirected: true);
        int k = 0;
        for (int row = 0; row < side; row++)
        {
            for (int column = 0; column < side; column++)
            {
                int v = (row * side) + column;
                if (column + 1 < side)
                {
                    Add(v, v + 1);
                }

                if (row + 1 < side)
                {
                    Add(v, v + side);
                }
            }
        }

        return (streets, arcs);

        void Add(int u, int v)
        {
            if (++k % 3 != 0)
            {
                streets.AddEdge(u, v);
            }
            else if (k % 2 == 0)
            {
                arcs.AddEdge(u, v);
            }
            else
            {
                arcs.AddEdge(v, u);
            }
        }
    }

    private static void Check(Graph<int> streets, Graph<int> arcs, Rational length)
    {
        var tour = GraphAlgorithms.RouteInspection(streets, arcs)!;
        Assert.Equal(length, tour.Length);
        Verify(streets, arcs, tour);
    }

    // the walk is closed, every step follows a street, and the steps can be shared out so that every street is used and the lengths add up
    private static void Verify(Graph<int> streets, Graph<int> arcs, GraphAlgorithms.TourResult<int> tour)
    {
        Assert.Equal(tour.Walk[0], tour.Walk[^1]);
        var steps = tour.Walk.Zip(tour.Walk.Skip(1)).ToList();
        var pairs = streets.Edges.Concat(arcs.Edges).Select(e => (Math.Min(e.Source, e.Target), Math.Max(e.Source, e.Target))).Distinct().ToList();
        Assert.All(steps, s => Assert.Contains((Math.Min(s.First, s.Second), Math.Max(s.First, s.Second)), pairs));
        var totals = new HashSet<Rational> { Rational.Zero };
        foreach (var (u, v) in pairs)
        {
            int there = steps.Count(s => s == (u, v)), back = u == v ? 0 : steps.Count(s => s == (v, u));
            var edge = streets.GetEdge(u, v);
            var forward = arcs.GetEdge(u, v);
            var backward = u == v ? null : arcs.GetEdge(v, u);
            var sums = new HashSet<Rational>();
            for (int i = 0; i <= (edge is null ? 0 : there); i++)
            {
                for (int j = 0; j <= (edge is null ? 0 : back); j++)
                {
                    int a = there - i, b = back - j;
                    if (u == v)
                    {
                        // a loop step belongs to the edge (i) or to the arc (a)
                        b = 0;
                    }

                    if ((edge is null || i + j > 0) && (forward is null ? a == 0 : a > 0) && (backward is null ? b == 0 : b > 0))
                    {
                        sums.Add((i + j) * (edge?.Weight ?? 0) + (a * (forward?.Weight ?? 0)) + (b * (backward?.Weight ?? 0)));
                    }
                }
            }

            Assert.NotEmpty(sums);
            totals = [.. totals.SelectMany(t => sums.Select(s => t + s))];
        }

        Assert.Contains(tour.Length, totals);
    }

    private static Rational? SearchOverWalks(Graph<int> streets, Graph<int> arcs)
    {
        var all = streets.Edges.Select(e => (e.Source, e.Target, e.Weight, OneWay: false))
            .Concat(arcs.Edges.Select(e => (e.Source, e.Target, e.Weight, OneWay: true))).ToList();
        int full = (1 << all.Count) - 1, start = all[0].Source;
        var moves = all.SelectMany((s, i) => s.OneWay
                ? [(From: s.Source, To: s.Target, s.Weight, Bit: 1 << i)]
                : new[] { (From: s.Source, To: s.Target, s.Weight, Bit: 1 << i), (From: s.Target, To: s.Source, s.Weight, Bit: 1 << i) })
            .ToLookup(m => m.From);
        var distance = new Dictionary<(int, int), Rational> { [(start, 0)] = Rational.Zero };
        var open = new PriorityQueue<(int At, int Used), Rational>();
        open.Enqueue((start, 0), Rational.Zero);
        while (open.TryDequeue(out var state, out var d))
        {
            if (d > distance[state])
            {
                continue;
            }

            if (state == (start, full))
            {
                return d;
            }

            foreach (var move in moves[state.At])
            {
                var next = (move.To, state.Used | move.Bit);
                if (!distance.TryGetValue(next, out var old) || d + move.Weight < old)
                {
                    distance[next] = d + move.Weight;
                    open.Enqueue(next, d + move.Weight);
                }
            }
        }

        return null;
    }
}
