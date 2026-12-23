#nullable enable

using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Algebra;

/// <summary>
/// The gcd in $\mathbb{Q}[x]$ computed over $\mathbb{Z}$: a modular test settles the common coprime case, otherwise a
/// primitive polynomial remainder sequence runs on integer coefficients (no rational reductions per operation).
/// </summary>
internal static class IntegerGcd
{
    private const long Prime = int.MaxValue;   // 2^31 - 1, so products of residues fit in a long

    /// <summary>The monic gcd of two non-zero polynomials over $\mathbb{Q}$.</summary>
    public static Polynomial<Rational> Monic(Polynomial<Rational> a, Polynomial<Rational> b)
    {
        var u = a.IntegerForm().Coefficients;
        var v = b.IntegerForm().Coefficients;
        if (CoprimeModPrime(u, v))
        {
            return Polynomial.Of(Rational.One);
        }

        u = Primitive([.. u]);
        v = Primitive([.. v]);
        if (u.Length < v.Length)
        {
            (u, v) = (v, u);
        }

        while (v.Length > 1)
        {
            var r = PseudoRemainder(u, v);
            if (r.Length == 0)
            {
                break;
            }

            (u, v) = (v, Primitive(r));
        }

        if (v.Length == 1)
        {
            return Polynomial.Of(Rational.One);
        }

        var monic = new Rational[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            monic[i] = new Rational(v[i], v[^1]);
        }

        return Polynomial.Of(monic);
    }

    // If the prime does not divide either leading coefficient, deg gcd over Q <= deg gcd mod p,
    // so a constant gcd mod p proves that the polynomials are coprime over Q.
    private static bool CoprimeModPrime(BigInteger[] a, BigInteger[] b)
    {
        var u = Reduce(a);
        var v = Reduce(b);
        if (u[^1] == 0 || v[^1] == 0)
        {
            return false;
        }

        if (u.Length < v.Length)
        {
            (u, v) = (v, u);
        }

        int m = u.Length, n = v.Length;
        while (n > 1)
        {
            long inverse = Inverse(v[n - 1]);
            while (m >= n)
            {
                long factor = u[m - 1] * inverse % Prime;
                int shift = m - n;
                for (int i = 0; i < n - 1; i++)
                {
                    u[shift + i] = (u[shift + i] + (Prime - factor) * v[i]) % Prime;
                }

                m--;
                while (m > 0 && u[m - 1] == 0)
                {
                    m--;
                }
            }

            if (m == 0)
            {
                return false;
            }

            (u, v) = (v, u);
            (m, n) = (n, m);
        }

        return true;
    }

    private static long[] Reduce(BigInteger[] a)
    {
        var r = new long[a.Length];
        for (int i = 0; i < a.Length; i++)
        {
            long c = (long)(a[i] % Prime);
            r[i] = c < 0 ? c + Prime : c;
        }

        return r;
    }

    // Fermat: a^(p-2) is the inverse of a modulo the prime p.
    private static long Inverse(long a)
    {
        long result = 1;
        for (long e = Prime - 2; e > 0; e >>= 1)
        {
            if ((e & 1) == 1)
            {
                result = result * a % Prime;
            }

            a = a * a % Prime;
        }

        return result;
    }

    // Divides by the content, in place.
    private static BigInteger[] Primitive(BigInteger[] a)
    {
        var content = BigInteger.Zero;
        foreach (var c in a)
        {
            content = BigInteger.GreatestCommonDivisor(content, c);
            if (content.IsOne)
            {
                return a;
            }
        }

        for (int i = 0; i < a.Length; i++)
        {
            a[i] /= content;
        }

        return a;
    }

    // A non-zero integer multiple of the remainder of u by v (trimmed; empty if v divides u over Q).
    private static BigInteger[] PseudoRemainder(BigInteger[] u, BigInteger[] v)
    {
        var r = (BigInteger[])u.Clone();
        var lead = v[^1];
        int m = r.Length, n = v.Length;
        while (m >= n)
        {
            var g = BigInteger.GreatestCommonDivisor(lead, r[m - 1]);
            var scale = lead / g;
            var factor = r[m - 1] / g;
            int shift = m - n;
            for (int i = 0; i < m - 1; i++)
            {
                r[i] *= scale;
                if (i >= shift)
                {
                    r[i] -= factor * v[i - shift];
                }
            }

            m--;
            while (m > 0 && r[m - 1].IsZero)
            {
                m--;
            }
        }

        return r[..m];
    }
}
