using AxiomSharp.GraphTheory;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/graph-theory.md: cuts, dominators, decompositions, cycles, matchings and certificates.</summary>
public class GraphAlgorithmExamples
{
    [Fact]
    public void CutTree()
    {
        #region CutTree
        var g = Graph<int>.Undirected((1, 2, 3), (2, 3, 1), (3, 4, 3), (4, 1, 1));
        var tree = GraphAlgorithms.GomoryHuTree(g);
        var (weight, side) = tree.MinimumCut(1, 3);   // 2: the two edges of weight 1
        Assert.Equal(2, weight);
        Assert.Equal([1, 2], side.Order());
        #endregion
    }

    [Fact]
    public void Dominators()
    {
        #region Dominators
        // a diamond with a loop back from the join to the entry of the branch
        var g = Graph<string>.Directed(("in", "if"), ("if", "a"), ("if", "b"), ("a", "join"), ("b", "join"), ("join", "if"));
        var tree = GraphAlgorithms.Dominators(g, "in");
        Assert.Equal("if", tree.ImmediateDominators["join"]);
        Assert.Equal(["join"], tree.DominanceFrontiers["a"]);
        #endregion
    }

    [Fact]
    public void TransitiveReduction()
    {
        #region TransitiveReduction
        var g = Graph<int>.Directed((1, 2), (2, 3), (1, 3));
        var reduced = GraphAlgorithms.TransitiveReduction(g);
        Assert.False(reduced.HasEdge(1, 3));   // implied by 1 -> 2 -> 3
        Assert.Equal(2, reduced.EdgeCount);
        #endregion
    }

    [Fact]
    public void Treewidth()
    {
        #region Treewidth
        var cycle = Graph<int>.Undirected((0, 1), (1, 2), (2, 3), (3, 4), (4, 0));
        var result = GraphAlgorithms.TreeDecomposition(cycle);
        Assert.Equal(2, result.UpperBound);
        Assert.True(result.IsOptimal && result.Decomposition.IsValidFor(cycle));
        #endregion
    }

    [Fact]
    public void Chordal()
    {
        #region Chordal
        var square = Graph<int>.Undirected((1, 2), (2, 3), (3, 4), (4, 1));
        Assert.Equal(4, GraphAlgorithms.Chordality(square).ChordlessCycle!.Count);

        square.AddEdge(1, 3);                            // the chord
        var result = GraphAlgorithms.Chordality(square);
        Assert.True(result.IsChordal);
        Assert.Equal(2, result.MaximalCliques().Count);  // two triangles
        Assert.Equal(2, result.MaximumIndependentSet().Count);
        Assert.Single(result.CliqueTree().Edges);
        #endregion
    }

    [Fact]
    public void Cycles()
    {
        #region Cycles
        // two triangles sharing the edge 2-3, its weight 5
        var g = Graph<int>.Undirected((1, 2, 1), (2, 3, 5), (3, 1, 1), (2, 4, 1), (4, 3, 1));
        Assert.Equal(3, GraphAlgorithms.Girth(g));
        var basis = GraphAlgorithms.MinimumCycleBasis(g);
        Assert.Equal(11, basis.TotalWeight);            // the outer cycle (4) and one triangle (7)
        Assert.True(GraphAlgorithms.EarDecomposition(g).IsOpen);
        #endregion
    }

    [Fact]
    public void StableMatching()
    {
        #region StableMatching
        var doctors = new Dictionary<string, IReadOnlyList<string>> { ["a"] = ["City"], ["b"] = ["City", "Lake"], ["c"] = ["City", "Lake"] };
        var clinics = new Dictionary<string, IReadOnlyList<string>> { ["City"] = ["c", "a", "b"], ["Lake"] = ["b", "c"] };
        var places = new Dictionary<string, int> { ["City"] = 2 };
        var matching = GraphAlgorithms.StableMatching(doctors, clinics, places);
        Assert.Equal([("a", "City"), ("b", "Lake"), ("c", "City")], matching);
        Assert.Empty(GraphAlgorithms.BlockingPairs(doctors, clinics, matching, places));
        #endregion
    }

    [Fact]
    public void DegreeSequences()
    {
        #region DegreeSequences
        Assert.True(GraphAlgorithms.IsGraphicalDegreeSequence([3, 2, 2, 2, 1]));
        Assert.Null(GraphAlgorithms.HavelHakimi([3, 3, 1, 1]));
        var tree = GraphAlgorithms.TreeFromPruferCode([3, 3, 3]);   // a star with centre 3
        Assert.Equal(4, tree.GetDegree(3));
        Assert.Equal([3, 3, 3], GraphAlgorithms.PruferCode(tree));
        Assert.True(GraphAlgorithms.LineGraph(tree).IsComplete());
        #endregion
    }

    [Fact]
    public void SteinerAndCovering()
    {
        #region SteinerAndCovering
        var star = Graph<string>.Undirected(("a", "b", 4), ("b", "c", 4), ("c", "a", 4), ("a", "s", 2), ("b", "s", 2), ("c", "s", 2));
        var steiner = GraphAlgorithms.SteinerTree(star, ["a", "b", "c"])!;
        Assert.Equal(6, steiner.Weight);                                  // through the extra vertex s
        Assert.Single(GraphAlgorithms.MinimumDominatingSet(star));                 // any vertex of K4 will do
        Assert.Equal(2, GraphAlgorithms.MinimumFeedbackVertexSet(star).Count);   // the complete graph on 4 vertices
        #endregion
    }

    [Fact]
    public void PlanarityCertificate()
    {
        #region PlanarityCertificate
        var k4 = Graph<int>.Undirected((0, 1), (0, 2), (0, 3), (1, 2), (1, 3), (2, 3));
        var plane = GraphAlgorithms.Planarity(k4);
        Assert.Equal(4, plane.Faces!.Count);                      // 4 - 6 + 4 = 2

        var k33 = Graph<int>.Undirected((0, 3), (0, 4), (0, 5), (1, 3), (1, 4), (1, 5), (2, 3), (2, 4), (2, 5));
        var witness = GraphAlgorithms.Planarity(k33);
        Assert.Equal(KuratowskiType.K33, witness.Type);
        Assert.Equal(9, witness.KuratowskiSubgraph!.Count);
        #endregion
    }
}
