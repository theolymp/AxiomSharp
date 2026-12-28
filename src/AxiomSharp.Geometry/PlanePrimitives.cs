using System.Numerics;
using Point = AxiomSharp.Geometry.Shapes.Point;

namespace AxiomSharp.Geometry;

/// <summary>Rational plane point used by the computational geometry routines; ordered by <c>x</c>, then <c>y</c>.</summary>
internal readonly record struct P2(Rational X, Rational Y) : IComparable<P2>
{
    public int CompareTo(P2 other)
    {
        int c = X.CompareTo(other.X);
        return c != 0 ? c : Y.CompareTo(other.Y);
    }

    public static P2 operator +(P2 a, P2 b) => new(a.X + b.X, a.Y + b.Y);
    public static P2 operator -(P2 a, P2 b) => new(a.X - b.X, a.Y - b.Y);
    public static P2 operator *(Rational k, P2 a) => new(k * a.X, k * a.Y);
    public Rational SquaredNorm => X * X + Y * Y;
}

/// <summary>Exact predicates and conversions between <see cref="Point"/> and rational coordinates.</summary>
internal static class Exact2D
{
    internal static Rational Min(Rational a, Rational b) => a <= b ? a : b;

    internal static Rational Max(Rational a, Rational b) => a >= b ? a : b;

    internal static Rational Dot(P2 a, P2 b) => a.X * b.X + a.Y * b.Y;

    internal static Rational Cross(P2 a, P2 b) => a.X * b.Y - a.Y * b.X;

    /// <summary>Twice the signed area of the triangle $oab$; positive for a left turn.</summary>
    internal static Rational Cross(P2 o, P2 a, P2 b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);

    internal static int Orient(P2 o, P2 a, P2 b) => Math.Sign(Cross(o, a, b).CompareTo(Rational.Zero));

    internal static Rational SquaredDistance(P2 a, P2 b) => (a - b).SquaredNorm;

    /// <summary>Whether <paramref name="p"/> lies on the closed segment <paramref name="a"/><paramref name="b"/>.</summary>
    internal static bool OnSegment(P2 p, P2 a, P2 b)
        => Orient(a, b, p) == 0
           && p.X >= Exact2D.Min(a.X, b.X) && p.X <= Exact2D.Max(a.X, b.X)
           && p.Y >= Exact2D.Min(a.Y, b.Y) && p.Y <= Exact2D.Max(a.Y, b.Y);

    /// <summary>Whether the closed segments $ab$ and $cd$ have a common point.</summary>
    internal static bool SegmentsMeet(P2 a, P2 b, P2 c, P2 d)
    {
        int o1 = Orient(a, b, c), o2 = Orient(a, b, d), o3 = Orient(c, d, a), o4 = Orient(c, d, b);
        if (o1 * o2 < 0 && o3 * o4 < 0)
        {
            return true;
        }

        return (o1 == 0 && OnSegment(c, a, b)) || (o2 == 0 && OnSegment(d, a, b))
            || (o3 == 0 && OnSegment(a, c, d)) || (o4 == 0 && OnSegment(b, c, d));
    }

    internal static Rational Coordinate(Expression e, string parameter)
    {
        ArgumentNullException.ThrowIfNull(e, parameter);
        if (e is ConstantExpression c)
        {
            return c.Value;
        }

        if (ExactTests.IsRational(e, null) && ExactTests.TryValue(e, null, out var v))
        {
            return v;
        }

        throw new ArgumentException($"The coordinate {e} is not a rational number.", parameter);
    }

    internal static P2 From(Point point, string parameter)
    {
        ArgumentNullException.ThrowIfNull(point, parameter);
        if (point.Is3D)
        {
            throw new ArgumentException("A point of the plane is required.", parameter);
        }

        return new P2(Coordinate(point.X, parameter), Coordinate(point.Y, parameter));
    }

    internal static P2[] From(IReadOnlyList<Point> points, string parameter)
    {
        ArgumentNullException.ThrowIfNull(points, parameter);
        var result = new P2[points.Count];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = From(points[i], parameter);
        }

        return result;
    }

    internal static Point To(P2 p) => Point.Create2D(p.X, p.Y);

    internal static Point[] To(IReadOnlyList<P2> points)
    {
        var result = new Point[points.Count];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = To(points[i]);
        }

        return result;
    }

    /// <summary>
    /// Andrew's monotone chain: the vertices of the convex hull counter-clockwise, starting at the smallest point, without
    /// collinear boundary points; one point or the two end points for degenerate input. $O(n \log n)$.
    /// </summary>
    internal static List<P2> Hull(IEnumerable<P2> points)
    {
        var p = points.Distinct().ToArray();
        Array.Sort(p);
        if (p.Length < 3)
        {
            return [.. p];
        }

        var hull = new List<P2>(p.Length + 1);
        for (int pass = 0; pass < 2; pass++)
        {
            int start = hull.Count;
            for (int k = 0; k < p.Length; k++)
            {
                var q = pass == 0 ? p[k] : p[p.Length - 1 - k];
                while (hull.Count >= start + 2 && Orient(hull[^2], hull[^1], q) <= 0)
                {
                    hull.RemoveAt(hull.Count - 1);
                }

                hull.Add(q);
            }

            hull.RemoveAt(hull.Count - 1);
        }

        return hull;
    }

    internal static BigInteger Gcd(BigInteger a, BigInteger b) => BigInteger.GreatestCommonDivisor(a, b);
}
