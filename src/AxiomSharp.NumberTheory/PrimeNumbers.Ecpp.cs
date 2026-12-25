using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberTheory;

public static partial class PrimeNumbers
{
    /// <summary>Largest number of curve constructions of one <see cref="ProveByEllipticCurves"/> call (the search is bounded).</summary>
    private const int EcpTotalAttempts = 600;

    /// <summary>Primes up to this bound are removed from the order of a candidate curve before the rest must be prime.</summary>
    private const int EcppSmoothBound = 1 << 14;

    /// <summary>Candidate discriminants examined per round of the search.</summary>
    private const int EcppChunk = 24;

    /// <summary>A search stops widening the set of discriminants once a prime $q$ with $m / q \ge 2^{b}$ is known; $b$ is this value.</summary>
    private const int EcppTargetBits = 8;

    private readonly record struct EcppCandidate(int D, BigInteger M, BigInteger Q);

    /// <summary>The primes up to <see cref="EcppSmoothBound"/> in groups whose product fits into 62 bits.</summary>
    private static readonly Lazy<(long Product, int[] Primes)[]> EcppPrimeGroups = new(() =>
    {
        var groups = new List<(long, int[])>();
        var current = new List<int>();
        long product = 1;
        foreach (int p in PrimesUpTo(EcppSmoothBound))
        {
            if (product > (1L << 62) / p)
            {
                groups.Add((product, current.ToArray()));
                current.Clear();
                product = 1;
            }

            current.Add(p);
            product *= p;
        }

        groups.Add((product, current.ToArray()));
        return groups.ToArray();
    });

    /// <summary>
    /// The elliptic-curve primality proof (complex multiplication): bounded, deterministic; returns a verified
    /// certificate or <c>null</c> if the search found none.
    /// </summary>
    internal static PrimalityCertificate? ProveByEllipticCurves(BigInteger n)
    {
        if (n < 5 || n.IsEven || !BigInteger.GreatestCommonDivisor(n, 6).IsOne)
        {
            return null;
        }

        var budget = new int[] { EcpTotalAttempts };
        var cert = EcppProve(n, budget);
        if (cert is null || !cert.Verify())
        {
            return null;
        }

        if (Steps.IsRecording)
        {
            var chain = new List<BigInteger>();
            for (var c = cert; c.Method == PrimalityProofMethod.EllipticCurve; c = c.Curve!.Certificate)
            {
                chain.Add(c.Curve!.Q);
            }

            Steps.AddFormula("Elliptic-curve proof: on each curve a point is killed by a prime q > (n^(1/4) + 1)^2",
                $@"{n} \to {string.Join(@" \to ", chain)} \Rightarrow {n} \text{{ is prime}}", rule: "elliptic-curve primality proof");
        }

        return cert;
    }

    private static PrimalityCertificate? EcppProve(BigInteger n, int[] budget)
    {
        if (n < ThirteenBaseLimit)
        {
            return IsPrimeQuiet(n) ? new PrimalityCertificate(n, PrimalityProofMethod.DeterministicMillerRabin, []) : null;
        }

        foreach (var cand in EcppCandidates(n))
        {
            if (--budget[0] < 0)
            {
                return null;
            }

            var step = EcppBuildStep(n, cand);
            if (step is null)
            {
                continue;
            }

            var sub = EcppProve(cand.Q, budget);
            if (sub is not null)
            {
                return new PrimalityCertificate(n, PrimalityProofMethod.EllipticCurve, [])
                {
                    Curve = step with { Certificate = sub },
                };
            }
        }

        return null;
    }

    /// <summary>
    /// Group orders $m = n + 1 - t$ of curves with complex multiplication by small discriminants whose cofactor after the
    /// small primes is a probable prime $q$ above the size bound, best (smallest $q$) first in each batch of discriminants.
    /// </summary>
    private static IEnumerable<EcppCandidate> EcppCandidates(BigInteger n)
    {
        var root = CeilingFourthRoot(n) + 1;
        var bound = root * root;
        var target = n >> EcppTargetBits;
        var pending = new List<EcppCandidate>();
        for (int tier = 0; tier < HilbertClassPolynomials.TierCount; tier++)
        {
            var table = HilbertClassPolynomials.Tier(tier);
            for (int i = 0; i < table.Length; i += EcppChunk)
            {
                for (int j = i; j < Math.Min(table.Length, i + EcppChunk); j++)
                {
                    int d = table[j].D;
                    if (JacobiSymbol(d, n) != 1)
                    {
                        continue;
                    }

                    var sq = SqrtModPrime(Residue(d, n), n);
                    if (sq is null || !TryCornacchia(n, d, sq.Value, out var t, out var v))
                    {
                        continue;
                    }

                    foreach (var trace in EcppTraces(d, t, v))
                    {
                        var m = n + 1 - trace;
                        var q = RemoveSmallPrimes(m);
                        if (q > bound && q < n)
                        {
                            pending.Add(new EcppCandidate(d, m, q));
                        }
                    }
                }

                bool last = i + EcppChunk >= table.Length;
                if (pending.Count == 0 || (!last && !pending.Any(c => c.Q <= target)))
                {
                    continue;
                }

                pending.Sort((x, y) => x.Q.CompareTo(y.Q));
                foreach (var c in pending)
                {
                    if (BigInteger.ModPow(2, c.Q - 1, c.Q).IsOne && IsPrimeQuiet(c.Q))
                    {
                        yield return c;
                    }
                }

                pending.Clear();
            }
        }
    }

    /// <summary>All traces of Frobenius of curves with complex multiplication by the order of discriminant $D$ given $4n = t^2 + |D| v^2$.</summary>
    private static IEnumerable<BigInteger> EcppTraces(int d, BigInteger t, BigInteger v)
    {
        if (d == -3)
        {
            foreach (var x in new[] { t, (t + 3 * v) / 2, (t - 3 * v) / 2 })
            {
                yield return x;
                yield return -x;
            }
        }
        else if (d == -4)
        {
            foreach (var x in new[] { t, 2 * v })
            {
                yield return x;
                yield return -x;
            }
        }
        else
        {
            yield return t;
            yield return -t;
        }
    }

    /// <summary>The part of $m$ left after dividing out all primes up to <see cref="EcppSmoothBound"/>.</summary>
    private static BigInteger RemoveSmallPrimes(BigInteger m)
    {
        foreach (var (product, primes) in EcppPrimeGroups.Value)
        {
            var r = (long)(m % product);
            foreach (int p in primes)
            {
                if (r % p == 0)
                {
                    do { m /= p; } while ((m % p).IsZero);
                }
            }
        }

        return m;
    }

    /// <summary>A solution of $4n = t^2 + |D| v^2$ (Cornacchia's algorithm) from a square root $x_0$ of $D$ modulo $n$.</summary>
    private static bool TryCornacchia(BigInteger n, int d, BigInteger x0, out BigInteger t, out BigInteger v)
    {
        t = v = BigInteger.Zero;
        if (((x0 ^ d) & 1).IsZero == false)
        {
            x0 = n - x0;
        }

        BigInteger a = 2 * n, b = x0, limit = RationalMath.IntegerSqrt(4 * n);
        while (b > limit)
        {
            (a, b) = (b, a % b);
        }

        var rest = 4 * n - b * b;
        var abs = -d;
        if (rest.Sign <= 0 || !(rest % abs).IsZero)
        {
            return false;
        }

        var s2 = rest / abs;
        var s = RationalMath.IntegerSqrt(s2);
        if (s * s != s2)
        {
            return false;
        }

        t = b;
        v = s;
        return true;
    }

    /// <summary>A square root of $a$ modulo the odd prime $p$ (Tonelli–Shanks), or <c>null</c> if there is none.</summary>
    internal static BigInteger? SqrtModPrime(BigInteger a, BigInteger p)
    {
        a = Residue(a, p);
        if (a.IsZero)
        {
            return a;
        }

        if (JacobiSymbol(a, p) != 1)
        {
            return null;
        }

        if ((p & 3) == 3)
        {
            return BigInteger.ModPow(a, (p + 1) / 4, p);
        }

        BigInteger q = p - 1;
        int s = 0;
        while (q.IsEven)
        {
            q >>= 1;
            s++;
        }

        BigInteger z = 2;
        while (JacobiSymbol(z, p) != -1)
        {
            if (++z > 200)
            {
                return null;   // p is not prime (a square, for instance)
            }
        }

        BigInteger c = BigInteger.ModPow(z, q, p), t = BigInteger.ModPow(a, q, p), r = BigInteger.ModPow(a, (q + 1) / 2, p);
        int m = s;
        while (!t.IsOne)
        {
            int i = 0;
            var tt = t;
            while (!tt.IsOne)
            {
                tt = tt * tt % p;
                if (++i >= m)
                {
                    return null;
                }
            }

            var b = c;
            for (int k = 0; k < m - i - 1; k++)
            {
                b = b * b % p;
            }

            r = r * b % p;
            c = b * b % p;
            t = t * c % p;
            m = i;
        }

        return r;
    }

    /// <summary>
    /// A curve modulo $n$ with a point whose multiple by $m/q$ has order $q$: the curve with complex multiplication by the
    /// discriminant of the candidate (or a twist) whose order is $m$.
    /// </summary>
    private static EllipticCurveStep? EcppBuildStep(BigInteger n, EcppCandidate cand)
    {
        var k = cand.M / cand.Q;
        IEnumerable<(BigInteger A, BigInteger B)> curves;
        if (cand.D == -3)
        {
            curves = Enumerable.Range(1, 400).Select(b => ((BigInteger)0, (BigInteger)b));
        }
        else if (cand.D == -4)
        {
            curves = Enumerable.Range(1, 400).Select(a => ((BigInteger)a, (BigInteger)0));
        }
        else
        {
            var poly = HilbertClassPolynomials.Get(cand.D);
            if (poly is null)
            {
                return null;
            }

            var j = FindRootModPrime(poly, n);
            if (j is null || j.Value.IsZero || j.Value == 1728 % n)
            {
                return null;
            }

            var u = Residue(1728 - j.Value, n);
            var a0 = Residue(3 * j.Value * u, n);
            var b0 = Residue(2 * j.Value * u % n * u, n);
            BigInteger z = 2;
            while (JacobiSymbol(z, n) != -1)
            {
                if (++z > 200)
                {
                    return null;
                }
            }

            var z2 = z * z % n;
            curves = [(a0, b0), (a0 * z2 % n, b0 * z2 % n * z % n)];
        }

        foreach (var (a, b) in curves)
        {
            if (!BigInteger.GreatestCommonDivisor((4 * BigInteger.Pow(a, 3) + 27 * b * b) % n, n).IsOne)
            {
                continue;
            }

            for (int x = 1; x < 40; x++)
            {
                var rhs = Residue(BigInteger.Pow(x, 3) + a * x + b, n);
                if (rhs.IsZero || JacobiSymbol(rhs, n) != 1)
                {
                    continue;
                }

                var y = SqrtModPrime(rhs, n);
                if (y is null)
                {
                    return null;
                }

                var point = new CurvePoint(x, y.Value, false);
                if (!TryMultiplyPoint(k, point, a, n, out var scaled))
                {
                    return null;   // an inversion failed: n is composite
                }

                if (scaled.IsInfinity)
                {
                    continue;
                }

                if (!TryMultiplyPoint(cand.Q, scaled, a, n, out var killed))
                {
                    return null;
                }

                if (killed.IsInfinity)
                {
                    return new EllipticCurveStep(a, b, x, y.Value, cand.M, cand.Q, null!);
                }

                break;   // wrong twist: the order is the other candidate
            }
        }

        return null;
    }

    // ---- polynomials over F_n (coefficients ascending) for the roots of class polynomials ----

    private static BigInteger[] PolyTrim(BigInteger[] a)
    {
        int len = a.Length;
        while (len > 0 && a[len - 1].IsZero)
        {
            len--;
        }

        return len == a.Length ? a : a[..len];
    }

    /// <summary>The remainder of $a$ modulo the monic polynomial $m$, coefficients modulo $n$.</summary>
    private static BigInteger[] PolyRem(BigInteger[] a, BigInteger[] m, BigInteger n)
    {
        var r = (BigInteger[])a.Clone();
        for (int i = r.Length - 1; i >= m.Length - 1; i--)
        {
            var c = r[i];
            if (c.IsZero)
            {
                continue;
            }

            for (int j = 0; j < m.Length; j++)
            {
                r[i - m.Length + 1 + j] = Residue(r[i - m.Length + 1 + j] - c * m[j], n);
            }
        }

        return PolyTrim(r[..Math.Min(r.Length, m.Length - 1)]);
    }

    private static BigInteger[] PolyMulMod(BigInteger[] a, BigInteger[] b, BigInteger[] m, BigInteger n)
    {
        if (a.Length == 0 || b.Length == 0)
        {
            return [];
        }

        var r = new BigInteger[a.Length + b.Length - 1];
        for (int i = 0; i < a.Length; i++)
        {
            for (int j = 0; j < b.Length; j++)
            {
                r[i + j] += a[i] * b[j];
            }
        }

        for (int i = 0; i < r.Length; i++)
        {
            r[i] %= n;
        }

        return PolyRem(r, m, n);
    }

    private static BigInteger[] PolyPowMod(BigInteger[] b, BigInteger e, BigInteger[] m, BigInteger n)
    {
        BigInteger[] result = [BigInteger.One];
        for (long bit = e.GetBitLength() - 1; bit >= 0; bit--)
        {
            result = PolyMulMod(result, result, m, n);
            if (!((e >> (int)bit) & 1).IsZero)
            {
                result = PolyMulMod(result, b, m, n);
            }
        }

        return result;
    }

    /// <summary>The monic form of $a$ (coefficients modulo prime $n$), or <c>null</c> if the leading coefficient is not invertible.</summary>
    private static BigInteger[]? PolyMonic(BigInteger[] a, BigInteger n)
    {
        var inv = InverseOrGcd(a[^1], n, out var g);
        if (!g.IsOne)
        {
            return null;
        }

        return a.Select(c => c * inv % n).ToArray();
    }

    private static BigInteger[]? PolyGcd(BigInteger[] a, BigInteger[] b, BigInteger n)
    {
        a = PolyTrim(a);
        b = PolyTrim(b);
        while (b.Length > 0)
        {
            var mb = PolyMonic(b, n);
            if (mb is null)
            {
                return null;
            }

            (a, b) = (mb, PolyRem(a, mb, n));
        }

        return a.Length == 0 ? a : PolyMonic(a, n);
    }

    /// <summary>A root of the polynomial modulo the prime $n$ (equal-degree splitting with a fixed sequence of shifts), or <c>null</c>.</summary>
    private static BigInteger? FindRootModPrime(BigInteger[] poly, BigInteger n)
    {
        var h = PolyMonic(PolyTrim(poly.Select(c => Residue(c, n)).ToArray()), n);
        if (h is null || h.Length < 2)
        {
            return null;
        }

        var g = h;
        if (h.Length > 2)
        {
            // g = gcd(x^n - x, h): the product of the distinct linear factors.
            var xn = PolyPowMod([0, 1], n, h, n);
            var diff = new BigInteger[Math.Max(xn.Length, 2)];
            for (int i = 0; i < xn.Length; i++)
            {
                diff[i] = xn[i];
            }

            diff[1] = Residue(diff[1] - 1, n);
            g = PolyGcd(h, diff, n);
            if (g is null || g.Length < 2)
            {
                return null;
            }

            for (int shift = 0; g.Length > 2 && shift < 200; shift++)
            {
                var w = PolyPowMod([shift, 1], (n - 1) / 2, g, n);
                var wm = w.Length == 0 ? new BigInteger[] { n - 1 } : (BigInteger[])w.Clone();
                wm[0] = Residue(wm[0] - 1, n);
                var d = PolyGcd(g, PolyTrim(wm), n);
                if (d is null)
                {
                    return null;
                }

                if (d.Length > 1 && d.Length < g.Length)
                {
                    g = d;
                }
            }

            if (g.Length != 2)
            {
                return null;
            }
        }

        var root = Residue(-g[0], n);
        // Evaluate h(root) = 0 as a check.
        BigInteger value = 0;
        for (int i = h.Length - 1; i >= 0; i--)
        {
            value = (value * root + h[i]) % n;
        }

        return value.IsZero ? root : null;
    }
}
