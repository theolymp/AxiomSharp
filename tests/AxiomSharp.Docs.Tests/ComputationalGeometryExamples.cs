using AxiomSharp.Geometry;
using Point = AxiomSharp.Geometry.Shapes.Point;

namespace AxiomSharp.Docs.Tests;

/// <summary>Computational geometry samples for docs/modules/geometry.md.</summary>
public class ComputationalGeometryExamples
{
    private static Point P(Rational x, Rational y) => Point.Create2D(x, y);

    [Fact]
    public void ConvexHulls()
    {
        #region ConvexHulls
        var hull = ConvexHull.Of([P(0, 0), P(2, 0), P(1, 0), P(2, 2), P(1, 1), P(0, 2)]); // four corners, counter-clockwise
        var tetrahedron = ConvexHull.OfSpace(
            [Point.Create3D(0, 0, 0), Point.Create3D(1, 0, 0), Point.Create3D(0, 1, 0), Point.Create3D(0, 0, 1)]);
        #endregion

        Assert.Equal(4, hull.Count);
        Assert.Equal((3, 4), (tetrahedron.Dimension, tetrahedron.Faces.Count));
    }

    [Fact]
    public void SimplePolygons()
    {
        #region SimplePolygons
        Point[] shape = [P(0, 0), P(2, 0), P(2, 1), P(1, 1), P(1, 2), P(0, 2)];
        var area = PolygonGeometry.SignedArea(shape);                     // 3, counter-clockwise
        var centroid = PolygonGeometry.Centroid(shape);                   // (5/6, 5/6)
        var (inner, boundary) = PolygonGeometry.LatticePoints(shape);     // Pick: 3 = 0 + 8/2 - 1
        var triangles = PolygonGeometry.Triangulate(shape);               // four index triples
        var where = PolygonGeometry.Locate(shape, P(1, 1));               // Boundary
        #endregion

        Assert.Equal(3, area);
        Assert.Equal(P(new Rational(5, 6), new Rational(5, 6)), centroid);
        Assert.Equal((0, 8), ((int)inner, (int)boundary));
        Assert.Equal(4, triangles.Count);
        Assert.Equal(PointLocation.Boundary, where);
    }

    [Fact]
    public void PolygonBooleans()
    {
        #region PolygonBooleans
        Point[] outer = [P(0, 0), P(4, 0), P(4, 4), P(0, 4)];
        Point[] inner = [P(1, 1), P(3, 1), P(3, 3), P(1, 3)];
        var ring = PolygonBoolean.Difference(outer, inner);   // one region with one hole, area 12
        var both = PolygonBoolean.Intersection(outer, inner); // the inner square
        var all = PolygonBoolean.Union(outer, inner);         // the outer square
        #endregion

        Assert.Equal(12, ring.Single().Area);
        Assert.Single(ring.Single().Holes);
        Assert.Equal(4, both.Single().Area);
        Assert.Equal(16, all.Single().Area);
    }

    [Fact]
    public void CircleGeometrySample()
    {
        #region CircleGeometrySample
        var unit = new PlaneCircle(P(0, 0), 4);                                  // centre and squared radius
        var image = CircleGeometry.Invert(unit, P(2, 2));                        // (1, 1)
        var line = CircleGeometry.Invert(unit, new PlaneCircle(P(1, 0), 1)).Line; // a circle through the centre becomes a line
        var power = unit.Power(P(1, 0));                                         // -3
        var locus = CircleGeometry.Apollonius(P(0, 0), P(3, 0), 4).Circle!;       // |PA| = 2|PB|
        #endregion

        Assert.Equal(P(1, 1), image);
        Assert.NotNull(line);
        Assert.Equal(-3, power);
        Assert.Equal((P(4, 0), (Rational)4), (locus.Center, locus.SquaredRadius));
    }

    [Fact]
    public void DelaunayVoronoi()
    {
        #region DelaunayVoronoi
        Point[] sites = [P(1, 1), P(0, 0), P(2, 0), P(2, 2), P(0, 2)];
        var mesh = Delaunay.Triangulate(sites);    // four triangles around the centre
        var diagram = Delaunay.Voronoi(sites);
        var cell = diagram.Cells[0];               // the cell of (1, 1) is a square
        var rays = diagram.Edges.Where(e => e.End is null).ToList();
        #endregion

        Assert.Equal(4, mesh.Triangles.Count);
        Assert.True(cell.IsBounded);
        Assert.Equal(4, cell.Vertices.Count);
        Assert.Equal(4, rays.Count);
    }

    [Fact]
    public void ProximitySample()
    {
        #region ProximitySample
        Point[] points = [P(0, 0), P(4, 0), P(4, 3), P(1, 1)];
        var circle = Proximity.SmallestEnclosingCircle(points);   // centre (2, 3/2), squared radius 25/4
        var diameter = Proximity.Diameter(points).SquaredDistance; // 25
        var width = Proximity.SquaredWidth(points);                // 81/13
        var closest = Proximity.ClosestPair(points).SquaredDistance;
        var sum = Proximity.MinkowskiSum([P(0, 0), P(1, 0), P(0, 1)], [P(0, 0), P(1, 0), P(1, 1), P(0, 1)]);
        var hausdorff = Proximity.SquaredHausdorffDistance(points, [P(0, 0)]);
        #endregion

        Assert.Equal((P(2, new Rational(3, 2)), new Rational(25, 4)), (circle.Center, circle.SquaredRadius));
        Assert.Equal(25, diameter);
        Assert.Equal(new Rational(81, 13), width);
        Assert.Equal(2, closest);
        Assert.Equal(5, sum.Count);
        Assert.Equal(25, hausdorff);
    }

    [Fact]
    public void Curves()
    {
        #region Curves
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var parabola = new BezierCurve([P(-1, 1), P(0, -1), P(1, 1)]);
        var middle = parabola.Evaluate(new Rational(1, 2));                       // (0, 0)
        var equation = parabola.ImplicitEquation(x, y);                           // x^2 = y
        var hits = parabola.Intersect(new ImplicitLine2D(0, 1, -1));              // the end points, y = 1
        var spline = new BSplineCurve(2, [P(0, 0), P(1, 2), P(3, 2), P(4, 0)], [0, 0, 0, 1, 2, 2, 2]);
        var pieces = spline.ToBezierPieces();                                     // two quadratic pieces
        #endregion

        Assert.Equal(P(0, 0), middle);
        Assert.Equal(0, equation.Evaluate(x.Is(3), y.Is(9)));
        Assert.Equal([0, 1], hits.Select(h => h.Lower));
        Assert.Equal(2, pieces.Count);
    }
}
