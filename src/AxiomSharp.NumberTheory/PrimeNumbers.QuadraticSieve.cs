using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberTheory;

/// <summary>The self-initialising multiple-polynomial quadratic sieve (SIQS).</summary>
public static partial class PrimeNumbers
{
    // (decimal digits of kn, factor-base size, sieve half-width M, large-prime multiplier)
    private static readonly (int Digits, int FactorBase, int M, int LargePrime)[] SiqsTable =
    [
        (20, 80, 16_384, 20), (25, 120, 16_384, 30), (30, 200, 32_768, 40), (35, 350, 32_768, 50),
        (40, 550, 32_768, 60), (45, 800, 65_536, 70), (50, 1_200, 65_536, 80), (55, 1_700, 65_536, 90),
        (60, 2_400, 98_304, 100), (65, 3_500, 98_304, 110), (70, 5_000, 131_072, 120), (75, 7_000, 131_072, 120),
        (80, 9_500, 196_608, 130), (90, 14_000, 196_608, 130),
    ];

    private const int SiqsSmallPrimeLimit = 40;   // primes below are not sieved, only trial-divided

    /// <summary>
    /// Self-initialising multiple-polynomial quadratic sieve (SIQS) with the large-prime variation: returns a nontrivial
    /// factor of the composite <paramref name="n"/>, or <paramref name="n"/> itself for $n \le 3$, a prime, or when no
    /// dependency splits $n$.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The sieve collects congruences $Y^2 \equiv (-1)^{e_0} p_1^{e_1} \cdots p_m^{e_m} \pmod n$ over a factor base of primes
    /// $p$ with $\left(\frac{kn}{p}\right) = 1$ ($k$ is a small square-free multiplier chosen by the Knuth–Schroeppel
    /// function so that many small primes are in the factor base). Once there are more congruences than primes, Gaussian
    /// elimination over $\mathrm{GF}(2)$ finds a subset whose exponent vectors add up to even numbers; the product gives
    /// $X^2 \equiv Y^2 \pmod n$, and $\gcd(X - Y, n)$ is a proper factor with probability about $1/2$ per dependency.
    /// </para>
    /// <para>
    /// The polynomials are $Q(x) = (Ax + B)^2 - kn = A\,g(x)$ with $g(x) = Ax^2 + 2Bx + C$, $C = (B^2 - kn)/A$, for
    /// $x \in [-M, M]$. $A = q_1 \cdots q_s \approx \sqrt{2kn}/M$ is a product of factor-base primes, which keeps
    /// $\lvert g(x)\rvert \lesssim M\sqrt{kn/2}$. With $t_l^2 \equiv kn \pmod{q_l}$ and
    /// $B_l = \frac{A}{q_l}\,\bigl(t_l (A/q_l)^{-1} \bmod q_l\bigr)$, every sign choice $B = \sum_l \pm B_l$ satisfies
    /// $B^2 \equiv kn \pmod A$, so one $A$ gives $2^{s-1}$ polynomials. They are visited in Gray-code order: each step
    /// flips one sign, $B \leftarrow B \pm 2B_l$, and the sieve roots $x \equiv A^{-1}(\pm t_p - B) \pmod p$ move by
    /// $\mp 2B_l A^{-1} \bmod p$ – this is the self-initialisation.
    /// </para>
    /// <para>
    /// Sieving adds $\log_2 p$ at the two roots of every factor-base prime $p \ge 40$; positions whose sum comes within
    /// $\log_2$ of the large-prime bound of $\log_2\lvert g\rvert$ are trial-divided. A remaining cofactor $L$ below
    /// $c\,p_{\max}$ (smaller than $p_{\max}^2$, hence prime) gives a partial relation; two partials with the same $L$
    /// multiply to a full one in which $L^2$ is a square.
    /// </para>
    /// <para>
    /// The running time grows like $\exp\bigl(\sqrt{\ln n \ln\ln n}\bigr)$ independently of the size of the factors:
    /// 50 digits take about a second, 60 digits about ten seconds, 70 digits about two minutes.
    /// </para>
    /// </remarks>
    public static BigInteger QuadraticSieveFactor(BigInteger n)
    {
        if (n <= 3)
        {
            return n;
        }

        if (n.IsEven)
        {
            return 2;
        }

        foreach (int p in SmallPrimes)
        {
            if ((n % p).IsZero)
            {
                return n == p ? n : p;
            }
        }

        if (IsPrimeQuiet(n))
        {
            return n;
        }

        var power = PerfectPowerRoot(n);
        if (power is { } r)
        {
            return r;
        }

        var siqs = new Siqs(n);
        var d = siqs.Run();
        if (d != n && Steps.IsRecording)
        {
            Steps.AddFormula("Split by the self-initialising quadratic sieve",
                $@"{n} = {d} \cdot {n / d}\quad(k = {siqs.Multiplier},\ {siqs.FactorBaseSize} \text{{ primes}},\ {siqs.RelationsUsed} \text{{ relations}})",
                rule: "quadratic sieve");
        }

        return d;
    }

    /// <summary>The root r of n = r^k (k ≥ 2) with the smallest r, or null if n is no perfect power.</summary>
    private static BigInteger? PerfectPowerRoot(BigInteger n)
    {
        int bits = (int)n.GetBitLength();
        for (int k = 2; k <= bits; k++)
        {
            if (k > 2 && !IsPrime((long)k))
            {
                continue;
            }

            var r = RationalMath.IntegerRoot(n, k);
            if (r < 2)
            {
                break;
            }

            if (BigInteger.Pow(r, k) == n)
            {
                return PerfectPowerRoot(r) ?? r;
            }
        }
        return null;
    }

    private static int ModInverseInt(long a, int p)
    {
        long t = 0, newT = 1, r = p, newR = ((a % p) + p) % p;
        while (newR != 0)
        {
            long q = r / newR;
            (t, newT) = (newT, t - q * newT);
            (r, newR) = (newR, r - q * newR);
        }
        return (int)(t < 0 ? t + p : t);
    }

    private static long PowMod(long b, long e, long m)
    {
        long r = 1;
        b %= m;
        while (e > 0)
        {
            if ((e & 1) == 1)
            {
                r = r * b % m;
            }

            b = b * b % m;
            e >>= 1;
        }
        return r;
    }

    /// <summary>Tonelli–Shanks for a quadratic residue a modulo an odd prime p &lt; 2^31.</summary>
    private static int SqrtModInt(int a, int p)
    {
        if (a == 0)
        {
            return 0;
        }

        if (p % 4 == 3)
        {
            return (int)PowMod(a, (p + 1) / 4, p);
        }

        long q = p - 1;
        int s = 0;
        while ((q & 1) == 0) { q >>= 1; s++; }
        long z = 2;
        while (PowMod(z, (p - 1) / 2, p) == 1)
        {
            z++;
        }

        long c = PowMod(z, q, p), t = PowMod(a, q, p), r = PowMod(a, (q + 1) / 2, p);
        int m = s;
        while (t != 1)
        {
            int i = 0;
            long t2 = t;
            while (t2 != 1) { t2 = t2 * t2 % p; i++; }
            long b = c;
            for (int j = 0; j < m - i - 1; j++)
            {
                b = b * b % p;
            }

            m = i;
            c = b * b % p;
            t = t * c % p;
            r = r * b % p;
        }
        return (int)r;
    }

    private sealed class Siqs
    {
        private readonly BigInteger _n, _kn;
        private readonly int[] _p, _t;      // factor base primes and square roots of kn
        private readonly byte[] _log;
        private readonly int _m, _fb;
        private readonly long _largeBound;
        private readonly Random _random = new(20_111);

        public int Multiplier { get; }
        public int FactorBaseSize => _fb;
        public int RelationsUsed { get; private set; }

        private BigInteger _found = BigInteger.Zero;

        private readonly record struct Relation(BigInteger Y, int[] Factors, BigInteger Large);

        private readonly List<Relation> _relations = [];
        private readonly Dictionary<long, Relation> _partials = [];

        public Siqs(BigInteger n)
        {
            _n = n;
            Multiplier = ChooseMultiplier(n);
            _kn = n * Multiplier;
            int digits = _kn.ToString().Length;
            var row = SiqsTable[^1];
            foreach (var e in SiqsTable)
            {
                if (e.Digits >= digits) { row = e; break; }
            }

            _m = row.M;

            var p = new List<int>();
            var t = new List<int>();
            p.Add(2); t.Add(1);
            for (int q = 3; p.Count < row.FactorBase; q += 2)
            {
                if (!IsPrime((long)q))
                {
                    continue;
                }

                int r = (int)(n % q);
                if (r == 0) { _found = q; break; }
                int knq = (int)(_kn % q);
                if (knq == 0) { p.Add(q); t.Add(0); continue; }
                if (PowMod(knq, (q - 1) / 2, q) != 1)
                {
                    continue;
                }

                p.Add(q); t.Add(SqrtModInt(knq, q));
            }
            _p = [.. p];
            _t = [.. t];
            _fb = _p.Length;
            _log = new byte[_fb];
            for (int i = 0; i < _fb; i++)
            {
                _log[i] = (byte)Math.Round(Math.Log2(_p[i]));
            }

            _largeBound = (long)_p[^1] * row.LargePrime;
        }

        private static int ChooseMultiplier(BigInteger n)
        {
            int[] candidates = [1, 2, 3, 5, 6, 7, 10, 11, 13, 14, 15, 17, 19, 21, 22, 23, 26, 29, 30, 31, 33, 34, 35, 37, 38, 39, 41, 42, 43, 46, 47, 51, 53, 55, 57, 58, 59, 61, 62, 65, 66, 67, 69, 70, 71, 73];
            int best = 1;
            double bestScore = double.NegativeInfinity;
            foreach (int k in candidates)
            {
                BigInteger kn = n * k;
                double score = -0.5 * Math.Log(k);
                int m8 = (int)(kn % 8);
                score += m8 switch { 1 => 2 * Math.Log(2), 5 => Math.Log(2), 3 or 7 => 0.5 * Math.Log(2), _ => 0 };
                for (int q = 3; q < 1000; q += 2)
                {
                    if (!IsPrime((long)q))
                    {
                        continue;
                    }

                    int r = (int)(kn % q);
                    if (r == 0)
                    {
                        score += Math.Log(q) / q;
                    }
                    else if (PowMod(r, (q - 1) / 2, q) == 1)
                    {
                        score += 2 * Math.Log(q) / (q - 1);
                    }
                }
                if (score > bestScore) { bestScore = score; best = k; }
            }
            return best;
        }

        public BigInteger Run()
        {
            if (!_found.IsZero)
            {
                return _found;
            }

            int needed = _fb + 1 + 24;
            var usedA = new HashSet<BigInteger>();
            int attempts = 0;
            while (true)
            {
                while (_relations.Count < needed)
                {
                    var a = ChooseA(usedA);
                    if (a is null)
                    {
                        return _n;
                    }

                    SievePolynomials(a.Value.A, a.Value.Q);
                    if (!_found.IsZero)
                    {
                        return _found;
                    }
                }
                var d = Solve();
                if (d != _n)
                {
                    return d;
                }

                if (++attempts > 4)
                {
                    return _n;
                }

                needed += 40;
            }
        }

        private (BigInteger A, int[] Q)? ChooseA(HashSet<BigInteger> used)
        {
            double logTarget = (BigInteger.Log(_kn * 2) / 2) - Math.Log(_m);
            int s = 2;
            while (Math.Exp(logTarget / s) > 2_000 && s < 20)
            {
                s++;
            }

            double mid = Math.Exp(logTarget / s);
            int lo = 0;
            while (lo < _fb - 1 && (_p[lo] < mid / 2 || _p[lo] < SiqsSmallPrimeLimit))
            {
                lo++;
            }

            int hi = lo;
            while (hi < _fb - 1 && _p[hi] < mid * 2)
            {
                hi++;
            }

            if (hi - lo < s + 2) { lo = Math.Max(1, lo - s - 2); hi = Math.Min(_fb - 1, hi + 2 * s + 4); }
            if (hi - lo < s + 1)
            {
                return null;
            }

            for (int tries = 0; tries < 10_000; tries++)
            {
                var chosen = new List<int>();
                double logA = 0;
                for (int g = 0; g < 3 * s && chosen.Count < s - 1; g++)
                {
                    int idx = _random.Next(lo, hi + 1);
                    if (chosen.Contains(idx) || _t[idx] == 0)
                    {
                        continue;
                    }

                    chosen.Add(idx);
                    logA += Math.Log(_p[idx]);
                }
                if (chosen.Count < s - 1)
                {
                    continue;
                }

                double want = Math.Exp(logTarget - logA);
                // nearest factor-base prime to the remaining part
                int best = -1;
                double bestDiff = double.MaxValue;
                for (int i = 1; i < _fb; i++)
                {
                    if (_p[i] < SiqsSmallPrimeLimit || _t[i] == 0 || chosen.Contains(i))
                    {
                        continue;
                    }

                    double diff = Math.Abs(Math.Log(_p[i] / want));
                    if (diff < bestDiff) { bestDiff = diff; best = i; }
                }
                if (best < 0 || bestDiff > Math.Log(4))
                {
                    continue;
                }

                chosen.Add(best);
                chosen.Sort();
                BigInteger a = BigInteger.One;
                foreach (int i in chosen)
                {
                    a *= _p[i];
                }

                if (!used.Add(a))
                {
                    continue;
                }

                return (a, [.. chosen]);
            }
            return null;
        }

        private void SievePolynomials(BigInteger a, int[] q)
        {
            int s = q.Length;
            var bl = new BigInteger[s];
            for (int l = 0; l < s; l++)
            {
                int ql = _p[q[l]];
                BigInteger aq = a / ql;
                long gamma = (long)_t[q[l]] * ModInverseInt((long)(aq % ql), ql) % ql;
                if (gamma > ql / 2)
                {
                    gamma = ql - gamma;
                }

                bl[l] = aq * gamma;
            }
            BigInteger b = BigInteger.Zero;
            foreach (var x in bl)
            {
                b += x;
            }

            var inA = new bool[_fb];
            foreach (int i in q)
            {
                inA[i] = true;
            }

            var ainv = new int[_fb];
            var bainv = new int[s][];
            for (int l = 0; l < s; l++)
            {
                bainv[l] = new int[_fb];
            }

            var r1 = new int[_fb];
            var r2 = new int[_fb];
            for (int i = 1; i < _fb; i++)
            {
                if (inA[i])
                {
                    continue;
                }

                int p = _p[i];
                ainv[i] = ModInverseInt((long)(a % p), p);
                for (int l = 0; l < s; l++)
                {
                    bainv[l][i] = (int)(2L * (long)(bl[l] % p) * ainv[i] % p);
                }

                long bm = (long)(b % p);
                r1[i] = (int)((((_t[i] - bm) % p + p) % p * ainv[i] + _m) % p);
                r2[i] = (int)((((-_t[i] - bm) % p + 2L * p) % p * ainv[i] + _m) % p);
            }

            var sign = new int[s];
            Array.Fill(sign, 1);
            var sieve = new byte[2 * _m];
            int polys = 1 << (s - 1);
            for (int poly = 0; poly < polys; poly++)
            {
                if (poly > 0)
                {
                    int v = BitOperations.TrailingZeroCount(poly);
                    // flip the sign of B_v: B <- B - 2 sign_v B_v; the roots move by + sign_v * 2 B_v A^-1
                    int sv = sign[v];
                    b -= 2 * sv * bl[v];
                    sign[v] = -sv;
                    for (int i = 1; i < _fb; i++)
                    {
                        if (inA[i])
                        {
                            continue;
                        }

                        int p = _p[i];
                        int delta = sv > 0 ? bainv[v][i] : p - bainv[v][i];
                        int x1 = r1[i] + delta; if (x1 >= p)
                        {
                            x1 -= p;
                        }

                        r1[i] = x1;
                        int x2 = r2[i] + delta; if (x2 >= p)
                        {
                            x2 -= p;
                        }

                        r2[i] = x2;
                    }
                }
                SieveOne(a, b, inA, r1, r2, sieve);
                if (!_found.IsZero || _relations.Count > _fb + 1 + 24 + 200)
                {
                    return;
                }
            }
        }

        private void SieveOne(BigInteger a, BigInteger b, bool[] inA, int[] r1, int[] r2, byte[] sieve)
        {
            Array.Clear(sieve);
            int len = sieve.Length;
            for (int i = 1; i < _fb; i++)
            {
                int p = _p[i];
                if (p < SiqsSmallPrimeLimit || inA[i])
                {
                    continue;
                }

                byte lg = _log[i];
                for (int j = r1[i]; j < len; j += p)
                {
                    sieve[j] += lg;
                }

                if (r2[i] != r1[i])
                {
                    for (int j = r2[i]; j < len; j += p)
                    {
                        sieve[j] += lg;
                    }
                }
            }

            // log2 of max |g(x)| ≈ log2(M sqrt(kn/2)), minus the large-prime allowance and the unsieved small primes
            double logMax = Math.Log2(_m) + BigInteger.Log(_kn, 2) / 2 - 0.5;
            int threshold = (int)(logMax - Math.Log2(_largeBound) - 2);
            if (threshold < 1)
            {
                threshold = 1;
            }

            BigInteger c = (b * b - _kn) / a;

            var span = sieve.AsSpan();
            int pos = 0;
            while (true)
            {
                int k = span[pos..].IndexOfAnyInRange((byte)threshold, (byte)255);
                if (k < 0)
                {
                    break;
                }

                pos += k;
                TrialDivide(a, b, c, inA, r1, r2, pos);
                pos++;
                if (pos >= len || !_found.IsZero)
                {
                    break;
                }
            }
        }

        private void TrialDivide(BigInteger a, BigInteger b, BigInteger c, bool[] inA, int[] r1, int[] r2, int pos)
        {
            long x = pos - _m;
            BigInteger g = (a * x + 2 * b) * x + c;
            if (g.IsZero)
            {
                return;
            }

            var factors = new List<int>();
            if (g.Sign < 0) { factors.Add(0); g = -g; }
            for (int i = 0; i < _fb; i++)
            {
                int p = _p[i];
                if (inA[i])
                {
                    factors.Add(i + 1);   // the factor A of Q(x) = A g(x)
                }
                else if (i > 0)
                {
                    int rr = pos % p;
                    if (rr != r1[i] && rr != r2[i])
                    {
                        continue;
                    }
                }
                while (true)
                {
                    var quot = BigInteger.DivRem(g, p, out var rem);
                    if (!rem.IsZero)
                    {
                        break;
                    }

                    g = quot;
                    factors.Add(i + 1);
                }
            }
            BigInteger y = a * x + b;
            if (g.IsOne)
            {
                _relations.Add(new Relation(y, [.. factors], BigInteger.One));
                return;
            }
            if (g >= _largeBound)
            {
                return;
            }

            long large = (long)g;
            var gcd = BigInteger.GreatestCommonDivisor(g, _n);
            if (!gcd.IsOne && gcd != _n) { _found = gcd; return; }
            var rel = new Relation(y, [.. factors], g);
            if (_partials.Remove(large, out var other))
            {
                int[] combined = [.. other.Factors, .. rel.Factors];
                _relations.Add(new Relation(other.Y * rel.Y % _n, combined, g));
            }
            else
            {
                _partials[large] = rel;
            }
        }

        private BigInteger Solve()
        {
            int rows = _fb + 1;
            int count = _relations.Count;
            int rowWords = (rows + 63) / 64, histWords = (count + 63) / 64;
            var vec = new ulong[count][];
            var hist = new ulong[count][];
            for (int j = 0; j < count; j++)
            {
                vec[j] = new ulong[rowWords];
                hist[j] = new ulong[histWords];
                hist[j][j >> 6] |= 1UL << (j & 63);
                foreach (int f in _relations[j].Factors)
                {
                    vec[j][f >> 6] ^= 1UL << (f & 63);
                }
            }
            var pivotUsed = new bool[count];
            for (int r = 0; r < rows; r++)
            {
                int w = r >> 6;
                ulong bit = 1UL << (r & 63);
                int piv = -1;
                for (int j = 0; j < count; j++)
                {
                    if (!pivotUsed[j] && (vec[j][w] & bit) != 0) { piv = j; break; }
                }

                if (piv < 0)
                {
                    continue;
                }

                pivotUsed[piv] = true;
                var pv = vec[piv];
                var ph = hist[piv];
                for (int j = 0; j < count; j++)
                {
                    if (j == piv || (vec[j][w] & bit) == 0)
                    {
                        continue;
                    }

                    var vj = vec[j];
                    for (int k = w; k < rowWords; k++)
                    {
                        vj[k] ^= pv[k];
                    }

                    var hj = hist[j];
                    for (int k = 0; k < histWords; k++)
                    {
                        hj[k] ^= ph[k];
                    }
                }
            }

            var exps = new int[rows];
            for (int j = 0; j < count; j++)
            {
                if (pivotUsed[j])
                {
                    continue;
                }

                bool zero = true;
                foreach (ulong word in vec[j])
                {
                    if (word != 0) { zero = false; break; }
                }

                if (!zero)
                {
                    continue;
                }

                Array.Clear(exps);
                BigInteger xProd = BigInteger.One, yProd = BigInteger.One;
                int used = 0;
                for (int i = 0; i < count; i++)
                {
                    if ((hist[j][i >> 6] & (1UL << (i & 63))) == 0)
                    {
                        continue;
                    }

                    var rel = _relations[i];
                    used++;
                    xProd = xProd * rel.Y % _n;
                    if (!rel.Large.IsOne)
                    {
                        yProd = yProd * rel.Large % _n;
                    }

                    foreach (int f in rel.Factors)
                    {
                        exps[f]++;
                    }
                }
                for (int f = 1; f < rows; f++)
                {
                    if (exps[f] > 0)
                    {
                        yProd = yProd * BigInteger.ModPow(_p[f - 1], exps[f] / 2, _n) % _n;
                    }
                }

                var d = BigInteger.GreatestCommonDivisor(BigInteger.Abs(xProd - yProd), _n);
                if (!d.IsOne && d != _n)
                {
                    RelationsUsed = used;
                    return d;
                }
            }
            return _n;
        }
    }
}
