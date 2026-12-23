using AxiomSharp.Core.Domains;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests.Core.Domains;

public class DomainAnalysisTests
{
    private static Rational[] P(params int[] c) => [.. c.Select(x => new Rational(x))];
    private static RectangularDomain Box(params (int Min, int Max)[] b) => new([.. b.Select(x => (new Rational(x.Min), new Rational(x.Max)))]);

    [Fact]
    public void Volumes_are_exact()
    {
        Assert.Equal(24, AdvancedDomainAnalysis.ComputeMeasure(Box((0, 2), (-1, 2), (1, 5)))!.Evaluate());
        // radius 2: interval 4, disk 4 pi, ball 32 pi / 3, four dimensions 8 pi^2
        double[] expected = [4, 4 * Math.PI, 32 * Math.PI / 3, 8 * Math.PI * Math.PI];
        for (int n = 1; n <= 4; n++)
        {
            Assert.Equal(expected[n - 1], AdvancedDomainAnalysis.ComputeMeasure(new SphericalDomain(P(new int[n]), 2))!.EvaluateDouble(), 1e-10);
        }

        Assert.Null(AdvancedDomainAnalysis.ComputeMeasure(ComplexDomain.Instance));
    }

    [Fact]
    public void Hausdorff_distance_of_boxes()
    {
        // from the corner (4, 5) to (1, 1): sqrt(9 + 16) = 5; the other direction is 0, because the first box lies in the second
        Assert.Equal(5, AdvancedDomainAnalysis.HausdorffDistance(Box((0, 1), (0, 1)), Box((0, 4), (0, 5))).Evaluate());
        Assert.Equal(0, AdvancedDomainAnalysis.HausdorffDistance(Box((0, 1)), Box((0, 1))).Evaluate());
        Assert.Equal(3, AdvancedDomainAnalysis.HausdorffDistance(Box((0, 1)), Box((3, 4))).Evaluate());
    }

    [Fact]
    public void Union_and_intersection()
    {
        var union = new DomainBuilder().AddRectangular((0, 1), (0, 1)).AddSpherical(P(5, 0), 1).BuildUnion();
        Assert.True(union.Contains(P(1, 1)));
        Assert.True(union.Contains(P(6, 0)));
        Assert.False(union.Contains(P(3, 0)));
        Assert.True(AdvancedDomainAnalysis.IsBounded(union));
        Assert.Null(AdvancedDomainAnalysis.IsConnected(union));
        Assert.False(union.Intersect(Box((4, 9), (-2, 2))).Contains(P(1, 1)));

        Assert.True(Assert.IsType<PointSetIntersection>(Box((0, 1)).Intersect(Box((3, 4)))).IsEmpty);
        var half = Box((0, 2), (0, 2)).Intersect(new SphericalDomain(P(0, 0), 1));
        Assert.True(half.Contains(P(1, 0)));
        Assert.False(half.Contains(P(-1, 0)));
        Assert.True(AdvancedDomainAnalysis.IsConnected(half));
    }

    [Fact]
    public void Bounding_box_and_unknown_answers()
    {
        Assert.Equal([(new Rational(0), new Rational(3)), (new Rational(-1), new Rational(2))], AdvancedDomainAnalysis.BoundingBox([P(0, 2), P(3, -1), P(1, 1)]).GetBounds());
        Assert.False(AdvancedDomainAnalysis.IsBounded(ComplexDomain.Instance));
        Assert.Null(AdvancedDomainAnalysis.IsBounded(new ProductDomain(RealDomain.Instance)));
    }
}
