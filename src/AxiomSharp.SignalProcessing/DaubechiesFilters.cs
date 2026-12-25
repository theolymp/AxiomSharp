using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// The Daubechies filters with $N = 1,\dots,4$ vanishing moments from their defining equations.
/// </summary>
/// <remarks>
/// Orthonormality and $N$ vanishing moments mean $h(x) = \sqrt2\,((1+x)/2)^N Q(x)/Q(1)$ with $|Q|^2 = P(y)$,
/// $P(y) = \sum_{k&lt;N}\binom{N-1+k}{k}y^k$ and $y = (2 - x - 1/x)/4$. A zero $y$ of $P$ gives the two zeros $z$, $1/z$ of
/// $z + 1/z = w = 2 - 4y$; $Q(x) = \prod (1 - z x)$ takes those with $|z| &lt; 1$.
/// A real $y &lt; 0$ gives $z = 1 - 2y - 2\sqrt{y^2 - y}$. A complex pair with $y^2 + py + q = 0$ has $|w - 2|\,$$= 4\sqrt q$ and
/// $|w + 2| = 4\sqrt{1+p+q}$; because $|z + 1/z - 2| + |z + 1/z + 2| = 2(r + 1/r)$ for $r = |z|$, this gives
/// $u = r + 1/r = 2(\sqrt q + \sqrt{1+p+q})$ and the real factor $1 - (rS/u)\,x + r^2x^2$ with $S = w_1 + w_2 = 4 + 4p$.
/// $N = 3$ has $p = 1/2$, $q = 1/6$; $N = 4$ has the real zero $y_1$ of $20y^3+10y^2+4y+1$ (Cardano) and the pair
/// $p = 1/2 + y_1$, $q = -1/(20y_1)$.
/// </remarks>
internal static class DaubechiesFilters
{
    public static Rational[] Numeric(WaveletFamily family, int digits)
    {
        int work = digits + 10;
        var root2 = RationalMath.Sqrt(2, work);
        Rational Scaled(Rational v) => v * root2;
        switch (family)
        {
            case WaveletFamily.Haar:
                return [Scaled(Precise.Half), Scaled(Precise.Half)];
            case WaveletFamily.Daubechies4:
                {
                    var r3 = RationalMath.Sqrt(3, work);
                    var s = root2 * new Rational(1, 8);
                    return [(1 + r3) * s, (3 + r3) * s, (3 - r3) * s, (1 - r3) * s];
                }

            case WaveletFamily.Daubechies6:
                {
                    var r10 = RationalMath.Sqrt(10, work);
                    var t = RationalMath.Sqrt(5 + 2 * r10, work);
                    var s = root2 * new Rational(1, 32);
                    return [(1 + r10 + t) * s, (5 + r10 + 3 * t) * s, (10 - 2 * r10 + 2 * t) * s,
                    (10 - 2 * r10 - 2 * t) * s, (5 + r10 - 3 * t) * s, (1 + r10 - t) * s];
                }

            case WaveletFamily.Daubechies8:
                {
                    var a = RationalMath.Sqrt(15, work) * new Rational(7, 1800);
                    var b = new Rational(7, 540);
                    var y = new Rational(-1, 6) + RationalMath.Root(a - b, 3, work) - RationalMath.Root(a + b, 3, work);
                    var p = Precise.Half + y;
                    var q = -1 / (20 * y);
                    var z = 1 - 2 * y - 2 * RationalMath.Sqrt(y * y - y, work);
                    var u = 2 * (RationalMath.Sqrt(q, work) + RationalMath.Sqrt(1 + p + q, work));
                    var r = (u - RationalMath.Sqrt(u * u - 4, work)) / 2;
                    r = RationalMath.Round(r, work);
                    Rational[] factor = [1, -RationalMath.Round(r * (4 + 4 * p) / u, work), RationalMath.Round(r * r, work)];
                    Rational[] quotient = [factor[0], factor[1] - z * factor[0], factor[2] - z * factor[1], -z * factor[2]];
                    var h = quotient;
                    for (int k = 0; k < 4; k++)
                    {
                        // times (1 + x): the zeros at -1 stay exact in rational arithmetic
                        h = [.. Enumerable.Range(0, h.Length + 1).Select(n => (n < h.Length ? h[n] : 0) + (n > 0 ? h[n - 1] : 0))];
                    }

                    // h(1) = sqrt2
                    var scale = root2 / h.Aggregate(Rational.Zero, (sum, v) => sum + v);
                    return [.. h.Select(v => v * scale)];
                }

            default:
                throw new ArgumentOutOfRangeException(nameof(family));
        }
    }

    public static Expression[] Radicals(WaveletFamily family)
    {
        static Expression C(int n, int d = 1) => new ConstantExpression(new Rational(n, d));
        static Expression Sqrt(Expression x) => Expression.Sqrt(x);
        static Expression Cbrt(Expression x) => Expression.Pow(x, C(1, 3));
        var root2 = Sqrt(C(2));
        switch (family)
        {
            case WaveletFamily.Haar:
                return [root2 / C(2), root2 / C(2)];
            case WaveletFamily.Daubechies4:
                {
                    var r3 = Sqrt(C(3));
                    return [.. new[] { C(1) + r3, C(3) + r3, C(3) - r3, C(1) - r3 }.Select(b => root2 * b / C(8))];
                }

            case WaveletFamily.Daubechies6:
                {
                    var r10 = Sqrt(C(10));
                    var t = Sqrt(C(5) + C(2) * r10);
                    return [.. new[]
                {
                    C(1) + r10 + t, C(5) + r10 + C(3) * t, C(10) - C(2) * r10 + C(2) * t,
                    C(10) - C(2) * r10 - C(2) * t, C(5) + r10 - C(3) * t, C(1) + r10 - t,
                }.Select(b => root2 * b / C(32))];
                }

            case WaveletFamily.Daubechies8:
                {
                    var a = C(7, 1800) * Sqrt(C(15));
                    var y = C(-1, 6) + Cbrt(a - C(7, 540)) - Cbrt(a + C(7, 540));
                    var p = C(1, 2) + y;
                    var q = C(-1) / (C(20) * y);
                    var z = C(1) - C(2) * y - C(2) * Sqrt(y * y - y);
                    var u = C(2) * (Sqrt(q) + Sqrt(C(1) + p + q));
                    var r = (u - Sqrt(u * u - C(4))) / C(2);
                    Expression[] factor = [C(1), C(-1) * r * (C(4) + C(4) * p) / u, r * r];
                    Expression[] quotient = [factor[0], factor[1] - z, factor[2] - z * factor[1], C(-1) * z * factor[2]];
                    var h = quotient;
                    for (int k = 0; k < 4; k++)
                    {
                        h = [.. Enumerable.Range(0, h.Length + 1).Select(n => n == 0 ? h[0] : n == h.Length ? h[n - 1] : h[n] + h[n - 1])];
                    }

                    // Q(1) 2^4 = h(1)
                    var total = C(16) * (quotient[0] + quotient[1] + quotient[2] + quotient[3]);
                    return [.. h.Select(v => root2 * v / total)];
                }

            default:
                throw new ArgumentOutOfRangeException(nameof(family));
        }
    }
}
