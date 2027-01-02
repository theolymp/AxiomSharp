using System.Numerics;

namespace AxiomSharp.Core.Algebra;

// Integer polynomials are BigInteger arrays, constant term first, without trailing zeros.
internal static partial class IntegerFactorization
{
    private static BigInteger ModP(BigInteger a, BigInteger p)
    {
        var r = a % p;
        return r.Sign < 0 ? r + p : r;
    }

    private static BigInteger IntegerSqrtCeiling(BigInteger n)
    {
        if (n.IsZero)
        {
            return n;
        }
        // Newton's iteration from a power of two above sqrt(n): decreases monotonically to floor(sqrt(n))
        var r = BigInteger.One << (int)((n.GetBitLength() + 1) / 2);
        while (true)
        {
            var next = (r + n / r) >> 1;
            if (next >= r)
            {
                break;
            }

            r = next;
        }
        return r * r == n ? r : r + 1;
    }

    // ---------------------------------------------------------------- integer polynomial helpers

    private static BigInteger[] Trim(BigInteger[] a)
    {
        int n = a.Length;
        while (n > 0 && a[n - 1].IsZero)
        {
            n--;
        }

        return n == a.Length ? a : a[..n];
    }

    private static BigInteger[] Add(BigInteger[] a, BigInteger[] b)
    {
        var r = new BigInteger[Math.Max(a.Length, b.Length)];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = (i < a.Length ? a[i] : 0) + (i < b.Length ? b[i] : 0);
        }

        return Trim(r);
    }

    private static BigInteger[] Sub(BigInteger[] a, BigInteger[] b)
    {
        var r = new BigInteger[Math.Max(a.Length, b.Length)];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = (i < a.Length ? a[i] : 0) - (i < b.Length ? b[i] : 0);
        }

        return Trim(r);
    }

    private static BigInteger[] Scale(BigInteger[] a, BigInteger c) => Trim(a.Select(x => x * c).ToArray());

    private static BigInteger[] Mul(BigInteger[] a, BigInteger[] b)
    {
        if (a.Length == 0 || b.Length == 0)
        {
            return [];
        }

        var r = new BigInteger[a.Length + b.Length - 1];
        MulInto(a, b, r);
        return Trim(r);
    }

    // Adds a*b to r: schoolbook below the Karatsuba threshold, Karatsuba (three half products) above it.
    private static void MulInto(ReadOnlySpan<BigInteger> a, ReadOnlySpan<BigInteger> b, Span<BigInteger> r)
    {
        const int threshold = 24;
        if (a.Length < threshold || b.Length < threshold)
        {
            for (int i = 0; i < a.Length; i++)
            {
                if (!a[i].IsZero)
                {
                    for (int j = 0; j < b.Length; j++)
                    {
                        r[i + j] += a[i] * b[j];
                    }
                }
            }

            return;
        }
        if (a.Length < b.Length) { var t = a; a = b; b = t; }
        int h = (a.Length + 1) / 2;
        if (b.Length <= h)
        {
            for (int s = 0; s < a.Length; s += b.Length)
            {
                MulInto(a.Slice(s, Math.Min(b.Length, a.Length - s)), b, r[s..]);
            }

            return;
        }
        var z0 = new BigInteger[2 * h - 1];
        var z2 = new BigInteger[a.Length + b.Length - 2 * h - 1];
        MulInto(a[..h], b[..h], z0);
        MulInto(a[h..], b[h..], z2);
        var sa = a[..h].ToArray(); for (int i = h; i < a.Length; i++)
        {
            sa[i - h] += a[i];
        }

        var sb = b[..h].ToArray(); for (int i = h; i < b.Length; i++)
        {
            sb[i - h] += b[i];
        }

        var z1 = new BigInteger[2 * h - 1];
        MulInto(sa, sb, z1);
        for (int i = 0; i < z0.Length; i++) { z1[i] -= z0[i]; r[i] += z0[i]; }
        for (int i = 0; i < z2.Length; i++) { z1[i] -= z2[i]; r[2 * h + i] += z2[i]; }
        for (int i = 0; i < z1.Length && h + i < r.Length; i++)
        {
            r[h + i] += z1[i];
        }
    }

    private static BigInteger[] Mod(BigInteger[] a, BigInteger m) => Trim(a.Select(x => ModP(x, m)).ToArray());

    private static BigInteger[] MulMod(BigInteger[] a, BigInteger[] b, BigInteger m) => Mod(Mul(a, b), m);

    private static BigInteger[] Symmetric(BigInteger[] a, BigInteger m)
    {
        var half = m / 2;
        return Trim(a.Select(x => { var r = ModP(x, m); return r > half ? r - m : r; }).ToArray());
    }

    /// <summary>$a / b$ over $\mathbb{Z}$ for a monic $b$, or <c>null</c> if the division leaves a remainder.</summary>
    private static BigInteger[]? DivideExactMonic(BigInteger[] a, BigInteger[] b)
    {
        int db = b.Length - 1;
        if (a.Length - 1 < db)
        {
            return null;
        }

        var r = (BigInteger[])a.Clone();
        var q = new BigInteger[a.Length - db];
        for (int i = a.Length - 1; i >= db; i--)
        {
            var c = r[i];
            q[i - db] = c;
            if (c.IsZero)
            {
                continue;
            }

            for (int j = 0; j <= db; j++)
            {
                r[i - db + j] -= c * b[j];
            }
        }
        for (int i = 0; i < db; i++)
        {
            if (!r[i].IsZero)
            {
                return null;
            }
        }

        return Trim(q);
    }

    internal static string Format(BigInteger[] a)
    {
        var parts = new List<string>();
        for (int i = a.Length - 1; i >= 0; i--)
        {
            if (a[i].IsZero)
            {
                continue;
            }

            string power = i == 0 ? "" : i == 1 ? "x" : $"x^{{{i}}}";
            string coefficient = i > 0 && BigInteger.Abs(a[i]).IsOne ? (a[i].Sign < 0 ? "-" : "") : a[i].ToString();
            parts.Add(parts.Count > 0 && !coefficient.StartsWith('-') ? "+ " + coefficient + power : coefficient + power);
        }
        return parts.Count == 0 ? "0" : string.Join(" ", parts);
    }
}
