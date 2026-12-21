using AxiomSharp.Core.Domains;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests.Core.Domains;

/// <summary>Exact intersections of balls, boxes and the complex plane (membership decided with exact squared distances).</summary>
public class PointSetIntersectionTests
{
    private static Rational[] P(params long[] c) => [.. c.Select(v => new Rational(v))];
    private static Rational[] Q(long p1, long q1, long p2, long q2) => [new Rational(p1, q1), new Rational(p2, q2)];

    [Fact]
    public void LensOfTwoBalls()
    {
        // B((0,0), 1) and B((1,0), 1): the lens contains (1/2, 0) and (1/2, 4/5) (|.|^2 = 1/4 + 16/25 = 89/100 <= 1 for both
        // centres), but not (-1/2, 0) which lies only in the first ball - the old "smaller ball" answer contained it.
        var a = new SphericalDomain(P(0, 0), 1);
        var b = new SphericalDomain(P(1, 0), 1);
        var lens = a.Intersect(b);
        Assert.IsType<PointSetIntersection>(lens);
        Assert.True(lens.Contains(Q(1, 2, 0, 1)));
        Assert.True(lens.Contains(Q(1, 2, 4, 5)));
        Assert.False(lens.Contains(Q(-1, 2, 0, 1)));
        Assert.False(lens.Contains(Q(3, 2, 0, 1)));
        // (1/2, 9/10): 1/4 + 81/100 = 106/100 > 1, outside both
        Assert.False(lens.Contains(Q(1, 2, 9, 10)));
    }

    [Fact]
    public void NestedTouchingAndDisjointBalls()
    {
        var big = new SphericalDomain(P(0, 0), 3);
        var inner = new SphericalDomain(P(1, 1), 1);          // |c| = sqrt 2 <= 3 - 1: inside
        Assert.Same(inner, big.Intersect(inner));
        Assert.Same(inner, inner.Intersect(big));
        // internally tangent: centre distance 2 = 3 - 1 exactly (decided without floating point)
        var tangent = new SphericalDomain(P(2, 0), 1);
        Assert.Same(tangent, big.Intersect(tangent));
        // externally tangent: distance 4 = 3 + 1 -> the single point (3, 0)
        var touching = big.Intersect(new SphericalDomain(P(4, 0), 1));
        Assert.True(touching.Contains(P(3, 0)));
        Assert.False(touching.Contains(P(2, 0)));
        // distance 5 > 3 + 1: empty
        var none = big.Intersect(new SphericalDomain(P(5, 0), 1));
        Assert.True(none is PointSetIntersection { IsEmpty: true });
        Assert.False(none.Contains(P(3, 0)));
    }

    [Fact]
    public void BallAndBox()
    {
        var ball = new SphericalDomain(P(0, 0), 1);
        var box = new RectangularDomain((Rational.Zero, new Rational(2)), (Rational.Zero, new Rational(2)));
        var cut = ball.Intersect(box);
        // the quarter disc: (9/10, 9/10) is in the box and in the bounding box of the ball but not in the ball
        Assert.True(cut.Contains(Q(1, 2, 1, 2)));
        Assert.False(cut.Contains(Q(9, 10, 9, 10)));
        Assert.False(cut.Contains(Q(-1, 2, 1, 2)));
        // a box around the whole ball gives the ball; a far box gives the empty set (distance^2 = 8 > 1)
        Assert.Same(ball, ball.Intersect(new RectangularDomain((new Rational(-1), Rational.One), (new Rational(-1), Rational.One))));
        Assert.True(ball.Intersect(new RectangularDomain((new Rational(2), new Rational(3)), (new Rational(2), new Rational(3)))) is PointSetIntersection { IsEmpty: true });
    }

    [Fact]
    public void ComplexPlaneIsNeutral()
    {
        var disc = new SphericalDomain(P(0, 0), 1);
        Assert.Same(disc, ComplexDomain.Instance.Intersect(disc));
        // fundamental domain cut by the disc |z| <= 1: only the arc |z| = 1 remains, e.g. z = i
        var arc = ModularDomain.Instance.Intersect(disc);
        Assert.True(arc.Contains(P(0, 1)));
        Assert.False(arc.Contains(P(0, 2)));
        Assert.Throws<NotSupportedException>(() => arc.Project([0]));
    }
}
