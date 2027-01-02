using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// Enclosures of $\Gamma$ between its poles. There $\Gamma$ has one sign and $\ln|\Gamma|$ is convex, since its second
/// derivative $\psi'(x) = \sum_{k \ge 0} (x+k)^{-2}$ is positive. So on $[a, b]$ the largest $|\Gamma|$ is at an end, and
/// the smallest is at $a$ if $\psi(a) \ge 0$, at $b$ if $\psi(b) \le 0$, and otherwise not below the tangents of
/// $\ln|\Gamma|$ at the ends. At a point, $x$ is moved to $y = x + N \ge 20$ by $\Gamma(x+1) = x\,\Gamma(x)$; there the
/// Stirling series of $\ln\Gamma$ and $\psi$ envelop the values: the error is smaller than the first omitted term and
/// has its sign.
/// </summary>
internal static class IntervalGamma
{
    // beyond these Gamma leaves the range of double, and the recurrence gets long
    private const double Lowest = -150, Highest = 1e12, Shifted = 20;

    private static Bounds Ratio(int n, int d) => Bounds.Around(new Rational(n, d));

    private static readonly Bounds HalfLogTwoPi = new Bounds(0.5, 0.5)
        * new Bounds(Bounds.LnAt((new Bounds(2, 2) * Bounds.Pi).Lo).Lo, Bounds.LnAt((new Bounds(2, 2) * Bounds.Pi).Hi).Hi);

    /// <summary>
    /// $\Gamma([a,b])$ and $\psi([a,b])$; <c>null</c> where the interval holds a pole $0, -1, -2, \dots$ or is out of range.
    /// </summary>
    public static (Bounds Gamma, Bounds Digamma)? Of(Bounds x)
    {
        var (a, b) = (x.Lo, x.Hi);
        if (!(a >= Lowest && b <= Highest) || Math.Ceiling(a) <= Math.Min(b, 0))
        {
            return null;
        }

        var (la, pa) = At(a);
        var (lb, pb) = a == b ? (la, pa) : At(b);
        double high = Math.Max(Bounds.ExpAt(la.Hi).Hi, Bounds.ExpAt(lb.Hi).Hi);
        double low;
        if (pa.Lo >= 0)
        {
            low = Bounds.ExpAt(la.Lo).Lo;
        }
        else if (pb.Hi <= 0)
        {
            low = Bounds.ExpAt(lb.Lo).Lo;
        }
        else
        {
            var width = new Bounds(b, b) - new Bounds(a, a);
            var fromLeft = la + new Bounds(pa.Lo, pa.Lo) * width;
            var fromRight = lb - new Bounds(pb.Hi, pb.Hi) * width;
            low = Math.Max(0, Bounds.ExpAt(Math.Max(fromLeft.Lo, fromRight.Lo)).Lo);
        }

        var size = new Bounds(Math.Min(low, high), high);
        bool negative = a < 0 && Math.Floor(a) % 2 != 0;
        return (negative ? -size : size, new(pa.Lo, pb.Hi));
    }

    // ln |Gamma(t)| and psi(t)
    private static (Bounds LogSize, Bounds Digamma) At(double t)
    {
        var x = new Bounds(t, t);
        int shift = t >= Shifted ? 0 : (int)Math.Ceiling(Shifted - t);
        var product = Bounds.One;
        var sum = Bounds.Zero;
        for (int k = 0; k < shift; k++)
        {
            var factor = x + new Bounds(k, k);
            product *= factor.Abs();
            sum += factor.Reciprocal()!.Value;
        }

        var y = x + new Bounds(shift, shift);
        var ln = new Bounds(Bounds.LnAt(y.Lo).Lo, Bounds.LnAt(y.Hi).Hi);
        var r = y.Reciprocal()!.Value;
        var r2 = r * r;

        // Bernoulli terms of ln Gamma: 1/(12y) - 1/(360y^3) + 1/(1260y^5) - 1/(1680y^7) + [0, 1/(1188y^9)]
        var tail = r * (Ratio(1, 12) + r2 * (Ratio(-1, 360) + r2 * (Ratio(1, 1260) + r2 * (Ratio(-1, 1680) + r2 * (Ratio(1, 1188) * new Bounds(0, 1))))));
        var log = (y - new Bounds(0.5, 0.5)) * ln - y + HalfLogTwoPi + tail;
        if (shift > 0)
        {
            log -= new Bounds(Bounds.LnAt(product.Lo).Lo, Bounds.LnAt(product.Hi).Hi);
        }

        // psi(y) = ln y - 1/(2y) - 1/(12y^2) + 1/(120y^4) - 1/(252y^6) + 1/(240y^8) - [0, 1/(132y^10)]
        var correction = r2 * (Ratio(-1, 12) + r2 * (Ratio(1, 120) + r2 * (Ratio(-1, 252) + r2 * (Ratio(1, 240) + r2 * (Ratio(-1, 132) * new Bounds(0, 1))))));
        return (log, ln - Ratio(1, 2) * r + correction - sum);
    }
}
