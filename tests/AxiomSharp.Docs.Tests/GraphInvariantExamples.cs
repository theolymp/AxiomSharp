using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.GraphTheory;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/graph-theory.md: counting, cliques, isomorphism, tours, costs, centrality.</summary>
public class GraphInvariantExamples
{
    [Fact]
    public void Invariants()
    {
        #region Invariants
        var square = Graph<int>.Undirected((1, 2), (2, 3), (3, 4), (4, 1));
        var trees = GraphAlgorithms.SpanningTreeCount(square);            // 4: leave out any one edge
        var p = GraphAlgorithms.ChromaticPolynomial(square);              // k^4 - 4k^3 + 6k^2 - 3k
        var three = p.Evaluate(3);                                        // 18 colourings with three colours

        var bowTie = Graph<string>.Undirected(("a", "b"), ("b", "c"), ("c", "a"), ("c", "d"), ("d", "e"), ("e", "c"));
        var cliques = GraphAlgorithms.MaximalCliques(bowTie).ToList();    // the two triangles
        var apart = GraphAlgorithms.MaximumIndependentSet(bowTie);        // two vertices, one of each triangle
        var cover = GraphAlgorithms.MinimumVertexCover(bowTie);           // the other three

        var letters = Graph<char>.Undirected(('p', 'r'), ('r', 'q'), ('q', 's'), ('s', 'p'));
        var map = GraphAlgorithms.FindIsomorphism(square, letters);       // e.g. 1 -> p, 2 -> r, 3 -> q, 4 -> s
        var symmetries = GraphAlgorithms.AutomorphismCount(square);       // 8, the dihedral group
        #endregion

        Assert.Equal(4, trees);
        Assert.Equal(Polynomial.Of(0, -3, 6, -4, 1), p);
        Assert.Equal(new Rational(18), three);
        Assert.Equal([3, 3], cliques.Select(c => c.Count));
        Assert.Equal((2, 3), (apart.Count, cover.Count));
        Assert.NotNull(map);
        Assert.All(square.Edges, e => Assert.True(letters.HasEdge(map[e.Source], map[e.Target])));
        Assert.Equal(8, symmetries);
    }

    [Fact]
    public void MixedRouting()
    {
        #region MixedRouting
        var twoWay = Graph<string>.Undirected(("A", "C", 5));
        var oneWay = Graph<string>.Directed(("A", "B", 1), ("B", "C", 1), ("C", "A", 1));
        var round = GraphAlgorithms.RouteInspection(twoWay, oneWay)!;    // length 9: A B C A C A in some rotation
        #endregion

        Assert.Equal(new Rational(9), round.Length);
        Assert.Equal(6, round.Walk.Count);
        Assert.Equal(round.Walk[0], round.Walk[^1]);
    }

    [Fact]
    public void Routing()
    {
        #region Routing
        // two suppliers with costs per unit; the cheap one delivers at most 4
        var plan = GraphAlgorithms.MinimumCostFlow(
            [("start", "cheap", 4, 1), ("start", "dear", 9, 3), ("cheap", "shop", 9, 1), ("dear", "shop", 9, 1)],
            "start", "shop", amount: 6)!;                                 // cost 16, flow 4, 2, 4, 2

        var roads = Graph<string>.Undirected(
            ("A", "B", 2), ("B", "C", 2), ("C", "D", 2), ("D", "A", 2), ("A", "C", 3));
        var tour = GraphAlgorithms.TravellingSalesman(roads)!;            // every town once: 8
        var post = GraphAlgorithms.RouteInspection(roads)!;               // every road: 11, plus A-C again: 14
        var (weight, side) = GraphAlgorithms.GlobalMinimumCut(roads);     // 4 separates B (or D)
        #endregion

        Assert.Equal(new Rational(16), plan.Cost);
        Assert.Equal([4, 2, 4, 2], plan.Flow);
        Assert.Equal((new Rational(8), new Rational(14)), (tour.Length, post.Length));
        Assert.Equal(new Rational(4), weight);
        Assert.Contains(side.Count, new[] { 1, 3 });
    }

    [Fact]
    public void Centrality()
    {
        #region Centrality
        var chain = Graph<string>.Undirected(("a", "b"), ("b", "c"), ("c", "d"));
        var between = GraphAlgorithms.BetweennessCentrality(chain)["b"];  // 2: a-c and a-d pass through b
        var close = GraphAlgorithms.ClosenessCentrality(chain)["b"];      // 3/4: distances 1, 1, 2

        var links = Graph<string>.Directed(("home", "shop"));
        var rank = GraphAlgorithms.PageRank(links, damping: (Rational)1 / 2);  // home 2/5, shop 3/5
        #endregion

        Assert.Equal(new Rational(2), between);
        Assert.Equal(new Rational(3, 4), close);
        Assert.Equal((new Rational(2, 5), new Rational(3, 5)), (rank["home"], rank["shop"]));
    }
}
