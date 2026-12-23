using System.Numerics;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>Word-size prime-field helpers shared by the modular gcd algorithms (primes below $2^{31}$, so products fit a <c>long</c>).</summary>
internal static class ModP
{
    /// <summary>Primes $p \lt 2^{31}$ in decreasing order.</summary>
    public static IEnumerable<long> Primes()
    {
        for (long q = int.MaxValue; q > 3; q -= 2)
        {
            if (IsPrime(q))
            {
                yield return q;
            }
        }
    }

    private static bool IsPrime(long q)
    {
        if (q % 3 == 0)
        {
            return false;
        }

        for (long d = 5; d * d <= q; d += 6)
        {
            if (q % d == 0 || q % (d + 2) == 0)
            {
                return false;
            }
        }

        return true;
    }

    public static long Reduce(BigInteger x, long p) { var r = (long)(x % p); return r < 0 ? r + p : r; }

    /// <summary>$r \bmod p$ for a rational whose denominator is prime to $p$; false otherwise.</summary>
    public static bool TryReduce(Rational r, long p, out long value)
    {
        long d = Reduce(r.Denominator, p);
        value = 0;
        if (d == 0)
        {
            return false;
        }

        value = Reduce(r.Numerator, p) * Inverse(d, p) % p;
        return true;
    }

    public static long Inverse(long a, long p)
    {
        long t = 0, nt = 1, r = p, nr = a % p;
        if (nr < 0)
        {
            nr += p;
        }

        while (nr != 0)
        {
            long q = r / nr;
            (t, nt) = (nt, t - q * nt);
            (r, nr) = (nr, r - q * nr);
        }
        if (r != 1)
        {
            throw new ArithmeticException("Not invertible.");
        }

        return t < 0 ? t + p : t;
    }

    /// <summary>The $x \in [0, mp)$ with $x \equiv r \pmod m$ and $x \equiv a \pmod p$.</summary>
    public static BigInteger Crt(BigInteger r, BigInteger m, long a, long p)
    {
        long rp = Reduce(r, p);
        long t = (a - rp) % p; if (t < 0)
        {
            t += p;
        }

        t = t * Inverse(Reduce(m, p), p) % p;
        return r + m * t;
    }

    /// <summary>The symmetric representative of $x$ modulo $m$ in $(-m/2, m/2]$.</summary>
    public static BigInteger Symmetric(BigInteger x, BigInteger m)
    {
        x %= m; if (x < 0)
        {
            x += m;
        }

        return x > m / 2 ? x - m : x;
    }

    /// <summary>
    /// Rational reconstruction: the fraction $u/v \equiv x \pmod m$ with $|u|, |v| \le \sqrt{m/2}$ (extended Euclid on $(m, x)$),
    /// unique when it exists.
    /// </summary>
    public static bool TryRational(BigInteger x, BigInteger m, out Rational value)
    {
        x %= m; if (x < 0)
        {
            x += m;
        }

        var bound = Sqrt(m / 2);
        BigInteger r0 = m, r1 = x, t0 = 0, t1 = 1;
        while (r1 > bound)
        {
            var q = r0 / r1;
            (r0, r1) = (r1, r0 - q * r1);
            (t0, t1) = (t1, t0 - q * t1);
        }
        value = Rational.Zero;
        if (t1.IsZero || BigInteger.Abs(t1) > bound || BigInteger.GreatestCommonDivisor(r1, t1) != 1)
        {
            return false;
        }

        value = new Rational(r1, t1);
        return true;
    }

    private static BigInteger Sqrt(BigInteger n)
    {
        if (n < 2)
        {
            return n;
        }

        var x = (BigInteger)Math.Sqrt((double)n);
        while (x * x > n)
        {
            x--;
        }

        while ((x + 1) * (x + 1) <= n)
        {
            x++;
        }

        return x;
    }

    // ---- dense univariate polynomials over Z_p (ascending coefficients, no trailing zeros) ----

    public static long[] Trim(long[] a)
    {
        int n = a.Length;
        while (n > 0 && a[n - 1] == 0)
        {
            n--;
        }

        return n == a.Length ? a : a[..n];
    }

    public static long[] Mul(long[] a, long[] b, long p)
    {
        if (a.Length == 0 || b.Length == 0)
        {
            return [];
        }

        var c = new long[a.Length + b.Length - 1];
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] == 0)
            {
                continue;
            }

            for (int j = 0; j < b.Length; j++)
            {
                c[i + j] = (c[i + j] + a[i] * b[j]) % p;
            }
        }
        return Trim(c);
    }

    public static long[] AddScaled(long[] a, long[] b, long s, long p)
    {
        var c = new long[Math.Max(a.Length, b.Length)];
        for (int i = 0; i < c.Length; i++)
        {
            c[i] = ((i < a.Length ? a[i] : 0) + (i < b.Length ? b[i] * s % p : 0)) % p;
        }

        return Trim(c);
    }

    public static (long[] Q, long[] R) DivRem(long[] a, long[] b, long p)
    {
        var r = (long[])a.Clone();
        int db = b.Length - 1;
        if (r.Length - 1 < db)
        {
            return ([], Trim(r));
        }

        var q = new long[r.Length - db];
        long inv = Inverse(b[db], p);
        for (int k = r.Length - 1; k >= db; k--)
        {
            long f = r[k] * inv % p;
            if (f == 0)
            {
                continue;
            }

            q[k - db] = f;
            for (int j = 0; j <= db; j++)
            {
                r[k - db + j] = (r[k - db + j] - f * b[j]) % p; if (r[k - db + j] < 0)
                {
                    r[k - db + j] += p;
                }
            }
        }
        return (Trim(q), Trim(r[..db]));
    }

    public static long[] Monic(long[] a, long p)
    {
        if (a.Length == 0 || a[^1] == 1)
        {
            return a;
        }

        long inv = Inverse(a[^1], p);
        return [.. a.Select(c => c * inv % p)];
    }

    public static long[] Gcd(long[] a, long[] b, long p)
    {
        while (b.Length > 0)
        {
            (a, b) = (b, DivRem(a, b, p).R);
        }

        return Monic(a, p);
    }

    public static long Eval(long[] a, long x, long p)
    {
        long r = 0;
        for (int k = a.Length - 1; k >= 0; k--)
        {
            r = (r * x + a[k]) % p;
        }

        return r;
    }
}

/// <summary>
/// Modular gcd in $K[x]$ for a number field $K = \mathbb{Q}(\theta)$: monic Euclid over $\mathbb{Z}_p[t]/(\bar m)$ for several word
/// primes, Chinese remaindering and rational reconstruction of the coordinates, verified by exact trial division.
/// </summary>
internal static class NumberFieldModularGcd
{
    public static Polynomial<NumberFieldElement>? TryGcd(Polynomial<NumberFieldElement> a, Polynomial<NumberFieldElement> b, int maxPrimes = 400)
    {
        var ring = a.Ring;
        var nf = ((AlgebraicNumberField)ring.CoefficientRing).NumberField;
        int n = nf.Degree;
        int bestDeg = int.MaxValue, primes = 0;
        BigInteger modulus = 1;
        BigInteger[][]? acc = null;
        Polynomial<NumberFieldElement>? previous = null;
        foreach (var p in ModP.Primes())
        {
            if (++primes > maxPrimes)
            {
                return null;
            }

            if (!TryImage(nf.Modulus, p, out var m))
            {
                continue;
            }

            if (!TryImage(a, n, p, out var A) || !TryImage(b, n, p, out var B))
            {
                continue;
            }

            var g = MonicGcd(A, B, m, p);
            if (g is null)
            {
                continue;   // a zero divisor of Z_p[t]/(m) occurred: p is unlucky
            }

            int d = g.Length - 1;
            // Every remainder had an invertible leading coefficient, so (A, B) = (g) and a degree-0 image proves that the
            // resultant of a and b is a unit modulo p, hence non-zero: a and b are coprime over K.
            if (d == 0)
            {
                return ring.One;
            }

            if (d > bestDeg)
            {
                continue;
            }

            if (d < bestDeg)
            {
                bestDeg = d; modulus = p; previous = null;
                acc = [.. g.Select(c => c.Select(v => (BigInteger)v).ToArray())];
                continue;
            }
            for (int i = 0; i <= d; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    acc![i][j] = ModP.Crt(acc[i][j], modulus, g[i][j], p);
                }
            }

            modulus *= p;
            var candidate = Reconstruct(ring, nf, acc!, modulus);
            if (candidate is null)
            {
                continue;
            }

            if (previous is not null && candidate.Equals(previous)
                && ring.DivideWithRemainder(a, candidate).Remainder.IsZero && ring.DivideWithRemainder(b, candidate).Remainder.IsZero)
            {
                return candidate;
            }

            previous = candidate;
        }
        return null;
    }

    private static Polynomial<NumberFieldElement>? Reconstruct(PolynomialRing<NumberFieldElement> ring, NumberField nf, BigInteger[][] acc, BigInteger modulus)
    {
        var coefficients = new NumberFieldElement[acc.Length];
        for (int i = 0; i < acc.Length; i++)
        {
            var c = new Rational[acc[i].Length];
            for (int j = 0; j < c.Length; j++)
            {
                if (!ModP.TryRational(acc[i][j], modulus, out c[j]))
                {
                    return null;
                }
            }

            coefficients[i] = nf.FromPolynomial(c);
        }
        return ring.Create(coefficients);
    }

    private static bool TryImage(IReadOnlyList<Rational> m, long p, out long[] image)
    {
        image = new long[m.Count];
        for (int i = 0; i < m.Count; i++)
        {
            if (!ModP.TryReduce(m[i], p, out image[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryImage(Polynomial<NumberFieldElement> f, int n, long p, out long[][] image)
    {
        image = new long[f.Coefficients.Length][];
        for (int i = 0; i < image.Length; i++)
        {
            var c = f.Coefficients[i].Coefficients;
            var e = new long[n];
            for (int j = 0; j < c.Count && j < n; j++)
            {
                if (!ModP.TryReduce(c[j], p, out e[j]))
                {
                    return false;
                }
            }

            image[i] = e;
        }
        return !IsZero(image[^1]);
    }

    private static bool IsZero(long[] e) => e.All(c => c == 0);

    // Element arithmetic in Z_p[t]/(m), m monic of degree n.
    private static long[] Mul(long[] x, long[] y, long[] m, long p)
    {
        int n = m.Length - 1;
        var prod = ModP.Mul(ModP.Trim((long[])x.Clone()), ModP.Trim((long[])y.Clone()), p);
        var r = ModP.DivRem(prod, m, p).R;
        var e = new long[n];
        Array.Copy(r, e, r.Length);
        return e;
    }

    private static long[]? Inverse(long[] x, long[] m, long p)
    {
        // extended Euclid in Z_p[t]
        long[] r0 = m, r1 = ModP.Trim((long[])x.Clone()), s0 = [], s1 = [1];
        while (r1.Length > 1)
        {
            var (q, r) = ModP.DivRem(r0, r1, p);
            (r0, r1) = (r1, r);
            (s0, s1) = (s1, ModP.AddScaled(s0, ModP.Mul(q, s1, p), p - 1, p));
        }
        if (r1.Length == 0)
        {
            return null;   // gcd of positive degree: x is a zero divisor
        }

        long inv = ModP.Inverse(r1[0], p);
        var e = new long[m.Length - 1];
        for (int i = 0; i < s1.Length; i++)
        {
            e[i] = s1[i] * inv % p;
        }

        return e;
    }

    private static long[][]? MakeMonic(long[][] f, long[] m, long p)
    {
        var inv = Inverse(f[^1], m, p);
        if (inv is null)
        {
            return null;
        }

        return [.. f.Select(c => Mul(c, inv, m, p))];
    }

    private static long[][] Trim(long[][] f)
    {
        int k = f.Length;
        while (k > 0 && IsZero(f[k - 1]))
        {
            k--;
        }

        return k == f.Length ? f : f[..k];
    }

    private static long[][]? MonicGcd(long[][] a, long[][] b, long[] m, long p)
    {
        var x = MakeMonic(a, m, p);
        var y = MakeMonic(b, m, p);
        if (x is null || y is null)
        {
            return null;
        }

        if (x.Length < y.Length)
        {
            (x, y) = (y, x);
        }

        while (y.Length > 0)
        {
            // y is monic; reduce x modulo y
            var r = x.Select(c => (long[])c.Clone()).ToArray();
            int dy = y.Length - 1;
            for (int k = r.Length - 1; k >= dy; k--)
            {
                var f = r[k];
                if (IsZero(f))
                {
                    continue;
                }

                for (int j = 0; j <= dy; j++)
                {
                    var t = Mul(f, y[j], m, p);
                    var target = r[k - dy + j];
                    for (int s = 0; s < target.Length; s++)
                    {
                        target[s] = (target[s] - t[s]) % p; if (target[s] < 0)
                        {
                            target[s] += p;
                        }
                    }
                }
            }
            var rem = Trim(r[..dy]);
            x = y;
            if (rem.Length == 0) { y = []; break; }
            y = MakeMonic(rem, m, p);
            if (y is null)
            {
                return null;
            }
        }
        return x;
    }
}

/// <summary>
/// Brown's dense modular gcd in $\mathbb{Q}[x_1, \dots, x_n]$: images modulo word primes, inside each prime recursive evaluation of
/// the last variable and Newton interpolation, then Chinese remaindering and exact trial division over $\mathbb{Q}$.
/// </summary>
internal static class MultivariateModularGcd
{
    public static MultivariatePolynomial<Rational>? TryGcd(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b, int maxPrimes = 60)
    {
        var ring = a.Ring;
        int nv = ring.Variables.Count;
        var A = ToInteger(a);
        var B = ToInteger(b);
        var lcA = A[LexLead(A.Keys, nv)];
        var lcB = B[LexLead(B.Keys, nv)];
        var gamma = BigInteger.GreatestCommonDivisor(lcA, lcB);
        Monomial? best = null;
        BigInteger modulus = 1;
        Dictionary<Monomial, BigInteger>? acc = null;
        MultivariatePolynomial<Rational>? previous = null;
        int primes = 0;
        foreach (var p in ModP.Primes())
        {
            if (++primes > maxPrimes)
            {
                return null;
            }

            if (lcA % p == 0 || lcB % p == 0)
            {
                continue;
            }

            var g = GcdP(Reduce(A, p), Reduce(B, p), nv - 1, nv, p);
            if (g is null)
            {
                continue;
            }

            var lead = LexLead(g.Keys, nv);
            if (lead.IsOne)
            {
                return ring.One;   // the image of the true gcd divides g, so the gcd is constant
            }

            int cmp = best is null ? -1 : LexCompare(lead, best, nv);
            if (cmp > 0)
            {
                continue;
            }

            long gp = ModP.Reduce(gamma, p);
            if (cmp < 0)
            {
                best = lead; modulus = p; previous = null;
                acc = g.ToDictionary(t => t.Key, t => (BigInteger)(t.Value * gp % p));
                continue;
            }
            var next = new Dictionary<Monomial, BigInteger>();
            foreach (var m in acc!.Keys.Union(g.Keys))
            {
                next[m] = ModP.Crt(acc.GetValueOrDefault(m), modulus, g.GetValueOrDefault(m) * gp % p, p);
            }

            acc = next;
            modulus *= p;
            var candidate = PrimitiveOverZ(ring, acc, modulus);
            if (previous is not null && candidate.Equals(previous) && Divides(candidate, a) && Divides(candidate, b))
            {
                return candidate.MakeMonic();
            }

            previous = candidate;
        }
        return null;
    }

    private static bool Divides(MultivariatePolynomial<Rational> d, MultivariatePolynomial<Rational> f)
    {
        for (int i = 0; i < f.Ring.Variables.Count; i++)
        {
            if (d.DegreeIn(i) > f.DegreeIn(i))
            {
                return false;
            }
        }

        return Groebner.Divide(f, [d]).Remainder.IsZero;
    }

    private static MultivariatePolynomial<Rational> PrimitiveOverZ(MultivariatePolynomialRing<Rational> ring, Dictionary<Monomial, BigInteger> acc, BigInteger modulus)
    {
        var terms = acc.Select(t => (t.Key, ModP.Symmetric(t.Value, modulus))).Where(t => !t.Item2.IsZero).ToList();
        var g = terms.Aggregate(BigInteger.Zero, (s, t) => BigInteger.GreatestCommonDivisor(s, t.Item2));
        return ring.Create(terms.Select(t => (t.Key, new Rational(t.Item2 / g))));
    }

    private static Dictionary<Monomial, BigInteger> ToInteger(MultivariatePolynomial<Rational> f)
    {
        var l = f.Terms.Aggregate(BigInteger.One, (s, t) => s / BigInteger.GreatestCommonDivisor(s, t.Coefficient.Denominator) * t.Coefficient.Denominator);
        var r = f.Terms.ToDictionary(t => t.Monomial, t => t.Coefficient.Numerator * (l / t.Coefficient.Denominator));
        var g = r.Values.Aggregate(BigInteger.Zero, BigInteger.GreatestCommonDivisor);
        foreach (var k in r.Keys.ToList())
        {
            r[k] /= g;
        }

        return r;
    }

    private static Dictionary<Monomial, long> Reduce(Dictionary<Monomial, BigInteger> f, long p)
    {
        var r = new Dictionary<Monomial, long>();
        foreach (var (m, c) in f)
        {
            var v = ModP.Reduce(c, p); if (v != 0)
            {
                r[m] = v;
            }
        }
        return r;
    }

    /// <summary>Lexicographic comparison of the exponents of the first <paramref name="k"/> variables.</summary>
    private static int LexCompare(Monomial x, Monomial y, int k)
    {
        for (int i = 0; i < k; i++)
        {
            if (x[i] != y[i])
            {
                return x[i].CompareTo(y[i]);
            }
        }

        return 0;
    }

    private static Monomial LexLead(IEnumerable<Monomial> monomials, int k)
    {
        Monomial? best = null;
        foreach (var m in monomials)
        {
            if (best is null || LexCompare(m, best, k) > 0)
            {
                best = m;
            }
        }

        return best!;
    }

    private static Monomial WithExponent(Monomial m, int v, int e)
    {
        var x = (int[])m.Exponents.Clone();
        x[v] = e;
        return new Monomial(x);
    }

    // Groups f in Z_p[x_0..x_k] by the exponents of x_0..x_{k-1}: coefficient polynomials in x_k.
    private static Dictionary<Monomial, long[]> Group(Dictionary<Monomial, long> f, int k)
    {
        var parts = new Dictionary<Monomial, long[]>();
        foreach (var (m, c) in f)
        {
            var key = WithExponent(m, k, 0);
            if (!parts.TryGetValue(key, out var u) || u.Length <= m[k])
            {
                var w = new long[Math.Max(m[k] + 1, u?.Length ?? 0)];
                u?.CopyTo(w, 0);
                parts[key] = u = w;
            }
            u[m[k]] = c;
        }
        return parts;
    }

    private static Dictionary<Monomial, long> Ungroup(Dictionary<Monomial, long[]> parts, int k)
    {
        var r = new Dictionary<Monomial, long>();
        foreach (var (key, u) in parts)
        {
            for (int e = 0; e < u.Length; e++)
            {
                if (u[e] != 0)
                {
                    r[WithExponent(key, k, e)] = u[e];
                }
            }
        }

        return r;
    }

    private static Dictionary<Monomial, long> MonicLex(Dictionary<Monomial, long> f, int k, long p)
    {
        if (f.Count == 0)
        {
            return f;
        }

        long inv = ModP.Inverse(f[LexLead(f.Keys, k + 1)], p);
        return f.ToDictionary(t => t.Key, t => t.Value * inv % p);
    }

    /// <summary>Monic (lex in $x_0, \dots, x_k$) gcd in $\mathbb{Z}_p[x_0, \dots, x_k]$; null if no lucky evaluation point was found.</summary>
    private static Dictionary<Monomial, long>? GcdP(Dictionary<Monomial, long> a, Dictionary<Monomial, long> b, int k, int nv, long p)
    {
        if (a.Count == 0)
        {
            return MonicLex(b, k, p);
        }

        if (b.Count == 0)
        {
            return MonicLex(a, k, p);
        }

        if (k == 0)
        {
            var g = ModP.Gcd(ToDense(a), ToDense(b), p);
            var r = new Dictionary<Monomial, long>();
            var e = new int[nv];
            for (int i = 0; i < g.Length; i++)
            {
                if (g[i] != 0) { e[0] = i; r[new Monomial(e)] = g[i]; }
            }

            return r;
        }
        var ga = Group(a, k);
        var gb = Group(b, k);
        var ca = ga.Values.Aggregate(Array.Empty<long>(), (s, u) => ModP.Gcd(s, u, p));
        var cb = gb.Values.Aggregate(Array.Empty<long>(), (s, u) => ModP.Gcd(s, u, p));
        var content = ModP.Gcd(ca, cb, p);
        foreach (var key in ga.Keys.ToList())
        {
            ga[key] = ModP.DivRem(ga[key], ca, p).Q;
        }

        foreach (var key in gb.Keys.ToList())
        {
            gb[key] = ModP.DivRem(gb[key], cb, p).Q;
        }

        var lca = ga[LexLead(ga.Keys, k)];
        var lcb = gb[LexLead(gb.Keys, k)];
        var gamma = ModP.Gcd(lca, lcb, p);
        int bound = gamma.Length - 1 + Math.Min(ga.Values.Max(u => u.Length), gb.Values.Max(u => u.Length)) - 1;
        var pa = Ungroup(ga, k);
        var pb = Ungroup(gb, k);
        Monomial? best = null;
        List<Monomial>? skeleton = null;
        var random = new Random(17);
        Dictionary<Monomial, long[]>? h = null;
        long[] nodes = [1];   // prod (x_k - beta) over the interpolation points
        int count = 0;
        for (long alpha = 0; alpha < p && alpha < 4L * bound + 64; alpha++)
        {
            if (ModP.Eval(lca, alpha, p) == 0 || ModP.Eval(lcb, alpha, p) == 0)
            {
                continue;
            }

            var (ea, eb) = (Evaluate(pa, k, alpha, p), Evaluate(pb, k, alpha, p));
            // after the first image only its coefficients are unknown (Zippel); the dense recursion is the fallback
            var image = (skeleton is not null && k >= 2 ? SparseImage(ea, eb, skeleton, best!, k, p, random) : null) ?? GcdP(ea, eb, k - 1, nv, p);
            if (image is null)
            {
                return null;
            }

            var lead = LexLead(image.Keys, k);
            if (lead.IsOne)
            {
                return Ungroup(new() { [Monomial.One(nv)] = content }, k);
            }

            int cmp = best is null ? -1 : LexCompare(lead, best, k);
            if (cmp > 0)
            {
                continue;
            }

            if (cmp < 0) { best = lead; skeleton = [.. image.Keys]; h = []; nodes = [1]; count = 0; }
            long scale = ModP.Eval(gamma, alpha, p);
            // Newton step: h += (scale * image - h(alpha)) * nodes / nodes(alpha)
            long inv = ModP.Inverse(ModP.Eval(nodes, alpha, p), p);
            foreach (var key in h!.Keys.Union(image.Keys).ToList())
            {
                long target = image.GetValueOrDefault(key) * scale % p;
                var u = h.GetValueOrDefault(key) ?? [];
                long diff = (target - ModP.Eval(u, alpha, p)) % p;
                if (diff < 0)
                {
                    diff += p;
                }

                if (diff != 0)
                {
                    h[key] = ModP.AddScaled(u, nodes, diff * inv % p, p);
                }
            }
            nodes = ModP.Mul(nodes, [p - alpha % p, 1], p);
            if (++count <= bound)
            {
                continue;
            }
            // Enough points: primitive part in x_k, times the content; accept only if it divides both inputs.
            var parts = h.Where(t => t.Value.Length > 0).ToDictionary(t => t.Key, t => t.Value);
            var ch = parts.Values.Aggregate(Array.Empty<long>(), (s, u) => ModP.Gcd(s, u, p));
            var result = new Dictionary<Monomial, long[]>();
            foreach (var (key, u) in parts)
            {
                result[key] = ModP.Mul(ModP.DivRem(u, ch, p).Q, content, p);
            }

            var candidate = MonicLex(Ungroup(result, k), k, p);
            if (DividesP(candidate, a, k, p) && DividesP(candidate, b, k, p))
            {
                return candidate;
            }
            // all points so far were unlucky in the same way: keep collecting, a smaller degree resets
        }
        return null;
    }

    /// <summary>
    /// The gcd of $a, b \in \mathbb{Z}_p[x_0, \dots, x_{k-1}]$ when its monomials are those of <paramref name="skeleton"/> (Zippel's sparse
    /// interpolation): at random points $\beta_j$ for $x_1, \dots, x_{k-1}$ the monic univariate gcd $g_j(x_0)$ equals the wanted
    /// $g(x_0, \beta_j)$ up to a factor $\lambda_j$, so $\sum_m c_m\, m(\beta_j) = \lambda_j\, g_j$ is linear in the coefficients $c_m$
    /// (with $c_{\text{lead}} = 1$) and the $\lambda_j$. The solution is accepted only when it divides $a$ and $b$; otherwise <c>null</c>.
    /// </summary>
    private static Dictionary<Monomial, long>? SparseImage(Dictionary<Monomial, long> a, Dictionary<Monomial, long> b, List<Monomial> skeleton,
        Monomial lead, int k, long p, Random random)
    {
        if (a.Count == 0 || b.Count == 0 || skeleton.Count > 400)
        {
            return null;
        }

        int degree = skeleton.Max(m => m[0]);
        if (degree == 0)
        {
            return null;
        }

        var unknowns = skeleton.Where(m => !m.Equals(lead)).ToList();
        int points = (unknowns.Count + 1) / degree + 2;
        int columns = unknowns.Count + points;
        var rows = new List<long[]>();
        long Value(Monomial m, long[] beta)
        {
            long v = 1;
            for (int i = 1; i < k; i++)
            {
                for (int e = 0; e < m[i]; e++)
                {
                    v = v * beta[i] % p;
                }
            }

            return v;
        }
        long[] Univariate(Dictionary<Monomial, long> f, long[] beta)
        {
            var u = new long[f.Keys.Max(m => m[0]) + 1];
            foreach (var (m, c) in f)
            {
                u[m[0]] = (u[m[0]] + c * Value(m, beta)) % p;
            }

            return ModP.Trim(u);
        }
        for (int j = 0; j < points; j++)
        {
            var beta = new long[k];
            for (int i = 1; i < k; i++)
            {
                beta[i] = random.NextInt64(1, p);
            }

            var g = ModP.Gcd(Univariate(a, beta), Univariate(b, beta), p);
            if (g.Length - 1 != degree)
            {
                return null;                  // an unlucky point or a wrong skeleton
            }

            for (int d = 0; d <= degree; d++)
            {
                var row = new long[columns + 1];
                for (int i = 0; i < unknowns.Count; i++)
                {
                    if (unknowns[i][0] == d)
                    {
                        row[i] = Value(unknowns[i], beta);
                    }
                }

                row[unknowns.Count + j] = (p - g[d]) % p;
                if (lead[0] == d)
                {
                    row[columns] = (p - Value(lead, beta)) % p;
                }

                rows.Add(row);
            }
        }
        var solution = Solve(rows, columns, p);
        if (solution is null)
        {
            return null;
        }

        var image = new Dictionary<Monomial, long> { [lead] = 1 };
        for (int i = 0; i < unknowns.Count; i++)
        {
            if (solution[i] != 0)
            {
                image[unknowns[i]] = solution[i];
            }
        }

        return DividesP(image, a, k - 1, p) && DividesP(image, b, k - 1, p) ? image : null;
    }

    /// <summary>The unique solution of a linear system over $\mathbb{Z}_p$ (last column the right-hand side), or <c>null</c>.</summary>
    private static long[]? Solve(List<long[]> rows, int columns, long p)
    {
        int r = 0;
        var pivots = new int[columns];
        for (int c = 0; c < columns; c++)
        {
            int pivot = rows.FindIndex(r, row => row[c] != 0);
            if (pivot < 0)
            {
                return null;                                 // not determined
            }

            (rows[r], rows[pivot]) = (rows[pivot], rows[r]);
            long inv = ModP.Inverse(rows[r][c], p);
            for (int i = c; i <= columns; i++)
            {
                rows[r][i] = rows[r][i] * inv % p;
            }

            for (int i = 0; i < rows.Count; i++)
            {
                if (i == r || rows[i][c] == 0)
                {
                    continue;
                }

                long f = rows[i][c];
                for (int t = c; t <= columns; t++)
                {
                    rows[i][t] = ((rows[i][t] - f * rows[r][t]) % p + p) % p;
                }
            }
            pivots[c] = r++;
        }
        for (int i = r; i < rows.Count; i++)
        {
            if (rows[i][columns] != 0)
            {
                return null;   // inconsistent
            }
        }

        return [.. Enumerable.Range(0, columns).Select(c => rows[pivots[c]][columns])];
    }

    private static long[] ToDense(Dictionary<Monomial, long> f)
    {
        var u = new long[f.Keys.Max(m => m[0]) + 1];
        foreach (var (m, c) in f)
        {
            u[m[0]] = c;
        }

        return ModP.Trim(u);
    }

    private static Dictionary<Monomial, long> Evaluate(Dictionary<Monomial, long> f, int k, long alpha, long p)
    {
        var r = new Dictionary<Monomial, long>();
        foreach (var (key, u) in Group(f, k))
        {
            long v = ModP.Eval(u, alpha, p);
            if (v != 0)
            {
                r[key] = v;
            }
        }
        return r;
    }

    /// <summary>Exact division test in $\mathbb{Z}_p[x_0, \dots, x_k]$ with lex leading terms.</summary>
    private static bool DividesP(Dictionary<Monomial, long> d, Dictionary<Monomial, long> f, int k, long p)
    {
        var lead = LexLead(d.Keys, k + 1);
        long inv = ModP.Inverse(d[lead], p);
        var r = new Dictionary<Monomial, long>(f);
        while (r.Count > 0)
        {
            var m = LexLead(r.Keys, k + 1);
            if (!lead.Divides(m))
            {
                return false;
            }

            var q = m.Divide(lead);
            long c = r[m] * inv % p;
            foreach (var (dm, dc) in d)
            {
                var t = dm.Multiply(q);
                long v = (r.GetValueOrDefault(t) - c * dc) % p;
                if (v < 0)
                {
                    v += p;
                }

                if (v == 0)
                {
                    r.Remove(t);
                }
                else
                {
                    r[t] = v;
                }
            }
        }
        return true;
    }
}
