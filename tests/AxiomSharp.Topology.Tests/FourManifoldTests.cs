using Xunit;

namespace AxiomSharp.Topology.Tests;

public class FourManifoldTests
{
    private static int[][] Cycle(int offset, int length) =>
        [.. Enumerable.Range(0, length).Select(i => new[] { offset + i, offset + (i + 1) % length }.Order().ToArray())];

    private static int[][] Join(int[][] a, int[][] b) => [.. a.SelectMany(x => b.Select(y => x.Concat(y).Order().ToArray()))];

    // the suspension of the join of two hexagons (a 3-sphere with 36 tetrahedra)
    private static readonly int[][] Sphere = Join(Join(Cycle(0, 6), Cycle(6, 6)), [[12], [13]]);

    [Fact]
    public void SpheresAndBallsAreRecognised()
    {
        Assert.True(SimplicialComplex.FromFacets(Sphere).IsCombinatorialManifold());
        Assert.True(SimplicialComplex.Sphere(5).IsCombinatorialManifold());
        // a ball: the 4-sphere without one facet, so links have boundary
        Assert.True(SimplicialComplex.FromFacets([.. Sphere.Skip(1)]).IsCombinatorialManifold());
        Assert.True(SimplicialComplex.FromFacets([0, 1, 2, 3, 4], [1, 2, 3, 4, 5]).IsCombinatorialManifold());
    }

    [Fact]
    public void SingularComplexesAreRejected()
    {
        // two 4-simplices with one common vertex, or one common triangle
        Assert.False(SimplicialComplex.FromFacets([0, 1, 2, 3, 4], [0, 5, 6, 7, 8]).IsCombinatorialManifold());
        Assert.False(SimplicialComplex.FromFacets([0, 1, 2, 3, 4], [0, 1, 2, 5, 6]).IsCombinatorialManifold());
        // the suspension of the suspended torus is no manifold at the two apexes
        var torus = SimplicialComplex.Torus().Facets().ToArray();
        var suspended = Join(Join(torus, [[100], [101]]), [[102], [103]]);
        Assert.False(SimplicialComplex.FromFacets(suspended).IsCombinatorialManifold());
    }
}
