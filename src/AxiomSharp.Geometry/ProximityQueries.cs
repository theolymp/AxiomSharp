using Point = AxiomSharp.Geometry.Shapes.Point;

namespace AxiomSharp.Geometry;

/// <summary>Two points and their squared distance.</summary>
/// <param name="First">First point.</param>
/// <param name="Second">Second point.</param>
/// <param name="SquaredDistance">$|p - q|^2$.</param>
public sealed record PointPair(Point First, Point Second, Rational SquaredDistance);

/// <summary>
/// Extremal questions about finite point sets in the plane. Distances are returned squared, so that every value is rational.
/// </summary>
public static class Proximity
{
    /// <summary>
    /// The smallest circle containing all points (unique), by Welzl's incremental algorithm over a fixed random order;
    /// expected $O(n)$.
    /// </summary>
    /// <exception cref="ArgumentException">There is no point.</exception>
    public static PlaneCircle SmallestEnclosingCircle(IReadOnlyList<Point> points)
    {
        var p = Shuffled(points, nameof(points));
        var centre = p[0];
        Rational r = 0;
        bool Outside(P2 q) => Exact2D.SquaredDistance(q, centre) > r;
        void Diametral(P2 a, P2 b)
        {
            centre = new P2((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            r = Exact2D.SquaredDistance(a, centre);
        }

        for (int i = 1; i < p.Length; i++)
        {
            if (!Outside(p[i]))
            {
                continue;
            }

            Diametral(p[i], p[0]);
            for (int j = 1; j < i; j++)
            {
                if (!Outside(p[j]))
                {
                    continue;
                }

                Diametral(p[i], p[j]);
                for (int k = 0; k < j; k++)
                {
                    if (Outside(p[k]))
                    {
                        // p[k] cannot be on the line through p[i] and p[j]: a circle through both contains it.
                        centre = CircleGeometry.Circumcentre(p[i], p[j], p[k]);
                        r = Exact2D.SquaredDistance(p[i], centre);
                    }
                }
            }
        }

        return new PlaneCircle(Exact2D.To(centre), r);
    }

    /// <summary>A farthest pair of points (the diameter), by rotating calipers on the convex hull; $O(n \log n)$.</summary>
    /// <exception cref="ArgumentException">There is no point.</exception>
    public static PointPair Diameter(IReadOnlyList<Point> points)
    {
        var h = Exact2D.Hull(NotEmpty(points, nameof(points)));
        int n = h.Count;
        P2 first = h[0], second = h[n - 1];
        var best = Exact2D.SquaredDistance(first, second);
        void Try(P2 a, P2 b)
        {
            var d = Exact2D.SquaredDistance(a, b);
            if (d > best)
            {
                (first, second, best) = (a, b, d);
            }
        }

        for (int i = 0, j = 1; n > 2 && i < n; i++)
        {
            P2 a = h[i], b = h[(i + 1) % n];
            while (Exact2D.Cross(a, b, h[(j + 1) % n]) > Exact2D.Cross(a, b, h[j]))
            {
                j = (j + 1) % n;
            }

            Try(a, h[j]);
            Try(b, h[j]);
            Try(a, h[(j + 1) % n]);
            Try(b, h[(j + 1) % n]);
        }

        return new PointPair(Exact2D.To(first), Exact2D.To(second), best);
    }

    /// <summary>
    /// The squared width: the smallest distance between two parallel lines enclosing the points. One of the lines contains a
    /// hull edge; rotating calipers, $O(n \log n)$. It is $0$ for collinear points.
    /// </summary>
    /// <exception cref="ArgumentException">There is no point.</exception>
    public static Rational SquaredWidth(IReadOnlyList<Point> points)
    {
        var h = Exact2D.Hull(NotEmpty(points, nameof(points)));
        int n = h.Count;
        if (n < 3)
        {
            return Rational.Zero;
        }

        Rational? best = null;
        for (int i = 0, j = 1; i < n; i++)
        {
            P2 a = h[i], b = h[(i + 1) % n];
            while (Exact2D.Cross(a, b, h[(j + 1) % n]) > Exact2D.Cross(a, b, h[j]))
            {
                j = (j + 1) % n;
            }

            var area = Exact2D.Cross(a, b, h[j]);
            var width = area * area / Exact2D.SquaredDistance(a, b);
            if (best is null || width < best)
            {
                best = width;
            }
        }

        return best!.Value;
    }

    /// <summary>A closest pair by divide and conquer, $O(n \log^2 n)$; a repeated point gives distance $0$.</summary>
    /// <exception cref="ArgumentException">There are fewer than two points.</exception>
    public static PointPair ClosestPair(IReadOnlyList<Point> points)
    {
        var p = NotEmpty(points, nameof(points));
        if (p.Length < 2)
        {
            throw new ArgumentException("Two points are needed.", nameof(points));
        }

        Array.Sort(p);
        P2 first = p[0], second = p[1];
        var best = Exact2D.SquaredDistance(first, second);
        void Search(int lo, int hi)
        {
            if (hi - lo < 2)
            {
                return;
            }

            int mid = (lo + hi) / 2;
            var x = p[mid].X;
            Search(lo, mid);
            Search(mid, hi);
            var strip = new List<P2>();
            for (int i = lo; i < hi; i++)
            {
                var dx = p[i].X - x;
                if (dx * dx < best)
                {
                    strip.Add(p[i]);
                }
            }

            strip.Sort((a, b) => a.Y.CompareTo(b.Y));
            for (int i = 0; i < strip.Count; i++)
            {
                for (int j = i + 1; j < strip.Count; j++)
                {
                    var dy = strip[j].Y - strip[i].Y;
                    if (dy * dy >= best)
                    {
                        break;
                    }

                    var d = Exact2D.SquaredDistance(strip[i], strip[j]);
                    if (d < best)
                    {
                        (first, second, best) = (strip[i], strip[j], d);
                    }
                }
            }
        }

        Search(0, p.Length);
        return new PointPair(Exact2D.To(first), Exact2D.To(second), best);
    }

    /// <summary>
    /// The Minkowski sum $\{a + b\}$ of the convex hulls of two point sets (for convex polygons: of the polygons), as a convex
    /// hull in the form of <see cref="ConvexHull.Of"/>, by merging the edges by direction; $O(n \log n + m \log m)$.
    /// </summary>
    /// <exception cref="ArgumentException">A set is empty.</exception>
    public static IReadOnlyList<Point> MinkowskiSum(IReadOnlyList<Point> first, IReadOnlyList<Point> second)
    {
        var a = Exact2D.Hull(NotEmpty(first, nameof(first)));
        var b = Exact2D.Hull(NotEmpty(second, nameof(second)));

        // From the smallest vertex, counter-clockwise edge directions increase through (-90, 90] and then (90, 270] degrees.
        static int Half(P2 d) => d.X.IsPositive || (d.X.IsZero && d.Y.IsPositive) ? 0 : 1;
        static List<P2> Edges(List<P2> h) => h.Count < 2 ? [] : h.Select((v, i) => h[(i + 1) % h.Count] - v).ToList();
        List<P2> ea = Edges(a), eb = Edges(b);
        var sum = new List<P2> { a[0] + b[0] };
        for (int i = 0, j = 0; i < ea.Count || j < eb.Count;)
        {
            int order = i == ea.Count ? 1 : j == eb.Count ? -1
                : Half(ea[i]) != Half(eb[j]) ? Half(ea[i]).CompareTo(Half(eb[j])) : -Exact2D.Cross(ea[i], eb[j]).CompareTo(Rational.Zero);
            var step = order < 0 ? ea[i++] : order > 0 ? eb[j++] : ea[i++] + eb[j++];
            sum.Add(sum[^1] + step);
        }

        if (sum.Count > 1)
        {
            sum.RemoveAt(sum.Count - 1);
        }

        return Exact2D.To(sum);
    }

    /// <summary>
    /// The squared Hausdorff distance $\max\bigl(\max_a \min_b |a-b|^2,\ \max_b \min_a |a-b|^2\bigr)$ of two finite point sets.
    /// The inner search stops early in a random order; $O(nm)$ in the worst case.
    /// </summary>
    /// <exception cref="ArgumentException">A set is empty.</exception>
    public static Rational SquaredHausdorffDistance(IReadOnlyList<Point> first, IReadOnlyList<Point> second)
    {
        var a = Shuffled(first, nameof(first));
        var b = Shuffled(second, nameof(second));
        var forward = Directed(a, b, Rational.Zero);
        return Directed(b, a, forward);
    }

    private static Rational Directed(P2[] from, P2[] to, Rational best)
    {
        foreach (var p in from)
        {
            var nearest = Exact2D.SquaredDistance(p, to[0]);
            for (int i = 1; i < to.Length && nearest > best; i++)
            {
                var d = Exact2D.SquaredDistance(p, to[i]);
                if (d < nearest)
                {
                    nearest = d;
                }
            }

            if (nearest > best)
            {
                best = nearest;
            }
        }

        return best;
    }

    private static P2[] NotEmpty(IReadOnlyList<Point> points, string parameter)
    {
        var p = Exact2D.From(points, parameter);
        return p.Length > 0 ? p : throw new ArgumentException("At least one point is needed.", parameter);
    }

    private static P2[] Shuffled(IReadOnlyList<Point> points, string parameter)
    {
        var p = NotEmpty(points, parameter);
        new Random(1).Shuffle(p);
        return p;
    }
}
