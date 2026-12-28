using Xunit;

namespace AxiomSharp.Topology.Tests;

public class CechNerveTests
{
    private static SimplicialComplex Path(params int[] vertices) =>
        SimplicialComplex.FromFacets([.. vertices.Zip(vertices.Skip(1), (a, b) => new[] { a, b })]);

    // the facets cover every complex, and intersections of simplices are simplices
    private static SimplicialComplex[] Facets(SimplicialComplex k) => [.. k.Facets().Select(f => SimplicialComplex.FromFacets(f))];

    [Fact]
    public void CircleFromThreeArcs()
    {
        var circle = Path(0, 1, 2, 3, 4, 5, 0);
        var nerve = circle.CechNerve(Path(0, 1, 2), Path(2, 3, 4), Path(4, 5, 0));
        Assert.Equal([3, 3], nerve.FVector());
        Assert.Equal([1, 1], nerve.BettiNumbers());
    }

    [Fact]
    public void AgreesWithSimplicialCohomology()
    {
        foreach (var k in new[] { SimplicialComplex.Torus(), SimplicialComplex.ProjectivePlane(), SimplicialComplex.Sphere(2) })
        {
            var nerve = k.CechNerve(Facets(k));
            var expected = k.IntegerCohomology();
            var actual = nerve.IntegerCohomology();
            for (var i = 0; i < actual.Count; i++)
            {
                Assert.Equal(i < expected.Count ? expected[i] : new HomologyGroup(0, []), actual[i]);
            }

            Assert.Equal(k.BettiNumbers(2), nerve.BettiNumbers(2)[..(k.Dimension + 1)]);
        }
    }

    [Fact]
    public void CupProductOnTheNerveOfTheTorus()
    {
        var torus = SimplicialComplex.Torus();
        var table = torus.CechNerve(Facets(torus)).CupProductTable(1, 1, modulus: 2);
        Assert.False(table.IsTrivial);
    }

    [Fact]
    public void BadCoversAreRejected()
    {
        var circle = Path(0, 1, 2, 3, 4, 5, 0);
        // two arcs meet in two points
        Assert.Throws<ArgumentException>(() => circle.CechNerve(Path(0, 1, 2, 3), Path(3, 4, 5, 0)));
        Assert.Throws<ArgumentException>(() => circle.CechNerve(circle));
        Assert.Throws<ArgumentException>(() => circle.CechNerve(Path(0, 1, 2), Path(2, 3, 4)));
        Assert.Throws<ArgumentException>(() => circle.CechNerve(Path(0, 2), circle));
    }

    [Fact]
    public void NerveOfSets()
    {
        // three sets that meet in pairs but not all together: the boundary of a triangle
        var nerve = SimplicialComplex.Nerve<char>("ab", "bc", "ca", "");
        Assert.Equal([3, 3], nerve.FVector());
        Assert.Equal([3, 3, 1], SimplicialComplex.Nerve<int>([1, 2], [1], [1, 3]).FVector());
        Assert.Throws<NotSupportedException>(() => SimplicialComplex.Nerve([.. Enumerable.Range(0, 17).Select(_ => new[] { 0 })]));
    }
}
