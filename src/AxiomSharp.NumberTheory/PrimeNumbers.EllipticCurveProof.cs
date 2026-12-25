using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberTheory;

/// <summary>
/// One link of an elliptic-curve primality proof (Goldwasser–Kilian): on the curve $y^2 = x^3 + Ax + B$ modulo $N$ the
/// point $(X, Y)$ has a multiple $(M/Q)(X, Y)$ that is not the point at infinity and is killed by the prime $Q$, with
/// $Q &gt; (\sqrt[4]{N} + 1)^2$.
/// </summary>
/// <param name="A">The coefficient $A$ of the curve, $0 \le A &lt; N$.</param>
/// <param name="B">The coefficient $B$ of the curve, $0 \le B &lt; N$.</param>
/// <param name="X">The abscissa of the point, $0 \le X &lt; N$.</param>
/// <param name="Y">The ordinate of the point, $0 \le Y &lt; N$.</param>
/// <param name="M">
/// The claimed number of points of the curve modulo $N$; the proof only uses $Q \mid M$. A generator found it as
/// $N + 1 - t$ for a trace $t$.
/// </param>
/// <param name="Q">A prime factor of <paramref name="M"/>, $Q &lt; N$.</param>
/// <param name="Certificate">The certificate that $Q$ is prime (any method, including a further elliptic-curve link).</param>
public sealed record EllipticCurveStep(
    BigInteger A, BigInteger B, BigInteger X, BigInteger Y, BigInteger M, BigInteger Q, PrimalityCertificate Certificate);

public static partial class PrimeNumbers
{
    /// <summary>A point of an elliptic curve modulo $N$ in affine coordinates reduced to $[0, N)$, or the point at infinity.</summary>
    private readonly record struct CurvePoint(BigInteger X, BigInteger Y, bool IsInfinity)
    {
        public static CurvePoint Infinity => new(BigInteger.Zero, BigInteger.Zero, true);
    }

    /// <summary>
    /// The inverse of $a$ modulo $n$ by the extended Euclidean algorithm; <paramref name="gcd"/> is $\gcd(a, n)$ and the
    /// result is meaningful only if it is 1.
    /// </summary>
    internal static BigInteger InverseOrGcd(BigInteger a, BigInteger n, out BigInteger gcd)
    {
        BigInteger r0 = n, r1 = a % n, t0 = BigInteger.Zero, t1 = BigInteger.One;
        if (r1.Sign < 0)
        {
            r1 += n;
        }

        while (!r1.IsZero)
        {
            var q = BigInteger.DivRem(r0, r1, out var r2);
            (r0, r1) = (r1, r2);
            (t0, t1) = (t1, t0 - q * t1);
        }

        gcd = r0;
        return t0.Sign < 0 ? t0 + n : t0;
    }

    /// <summary>
    /// The sum of two points modulo $n$. Returns false when an inversion fails: the gcd of a denominator with $n$ is then a
    /// proper factor, or the two points have the same abscissa without being equal or opposite, so $n$ is composite.
    /// Whenever the sum is the point at infinity here ($x_1 \equiv x_2$ and $y_1 \equiv -y_2$ modulo $n$) it is so modulo
    /// every prime factor of $n$, which is what the proof uses.
    /// </summary>
    private static bool TryAddPoints(CurvePoint p, CurvePoint q, BigInteger a, BigInteger n, out CurvePoint r)
    {
        r = default;
        if (p.IsInfinity)
        {
            r = q;
            return true;
        }

        if (q.IsInfinity)
        {
            r = p;
            return true;
        }

        BigInteger num, den;
        if (p.X == q.X)
        {
            if (((p.Y + q.Y) % n).IsZero)
            {
                r = CurvePoint.Infinity;
                return true;
            }

            if (p.Y != q.Y)
            {
                return false;   // (y1 - y2)(y1 + y2) is 0 modulo n with both factors nonzero: n is composite
            }

            num = 3 * p.X * p.X + a;
            den = 2 * p.Y;
        }
        else
        {
            num = q.Y - p.Y;
            den = q.X - p.X;
        }

        var inv = InverseOrGcd(den, n, out var g);
        if (!g.IsOne)
        {
            return false;
        }

        var lambda = num % n * inv % n;
        var x3 = (lambda * lambda - p.X - q.X) % n;
        if (x3.Sign < 0)
        {
            x3 += n;
        }

        var y3 = (lambda * (p.X - x3) - p.Y) % n;
        if (y3.Sign < 0)
        {
            y3 += n;
        }

        r = new CurvePoint(x3, y3, false);
        return true;
    }

    /// <summary>The multiple $k P$ ($k \ge 1$) by double-and-add; false if some inversion fails (see <see cref="TryAddPoints"/>).</summary>
    private static bool TryMultiplyPoint(BigInteger k, CurvePoint p, BigInteger a, BigInteger n, out CurvePoint r)
    {
        r = CurvePoint.Infinity;
        for (long bit = k.GetBitLength() - 1; bit >= 0; bit--)
        {
            if (!TryAddPoints(r, r, a, n, out r))
            {
                return false;
            }

            if (!((k >> (int)bit) & 1).IsZero && !TryAddPoints(r, p, a, n, out r))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The least $r$ with $r^4 \ge n$.</summary>
    private static BigInteger CeilingFourthRoot(BigInteger n)
    {
        var r = RationalMath.IntegerRoot(n, 4);
        return BigInteger.Pow(r, 4) < n ? r + 1 : r;
    }

    /// <summary>
    /// Checks one link of an elliptic-curve proof for $n$ (everything except the certificate of $Q$): $\gcd(n, 6) = 1$, a
    /// nonsingular curve, a point on it, $Q \mid M$, $Q &lt; n$, $Q &gt; (\lceil n^{1/4} \rceil + 1)^2$, the point
    /// $P' = (M/Q) P$ is not the point at infinity and $Q P'$ is.
    /// </summary>
    internal static bool VerifyCurveStep(BigInteger n, EllipticCurveStep s)
    {
        if (n < 5 || !BigInteger.GreatestCommonDivisor(n, 6).IsOne)
        {
            return false;
        }

        foreach (var c in new[] { s.A, s.B, s.X, s.Y })
        {
            if (c.Sign < 0 || c >= n)
            {
                return false;
            }
        }

        // Nonsingular modulo every prime factor of n: gcd(4A^3 + 27B^2, n) = 1.
        if (!BigInteger.GreatestCommonDivisor((4 * BigInteger.Pow(s.A, 3) + 27 * s.B * s.B) % n, n).IsOne)
        {
            return false;
        }

        if ((s.Y * s.Y - (s.X * s.X * s.X + s.A * s.X + s.B)) % n != 0)
        {
            return false;   // the point is not on the curve
        }

        if (s.Q < 2 || s.Q >= n || s.M < s.Q || !(s.M % s.Q).IsZero)
        {
            return false;
        }

        var r = CeilingFourthRoot(n) + 1;
        if (s.Q <= r * r)
        {
            return false;
        }

        var point = new CurvePoint(s.X, s.Y, false);
        if (!TryMultiplyPoint(s.M / s.Q, point, s.A, n, out var scaled) || scaled.IsInfinity)
        {
            return false;
        }

        return TryMultiplyPoint(s.Q, scaled, s.A, n, out var killed) && killed.IsInfinity;
    }
}
