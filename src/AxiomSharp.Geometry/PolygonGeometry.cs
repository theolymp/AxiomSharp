using System.Numerics;
using Point = AxiomSharp.Geometry.Shapes.Point;

namespace AxiomSharp.Geometry;

/// <summary>Sense of rotation of the boundary of a polygon.</summary>
public enum PolygonOrientation
{
    /// <summary>Negative signed area.</summary>
    Clockwise = -1,

    /// <summary>Signed area zero.</summary>
    Degenerate = 0,

    /// <summary>Positive signed area.</summary>
    CounterClockwise = 1,
}

/// <summary>Position of a point relative to a polygon or circle.</summary>
public enum PointLocation
{
    /// <summary>Outside the closed region.</summary>
    Outside,

    /// <summary>On the boundary.</summary>
    Boundary,

    /// <summary>In the interior.</summary>
    Inside,
}

/// <summary>
/// Second moments of area $I_{xx} = \iint y^2\,dA$, $I_{yy} = \iint x^2\,dA$ and $I_{xy} = \iint xy\,dA$.
/// </summary>
/// <param name="Ixx">Second moment about the $x$ axis.</param>
/// <param name="Iyy">Second moment about the $y$ axis.</param>
/// <param name="Ixy">Product moment.</param>
public sealed record SecondMoments(Rational Ixx, Rational Iyy, Rational Ixy)
{
    /// <summary>Polar moment $I_{xx} + I_{yy}$.</summary>
    public Rational Polar => Ixx + Iyy;
}

/// <summary>
/// Exact geometry of simple polygons given by their vertices in order (either orientation, not closed by repeating the first
/// vertex). Vertices inside an edge (collinear neighbours) are allowed.
/// </summary>
public static class PolygonGeometry
{
    /// <summary>Signed area by the shoelace formula, positive for counter-clockwise order; $0$ for fewer than three vertices. $O(n)$.</summary>
    public static Rational SignedArea(IReadOnlyList<Point> vertices) => Area(Exact2D.From(vertices, nameof(vertices)));

    /// <summary>The sense of rotation, the sign of <see cref="SignedArea"/>. $O(n)$.</summary>
    public static PolygonOrientation Orientation(IReadOnlyList<Point> vertices)
        => (PolygonOrientation)Math.Sign(SignedArea(vertices).CompareTo(Rational.Zero));

    /// <summary>
    /// Whether the boundary is a simple closed curve: at least three distinct vertices, adjacent edges share only their common
    /// vertex and other edges are disjoint. Edges are compared only if their $x$ ranges overlap; $O(n^2)$ in the worst case.
    /// </summary>
    public static bool IsSimple(IReadOnlyList<Point> vertices) => IsSimple(Exact2D.From(vertices, nameof(vertices)));

    /// <summary>
    /// The centroid of the area, $\frac1{6A}\sum (p_i + p_{i+1})\,(p_i \times p_{i+1})$.
    /// </summary>
    /// <exception cref="ArgumentException">The polygon is not simple.</exception>
    public static Point Centroid(IReadOnlyList<Point> vertices) => Exact2D.To(Centroid(Simple(vertices)));

    /// <summary>
    /// Second moments of area about the coordinate axes through the origin, or through the centroid if
    /// <paramref name="centroidal"/> is set (parallel axis theorem).
    /// </summary>
    /// <exception cref="ArgumentException">The polygon is not simple.</exception>
    public static SecondMoments SecondMoments(IReadOnlyList<Point> vertices, bool centroidal = false)
    {
        var p = Simple(vertices);
        Rational xx = 0, yy = 0, xy = 0;
        for (int i = 0; i < p.Length; i++)
        {
            P2 a = p[i], b = p[(i + 1) % p.Length];
            var w = Exact2D.Cross(a, b);
            xx += w * (a.Y * a.Y + a.Y * b.Y + b.Y * b.Y);
            yy += w * (a.X * a.X + a.X * b.X + b.X * b.X);
            xy += w * (a.X * b.Y + 2 * a.X * a.Y + 2 * b.X * b.Y + b.X * a.Y);
        }

        var area = Area(p);
        var sign = area.IsNegative ? Rational.NegativeOne : Rational.One;
        xx = sign * xx / 12;
        yy = sign * yy / 12;
        xy = sign * xy / 24;
        if (centroidal)
        {
            var c = Centroid(p);
            var size = sign * area;
            xx -= size * c.Y * c.Y;
            yy -= size * c.X * c.X;
            xy -= size * c.X * c.Y;
        }

        return new SecondMoments(xx, yy, xy);
    }

    /// <summary>
    /// Inside, on the boundary or outside, by exact crossing counting with the half-open rule. The polygon is assumed to be
    /// simple (otherwise the even-odd rule applies). $O(n)$.
    /// </summary>
    public static PointLocation Locate(IReadOnlyList<Point> vertices, Point point)
    {
        var p = Exact2D.From(vertices, nameof(vertices));
        if (p.Length < 3)
        {
            throw new ArgumentException("A polygon needs at least three vertices.", nameof(vertices));
        }

        return Locate(p, Exact2D.From(point, nameof(point)));
    }

    /// <summary>
    /// The numbers of lattice points inside and on the boundary of a simple polygon with integer vertices: an edge contains
    /// $\gcd(|\Delta x|, |\Delta y|)$ boundary steps and Pick's theorem $A = I + B/2 - 1$ gives the interior points.
    /// </summary>
    /// <exception cref="ArgumentException">The polygon is not simple or a coordinate is not an integer.</exception>
    public static (BigInteger Interior, BigInteger Boundary) LatticePoints(IReadOnlyList<Point> vertices)
    {
        var p = Simple(vertices);
        if (p.Any(v => !v.X.IsInteger || !v.Y.IsInteger))
        {
            throw new ArgumentException("Pick's theorem needs integer coordinates.", nameof(vertices));
        }

        BigInteger boundary = 0;
        for (int i = 0; i < p.Length; i++)
        {
            var d = p[(i + 1) % p.Length] - p[i];
            boundary += Exact2D.Gcd(d.X.Numerator, d.Y.Numerator);
        }

        var interior = Rational.Abs(Area(p)) - new Rational(boundary, 2) + Rational.One;
        return (interior.Numerator, boundary);
    }

    /// <summary>
    /// Ear clipping: $n - 2$ triangles as counter-clockwise index triples which use every vertex, none of them degenerate.
    /// An ear is a strictly convex corner whose closed triangle contains no other vertex; the state of a corner is recomputed
    /// only when a neighbour is removed. $O(n^2)$.
    /// </summary>
    /// <exception cref="ArgumentException">The polygon is not simple.</exception>
    public static IReadOnlyList<(int A, int B, int C)> Triangulate(IReadOnlyList<Point> vertices)
    {
        var p = Simple(vertices);
        int n = p.Length;
        int step = Area(p).IsPositive ? 1 : n - 1;
        var next = new int[n];
        var prev = new int[n];
        for (int i = 0; i < n; i++)
        {
            next[i] = (i + step) % n;
            prev[next[i]] = i;
        }

        bool Convex(int i) => Exact2D.Orient(p[prev[i]], p[i], p[next[i]]) > 0;

        // Only corners that are not strictly convex can lie in the closed triangle of a convex corner.
        var blockers = new HashSet<int>(Enumerable.Range(0, n).Where(i => !Convex(i)));

        bool IsEar(int i)
        {
            if (!Convex(i))
            {
                return false;
            }

            int a = prev[i], c = next[i];
            foreach (var k in blockers)
            {
                if (k != a && k != c && Exact2D.Orient(p[a], p[i], p[k]) >= 0 && Exact2D.Orient(p[i], p[c], p[k]) >= 0
                    && Exact2D.Orient(p[c], p[a], p[k]) >= 0)
                {
                    return false;
                }
            }

            return true;
        }

        var ears = new bool[n];
        for (int i = 0; i < n; i++)
        {
            ears[i] = IsEar(i);
        }

        var result = new List<(int, int, int)>(n - 2);
        var removed = new bool[n];
        int left = n;
        var queue = new Queue<int>(Enumerable.Range(0, n).Where(i => ears[i]));
        while (left > 3)
        {
            int i = queue.Dequeue();
            if (removed[i] || !ears[i])
            {
                continue;
            }

            int a = prev[i], c = next[i];
            result.Add((a, i, c));
            removed[i] = true;
            left--;
            next[a] = c;
            prev[c] = a;
            foreach (var k in new[] { a, c })
            {
                if (Convex(k))
                {
                    blockers.Remove(k);
                }
            }

            foreach (var k in new[] { a, c })
            {
                ears[k] = IsEar(k);
                if (ears[k])
                {
                    queue.Enqueue(k);
                }
            }
        }

        int last = Array.IndexOf(removed, false);
        result.Add((prev[last], last, next[last]));
        return result;
    }

    internal static Rational Area(IReadOnlyList<P2> p)
    {
        Rational twice = 0;
        for (int i = 1; i + 1 < p.Count; i++)
        {
            twice += Exact2D.Cross(p[0], p[i], p[i + 1]);
        }

        return twice / 2;
    }

    private static P2 Centroid(P2[] p)
    {
        Rational x = 0, y = 0, twice = 0;
        for (int i = 0; i < p.Length; i++)
        {
            P2 a = p[i], b = p[(i + 1) % p.Length];
            var w = Exact2D.Cross(a, b);
            twice += w;
            x += w * (a.X + b.X);
            y += w * (a.Y + b.Y);
        }

        return new P2(x / (3 * twice), y / (3 * twice));
    }

    internal static P2[] Simple(IReadOnlyList<Point> vertices, string parameter = "vertices")
    {
        var p = Exact2D.From(vertices, parameter);
        if (!IsSimple(p))
        {
            throw new ArgumentException("The polygon is not simple.", parameter);
        }

        return p;
    }

    private static bool IsSimple(P2[] p)
    {
        int n = p.Length;
        if (n < 3 || p.Distinct().Count() != n)
        {
            return false;
        }

        for (int i = 0; i < n; i++)
        {
            P2 u = p[i], v = p[(i + 1) % n], w = p[(i + 2) % n];
            if (Exact2D.Orient(u, v, w) == 0 && Exact2D.Dot(v - u, w - v).IsNegative)
            {
                return false;
            }
        }

        var lo = new Rational[n];
        var hi = new Rational[n];
        var order = new int[n];
        for (int i = 0; i < n; i++)
        {
            Rational a = p[i].X, b = p[(i + 1) % n].X;
            lo[i] = Exact2D.Min(a, b);
            hi[i] = Exact2D.Max(a, b);
            order[i] = i;
        }

        Array.Sort(order, (i, j) => lo[i].CompareTo(lo[j]));
        for (int s = 0; s < n; s++)
        {
            int i = order[s];
            for (int t = s + 1; t < n && lo[order[t]] <= hi[i]; t++)
            {
                int j = order[t];
                P2 a = p[i], b = p[(i + 1) % n], c = p[j], d = p[(j + 1) % n];
                if ((c.Y < a.Y && c.Y < b.Y && d.Y < a.Y && d.Y < b.Y) || (c.Y > a.Y && c.Y > b.Y && d.Y > a.Y && d.Y > b.Y))
                {
                    continue;
                }

                if ((i + 1) % n != j && (j + 1) % n != i && Exact2D.SegmentsMeet(a, b, c, d))
                {
                    return false;
                }
            }
        }

        return true;
    }

    internal static PointLocation Locate(IReadOnlyList<P2> p, P2 q)
    {
        bool inside = false;
        for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
        {
            P2 a = p[j], b = p[i];
            if (Exact2D.OnSegment(q, a, b))
            {
                return PointLocation.Boundary;
            }

            // Half-open rule: an edge counts if its end points are on different sides of the horizontal line through q.
            if (a.Y > q.Y != b.Y > q.Y && Exact2D.Orient(a, b, q) == (b.Y > a.Y ? 1 : -1))
            {
                inside = !inside;
            }
        }

        return inside ? PointLocation.Inside : PointLocation.Outside;
    }
}
