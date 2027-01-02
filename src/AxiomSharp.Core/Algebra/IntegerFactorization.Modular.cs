using System.Numerics;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Core.Algebra;

// Arithmetic in F_p[x] for odd primes p < 50000: int arrays, constant term first, without trailing zeros.
internal static partial class IntegerFactorization
{
    private static IEnumerable<int> SmallPrimes()
    {
        for (int p = 3; p < 50_000; p += 2)
        {
            bool prime = true;
            for (int d = 3; d * d <= p; d += 2)
            {
                if (p % d == 0)
                {
                    prime = false;
                    break;
                }
            }

            if (prime)
            {
                yield return p;
            }
        }
    }

    private static BigInteger[] Big(int[] a)
    {
        var r = new BigInteger[a.Length];
        for (int i = 0; i < a.Length; i++)
        {
            r[i] = a[i];
        }

        return r;
    }

    private static int[] Reduce(BigInteger[] a, int p)
    {
        var r = new int[a.Length];
        for (int i = 0; i < a.Length; i++)
        {
            int c = (int)(a[i] % p);
            r[i] = c < 0 ? c + p : c;
        }

        return TrimModular(r);
    }

    private static int[] TrimModular(int[] a)
    {
        int n = a.Length;
        while (n > 0 && a[n - 1] == 0)
        {
            n--;
        }

        return n == a.Length ? a : a[..n];
    }

    private static int Inverse(int a, int p)
    {
        int r0 = p, r1 = a, t0 = 0, t1 = 1;
        while (r1 != 0)
        {
            int q = r0 / r1;
            (r0, r1) = (r1, r0 - q * r1);
            (t0, t1) = (t1, t0 - q * t1);
        }

        return t0 < 0 ? t0 + p : t0;
    }

    private static int[] MulP(int[] a, int[] b, int p)
    {
        if (a.Length == 0 || b.Length == 0)
        {
            return [];
        }

        var sum = new long[a.Length + b.Length - 1];
        for (int i = 0; i < a.Length; i++)
        {
            long x = a[i];
            if (x == 0)
            {
                continue;
            }

            for (int j = 0; j < b.Length; j++)
            {
                sum[i + j] += x * b[j];
            }
        }

        var r = new int[sum.Length];
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = (int)(sum[i] % p);
        }

        return TrimModular(r);
    }

    private static int[] SubP(int[] a, int[] b, int p)
    {
        var r = new int[Math.Max(a.Length, b.Length)];
        for (int i = 0; i < r.Length; i++)
        {
            int c = (i < a.Length ? a[i] : 0) - (i < b.Length ? b[i] : 0);
            r[i] = c < 0 ? c + p : c;
        }

        return TrimModular(r);
    }

    // a = q b + r with deg r < deg b
    private static (int[] Quotient, int[] Remainder) DivRemP(int[] a, int[] b, int p)
    {
        int db = b.Length - 1;
        if (a.Length - 1 < db)
        {
            return ([], a);
        }

        var r = (int[])a.Clone();
        var q = new int[a.Length - db];
        long inverse = Inverse(b[db], p);
        for (int i = a.Length - 1; i >= db; i--)
        {
            int c = (int)(r[i] * inverse % p);
            q[i - db] = c;
            if (c == 0)
            {
                continue;
            }

            long minus = p - c;
            for (int j = 0; j <= db; j++)
            {
                r[i - db + j] = (int)((r[i - db + j] + minus * b[j]) % p);
            }
        }

        return (TrimModular(q), TrimModular(r[..db]));
    }

    private static int[] MonicP(int[] a, int p)
    {
        if (a.Length == 0 || a[^1] == 1)
        {
            return a;
        }

        long inverse = Inverse(a[^1], p);
        var r = new int[a.Length];
        for (int i = 0; i < a.Length; i++)
        {
            r[i] = (int)(a[i] * inverse % p);
        }

        return r;
    }

    private static int[] GcdP(int[] a, int[] b, int p)
    {
        while (b.Length > 0)
        {
            (a, b) = (b, DivRemP(a, b, p).Remainder);
        }

        return MonicP(a, p);
    }

    // s a + t b = 1 for coprime a, b
    private static (int[] S, int[] T) BezoutP(int[] a, int[] b, int p)
    {
        int[] r0 = a, r1 = b, s0 = [1], s1 = [], t0 = [], t1 = [1];
        while (r1.Length > 0)
        {
            var (q, r) = DivRemP(r0, r1, p);
            (r0, r1) = (r1, r);
            (s0, s1) = (s1, SubP(s0, MulP(q, s1, p), p));
            (t0, t1) = (t1, SubP(t0, MulP(q, t1, p), p));
        }

        if (r0.Length != 1)
        {
            throw new InvalidOperationException("The modular factors are not coprime.");
        }

        int[] inverse = [Inverse(r0[0], p)];
        return (MulP(s0, inverse, p), MulP(t0, inverse, p));
    }

    private static int[] PowerModP(int[] a, BigInteger exponent, int[] f, int p)
    {
        int[] result = [1];
        for (int bit = (int)exponent.GetBitLength() - 1; bit >= 0; bit--)
        {
            result = DivRemP(MulP(result, result, p), f, p).Remainder;
            if (!(exponent >> bit).IsEven)
            {
                result = DivRemP(MulP(result, a, p), f, p).Remainder;
            }
        }

        return result;
    }

    // the products of all irreducible factors of degree d of F mod p, or null if F mod p is not square-free
    private static List<(int[] Product, int Degree)>? DistinctDegreeFactors(BigInteger[] f, int p)
    {
        var a = Reduce(f, p);
        var derivative = new int[a.Length - 1];
        for (int i = 1; i < a.Length; i++)
        {
            derivative[i - 1] = (int)((long)a[i] * (i % p) % p);
        }

        derivative = TrimModular(derivative);
        if (derivative.Length == 0 || GcdP(a, derivative, p).Length != 1)
        {
            return null;
        }

        var parts = new List<(int[], int)>();
        int[] x = [0, 1];
        var h = x;
        for (int d = 1; 2 * d <= a.Length - 1; d++)
        {
            WorkBudget.Current?.Charge(SearchStage.Factorisation, a.Length);
            h = PowerModP(h, p, a, p);                  // x^(p^d) mod a
            var g = GcdP(a, SubP(h, x, p), p);
            if (g.Length > 1)
            {
                parts.Add((g, d));
                a = DivRemP(a, g, p).Quotient;
                h = DivRemP(h, a, p).Remainder;
            }
        }

        if (a.Length > 1)
        {
            parts.Add((a, a.Length - 1));
        }

        return parts;
    }

    // Cantor-Zassenhaus: gcd(g, r^((p^d - 1) / 2) - 1) splits g for about half of all r; fixed seed, reproducible
    private static List<int[]> EqualDegreeFactors(List<(int[] Product, int Degree)> parts, int p)
    {
        var random = new Random(1729);
        var factors = new List<int[]>();
        var open = new Stack<int[]>();
        foreach (var (product, d) in parts)
        {
            var exponent = (BigInteger.Pow(p, d) - 1) >> 1;
            open.Push(product);
            while (open.Count > 0)
            {
                var g = open.Pop();
                if (g.Length - 1 == d)
                {
                    factors.Add(g);
                    continue;
                }

                for (int attempt = 0; ; attempt++)
                {
                    if (attempt == 200)
                    {
                        throw new InvalidOperationException("Cantor-Zassenhaus did not split the polynomial.");
                    }

                    WorkBudget.Current?.Charge(SearchStage.Factorisation, g.Length);
                    var r = new int[g.Length - 1];
                    for (int i = 0; i < r.Length; i++)
                    {
                        r[i] = random.Next(p);
                    }

                    var split = GcdP(g, SubP(PowerModP(TrimModular(r), exponent, g, p), [1], p), p);
                    if (split.Length > 1 && split.Length < g.Length)
                    {
                        open.Push(split);
                        open.Push(DivRemP(g, split, p).Quotient);
                        break;
                    }
                }
            }
        }

        return factors;
    }
}
