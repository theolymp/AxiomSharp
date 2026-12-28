using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Point = AxiomSharp.Geometry.Shapes.Point;

namespace AxiomSharp.Geometry.Tests;

public class ComputationalGeometryTests
{
    private static Point P(Rational x, Rational y) => Point.Create2D(x, y);
    private static Point P3(int x, int y, int z) => Point.Create3D(x, y, z);
    private static Rational V(Expression e) => ((ConstantExpression)e).Value;
    private static (Rational X, Rational Y) XY(Point p) => (V(p.X), V(p.Y));
    private static (Rational X, Rational Y)[] XY(IEnumerable<Point> p) => p.Select(XY).ToArray();
    private static Point[] Poly(params (int X, int Y)[] p) => p.Select(q => P(q.X, q.Y)).ToArray();
    private static Point[] Square(int x, int y, int s) => Poly((x, y), (x + s, y), (x + s, y + s), (x, y + s));

    private static Point[] Cloud(Random random, int count, int size)
        => Enumerable.Range(0, count).Select(_ => P(random.Next(size), random.Next(size))).ToArray();

    private static Rational Cross((Rational X, Rational Y) o, (Rational X, Rational Y) a, (Rational X, Rational Y) b)
        => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);

    private static Rational D2((Rational X, Rational Y) a, (Rational X, Rational Y) b)
        => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

    /// <summary>A random simple polygon: points sorted by angle around an interior point, rejected if not simple.</summary>
    private static Point[] RandomPolygon(Random random, int count, int size)
    {
        while (true)
        {
            var p = Cloud(random, count, size).Select(q => (X: XY(q).X.ToDouble(), Y: XY(q).Y.ToDouble())).Distinct().ToArray();
            var c = (X: size / 2.0 + 0.13, Y: size / 2.0 + 0.29);
            var sorted = p.OrderBy(q => Math.Atan2(q.Y - c.Y, q.X - c.X)).Select(q => P((int)q.X, (int)q.Y)).ToArray();
            if (PolygonGeometry.IsSimple(sorted))
            {
                return sorted;
            }
        }
    }

    [Fact]
    public void Hull_DegenerateInput()
    {
        Assert.Empty(ConvexHull.Of([]));
        Assert.Equal([(2, 3)], XY(ConvexHull.Of(Poly((2, 3)))));
        Assert.Equal([(2, 3)], XY(ConvexHull.Of(Poly((2, 3), (2, 3), (2, 3)))));
        Assert.Equal([(0, 0), (3, 3)], XY(ConvexHull.Of(Poly((2, 2), (0, 0), (3, 3), (1, 1), (3, 3)))));
        Assert.Equal([(0, 0), (2, 0), (2, 2), (0, 2)], XY(ConvexHull.Of(Poly((1, 0), (2, 2), (0, 0), (1, 1), (0, 2), (2, 0), (2, 1)))));
        Assert.Throws<ArgumentException>(() => ConvexHull.Of([new Point(Expression.Variable("a"), 0)]));
        Assert.Throws<ArgumentException>(() => ConvexHull.Of([P3(0, 0, 0)]));
    }

    [Fact]
    public void Hull_AgreesWithBruteForceHalfPlanes()
    {
        var random = new Random(7);
        for (int run = 0; run < 150; run++)
        {
            var points = XY(Cloud(random, random.Next(1, 14), random.Next(2, 6))).Distinct().ToArray();
            var expected = points.Where(p => !IsNotExtreme(p, points)).ToHashSet();
            var hull = XY(ConvexHull.Of(points.Select(p => P(p.X, p.Y)).ToArray()));
            Assert.Equal(expected, hull.ToHashSet());
            for (int i = 0; hull.Length > 2 && i < hull.Length; i++)
            {
                Assert.All(points, p => Assert.True(Cross(hull[i], hull[(i + 1) % hull.Length], p) >= 0));
            }
        }

        // A point is not extreme iff it lies on a segment or in a closed triangle of other points.
        static bool IsNotExtreme((Rational X, Rational Y) p, (Rational X, Rational Y)[] all)
        {
            var others = all.Where(q => q != p).ToArray();
            foreach (var a in others)
            {
                foreach (var b in others)
                {
                    if (Cross(a, b, p) == 0 && (a.X - p.X) * (b.X - p.X) + (a.Y - p.Y) * (b.Y - p.Y) < 0)
                    {
                        return true;
                    }

                    if (others.Any(c => Cross(a, b, c) != 0 && Cross(a, b, p) >= 0 && Cross(b, c, p) >= 0 && Cross(c, a, p) >= 0))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    [Fact]
    public void SpatialHull_CubeAndDegenerateDimensions()
    {
        var cube = new List<Point>();
        foreach (var x in new[] { 0, 1, 2 })
        {
            foreach (var y in new[] { 0, 1, 2 })
            {
                foreach (var z in new[] { 0, 1, 2 })
                {
                    cube.Add(P3(x, y, z));
                }
            }
        }

        var hull = ConvexHull.OfSpace(cube);
        Assert.Equal(3, hull.Dimension);
        Assert.Equal(8, hull.Vertices.Count);
        Assert.Equal(6, hull.Faces.Count);
        Assert.All(hull.Faces, f => Assert.Equal(4, f.Count));

        Assert.Equal(-1, ConvexHull.OfSpace([]).Dimension);
        Assert.Equal(0, ConvexHull.OfSpace([P3(1, 1, 1), P3(1, 1, 1)]).Dimension);
        var line = ConvexHull.OfSpace([P3(1, 1, 1), P3(3, 3, 3), P3(0, 0, 0)]);
        Assert.Equal((1, 2, 1), (line.Dimension, line.Vertices[0], line.Vertices[1]));
        var plane = ConvexHull.OfSpace([P3(0, 0, 1), P3(2, 0, 1), P3(1, 0, 1), P3(0, 2, 1), P3(2, 2, 1)]);
        Assert.Equal(2, plane.Dimension);
        Assert.Equal(4, plane.Faces.Single().Count);
    }

    [Fact]
    public void SpatialHull_FacetsSupportAllPoints()
    {
        var random = new Random(11);
        for (int run = 0; run < 60; run++)
        {
            int size = random.Next(2, 5);
            var p = Enumerable.Range(0, random.Next(4, 30)).Select(_ => (random.Next(size), random.Next(size), random.Next(size))).ToArray();
            var hull = ConvexHull.OfSpace(p.Select(q => P3(q.Item1, q.Item2, q.Item3)).ToArray());
            if (hull.Dimension < 3)
            {
                continue;
            }

            var edges = new HashSet<(int, int)>();
            foreach (var face in hull.Faces)
            {
                var (a, b, c) = (p[face[0]], p[face[1]], p[face[2]]);
                var (ux, uy, uz) = (b.Item1 - a.Item1, b.Item2 - a.Item2, b.Item3 - a.Item3);
                var (vx, vy, vz) = (c.Item1 - a.Item1, c.Item2 - a.Item2, c.Item3 - a.Item3);
                var n = (uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx);
                int Side((int, int, int) q) => n.Item1 * (q.Item1 - a.Item1) + n.Item2 * (q.Item2 - a.Item2) + n.Item3 * (q.Item3 - a.Item3);
                Assert.All(p, q => Assert.True(Side(q) <= 0));
                Assert.All(face, i => Assert.Equal(0, Side(p[i])));
                for (int i = 0; i < face.Count; i++)
                {
                    Assert.True(edges.Add((face[i], face[(i + 1) % face.Count])));
                }
            }

            // A closed surface: every edge is traversed once in each direction, and Euler's formula holds.
            Assert.All(edges, e => Assert.Contains((e.Item2, e.Item1), edges));
            Assert.Equal(2, hull.Vertices.Count - edges.Count / 2 + hull.Faces.Count);
        }
    }

    [Fact]
    public void Polygon_HandDerivedValues()
    {
        // L-shape: the 2x2 square without its upper right unit square.
        var shape = Poly((0, 0), (2, 0), (2, 1), (1, 1), (1, 2), (0, 2));
        Assert.Equal(3, PolygonGeometry.SignedArea(shape));
        Assert.Equal(-3, PolygonGeometry.SignedArea(shape.Reverse().ToArray()));
        Assert.Equal(PolygonOrientation.CounterClockwise, PolygonGeometry.Orientation(shape));
        Assert.Equal((new Rational(5, 6), new Rational(5, 6)), XY(PolygonGeometry.Centroid(shape)));
        Assert.Equal(PointLocation.Inside, PolygonGeometry.Locate(shape, P(new Rational(1, 2), 1)));
        Assert.Equal(PointLocation.Boundary, PolygonGeometry.Locate(shape, P(1, 1)));
        Assert.Equal(PointLocation.Outside, PolygonGeometry.Locate(shape, P(new Rational(3, 2), new Rational(3, 2))));
        Assert.Equal(PointLocation.Outside, PolygonGeometry.Locate(shape, P(-1, 1)));

        // 2x1 rectangle: Ixx = w h^3 / 3, Iyy = h w^3 / 3, Ixy = w^2 h^2 / 4; centroidal w h^3 / 12.
        var rectangle = Poly((0, 0), (2, 0), (2, 1), (0, 1));
        var moments = PolygonGeometry.SecondMoments(rectangle);
        Assert.Equal((new Rational(2, 3), new Rational(8, 3), Rational.One), (moments.Ixx, moments.Iyy, moments.Ixy));
        var central = PolygonGeometry.SecondMoments(rectangle.Reverse().ToArray(), centroidal: true);
        Assert.Equal((new Rational(1, 6), new Rational(2, 3), Rational.Zero), (central.Ixx, central.Iyy, central.Ixy));
    }

    [Fact]
    public void Polygon_Simplicity()
    {
        Assert.False(PolygonGeometry.IsSimple(Poly((0, 0), (1, 1))));
        Assert.False(PolygonGeometry.IsSimple(Poly((0, 0), (2, 0), (0, 2), (2, 2))));              // crossing
        Assert.False(PolygonGeometry.IsSimple(Poly((0, 0), (3, 0), (1, 0), (1, 1))));              // spike back along an edge
        Assert.False(PolygonGeometry.IsSimple(Poly((0, 0), (1, 0), (2, 0))));                      // no area
        Assert.False(PolygonGeometry.IsSimple(Poly((0, 0), (4, 0), (4, 4), (2, 0), (0, 4))));      // vertex on an edge
        Assert.True(PolygonGeometry.IsSimple(Poly((0, 0), (1, 0), (2, 0), (2, 2))));               // collinear vertex
        Assert.Throws<ArgumentException>(() => PolygonGeometry.Centroid(Poly((0, 0), (2, 0), (0, 2), (2, 2))));
    }

    [Fact]
    public void Polygon_PickAndTriangulationAgreeWithCounting()
    {
        var random = new Random(3);
        for (int run = 0; run < 60; run++)
        {
            var polygon = RandomPolygon(random, random.Next(3, 10), 7);
            int inside = 0, boundary = 0;
            for (int x = 0; x < 7; x++)
            {
                for (int y = 0; y < 7; y++)
                {
                    var where = PolygonGeometry.Locate(polygon, P(x, y));
                    inside += where == PointLocation.Inside ? 1 : 0;
                    boundary += where == PointLocation.Boundary ? 1 : 0;
                }
            }

            Assert.Equal((inside, boundary), PolygonGeometry.LatticePoints(polygon) switch { var (i, b) => ((int)i, (int)b) });

            var triangles = PolygonGeometry.Triangulate(polygon);
            Assert.Equal(polygon.Length - 2, triangles.Count);
            Rational sum = 0;
            foreach (var (a, b, c) in triangles)
            {
                var area = PolygonGeometry.SignedArea([polygon[a], polygon[b], polygon[c]]);
                Assert.True(area > 0);
                sum += area;
                var mid = P((V(polygon[a].X) + V(polygon[b].X) + V(polygon[c].X)) / 3, (V(polygon[a].Y) + V(polygon[b].Y) + V(polygon[c].Y)) / 3);
                Assert.Equal(PointLocation.Inside, PolygonGeometry.Locate(polygon, mid));
            }

            Assert.Equal(Rational.Abs(PolygonGeometry.SignedArea(polygon)), sum);
        }
    }

    private static Rational Total(IReadOnlyList<PolygonRegion> regions) => regions.Aggregate(Rational.Zero, (s, r) => s + r.Area);

    private static bool Contains(IReadOnlyList<PolygonRegion> regions, Point p)
        => regions.Any(r => PolygonGeometry.Locate(r.Outer, p) == PointLocation.Inside
                            && r.Holes.All(h => PolygonGeometry.Locate(h, p) == PointLocation.Outside));

    /// <summary>Area identities, simplicity and orientation of all loops and point sampling.</summary>
    private static void CheckBoolean(Point[] a, Point[] b, Random random, int size)
    {
        var union = PolygonBoolean.Union(a, b);
        var common = PolygonBoolean.Intersection(a, b);
        var onlyA = PolygonBoolean.Difference(a, b);
        var onlyB = PolygonBoolean.Difference(b, a);
        var areaA = Rational.Abs(PolygonGeometry.SignedArea(a));
        var areaB = Rational.Abs(PolygonGeometry.SignedArea(b));
        Assert.Equal(areaA + areaB, Total(union) + Total(common));
        Assert.Equal(areaA - Total(common), Total(onlyA));
        Assert.Equal(areaB - Total(common), Total(onlyB));
        foreach (var region in union.Concat(common).Concat(onlyA).Concat(onlyB))
        {
            Assert.True(PolygonGeometry.IsSimple(region.Outer));
            Assert.True(PolygonGeometry.SignedArea(region.Outer) > 0);
            Assert.All(region.Holes, h => Assert.True(PolygonGeometry.IsSimple(h) && PolygonGeometry.SignedArea(h) < 0));
        }

        for (int k = 0; k < 40; k++)
        {
            // Coordinates with denominators 97 and 89 avoid all edges of these integer polygons.
            var p = P(new Rational(random.Next(97 * size), 97), new Rational(random.Next(89 * size), 89));
            var (ina, inb) = (PolygonGeometry.Locate(a, p), PolygonGeometry.Locate(b, p));
            if (ina == PointLocation.Boundary || inb == PointLocation.Boundary)
            {
                continue;
            }

            bool x = ina == PointLocation.Inside, y = inb == PointLocation.Inside;
            Assert.Equal(x || y, Contains(union, p));
            Assert.Equal(x && y, Contains(common, p));
            Assert.Equal(x && !y, Contains(onlyA, p));
        }
    }

    [Fact]
    public void Boolean_DegenerateContacts()
    {
        var random = new Random(5);
        var a = Square(0, 0, 2);
        // identical (also with the other orientation)
        Assert.Equal(4, Total(PolygonBoolean.Union(a, a.Reverse().ToArray())));
        Assert.Equal(4, Total(PolygonBoolean.Intersection(a, a)));
        Assert.Empty(PolygonBoolean.Difference(a, a));

        // shared edge: one rectangle without the inner edge and without collinear vertices; nothing in common
        var joined = PolygonBoolean.Union(a, Square(2, 0, 2)).Single();
        Assert.Equal(4, joined.Outer.Count);
        Assert.Empty(PolygonBoolean.Intersection(a, Square(2, 0, 2)));
        CheckBoolean(a, Square(2, 1, 2), random, 5);

        // touching in one vertex: two regions
        Assert.Equal(2, PolygonBoolean.Union(a, Square(2, 2, 2)).Count);
        Assert.Empty(PolygonBoolean.Intersection(a, Square(2, 2, 2)));

        // inner square: difference has a hole
        var ring = PolygonBoolean.Difference(Square(0, 0, 4), Square(1, 1, 2)).Single();
        Assert.Single(ring.Holes);
        Assert.Equal(12, ring.Area);

        // a U and a bar closing it: the union has a hole
        var u = Poly((0, 0), (5, 0), (5, 4), (4, 4), (4, 1), (1, 1), (1, 4), (0, 4));
        var closed = PolygonBoolean.Union(u, Poly((0, 3), (5, 3), (5, 4), (0, 4))).Single();
        Assert.Single(closed.Holes);
        CheckBoolean(u, Poly((0, 3), (5, 3), (5, 4), (0, 4)), random, 6);

        // a triangle whose vertex touches an edge from inside: the hole touches the outer boundary in one point
        var touching = PolygonBoolean.Difference(Square(0, 0, 4), Poly((2, 0), (3, 2), (1, 2))).Single();
        Assert.Equal(14, touching.Area);
        Assert.Equal(4, touching.Outer.Count);                       // (2, 0) lies inside an edge of the outer loop
        Assert.Contains((2, 0), XY(touching.Holes.Single()));
        CheckBoolean(Square(0, 0, 4), Poly((2, 0), (3, 2), (1, 2)), random, 5);

        // pieces touching each other in vertices
        CheckBoolean(Square(0, 0, 4), Poly((0, 2), (2, 0), (4, 2), (2, 4)), random, 5);
    }

    [Fact]
    public void Boolean_RandomPolygonsSatisfyAreaIdentityAndSampling()
    {
        var random = new Random(17);
        for (int run = 0; run < 400; run++)
        {
            int size = random.Next(3, 7);
            CheckBoolean(RandomPolygon(random, random.Next(3, 10), size), RandomPolygon(random, random.Next(3, 10), size), random, size);
        }
    }

    [Fact]
    public void Delaunay_EmptyCircleAndAreaOfHull()
    {
        var random = new Random(23);
        for (int run = 0; run < 200; run++)
        {
            var points = Cloud(random, random.Next(0, 25), random.Next(2, 8));
            var result = Delaunay.Triangulate(points);
            var xy = XY(points);
            var hull = ConvexHull.Of(points);
            Assert.Equal(hull.Count < 3, result.IsCollinear);
            Rational sum = 0;
            var used = new HashSet<(Rational, Rational)>();
            foreach (var (a, b, c) in result.Triangles)
            {
                var area = Cross(xy[a], xy[b], xy[c]) / 2;
                Assert.True(area > 0);
                sum += area;
                used.UnionWith([xy[a], xy[b], xy[c]]);
                var o = XY(CircleGeometry.RadicalCenter(new PlaneCircle(points[a], 0), new PlaneCircle(points[b], 0), new PlaneCircle(points[c], 0))!);
                var r = D2(o, xy[a]);
                Assert.All(xy, p => Assert.True(D2(o, p) >= r));
            }

            Assert.Equal(PolygonGeometry.SignedArea(hull), sum);
            if (!result.IsCollinear)
            {
                Assert.Equal(xy.Distinct().Count(), used.Count);
            }
        }
    }

    [Fact]
    public void Voronoi_CocircularAndCollinear()
    {
        var square = Delaunay.Voronoi(Square(0, 0, 2));
        Assert.Equal([(1, 1)], XY(square.Vertices));
        Assert.Equal(4, square.Edges.Count);
        Assert.All(square.Edges, e => Assert.True(e is { Start: 0, End: null }));
        Assert.All(square.Cells, c => Assert.Equal((false, 1, 2), (c.IsBounded, c.Vertices.Count, c.Neighbours.Count)));

        var line = Delaunay.Voronoi(Poly((4, 0), (0, 0), (2, 0), (0, 0)));
        Assert.Empty(line.Vertices);
        Assert.Equal(2, line.Edges.Count);
        Assert.All(line.Edges, e => Assert.True(e is { Start: null, End: null }));
        Assert.Equal(3, line.Cells.Count);
        Assert.Single(Delaunay.Voronoi(Poly((1, 1))).Cells);

        // Centre of a square with four corners around it: its cell is a square.
        var centred = Delaunay.Voronoi(Poly((1, 1), (0, 0), (2, 0), (2, 2), (0, 2)));
        var cell = centred.Cells[0];
        Assert.True(cell.IsBounded);
        Assert.Equal(2, PolygonGeometry.SignedArea(cell.Vertices.Select(i => centred.Vertices[i]).ToArray()));
    }

    [Fact]
    public void Voronoi_AgreesWithNearestSite()
    {
        var random = new Random(29);
        for (int run = 0; run < 100; run++)
        {
            var sites = Cloud(random, random.Next(3, 16), random.Next(3, 7));
            var diagram = Delaunay.Voronoi(sites);
            var xy = XY(sites);
            var v = XY(diagram.Vertices);
            Assert.Equal(v.Length, v.Distinct().Count());
            foreach (var vertex in v)
            {
                var nearest = xy.Min(s => D2(s, vertex));
                Assert.True(xy.Distinct().Count(s => D2(s, vertex) == nearest) >= 3);
            }

            foreach (var ray in diagram.Edges.Where(e => e is { Start: not null, End: null }))
            {
                var (o, d) = (v[ray.Start!.Value], XY(ray.Direction));
                var far = (o.X + 1000 * d.X, o.Y + 1000 * d.Y);
                Assert.Equal(D2(far, xy[ray.SiteA]), D2(far, xy[ray.SiteB]));
                Assert.All(xy, t => Assert.True(D2(far, xy[ray.SiteA]) <= D2(far, t)));
            }

            foreach (var cell in diagram.Cells)
            {
                var s = xy[cell.Site];
                foreach (var i in cell.Vertices)
                {
                    Assert.All(xy, t => Assert.True(D2(v[i], s) <= D2(v[i], t)));
                }

                // Rays stay in the cell.
                if (cell.StartRay is not null)
                {
                    foreach (var (i, ray) in new[] { (cell.Vertices[0], XY(cell.StartRay)), (cell.Vertices[^1], XY(cell.EndRay!)) })
                    {
                        var far = (v[i].X + 1000 * ray.X, v[i].Y + 1000 * ray.Y);
                        Assert.All(xy, t => Assert.True(D2(far, s) <= D2(far, t)));
                    }
                }

                if (cell.IsBounded)
                {
                    var polygon = cell.Vertices.Select(i => diagram.Vertices[i]).ToArray();
                    Assert.True(PolygonGeometry.IsSimple(polygon) && PolygonGeometry.SignedArea(polygon) > 0);
                    Assert.Equal(PointLocation.Inside, PolygonGeometry.Locate(polygon, sites[cell.Site]));
                }
            }
        }
    }

    [Fact]
    public void Proximity_AgreesWithBruteForce()
    {
        var random = new Random(31);
        for (int run = 0; run < 150; run++)
        {
            var points = Cloud(random, random.Next(2, 14), random.Next(2, 12));
            var other = Cloud(random, random.Next(1, 10), 9);
            var xy = XY(points);
            var pairs = xy.SelectMany((p, i) => xy.Skip(i + 1).Select(q => D2(p, q))).ToArray();
            Assert.Equal(pairs.Min(), Proximity.ClosestPair(points).SquaredDistance);
            var far = Proximity.Diameter(points);
            Assert.Equal(pairs.Max(), far.SquaredDistance);
            Assert.Equal(far.SquaredDistance, D2(XY(far.First), XY(far.Second)));

            // Width: the smallest over all lines through two points which have all points on one side.
            var widths = new List<Rational>();
            foreach (var a in xy.Distinct())
            {
                foreach (var b in xy.Distinct().Where(b => b != a))
                {
                    if (xy.All(p => Cross(a, b, p) >= 0))
                    {
                        var h = xy.Max(p => Cross(a, b, p));
                        widths.Add(h * h / D2(a, b));
                    }
                }
            }

            Assert.Equal(widths.Count == 0 ? 0 : widths.Min(), Proximity.SquaredWidth(points));

            // Smallest circle: the smallest among all circles on two or three points containing everything.
            var circles = new List<((Rational X, Rational Y) C, Rational R)> { (xy[0], 0) };
            for (int i = 0; i < xy.Length; i++)
            {
                for (int j = i + 1; j < xy.Length; j++)
                {
                    var mid = ((xy[i].X + xy[j].X) / 2, (xy[i].Y + xy[j].Y) / 2);
                    circles.Add((mid, D2(mid, xy[i])));
                    for (int k = j + 1; k < xy.Length; k++)
                    {
                        var o = CircleGeometry.RadicalCenter(new PlaneCircle(points[i], 0), new PlaneCircle(points[j], 0), new PlaneCircle(points[k], 0));
                        if (o is not null)
                        {
                            circles.Add((XY(o), D2(XY(o), xy[i])));
                        }
                    }
                }
            }

            var best = circles.Where(c => xy.All(p => D2(c.C, p) <= c.R)).MinBy(c => c.R);
            var circle = Proximity.SmallestEnclosingCircle(points);
            Assert.Equal(best.R, circle.SquaredRadius);
            Assert.Equal(best.C, XY(circle.Center));

            var sum = Proximity.MinkowskiSum(points, other);
            var direct = ConvexHull.Of(points.SelectMany(p => other.Select(q => P(V(p.X) + V(q.X), V(p.Y) + V(q.Y)))).ToArray());
            Assert.Equal(XY(direct), XY(sum));

            var b2 = XY(other);
            var hausdorff = new[] { xy.Max(p => b2.Min(q => D2(p, q))), b2.Max(p => xy.Min(q => D2(p, q))) }.Max();
            Assert.Equal(hausdorff, Proximity.SquaredHausdorffDistance(points, other));
        }
    }

    [Fact]
    public void Bezier_EvaluationSplittingElevationConversion()
    {
        var curve = new BezierCurve(Poly((0, 0), (1, 2), (3, 2), (4, 0)));
        Assert.Equal((2, new Rational(3, 2)), XY(curve.Evaluate(new Rational(1, 2))));
        var (x, y) = curve.ToPolynomials();
        var (left, right) = curve.Split(new Rational(1, 3));
        var elevated = curve.Elevate(2);
        Assert.Equal(5, elevated.Degree);
        var back = BezierCurve.FromPolynomials(x, y);
        Assert.Equal(XY(curve.ControlPoints), XY(back.ControlPoints));
        for (int k = 0; k <= 6; k++)
        {
            var t = new Rational(k, 6);
            var at = XY(curve.Evaluate(t));
            Assert.Equal(at, (x.Evaluate(t), y.Evaluate(t)));
            Assert.Equal(at, XY(elevated.Evaluate(t)));
            Assert.Equal(XY(curve.Evaluate(t / 3)), XY(left.Evaluate(t)));
            Assert.Equal(XY(curve.Evaluate(new Rational(1, 3) + t * new Rational(2, 3))), XY(right.Evaluate(t)));
            Assert.Equal((x.Derivative().Evaluate(t), y.Derivative().Evaluate(t)), XY(curve.Derivative().Evaluate(t)));
        }
    }

    [Fact]
    public void Bezier_ImplicitEquationVanishesOnTheCurve()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var random = new Random(37);
        var parabola = new BezierCurve(Poly((-1, 1), (0, -1), (1, 1)));   // x = 2t - 1, y = x^2
        var f = parabola.ImplicitEquation(x, y);
        Assert.Equal(0, f.Evaluate(x.Is(3), y.Is(9)));
        Assert.NotEqual(0, f.Evaluate(x.Is(3), y.Is(8)));
        for (int run = 0; run < 25; run++)
        {
            var curve = new BezierCurve(Cloud(random, random.Next(2, 5), 5));
            if (XY(curve.ControlPoints).Distinct().Count() == 1)
            {
                continue;
            }

            var equation = curve.ImplicitEquation(x, y);
            for (int k = -3; k <= 8; k++)
            {
                var p = XY(curve.Evaluate(new Rational(k, 5)));
                Assert.Equal(0, equation.Evaluate(x.Is(p.X), y.Is(p.Y)));
            }
        }

        Assert.Throws<InvalidOperationException>(() => new BezierCurve(Poly((1, 1), (1, 1))).ImplicitEquation(x, y));
    }

    [Fact]
    public void Bezier_LineIntersectionExactOrIsolated()
    {
        // x = 2t, y = 4t(1 - t).
        var arc = new BezierCurve(Poly((0, 0), (1, 2), (2, 0)));
        var tangent = arc.Intersect(new ImplicitLine2D(0, 1, -1)).Single();
        Assert.Equal((new Rational(1, 2), 2), (tangent.Lower, tangent.Multiplicity));
        Assert.Equal((1, 1), XY(tangent.Point!));
        var two = arc.Intersect(new ImplicitLine2D(0, 2, -1));   // 8t(1-t) = 1
        Assert.Equal(2, two.Count);
        foreach (var hit in two)
        {
            var t = hit.Parameter!.Evaluate(EvaluationContext.Empty.WithDigits(30));
            Assert.True(t > hit.Lower - new Rational(1, 1000000) && t < hit.Upper + new Rational(1, 1000000));
            Assert.Equal(new Rational(1, 2), hit.Point!.Y.Evaluate(EvaluationContext.Empty));
        }

        // A root of degree 3: only an interval, never a rounded value.
        var cubic = BezierCurve.FromPolynomials(Polynomial.Of(0, 1), Polynomial.Of(-1, 2, 0, 4));
        var root = cubic.Intersect(new ImplicitLine2D(0, 1, 0)).Single();
        Assert.Null(root.Parameter);
        Assert.Null(root.Point);
        var (_, y) = cubic.ToPolynomials();
        Assert.True(y.Evaluate(root.Lower) < 0 && y.Evaluate(root.Upper) > 0);
        Assert.Empty(arc.Intersect(new ImplicitLine2D(0, 1, -5)));
        Assert.Throws<InvalidOperationException>(() => new BezierCurve(Poly((0, 0), (1, 0))).Intersect(new ImplicitLine2D(0, 1, 0)));
    }

    [Fact]
    public void Bezier_LineIntersectionSeparatesRootsOfDifferentFactors()
    {
        // x = t, y = (25t - 13)(10t^2 - 3): the roots 13/25 = 0.52 and sqrt(3/10) = 0.5477... are closer than 1/10.
        var third = new Rational(1, 3);
        var curve = new BezierCurve([P(0, 39), P(third, 14), P(2 * third, new Rational(-163, 3)), P(1, 84)]);
        var hits = curve.Intersect(new ImplicitLine2D(0, 1, 0), EvaluationContext.Empty.WithDigits(1));
        Assert.Equal(2, hits.Count);
        Assert.Equal((new Rational(13, 25), new Rational(13, 25)), (hits[0].Lower, hits[0].Upper));
        Assert.True(hits[0].Upper < hits[1].Lower);
        Assert.True(10 * hits[1].Lower * hits[1].Lower < 3 && 10 * hits[1].Upper * hits[1].Upper > 3);
    }

    [Fact]
    public void Bezier_LineIntersectionAtBothEnds()
    {
        var arc = new BezierCurve(Poly((0, 0), (1, 2), (2, 0)));
        var hits = arc.Intersect(new ImplicitLine2D(0, 1, 0));
        Assert.Equal([0, 1], hits.Select(h => h.Lower));
        Assert.Equal([(0, 0), (2, 0)], hits.Select(h => XY(h.Point!)));
    }

    [Fact]
    public void Bezier_ImplicitEquationOfRepeatedAndAxisParallelCurves()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");

        // x = y = (2t - 1)^2 runs twice through the segment: the resultant is (x - y)^2.
        var twice = new BezierCurve(Poly((1, 1), (-1, -1), (1, 1))).ImplicitEquation(x, y);
        Assert.Equal(4, twice.Evaluate(x.Is(3), y.Is(1)));
        Assert.Equal(25, twice.Evaluate(x.Is(1), y.Is(6)));

        // A constant coordinate gives the line itself, without the power.
        var vertical = new BezierCurve(Poly((0, 0), (0, 1), (0, 0))).ImplicitEquation(x, y);
        Assert.Equal(3, vertical.Evaluate(x.Is(3), y.Is(5)));
    }

    [Fact]
    public void BSpline_DeBoorInsertionAndBezierPieces()
    {
        var control = Poly((0, 0), (1, 3), (3, 4), (5, 0), (6, 2), (8, 1));
        Rational[] knots = [0, 1, 2, 3, new Rational(7, 2), 5, 5, 7, 8, 9];
        var spline = new BSplineCurve(3, control, knots);
        var inserted = spline.InsertKnot(new Rational(17, 5)).InsertKnot(new Rational(7, 2));
        var pieces = spline.ToBezierPieces();
        Assert.Equal((3, 5), (pieces[0].Start, pieces[^1].End));
        for (int k = 0; k <= 20; k++)
        {
            var t = 3 + new Rational(k, 10);
            var expected = XY(spline.Evaluate(t));
            Assert.Equal(expected, XY(inserted.Evaluate(t)));
            var piece = pieces.First(p => p.Start <= t && t <= p.End);
            Assert.Equal(expected, XY(piece.Curve.Evaluate((t - piece.Start) / (piece.End - piece.Start))));
            Assert.Equal(expected, CoxDeBoor(t));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => spline.Evaluate(2));
        Assert.Throws<ArgumentException>(() => new BSplineCurve(2, control, [0, 0, 0, 0, 1, 2, 3, 3, 3]));
        Assert.Throws<ArgumentException>(() => new BSplineCurve(3, control, [0, 1]));

        // Degree 1 with a double inner knot: a third copy exceeds p + 1 = 2.
        var broken = new BSplineCurve(1, Poly((0, 0), (1, 0), (2, 1), (3, 1)), [0, 0, 1, 1, 2, 2]);
        Assert.Throws<ArgumentException>(() => broken.InsertKnot(1));
        Assert.Throws<ArgumentException>(() => broken.InsertKnot(0));

        // Independent route: the recursion of the basis functions.
        (Rational, Rational) CoxDeBoor(Rational t)
        {
            int last = t == knots[6] ? 4 : -1;
            Rational N(int i, int p)
            {
                if (p == 0)
                {
                    return (last < 0 ? knots[i] <= t && t < knots[i + 1] : i == last) ? 1 : 0;
                }

                Rational sum = 0;
                if (knots[i + p] != knots[i])
                {
                    sum += (t - knots[i]) / (knots[i + p] - knots[i]) * N(i, p - 1);
                }

                if (knots[i + p + 1] != knots[i + 1])
                {
                    sum += (knots[i + p + 1] - t) / (knots[i + p + 1] - knots[i + 1]) * N(i + 1, p - 1);
                }

                return sum;
            }

            Rational x = 0, y = 0;
            for (int i = 0; i < control.Length; i++)
            {
                var n = N(i, 3);
                x += n * V(control[i].X);
                y += n * V(control[i].Y);
            }

            return (x, y);
        }
    }

    [Fact]
    public void Circles_InversionRadicalAxisApollonius()
    {
        var unit = new PlaneCircle(P(0, 0), 4);
        Assert.Equal((2, 0), XY(CircleGeometry.Invert(unit, P(2, 0))));
        Assert.Equal((1, 1), XY(CircleGeometry.Invert(unit, P(2, 2))));
        Assert.Throws<ArgumentException>(() => CircleGeometry.Invert(unit, P(0, 0)));
        Assert.Equal(-3, unit.Power(P(1, 0)));
        Assert.Equal(PointLocation.Boundary, unit.Locate(P(0, -2)));

        // A circle through the centre becomes a line, and that line returns to the circle.
        var through = new PlaneCircle(P(1, 0), 1);
        var line = CircleGeometry.Invert(unit, through).Line!;
        Assert.True(line.Contains(2, 7));
        var circle = CircleGeometry.Invert(unit, line).Circle!;
        Assert.Equal(((1, 0), 1), (XY(circle.Center), circle.SquaredRadius));

        // Images of points of a circle lie on the image circle: (3,0) +- 1.
        var other = new PlaneCircle(P(3, 0), 1);
        var image = CircleGeometry.Invert(unit, other).Circle!;
        Assert.All(Poly((4, 0), (2, 0), (3, 1), (3, -1)), p => Assert.Equal(PointLocation.Boundary, image.Locate(CircleGeometry.Invert(unit, p))));

        var third = new PlaneCircle(P(0, 3), 2);
        var centre = CircleGeometry.RadicalCenter(unit, other, third)!;
        Assert.Equal(unit.Power(centre), other.Power(centre));
        Assert.Equal(unit.Power(centre), third.Power(centre));
        Assert.True(CircleGeometry.RadicalAxis(unit, other)!.Contains(centre.X, 100));
        Assert.Null(CircleGeometry.RadicalAxis(unit, new PlaneCircle(P(0, 0), 1)));
        Assert.Null(CircleGeometry.RadicalCenter(unit, other, new PlaneCircle(P(5, 0), 1)));

        var apollonius = CircleGeometry.Apollonius(P(0, 0), P(3, 0), 4).Circle!;
        Assert.Equal(((4, 0), 4), (XY(apollonius.Center), apollonius.SquaredRadius));
        Assert.Throws<ArgumentOutOfRangeException>(() => CircleGeometry.Apollonius(P(0, 0), P(3, 0), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => CircleGeometry.Apollonius(P(0, 0), P(3, 0), -4));
        Assert.True(CircleGeometry.Apollonius(P(0, 0), P(2, 0), 1).Line!.Contains(1, 9));
        Assert.Equal(2, V(unit.Radius));
    }
}
