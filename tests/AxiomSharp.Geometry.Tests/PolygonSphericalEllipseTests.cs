using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Geometry.Shapes;

namespace AxiomSharp.Geometry.Tests;

/// <summary>Polygons in space, simple-polygon test, the ambiguous case of the spherical law of sines and the exact ellipse perimeter.</summary>
public class PolygonSphericalEllipseTests
{
    private static readonly IReadOnlyDictionary<string, Rational> None = new Dictionary<string, Rational>();
    private static Expression C(Rational r) => Expression.Constant(r);
    private static Point P(int x, int y) => new(C(x), C(y));
    private static Point P(int x, int y, int z) => new(C(x), C(y), C(z));
    private static Point P(Rational x, Rational y, Rational z) => new(C(x), C(y), C(z));
    private static bool Holds(Expression predicate) => ((PredicateExpression)predicate).Holds(None);

    [Fact]
    public void Polygon3D_ContainsAndConvexity()
    {
        // the unit square lifted into the plane z = x + y (a parallelogram in space)
        var square = new Polygon([P(0, 0, 0), P(1, 0, 1), P(1, 1, 2), P(0, 1, 1)]);
        Assert.True(Holds(square.IsPlanar));
        Assert.True(Holds(square.IsConvex));
        var half = new Rational(1, 2);
        Assert.True(Holds(square.Contains(P(half, half, 1))));                        // inside, in the plane
        Assert.False(Holds(square.Contains(P(half, half, 2))));                       // above the plane
        Assert.False(Holds(square.Contains(P(new Rational(3, 2), half, 2))));         // in the plane, outside
        // an L-shaped (non-convex) hexagon in the plane x = 2
        var l = new Polygon([P(2, 0, 0), P(2, 2, 0), P(2, 2, 1), P(2, 1, 1), P(2, 1, 2), P(2, 0, 2)]);
        Assert.False(Holds(l.IsConvex));
        Assert.True(Holds(l.Contains(P(2, half, new Rational(3, 2)))));
        Assert.False(Holds(l.Contains(P(2, new Rational(3, 2), new Rational(3, 2)))));   // the missing corner
        // a skew quadrilateral is not planar
        Assert.False(Holds(new Polygon([P(0, 0, 0), P(1, 0, 0), P(1, 1, 1), P(0, 1, 0)]).IsPlanar));
    }

    [Fact]
    public void Polygon_IsSimple()
    {
        Assert.True(Holds(new Polygon([P(0, 0), P(2, 0), P(2, 2), P(0, 2)]).IsSimple));
        // bow tie: edges (0,0)-(2,2) and (2,0)-(0,2) cross at (1,1)
        Assert.False(Holds(new Polygon([P(0, 0), P(2, 2), P(2, 0), P(0, 2)]).IsSimple));
        // a non-adjacent vertex touching an edge counts as an intersection
        Assert.False(Holds(new Polygon([P(0, 0), P(4, 0), P(2, 0), P(2, 2)]).IsSimple));
        // non-convex but simple
        Assert.True(Holds(new Polygon([P(0, 0), P(4, 0), P(4, 4), P(2, 1), P(0, 4)]).IsSimple));
    }

    [Fact]
    public void LawOfSines_AmbiguousCase()
    {
        var ctx = EvaluationContext.Empty.WithDigits(30);
        // Start from a triangle with sides a = 0.5, b = 0.9, c = 0.6: its angles A, B come from the law of cosines; the law of
        // sines with A, a, b must return the true B, and here also pi - B (b > a, A acute, a + b < pi)
        Expression a = C(new Rational(1, 2)), b = C(new Rational(9, 10)), c = C(new Rational(3, 5));
        var angleA = SphericalTrigonometry.AngleFromSides(a, b, c);
        var angleB = SphericalTrigonometry.AngleFromSides(b, c, a).Evaluate(ctx).ToDouble();
        var solutions = SphericalTrigonometry.AnglesFromLawOfSines(angleA, a, b, ctx);
        Assert.Equal(2, solutions.Count);
        var values = solutions.Select(s => s.Evaluate(ctx).ToDouble()).ToArray();
        Assert.Contains(values, v => Math.Abs(v - angleB) < 1e-12);
        // each solution closes a triangle: Napier's analogy gives c' in (0, pi) and A recomputed from (a, b, c') matches
        double av = 0.5, bv = 0.9, A = angleA.Evaluate(ctx).ToDouble();
        foreach (var B in values)
        {
            var half = Math.Tan((av - bv) / 2) * Math.Sin((A + B) / 2) / Math.Sin((A - B) / 2);
            var cv = 2 * Math.Atan(half);
            Assert.InRange(cv, 0, Math.PI);
            var recomputed = Math.Acos((Math.Cos(av) - Math.Cos(bv) * Math.Cos(cv)) / (Math.Sin(bv) * Math.Sin(cv)));
            Assert.Equal(A, recomputed, 10);
        }
        // a > b: only the solution B < A exists
        var single = SphericalTrigonometry.AnglesFromLawOfSines(angleA, b, a, ctx);
        Assert.Single(single);
        // sin B > 1: no triangle
        Assert.Empty(SphericalTrigonometry.AnglesFromLawOfSines(C(new Rational(3, 2)), C(new Rational(1, 10)), C(new Rational(3, 2)), ctx));
    }

    [Fact]
    public void EllipsePerimeter_OfATinyCircle_IsNotRoundedToZero()
    {
        // circle: 2 pi r with r = 10^-40, to about 28 digits relative to r
        var r = new Rational(1, System.Numerics.BigInteger.Pow(10, 40));
        var circle = new Ellipse2D(C(r), C(r), C(0), C(0));
        Assert.True(Rational.Abs(circle.PerimeterValue() - 2 * RationalMath.Pi(40) * r) < r * new Rational(1, System.Numerics.BigInteger.Pow(10, 28)));
    }

    [Fact]
    public void EllipsePerimeter_ToFullAccuracy()
    {
        // circle: 2 pi r
        var circle = new Ellipse2D(C(3), C(3), C(0), C(0));
        Assert.True(Rational.Abs(circle.PerimeterValue() - 6 * RationalMath.Pi(40)) < new Rational(1, System.Numerics.BigInteger.Pow(10, 28)));
        // a = 2, b = 1: compare with Simpson's rule for 4a * int_0^{pi/2} sqrt(1 - e^2 sin^2 phi) dphi, e^2 = 3/4 (double, 2000 steps)
        var ellipse = new Ellipse2D(C(2), C(1), C(0), C(0));
        int n = 2000;
        double h = Math.PI / 2 / n, sum = 0;
        for (int k = 0; k <= n; k++)
        {
            double w = k == 0 || k == n ? 1 : k % 2 == 1 ? 4 : 2;
            double s = Math.Sin(k * h);
            sum += w * Math.Sqrt(1 - 0.75 * s * s);
        }
        var simpson = 4 * 2 * sum * h / 3;
        Assert.Equal(simpson, ellipse.PerimeterValue().ToDouble(), 10);
        // the Perimeter() expression 4a E(e) is exact: it agrees with PerimeterValue to the working accuracy
        var exact = ellipse.Perimeter().Evaluate(EvaluationContext.Empty);
        Assert.True(Rational.Abs(exact - ellipse.PerimeterValue()) < new Rational(1, System.Numerics.BigInteger.Pow(10, 25)));
        // Ramanujan's approximation is close but not equal
        var ramanujan = ellipse.PerimeterApproximation().Evaluate(EvaluationContext.Empty).ToDouble();
        Assert.InRange(Math.Abs(ramanujan - simpson), 1e-12, 1e-4);
    }
}
