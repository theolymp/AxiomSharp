using Point = AxiomSharp.Geometry.Shapes.Point;

namespace AxiomSharp.Geometry;

/// <summary>
/// The convex hull of a finite set of points in space.
/// </summary>
/// <param name="Dimension">$-1$ for no point, $0$ a single point, $1$ a segment, $2$ a planar polygon, $3$ a solid.</param>
/// <param name="Vertices">Indices of the extreme points (first occurrence of repeated points); for dimension $2$ in cyclic order.</param>
/// <param name="Faces">
/// For dimension $3$ the facets as polygons of point indices, counter-clockwise seen from outside, without collinear vertices; for
/// dimension $2$ the single polygon; empty below.
/// </param>
public sealed partial record SpatialHull(int Dimension, IReadOnlyList<int> Vertices, IReadOnlyList<IReadOnlyList<int>> Faces);

/// <summary>
/// Convex hulls with exact orientation tests: every decision is the sign of a rational determinant.
/// </summary>
public static class ConvexHull
{
    /// <summary>
    /// The convex hull of points of the plane: its vertices counter-clockwise, starting at the point with the smallest
    /// $x$ (then $y$), without repeated points and without points inside an edge. No point gives an empty list, a single
    /// (possibly repeated) point gives itself and collinear points give the two end points of the segment.
    /// Andrew's monotone chain, $O(n \log n)$.
    /// </summary>
    /// <exception cref="ArgumentException">A point is not a plane point with rational coordinates.</exception>
    public static IReadOnlyList<Point> Of(IReadOnlyList<Point> points) => Exact2D.To(Exact2D.Hull(Exact2D.From(points, nameof(points))));

    private readonly record struct P3(Rational X, Rational Y, Rational Z) : IComparable<P3>
    {
        public static P3 operator -(P3 a, P3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static P3 Cross(P3 a, P3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public static Rational Dot(P3 a, P3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public bool IsZero => X.IsZero && Y.IsZero && Z.IsZero;

        public int CompareTo(P3 other)
        {
            int c = X.CompareTo(other.X);
            if (c == 0)
            {
                c = Y.CompareTo(other.Y);
            }

            return c != 0 ? c : Z.CompareTo(other.Z);
        }
    }

    /// <summary>A triangle with its outward normal $n$; the plane is $n\cdot x = d$.</summary>
    private readonly record struct Face(int A, int B, int C, P3 N, Rational D);

    /// <summary>
    /// The convex hull of points of space. The points are added one by one: the triangles seen strictly from a new point are
    /// replaced by the cone from the point to their horizon; finally triangles in one plane are merged into one facet.
    /// $O(n \cdot f)$ for $f$ facets, hence $O(n^2)$ in the worst case. Degenerate input is reported by
    /// <see cref="SpatialHull.Dimension"/>.
    /// </summary>
    /// <exception cref="ArgumentException">A point is not a point of space with rational coordinates.</exception>
    public static SpatialHull OfSpace(IReadOnlyList<Point> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        var p = new P3[points.Count];
        for (int i = 0; i < p.Length; i++)
        {
            var q = points[i] ?? throw new ArgumentNullException(nameof(points));
            if (!q.Is3D)
            {
                throw new ArgumentException("Points of space are required.", nameof(points));
            }

            p[i] = new P3(Exact2D.Coordinate(q.X, nameof(points)), Exact2D.Coordinate(q.Y, nameof(points)), Exact2D.Coordinate(q.Z!, nameof(points)));
        }

        var first = new Dictionary<P3, int>();
        for (int i = 0; i < p.Length; i++)
        {
            first.TryAdd(p[i], i);
        }

        var ids = first.Values.ToList();
        if (ids.Count == 0)
        {
            return new SpatialHull(-1, [], []);
        }

        if (ids.Count == 1)
        {
            return new SpatialHull(0, [ids[0]], []);
        }

        int a = ids[0], b = ids[1];
        int c = ids.FirstOrDefault(i => !P3.Cross(p[b] - p[a], p[i] - p[a]).IsZero, -1);
        if (c < 0)
        {
            var ordered = ids.OrderBy(i => p[i]).ToList();
            return new SpatialHull(1, [ordered[0], ordered[^1]], []);
        }

        var normal = P3.Cross(p[b] - p[a], p[c] - p[a]);
        int d = ids.FirstOrDefault(i => !P3.Dot(normal, p[i] - p[a]).IsZero, -1);
        if (d < 0)
        {
            var polygon = FacePolygon(p, ids, normal);
            return new SpatialHull(2, polygon, [polygon]);
        }

        if (P3.Dot(normal, p[d] - p[a]).IsPositive)
        {
            (b, c) = (c, b);
        }

        Face Make(int i, int j, int k)
        {
            var n = P3.Cross(p[j] - p[i], p[k] - p[i]);
            return new Face(i, j, k, n, P3.Dot(n, p[i]));
        }

        var faces = new List<Face> { Make(a, b, c), Make(a, d, b), Make(b, d, c), Make(c, d, a) };
        var horizon = new HashSet<(int, int)>();
        foreach (var i in ids)
        {
            if (i == a || i == b || i == c || i == d)
            {
                continue;
            }

            horizon.Clear();
            var kept = new List<Face>(faces.Count);
            var seen = new List<Face>();
            foreach (var f in faces)
            {
                (P3.Dot(f.N, p[i]) > f.D ? seen : kept).Add(f);
            }

            if (seen.Count == 0)
            {
                continue;
            }

            foreach (var f in seen)
            {
                foreach (var (u, v) in new[] { (f.A, f.B), (f.B, f.C), (f.C, f.A) })
                {
                    // An edge shared by two visible triangles cancels; the others form the horizon.
                    if (!horizon.Remove((v, u)))
                    {
                        horizon.Add((u, v));
                    }
                }
            }

            kept.AddRange(horizon.Select(e => Make(e.Item1, e.Item2, i)));
            faces = kept;
        }

        var planes = new Dictionary<(P3, Rational), HashSet<int>>();
        foreach (var f in faces)
        {
            // The positive factor 1/|first non-zero component| gives equal keys for triangles of one facet.
            var scale = Rational.Abs(!f.N.X.IsZero ? f.N.X : !f.N.Y.IsZero ? f.N.Y : f.N.Z);
            var key = (new P3(f.N.X / scale, f.N.Y / scale, f.N.Z / scale), f.D / scale);
            if (!planes.TryGetValue(key, out var set))
            {
                planes[key] = set = [];
            }

            set.Add(f.A);
            set.Add(f.B);
            set.Add(f.C);
        }

        var facets = planes.Select(entry => (IReadOnlyList<int>)FacePolygon(p, entry.Value, entry.Key.Item1)).ToList();
        var vertices = facets.SelectMany(f => f).Distinct().Order().ToList();
        return new SpatialHull(3, vertices, facets);
    }

    /// <summary>
    /// The convex polygon of coplanar points, counter-clockwise around <paramref name="normal"/>: the coordinate in which the
    /// normal does not vanish is dropped, which maps the plane bijectively onto a coordinate plane.
    /// </summary>
    private static List<int> FacePolygon(P3[] p, IEnumerable<int> ids, P3 normal)
    {
        int axis = !normal.X.IsZero ? 0 : !normal.Y.IsZero ? 1 : 2;
        var sign = axis == 0 ? normal.X : axis == 1 ? normal.Y : normal.Z;
        var index = new Dictionary<P2, int>();
        foreach (var i in ids)
        {
            var q = p[i];
            index.TryAdd(axis == 0 ? new P2(q.Y, q.Z) : axis == 1 ? new P2(q.Z, q.X) : new P2(q.X, q.Y), i);
        }

        var polygon = Exact2D.Hull(index.Keys).Select(v => index[v]).ToList();
        if (sign.IsNegative)
        {
            polygon.Reverse();
        }

        return polygon;
    }
}
