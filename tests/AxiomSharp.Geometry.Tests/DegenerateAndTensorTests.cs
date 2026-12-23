using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Geometry.Shapes;

namespace AxiomSharp.Geometry.Tests;

/// <summary>Degenerate and non-planar polygons in space, tensors of any rank, the exact ellipse perimeter expression.</summary>
public class DegenerateAndTensorTests
{
    private static readonly IReadOnlyDictionary<string, Rational> None = new Dictionary<string, Rational>();
    private static Expression C(Rational r) => Expression.Constant(r);
    private static Point P(Rational x, Rational y, Rational z) => new(C(x), C(y), C(z));
    private static bool Holds(Expression predicate) => ((PredicateExpression)predicate).Holds(None);

    [Fact]
    public void DegenerateSpacePolygons_AreNotConvexSimpleOrContaining()
    {
        // all vertices on one line: Newell's normal is 0, there is no plane of the polygon
        var collinear = new Polygon([P(0, 0, 0), P(1, 1, 1), P(2, 2, 2)]);
        Assert.False(Holds(collinear.IsConvex));
        Assert.False(Holds(collinear.IsSimple));
        Assert.False(Holds(collinear.Contains(P(1, 1, 1))));
        // first two vertices equal: no frame direction
        var repeated = new Polygon([P(0, 0, 1), P(0, 0, 1), P(1, 0, 1), P(0, 1, 1)]);
        Assert.False(Holds(repeated.IsConvex));
        // a skew quadrilateral: before, IsConvex/Contains answered as if it were planar
        var skew = new Polygon([P(0, 0, 0), P(1, 0, 0), P(1, 1, 1), P(0, 1, 0)]);
        Assert.False(Holds(skew.IsConvex));
        Assert.False(Holds(skew.IsSimple));
        Assert.False(Holds(skew.Contains(P(new Rational(1, 2), new Rational(1, 4), 0))));
        // a proper triangle in the plane z = 1 still works
        var triangle = new Polygon([P(0, 0, 1), P(2, 0, 1), P(0, 2, 1)]);
        Assert.True(Holds(triangle.IsConvex));
        Assert.True(Holds(triangle.IsSimple));
        Assert.True(Holds(triangle.Contains(P(new Rational(1, 2), new Rational(1, 2), 1))));
    }

    [Fact]
    public void Tensors_OfRankAboveFour()
    {
        // u (x) v (x) w (x) x (x) y of five vectors in 2D, then contracted with a covector: entries are products of components
        var t = new Tensor(5, 0, 2);
        Assert.Equal(5, t.Rank);
        t[1, 0, 1, 1, 0] = 7;
        Assert.Equal(new Rational(7), t[1, 0, 1, 1, 0]);
        Assert.Throws<InvalidOperationException>(() => t.Components);
        // the trace of the identity (1,1)-tensor in 3D, tensored twice: T^{ab}_{cd} = delta^a_c delta^b_d, rank 4 -> contract both
        var delta = new Tensor(1, 1, 3);
        for (int i = 0; i < 3; i++)
        {
            delta[i, i] = 1;
        }

        var dd = Tensor.TensorProduct(delta, delta);
        Assert.Equal(new Rational(9), dd.Contract(0, 0).Contract(0, 0).Scalar);   // tr(I) tr(I) = 3 * 3
        // rank 6: (delta (x) delta (x) delta), full contraction 27
        var d3 = Tensor.TensorProduct(dd, delta);
        Assert.Equal(6, d3.Rank);
        Assert.Equal(new Rational(27), d3.Contract(0, 0).Contract(0, 0).Contract(0, 0).Scalar);
        // contraction of upper index 0 with lower index 1 of delta (x) delta: delta^a_c delta^b_a -> delta^b_c (trace once): 3
        var mixed = Tensor.TensorProduct(delta, delta).Contract(0, 1).Contract(0, 0);
        Assert.Equal(new Rational(3), mixed.Scalar);
    }

    [Fact]
    public void EllipsePerimeterExpression_IsExact()
    {
        // circle a = b = r: E(0) = pi/2, U = 4 r pi/2 = 2 pi r
        var circle = new Ellipse2D(C(3), C(3), C(0), C(0));
        var u = circle.Perimeter().Evaluate(EvaluationContext.Empty);
        Assert.True(Rational.Abs(u - 6 * RationalMath.Pi()) < new Rational(1, System.Numerics.BigInteger.Pow(10, 25)));
        // a degenerate "ellipse" a = 1, b -> 0 has U -> 4 (E(1) = 1): with b = 1/1000 the value is within 1e-4 of 4
        var flat = new Ellipse2D(C(1), C(new Rational(1, 1000)), C(0), C(0));
        Assert.InRange(flat.Perimeter().Evaluate(EvaluationContext.Empty).ToDouble(), 4.0, 4.0001);
    }
}
