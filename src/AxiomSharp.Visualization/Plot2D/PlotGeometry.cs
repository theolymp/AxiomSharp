using System.Numerics;

namespace AxiomSharp.Visualization;

/// <summary>A point of a plot in data coordinates. Plot geometry is inherently floating-point, so it uses <see cref="double"/>.</summary>
public readonly record struct PlotPoint(double X, double Y)
{
    /// <summary><see langword="true"/> when both coordinates are finite numbers.</summary>
    public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y);
}

/// <summary>An axis-parallel rectangle $[x_{\min}, x_{\max}] \times [y_{\min}, y_{\max}]$ in data coordinates.</summary>
public readonly record struct PlotRect(double XMin, double XMax, double YMin, double YMax)
{
    /// <summary><see langword="true"/> when the point lies in the closed rectangle.</summary>
    public bool Contains(PlotPoint p) => p.X >= XMin && p.X <= XMax && p.Y >= YMin && p.Y <= YMax;
}

/// <summary>An open or closed polygonal line (closed when the first and the last point coincide).</summary>
public sealed partial record Polyline(ImmutableArray<PlotPoint> Points)
{
    /// <summary>Number of points.</summary>
    public int Count => Points.Length;

    /// <summary><see langword="true"/> when the line has at least three points and ends where it starts.</summary>
    public bool IsClosed => Points.Length > 2 && Points[0] == Points[^1];
}

/// <summary>Pure geometric helpers of the plotting code (no rendering, no native dependencies).</summary>
public static class PlotGeometry
{
    /// <summary>
    /// Clips the segment $PQ$ to the rectangle with the Liang–Barsky method: the segment is written as
    /// $P + t\,(Q - P)$, $0 \le t \le 1$, and each of the four boundary inequalities narrows the interval of $t$.
    /// Returns <see langword="null"/> when no part of the segment lies inside.
    /// </summary>
    public static (PlotPoint Start, PlotPoint End)? ClipSegment(PlotPoint p, PlotPoint q, PlotRect r)
    {
        double dx = q.X - p.X, dy = q.Y - p.Y;
        double t0 = 0, t1 = 1;
        if (!Narrow(-dx, p.X - r.XMin, ref t0, ref t1) || !Narrow(dx, r.XMax - p.X, ref t0, ref t1) ||
            !Narrow(-dy, p.Y - r.YMin, ref t0, ref t1) || !Narrow(dy, r.YMax - p.Y, ref t0, ref t1))
        {
            return null;
        }

        if (t0 >= t1)
        {
            return null;            // only touches a corner or an edge (or rounding of a near-vertical segment)
        }

        var a = t0 == 0 ? p : At(t0);
        var b = t1 == 1 ? q : At(t1);
        // rounding of t for segments with a huge end point can accept a segment that misses the rectangle: verify
        double tx = 1e-9 * (r.XMax - r.XMin), ty = 1e-9 * (r.YMax - r.YMin);
        if (!Near(a) || !Near(b))
        {
            return null;
        }

        return (Snap(a, r), Snap(b, r));

        bool Near(PlotPoint z) => z.X >= r.XMin - tx && z.X <= r.XMax + tx && z.Y >= r.YMin - ty && z.Y <= r.YMax + ty;

        // interpolate from the nearer end point (avoids cancellation when one end point is huge, e.g. next to a pole)
        PlotPoint At(double t) => t <= 0.5
            ? new PlotPoint(p.X + t * dx, p.Y + t * dy)
            : new PlotPoint(q.X - (1 - t) * dx, q.Y - (1 - t) * dy);
    }

    private static PlotPoint Snap(PlotPoint p, PlotRect r) =>
        new(Math.Clamp(p.X, r.XMin, r.XMax), Math.Clamp(p.Y, r.YMin, r.YMax));

    private static bool Narrow(double pk, double qk, ref double t0, ref double t1)
    {
        if (pk == 0)
        {
            return qk >= 0;          // parallel to this boundary: inside or completely outside
        }

        var t = qk / pk;
        if (pk < 0)
        {
            if (t > t1)
            {
                return false;
            }

            if (t > t0)
            {
                t0 = t;
            }
        }
        else
        {
            if (t < t0)
            {
                return false;
            }

            if (t < t1)
            {
                t1 = t;
            }
        }
        return true;
    }

    /// <summary>
    /// Clips a polyline to the rectangle; every time the line leaves the rectangle a new piece starts, so the result
    /// may consist of several polylines. Non-finite points split the line as well.
    /// </summary>
    public static ImmutableArray<Polyline> Clip(Polyline line, PlotRect r)
    {
        var result = ImmutableArray.CreateBuilder<Polyline>();
        var current = new List<PlotPoint>();
        void Flush()
        {
            if (current.Count > 1)
            {
                result.Add(new Polyline([.. current]));
            }

            current.Clear();
        }

        var pts = line.Points;
        if (pts.Length == 1 && pts[0].IsFinite && r.Contains(pts[0]))
        {
            return [line];
        }

        for (int i = 1; i < pts.Length; i++)
        {
            var p = pts[i - 1];
            var q = pts[i];
            if (!p.IsFinite || !q.IsFinite) { Flush(); continue; }
            var c = ClipSegment(p, q, r);
            if (c is not { } s) { Flush(); continue; }
            if (current.Count == 0 || current[^1] != s.Start)
            {
                Flush();
                current.Add(s.Start);
            }
            current.Add(s.End);
            if (s.End != q)
            {
                Flush();
            }
        }
        Flush();
        return result.ToImmutable();
    }

    /// <summary>
    /// Converts a finite <see cref="double"/> to the <see cref="Rational"/> of exactly the same value
    /// ($m \cdot 2^{e}$ with the integer mantissa $m$), unlike <see cref="Rational.FromDouble(double, double)"/>, which
    /// returns a nearby fraction with small denominator.
    /// </summary>
    public static Rational ExactRational(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentException("Only finite values have a rational value.", nameof(value));
        }

        if (value == 0)
        {
            return Rational.Zero;
        }

        long bits = BitConverter.DoubleToInt64Bits(value);
        bool negative = bits < 0;
        int exponent = (int)((bits >> 52) & 0x7FF);
        long mantissa = bits & 0xFFFFFFFFFFFFFL;
        if (exponent == 0)
        {
            exponent = 1;
        }
        else
        {
            mantissa |= 1L << 52;
        }

        exponent -= 1075;                       // value = mantissa * 2^exponent
        var m = new BigInteger(negative ? -mantissa : mantissa);
        return exponent >= 0
            ? new Rational(m * BigInteger.Pow(2, exponent))
            : new Rational(m, BigInteger.Pow(2, -exponent));
    }
}
