using Point = AxiomSharp.Geometry.Shapes.Point;

namespace AxiomSharp.Geometry;

/// <summary>A circle given by its centre and squared radius, so that rational data stay rational.</summary>
public sealed record PlaneCircle
{
    /// <summary>Creates the circle with the given centre and squared radius $r^2 \ge 0$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The squared radius is negative.</exception>
    public PlaneCircle(Point center, Rational squaredRadius)
    {
        Exact2D.From(center, nameof(center));
        if (squaredRadius.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(squaredRadius), "A squared radius is not negative.");
        }

        Center = center;
        SquaredRadius = squaredRadius;
    }

    /// <summary>The centre.</summary>
    public Point Center { get; }

    /// <summary>$r^2$.</summary>
    public Rational SquaredRadius { get; }

    /// <summary>The radius $\sqrt{r^2}$, exact.</summary>
    public Expression Radius => Expression.Sqrt(Expression.Constant(SquaredRadius)).Simplify();

    /// <summary>The power $|p - c|^2 - r^2$ of a point: negative inside, zero on the circle.</summary>
    public Rational Power(Point point)
        => Exact2D.SquaredDistance(Exact2D.From(point, nameof(point)), Exact2D.From(Center, nameof(Center))) - SquaredRadius;

    /// <summary>Position of a point, the sign of <see cref="Power"/>.</summary>
    public PointLocation Locate(Point point)
    {
        var power = Power(point);
        return power.IsZero ? PointLocation.Boundary : power.IsNegative ? PointLocation.Inside : PointLocation.Outside;
    }
}

/// <summary>A generalised circle: exactly one of the two members is not <c>null</c>.</summary>
/// <param name="Circle">The circle, if the object is one.</param>
/// <param name="Line">The line, if the object is one.</param>
public sealed record CircleOrLine(PlaneCircle? Circle, ImplicitLine2D? Line);

/// <summary>Inversion, radical axes and circles of Apollonius, all with rational arithmetic.</summary>
public static class CircleGeometry
{
    /// <summary>The image $o + \frac{r^2}{|p-o|^2}(p - o)$ of a point under inversion in a circle.</summary>
    /// <exception cref="ArgumentException">The point is the centre (its image is at infinity) or the circle has radius $0$.</exception>
    public static Point Invert(PlaneCircle inversion, Point point)
    {
        var (o, r) = Inversion(inversion);
        var d = Exact2D.From(point, nameof(point)) - o;
        if (d.SquaredNorm.IsZero)
        {
            throw new ArgumentException("The centre of inversion has no image.", nameof(point));
        }

        return Exact2D.To(o + r / d.SquaredNorm * d);
    }

    /// <summary>
    /// The image of a circle: with $k = |c-o|^2 - s$ the power of the centre of inversion, the circle with centre
    /// $o + \frac{r^2}{k}(c-o)$ and squared radius $\frac{r^4 s}{k^2}$, or for $k = 0$ (the circle passes through $o$) the line
    /// $2(c-o)\cdot(x-o) = r^2$.
    /// </summary>
    public static CircleOrLine Invert(PlaneCircle inversion, PlaneCircle circle)
    {
        var (o, r) = Inversion(inversion);
        ArgumentNullException.ThrowIfNull(circle);
        if (circle.SquaredRadius.IsZero)
        {
            throw new ArgumentException("The circle has radius 0; invert its centre as a point.", nameof(circle));
        }

        var d = Exact2D.From(circle.Center, nameof(circle)) - o;
        var k = d.SquaredNorm - circle.SquaredRadius;
        if (k.IsZero)
        {
            return new CircleOrLine(null, Line(2 * d.X, 2 * d.Y, -r - 2 * Exact2D.Dot(d, o)));
        }

        return new CircleOrLine(new PlaneCircle(Exact2D.To(o + r / k * d), r * r * circle.SquaredRadius / (k * k)), null);
    }

    /// <summary>
    /// The image of a line $ax + by + c = 0$ with rational coefficients: the line itself if it passes through the centre of
    /// inversion, otherwise a circle through that centre.
    /// </summary>
    public static CircleOrLine Invert(PlaneCircle inversion, ImplicitLine2D line)
    {
        var (o, r) = Inversion(inversion);
        ArgumentNullException.ThrowIfNull(line);
        var n = new P2(Exact2D.Coordinate(line.A, nameof(line)), Exact2D.Coordinate(line.B, nameof(line)));
        var c = Exact2D.Coordinate(line.C, nameof(line));
        if (n.SquaredNorm.IsZero)
        {
            throw new ArgumentException("Not a line.", nameof(line));
        }

        var h = Exact2D.Dot(n, o) + c;
        if (h.IsZero)
        {
            return new CircleOrLine(null, line);
        }

        var centre = o + -r / (2 * h) * n;
        return new CircleOrLine(new PlaneCircle(Exact2D.To(centre), r * r * n.SquaredNorm / (4 * h * h)), null);
    }

    /// <summary>The line of points with equal power with respect to both circles; <c>null</c> for concentric circles.</summary>
    public static ImplicitLine2D? RadicalAxis(PlaneCircle first, PlaneCircle second)
    {
        var (a, b, c) = Axis(first, second);
        return a.IsZero && b.IsZero ? null : Line(a, b, c);
    }

    /// <summary>The point with equal power with respect to three circles; <c>null</c> if their centres are collinear.</summary>
    public static Point? RadicalCenter(PlaneCircle first, PlaneCircle second, PlaneCircle third)
    {
        var (a, b, c) = Axis(first, second);
        var (d, e, f) = Axis(first, third);
        var det = a * e - b * d;
        return det.IsZero ? null : Exact2D.To(new P2((b * f - c * e) / det, (c * d - a * f) / det));
    }

    /// <summary>
    /// The circle of Apollonius $\{p : |p-a|^2 = \lambda\,|p-b|^2\}$ for the squared distance ratio $\lambda > 0$: centre
    /// $\frac{a - \lambda b}{1 - \lambda}$, squared radius $\frac{\lambda |a-b|^2}{(1-\lambda)^2}$; for $\lambda = 1$ the
    /// perpendicular bisector.
    /// </summary>
    /// <exception cref="ArgumentException">The points coincide or the ratio is not positive.</exception>
    public static CircleOrLine Apollonius(Point a, Point b, Rational squaredRatio)
    {
        P2 p = Exact2D.From(a, nameof(a)), q = Exact2D.From(b, nameof(b));
        if (p == q)
        {
            throw new ArgumentException("The two points must differ.", nameof(b));
        }

        if (!squaredRatio.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(squaredRatio), "The ratio must be positive.");
        }

        var k = Rational.One - squaredRatio;
        if (k.IsZero)
        {
            var d = q - p;
            return new CircleOrLine(null, Line(2 * d.X, 2 * d.Y, p.SquaredNorm - q.SquaredNorm));
        }

        var centre = Rational.One / k * (p - squaredRatio * q);
        return new CircleOrLine(new PlaneCircle(Exact2D.To(centre), squaredRatio * Exact2D.SquaredDistance(p, q) / (k * k)), null);
    }

    internal static ImplicitLine2D Line(Rational a, Rational b, Rational c)
        => new(Expression.Constant(a), Expression.Constant(b), Expression.Constant(c));

    private static (P2 Center, Rational SquaredRadius) Inversion(PlaneCircle circle)
    {
        ArgumentNullException.ThrowIfNull(circle);
        if (circle.SquaredRadius.IsZero)
        {
            throw new ArgumentException("The circle of inversion needs a positive radius.", nameof(circle));
        }

        return (Exact2D.From(circle.Center, nameof(circle)), circle.SquaredRadius);
    }

    private static (Rational A, Rational B, Rational C) Axis(PlaneCircle first, PlaneCircle second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        P2 p = Exact2D.From(first.Center, nameof(first)), q = Exact2D.From(second.Center, nameof(second));
        return (2 * (q.X - p.X), 2 * (q.Y - p.Y), p.SquaredNorm - first.SquaredRadius - q.SquaredNorm + second.SquaredRadius);
    }

    /// <summary>Centre of the circle through three points that are not collinear.</summary>
    internal static P2 Circumcentre(P2 a, P2 b, P2 c)
    {
        P2 u = b - a, v = c - a;
        var twice = 2 * Exact2D.Cross(u, v);
        Rational s = u.SquaredNorm, t = v.SquaredNorm;
        return a + new P2((v.Y * s - u.Y * t) / twice, (u.X * t - v.X * s) / twice);
    }

    /// <summary>Positive iff $d$ lies inside the circle through the counter-clockwise triangle $abc$, zero iff on it.</summary>
    internal static int InCircle(P2 a, P2 b, P2 c, P2 d)
    {
        P2 u = a - d, v = b - d, w = c - d;
        var det = u.SquaredNorm * Exact2D.Cross(v, w) + v.SquaredNorm * Exact2D.Cross(w, u) + w.SquaredNorm * Exact2D.Cross(u, v);
        return det.CompareTo(Rational.Zero);
    }
}
