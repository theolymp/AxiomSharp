using AxiomSharp.GraphTheory;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/graph-theory.md: planarity, tours, colourings, matchings, reachability.</summary>
public class GraphStructureExamples
{
    private static Graph<int> Petersen()
    {
        var g = new Graph<int>();
        for (int i = 0; i < 5; i++)
        {
            g.AddEdge(i, (i + 1) % 5);       // outer 5-cycle
            g.AddEdge(i, i + 5);             // spokes
            g.AddEdge(i + 5, (i + 2) % 5 + 5); // inner pentagram
        }
        return g;
    }

    [Fact]
    public void Planarity()
    {
        #region Planarity
        var petersen = Petersen();                    // n = 10, m = 15
        bool eulerBoundHolds = petersen.EdgeCount <= 3 * petersen.VertexCount - 6;   // true: 15 <= 24
        bool planar = petersen.IsPlanar();            // false: a fragment fits into no face

        var cube = new Graph<int>();                  // Q3: vertices 0..7, edges between numbers differing in one bit
        for (int v = 0; v < 8; v++)
        {
            for (int bit = 1; bit < 8; bit <<= 1)
            {
                if ((v ^ bit) > v)
                {
                    cube.AddEdge(v, v ^ bit);
                }
            }
        }

        bool cubePlanar = cube.IsPlanar();            // true (bipartite and m = 12 = 2n - 4: extremal)
        #endregion

        Assert.True(eulerBoundHolds);
        Assert.False(planar);
        Assert.True(cubePlanar);
    }

    [Fact]
    public void EulerAndHamilton()
    {
        #region EulerAndHamilton
        // House: square 1-2-3-4 with roof 3-5-4; degrees 2, 2, 3, 3, 2
        var house = new Graph<int>();
        house.AddEdge(1, 2); house.AddEdge(2, 3); house.AddEdge(3, 4);
        house.AddEdge(4, 1); house.AddEdge(3, 5); house.AddEdge(5, 4);

        var circuit = GraphAlgorithms.FindEulerianCircuit(house);   // null: two odd vertices
        var trail = GraphAlgorithms.FindEulerianPath(house)!;       // 7 vertices, from 3 to 4 (or 4 to 3)

        var hamiltonCycle = GraphAlgorithms.FindHamiltonianCycle(house)!;   // e.g. 1, 2, 3, 5, 4, 1
        bool petersenHamiltonian = GraphAlgorithms.HasHamiltonianCycle(Petersen()); // false (classical)
        bool petersenPath = GraphAlgorithms.HasHamiltonianPath(Petersen());         // true
        #endregion

        Assert.Null(circuit);
        Assert.Equal(7, trail.Count);
        Assert.Equal(new[] { 3, 4 }, new[] { trail[0], trail[^1] }.Order());
        Assert.Equal(6, hamiltonCycle.Count);
        Assert.Equal(5, hamiltonCycle.Take(5).Distinct().Count());
        Assert.False(petersenHamiltonian);
        Assert.True(petersenPath);
    }

    [Fact]
    public void Colouring()
    {
        #region Colouring
        // Crown graph: u_i ~ v_j for i != j (i, j = 0..3); bipartite, so chi = 2
        var crown = new Graph<int>();
        for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 4; j++)
            {
                if (i != j)
                {
                    crown.AddEdge(i, 10 + j);
                }
            }
        }

        var badOrder = GraphAlgorithms.GreedyColoring(crown, [0, 10, 1, 11, 2, 12, 3, 13]);
        int greedyColours = badOrder.Values.Max() + 1;               // 4: the pair (u_i, v_i) gets colour i
        var optimal = GraphAlgorithms.OptimalColoring(crown);        // colours 0 and 1
        int chi = crown.GetChromaticNumber();                        // 2
        int chiPetersen = Petersen().GetChromaticNumber();           // 3: odd cycles force a third colour
        #endregion

        Assert.Equal(4, greedyColours);
        Assert.Equal(2, optimal.Values.Distinct().Count());
        foreach (var e in crown.Edges)
        {
            Assert.NotEqual(optimal[e.Source], optimal[e.Target]);
        }

        Assert.Equal(2, chi);
        Assert.Equal(3, chiPetersen);
    }

    [Fact]
    public void Matching()
    {
        #region Matching
        // Workers a, b, c and jobs x, y: a, b, c can do x, only c can also do y
        var g = new Graph<string>();
        g.AddEdge("a", "x"); g.AddEdge("b", "x"); g.AddEdge("c", "x"); g.AddEdge("c", "y");

        var m = GraphAlgorithms.MaximumBipartiteMatching(g, ["a", "b", "c"]);
        int size = m.Size;                       // 2: Hall's condition fails for {a, b} (one common job)
        var cover = m.VertexCover;               // {x, c}: Koenig, |cover| = |matching|
        #endregion

        Assert.Equal(2, size);
        Assert.Equal(new HashSet<string> { "x", "c" }, cover);
        Assert.Contains(("c", "y"), m.Pairs);
    }

    [Fact]
    public void Reachability()
    {
        #region Reachability
        var g = new Graph<string>(isDirected: true);
        g.AddEdge("s", "a", 1);
        g.AddEdge("a", "t", 2);
        g.AddEdge("s", "t", 4);
        g.AddVertex("island");

        var result = GraphAlgorithms.Dijkstra(g, "s");
        var path = result.PathTo("t");                     // s, a, t (length 3 < 4)
        bool reachable = result.IsReachable("island");     // false (distance holds the sentinel Infinity)
        bool[,] closure = GraphAlgorithms.TransitiveClosure(g);
        #endregion

        Assert.Equal(new[] { "s", "a", "t" }, path);
        Assert.False(reachable);
        Assert.Equal(GraphAlgorithms.Infinity, result.Distances["island"]);
        Assert.Equal(4, closure.GetLength(0));
    }
}
