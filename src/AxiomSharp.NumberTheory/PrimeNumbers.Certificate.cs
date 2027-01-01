using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberTheory;

/// <summary>How a <see cref="PrimalityCertificate"/> proves that its number is prime.</summary>
public enum PrimalityProofMethod
{
    /// <summary>$N &lt; 3.317 \cdot 10^{24}$: the Miller–Rabin test with the 13 bases $2, \dots, 41$ is exact.</summary>
    DeterministicMillerRabin,

    /// <summary>Pocklington's theorem with a factored part $F \mid N - 1$, $F &gt; \sqrt N - 1$.</summary>
    Pocklington,

    /// <summary>The Brillhart–Lehmer–Selfridge theorem with a factored part $N^{1/3} \le F \le \sqrt N - 1$.</summary>
    BrillhartLehmerSelfridge,

    /// <summary>
    /// Morrison's theorem with a factored part $F \mid N + 1$, $F - 1 &gt; \sqrt N$, and Lucas parameters
    /// <see cref="PrimalityCertificate.Lucas"/>.
    /// </summary>
    Morrison,

    /// <summary>
    /// The elliptic-curve proof of Goldwasser and Kilian: a point of order divisible by a prime $Q &gt; (\sqrt[4]{N} + 1)^2$
    /// on a curve modulo $N$, recorded in <see cref="PrimalityCertificate.Curve"/>; the certificate of $Q$ is part of it.
    /// </summary>
    EllipticCurve,
}

/// <summary>The Lucas parameters $P$ and $Q$ of a <see cref="PrimalityProofMethod.Morrison"/> proof, with $D = P^2 - 4Q$.</summary>
/// <param name="P">The parameter $P$.</param>
/// <param name="Q">The parameter $Q$.</param>
public sealed record LucasParameters(BigInteger P, BigInteger Q);

/// <summary>One prime power $q^e$ of the factored part of $N \mp 1$ with its witness.</summary>
/// <param name="Prime">The prime $q$.</param>
/// <param name="Exponent">The exponent $e$ of $q$ in the factored part.</param>
/// <param name="Witness">
/// For Pocklington and Brillhart–Lehmer–Selfridge: a base $a$ with $a^{N-1} \equiv 1$ and
/// $\gcd\bigl(a^{(N-1)/q} - 1, N\bigr) = 1$. For Morrison: the residue $U_{(N+1)/q} \bmod N$ of the Lucas sequence, which
/// must be a unit modulo $N$.
/// </param>
/// <param name="Certificate">The certificate that $q$ is prime.</param>
public sealed record PocklingtonFactor(BigInteger Prime, int Exponent, BigInteger Witness, PrimalityCertificate Certificate);

/// <summary>
/// A primality certificate: a proof that <see cref="N"/> is prime that <see cref="Verify"/> checks without any
/// factorization or search (see <see cref="PrimeNumbers.ProvePrime"/>).
/// </summary>
/// <param name="N">The prime.</param>
/// <param name="Method">The theorem the proof uses.</param>
/// <param name="Factors">
/// The prime powers of the factored part $F$ of $N - 1$ (of $N + 1$ for Morrison); empty for the Miller–Rabin method.
/// </param>
public sealed partial record PrimalityCertificate(BigInteger N, PrimalityProofMethod Method, IReadOnlyList<PocklingtonFactor> Factors)
{
    /// <summary>The Lucas parameters of a <see cref="PrimalityProofMethod.Morrison"/> proof; <c>null</c> for the other methods.</summary>
    public LucasParameters? Lucas { get; init; }

    /// <summary>The link of a <see cref="PrimalityProofMethod.EllipticCurve"/> proof; <c>null</c> for the other methods.</summary>
    public EllipticCurveStep? Curve { get; init; }

    /// <summary>The factored part $F = \prod q^e$ of $N - 1$ (of $N + 1$ for Morrison).</summary>
    public BigInteger FactoredPart
    {
        get
        {
            BigInteger f = BigInteger.One;
            foreach (var q in Factors)
            {
                f *= BigInteger.Pow(q.Prime, q.Exponent);
            }

            return f;
        }
    }

    /// <summary>Checks the certificate and, recursively, the certificates of the primes in $F$.</summary>
    public bool Verify() => PrimeNumbers.VerifyPrimalityCertificate(this);
}

public static partial class PrimeNumbers
{
    /// <summary>Largest $P$ tried for the Morrison method.</summary>
    private const int LucasSearchLimitP = 50;

    /// <summary>Largest $Q$ tried for the Morrison method (the search starts at $Q = 2$: for prime $n$ with even $n + 1$, $Q = 1$ gives $g = \alpha^2$ and fails).</summary>
    private const int LucasSearchLimitQ = 200;

    /// <summary>
    /// Proves that <paramref name="n"/> is prime and returns the certificate, or <c>null</c> if <paramref name="n"/> is
    /// composite or neither $n - 1$ nor $n + 1$ factors far enough for the proof.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Below $3.317 \cdot 10^{24}$ the 13-base Miller–Rabin test is exact. Above, the proof uses the factorization of
    /// $n - 1 = F R$ with completely factored $F = \prod q_i^{e_i}$ (trial division up to $10^5$, then Pollard's rho, the
    /// elliptic-curve method and, up to 60 digits, the quadratic sieve on the cofactor; prime factors are proven
    /// recursively). If for every $q_i$ there is a base $a_i$ with
    /// $$a_i^{\,n-1} \equiv 1 \pmod n, \qquad \gcd\bigl(a_i^{(n-1)/q_i} - 1,\ n\bigr) = 1,$$
    /// then the order of $a_i$ modulo every prime $p \mid n$ divides $n - 1$ but not $(n-1)/q_i$, so $q_i^{e_i} \mid p - 1$
    /// and therefore $p \equiv 1 \pmod F$ (Pocklington). If $(F + 1)^2 &gt; n$, a composite $n$ would have a prime factor
    /// $p \le \sqrt n &lt; F + 1$, so $n$ is prime.
    /// </para>
    /// <para>
    /// If only $F^3 \ge n$ holds (Brillhart–Lehmer–Selfridge), $n$ has at most two prime factors, both $\equiv 1 \pmod F$.
    /// Write $n = c_2 F^2 + c_1 F + 1$ with $0 \le c_1 &lt; F$. A composite $n = (aF + 1)(bF + 1)$ gives $c_2 = ab$ and
    /// $c_1 = a + b$, so $c_1^2 - 4c_2 = (a - b)^2$ is a square; hence $n$ is prime iff $c_1^2 - 4c_2$ is not a square.
    /// </para>
    /// <para>
    /// If $n + 1 = F R$ factors far enough instead, the Morrison method applies. Choose the first pair $(P, Q)$ with
    /// $1 \le P \le 50$, $Q \le 200$ among the first four with $\left(\frac{Q}{n}\right) = -1$, $\gcd(Q, n) = 1$, $D = P^2 - 4Q$ with $\left(\frac{D}{n}\right) = -1$, such that
    /// $U_{n+1} \equiv 0 \pmod n$ and $\gcd(U_{(n+1)/q}, n) = 1$ for every prime $q \mid F$. For a prime $p \mid n$ let $a, b$ be the roots of
    /// $x^2 - Px + Q$ modulo $p$ and $g = a / b$. Then $g^{n+1} = 1$ and $g^{(n+1)/q} \ne 1$, so $q^{e} \mid \operatorname{ord} g$
    /// for every $q^e \,\|\, F$. As $g$ lies in $\mathbb F_p^{*}$ (split $p$) or in the norm-one group of order $p + 1$
    /// (inert $p$), $\operatorname{ord} g$ divides $p - \left(\frac{D}{p}\right)$. Hence $F \mid p - \left(\frac{D}{p}\right)$
    /// and $p \ge F - 1$ for every prime factor $p$ of $n$. If $(F - 1)^2 &gt; n$, a composite $n$ would have a prime factor
    /// $p \le \sqrt n &lt; F - 1$, so $n$ is prime.
    /// </para>
    /// <para>
    /// The method needs a factored part of at least $n^{1/3}$ (or $n^{1/2}$ for Morrison); numbers whose $n \mp 1$ have
    /// large prime factors are handed to a deterministic, bounded elliptic-curve search (complex multiplication) that yields a
    /// <see cref="PrimalityProofMethod.EllipticCurve"/> chain, practical up to about 150 digits; <c>null</c> if it finds none.
    /// The order is: $n \mp 1$ with a small fixed factoring effort (a step count, no clock), the elliptic-curve search, then
    /// $n \mp 1$ with full effort. The witnesses are
    /// $a = 2, 3, 5, \dots$ (the Lucas parameters are searched in a fixed order), so the certificate is deterministic.
    /// </para>
    /// </remarks>
    public static PrimalityCertificate? ProvePrime(BigInteger n)
    {
        var cert = ProvePrimeCore(n);
        if (cert is null)
        {
            Steps.AddFormula("No primality proof", $@"{n}", rule: "n - 1 primality proof");
        }

        return cert;
    }

    private static PrimalityCertificate? ProvePrimeCore(BigInteger n)
    {
        if (n < 2)
        {
            return null;
        }

        if (n < ThirteenBaseLimit)
        {
            if (!IsPrimeQuiet(n))
            {
                return null;
            }

            return new PrimalityCertificate(n, PrimalityProofMethod.DeterministicMillerRabin, []);
        }
        if (n.IsEven || !IsPrimeQuiet(n))
        {
            return null;
        }

        // (a) n - 1 and n + 1 with a small, fixed factoring effort; (b) elliptic curves; (c) n - 1 and n + 1 with full effort.
        return ProveByFactoredPart(n, full: false) ?? ProveByLucasFactoredPart(n, full: false)
            ?? ProveByEllipticCurves(n) ?? ProveByFactoredPart(n) ?? ProveByLucasFactoredPart(n);
    }


    /// <summary>
    /// Collects prime powers of <paramref name="m"/> (each with a proof of primality) until <paramref name="complete"/>
    /// holds for the product <paramref name="f"/> of them; returns whether <paramref name="enough"/> holds at the end.
    /// Cofactors are split with bounded effort once <paramref name="enough"/> holds.
    /// </summary>
    private static bool CollectFactoredPart(BigInteger m, Func<BigInteger, bool> complete, Func<BigInteger, bool> enough,
        List<(BigInteger Q, PrimalityCertificate Cert)> primes, out BigInteger f, bool full = true)
    {
        BigInteger rest = m, product = BigInteger.One;

        void Take(BigInteger q, PrimalityCertificate cert)
        {
            primes.Add((q, cert));
            while ((rest % q).IsZero) { rest /= q; product *= q; }
        }

        foreach (int p in ProofTrialPrimes.Value)
        {
            if ((rest % p).IsZero)
            {
                Take(p, new PrimalityCertificate(p, PrimalityProofMethod.DeterministicMillerRabin, []));
            }
        }

        // Factor on until the method's bound holds; once it is sufficient only cheap splitting is used.
        var work = new Stack<BigInteger>();
        if (!rest.IsOne)
        {
            work.Push(rest);
        }

        while (!complete(product) && work.Count > 0)
        {
            var c = work.Pop();
            c = RemoveKnown(c, primes);
            if (c.IsOne)
            {
                continue;
            }

            if (IsPrimeQuiet(c))
            {
                var sub = ProvePrimeCore(c);
                if (sub is not null)
                {
                    Take(c, sub);
                }

                continue;
            }
            var d = SplitForProof(c, cheap: enough(product), full);
            if (d.IsOne || d == c)
            {
                continue;   // cofactor out of reach
            }

            work.Push(c / d);
            work.Push(d);
        }
        f = product;
        return enough(product);
    }

    /// <summary>The Pocklington and Brillhart–Lehmer–Selfridge proof from the factored part of $n - 1$.</summary>
    internal static PrimalityCertificate? ProveByFactoredPart(BigInteger n, bool full = true)
    {
        BigInteger m = n - 1;
        var primes = new List<(BigInteger Q, PrimalityCertificate Cert)>();
        if (!CollectFactoredPart(m, x => (x + 1) * (x + 1) > n, x => BigInteger.Pow(x, 3) >= n, primes, out var f, full))
        {
            return null;
        }

        // Witnesses: the factored part may contain more than needed; keep it, all factors are proven.
        primes.Sort((x, y) => x.Q.CompareTo(y.Q));
        var factors = new List<PocklingtonFactor>();
        foreach (var (q, cert) in primes)
        {
            int e = 0;
            for (BigInteger t = m; (t % q).IsZero; t /= q)
            {
                e++;
            }

            BigInteger? witness = null;
            for (int a = 2; a < 10_000; a++)
            {
                if (!BigInteger.ModPow(a, m, n).IsOne)
                {
                    return null;   // Fermat: n is composite
                }

                var g = BigInteger.GreatestCommonDivisor(BigInteger.ModPow(a, m / q, n) - 1, n);
                if (g.IsOne) { witness = a; break; }
                if (g != n)
                {
                    return null;                                  // proper factor of n
                }
            }
            if (witness is null)
            {
                return null;
            }

            factors.Add(new PocklingtonFactor(q, e, witness.Value, cert));
        }

        bool pocklington = (f + 1) * (f + 1) > n;
        if (!pocklington && !BlsDiscriminantIsNonSquare(n, f))
        {
            return null;   // n = (aF+1)(bF+1)
        }

        var certificate = new PrimalityCertificate(n,
            pocklington ? PrimalityProofMethod.Pocklington : PrimalityProofMethod.BrillhartLehmerSelfridge, factors);
        if (Steps.IsRecording)
        {
            Steps.AddFormula(pocklington ? "Pocklington's theorem: every prime factor is 1 mod F and F + 1 > sqrt(n)"
                    : "Brillhart–Lehmer–Selfridge: F^3 >= n and c1^2 - 4 c2 is not a square",
                $@"n - 1 = F R,\ F = {string.Join(@" \cdot ", factors.Select(q => q.Exponent == 1 ? $"{q.Prime}" : $"{q.Prime}^{{{q.Exponent}}}"))}\ \Rightarrow\ {n} \text{{ is prime}}",
                rule: "n - 1 primality proof");
        }

        return certificate;
    }

    /// <summary>
    /// The Morrison proof from the factored part of $n + 1$: the first Lucas pair in the search range whose witnesses
    /// satisfy the theorem. Does not test primality itself; <see cref="ProvePrimeCore"/> does.
    /// </summary>
    internal static PrimalityCertificate? ProveByLucasFactoredPart(BigInteger n, bool full = true)
    {
        if (n < 3 || n.IsEven)
        {
            return null;
        }

        BigInteger m = n + 1;
        var primes = new List<(BigInteger Q, PrimalityCertificate Cert)>();
        if (!CollectFactoredPart(m, x => (x - 1) * (x - 1) > n, x => (x - 1) * (x - 1) > n, primes, out _, full))
        {
            return null;
        }

        primes.Sort((x, y) => x.Q.CompareTo(y.Q));
        // For a prime n the witness condition at q = 2 can only hold when (Q/n) = -1, so only such Q are tried.
        var candidates = Enumerable.Range(2, LucasSearchLimitQ - 1).Where(q => JacobiSymbol(q, n) == -1).Take(4).ToList();
        for (int p = 1; p <= LucasSearchLimitP; p++)
        {
            foreach (int q in candidates)
            {
                var lucas = new LucasParameters(p, q);
                if (!TryLucasWitnesses(n, m, lucas, primes, out var factors))
                {
                    continue;
                }

                if (Steps.IsRecording)
                {
                    Steps.AddFormula("Morrison's theorem: every prime factor is -(D/p) mod F and F - 1 > sqrt(n)",
                        $@"n + 1 = F R,\ F = {string.Join(@" \cdot ", factors.Select(q => q.Exponent == 1 ? $"{q.Prime}" : $"{q.Prime}^{{{q.Exponent}}}"))}\ \Rightarrow\ {n} \text{{ is prime}}",
                        rule: "n + 1 primality proof");
                }

                return new PrimalityCertificate(n, PrimalityProofMethod.Morrison, factors) { Lucas = lucas };
            }
        }

        return null;
    }

    /// <summary>Lucas witnesses $U_{(n+1)/q}$ for the given parameters; false if the conditions fail for them.</summary>
    private static bool TryLucasWitnesses(BigInteger n, BigInteger m, LucasParameters lucas,
        List<(BigInteger Q, PrimalityCertificate Cert)> primes, out List<PocklingtonFactor> factors)
    {
        factors = [];
        if (!BigInteger.GreatestCommonDivisor(lucas.Q, n).IsOne)
        {
            return false;
        }

        if (JacobiSymbol(lucas.P * lucas.P - 4 * lucas.Q, n) != -1)
        {
            return false;
        }

        if (!LucasU(lucas, n, m).IsZero)
        {
            return false;
        }

        foreach (var (q, cert) in primes)
        {
            int e = 0;
            for (BigInteger t = m; (t % q).IsZero; t /= q)
            {
                e++;
            }

            BigInteger w = LucasU(lucas, n, m / q);
            if (!BigInteger.GreatestCommonDivisor(w, n).IsOne)
            {
                return false;
            }

            factors.Add(new PocklingtonFactor(q, e, w, cert));
        }
        return true;
    }

    /// <summary>$U_k \bmod n$ of the Lucas sequence with parameters $P$, $Q$ (the doubling ladder); $n$ odd, $k \ge 0$.</summary>
    private static BigInteger LucasU(LucasParameters lucas, BigInteger n, BigInteger k)
    {
        BigInteger p = Residue(lucas.P, n), q = Residue(lucas.Q, n);
        BigInteger d = Residue(p * p - 4 * q, n), inv2 = (n + 1) / 2;
        BigInteger u = BigInteger.Zero, v = Residue(2, n), qk = Residue(BigInteger.One, n);   // (U_0, V_0), Q^0
        for (long bit = k.GetBitLength() - 1; bit >= 0; bit--)
        {
            // k -> 2k: U_2k = U_k V_k, V_2k = V_k^2 - 2 Q^k
            u = u * v % n;
            v = Residue(v * v - 2 * qk, n);
            qk = qk * qk % n;
            if (((k >> (int)bit) & 1).IsZero)
            {
                continue;
            }
            // 2k -> 2k + 1: U = (P U + V) / 2, V = (D U + P V) / 2
            BigInteger nu = Residue(p * u + v, n) * inv2 % n;
            BigInteger nv = Residue(d * u + p * v, n) * inv2 % n;
            u = nu;
            v = nv;
            qk = qk * q % n;
        }
        return u;
    }

    private static BigInteger Residue(BigInteger x, BigInteger n)
    {
        var r = x % n;
        return r.Sign < 0 ? r + n : r;
    }

    /// <summary>Jacobi symbol $(a/n)$ for odd $n > 0$ (0 if $\gcd(a, n) \ne 1$).</summary>
    private static int JacobiSymbol(BigInteger a, BigInteger n)
    {
        a = Residue(a, n);
        int result = 1;
        while (!a.IsZero)
        {
            while (a.IsEven)
            {
                a >>= 1;
                int r8 = (int)(n & 7);
                if (r8 == 3 || r8 == 5)
                {
                    result = -result;
                }
            }
            (a, n) = (n, a);
            if ((a & 3) == 3 && (n & 3) == 3)
            {
                result = -result;
            }

            a %= n;
        }
        return n.IsOne ? result : 0;
    }

    private static BigInteger RemoveKnown(BigInteger c, List<(BigInteger Q, PrimalityCertificate Cert)> primes)
    {
        foreach (var (q, _) in primes)
        {
            while ((c % q).IsZero)
            {
                c /= q;
            }
        }

        return c;
    }

    private static readonly Lazy<int[]> ProofTrialPrimes = new(() => PrimesUpTo(100_000));

    /// <summary>A factor of the composite c found with bounded effort, or c itself.</summary>
    private static BigInteger SplitForProof(BigInteger c, bool cheap, bool full = true)
    {
        if (c <= long.MaxValue)
        {
            return PollardRho((long)c);
        }

        var root = RationalMath.IntegerSqrt(c);
        if (root * root == c)
        {
            return root;
        }

        if (!full)
        {
            // Small fixed effort (a step count, no clock): the sieve and the curve method are left to the last resort.
            return BrentRho(c, 1, 1 << 14);
        }

        var d = BrentRho(c, 1, cheap ? 1 << 12 : RhoStepBudget);
        if (cheap || (!d.IsOne && d != c))
        {
            return d;
        }

        if (c.ToString().Length <= 60)
        {
            return SplitWithoutSmallFactors(c);
        }

        long sigma = 6;
        for (int level = 0; level < 2; level++)
        {
            var (b1, curves) = EcmLevels[level];
            d = EllipticCurveFactor(c, b1, curves, 0, sigma);
            if (d != c)
            {
                return d;
            }

            sigma += curves;
        }
        return c;
    }

    /// <summary>For F^3 ≥ n: true iff c1^2 - 4 c2 is not a perfect square, where n = c2 F^2 + c1 F + 1.</summary>
    private static bool BlsDiscriminantIsNonSquare(BigInteger n, BigInteger f)
    {
        BigInteger r = (n - 1) / f;
        BigInteger c1 = r % f, c2 = r / f;
        BigInteger disc = c1 * c1 - 4 * c2;
        if (disc.Sign < 0)
        {
            return true;
        }

        var s = RationalMath.IntegerSqrt(disc);
        return s * s != disc;
    }

    /// <summary>
    /// Checks a <see cref="PrimalityCertificate"/>: the Miller–Rabin range, or $F \mid N \mp 1$ with distinct prime factors,
    /// the witness conditions for every prime power of $F$, the certificates of its primes, and $(F + 1)^2 &gt; N$
    /// (Pocklington), $F^3 \ge N$ with $c_1^2 - 4c_2$ not a square (Brillhart–Lehmer–Selfridge), or $(F - 1)^2 &gt; N$ with
    /// the Lucas conditions (Morrison).
    /// </summary>
    public static bool VerifyPrimalityCertificate(PrimalityCertificate certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        BigInteger n = certificate.N;
        if (certificate.Method == PrimalityProofMethod.EllipticCurve)
        {
            // Iterative over the chain of links: every link must verify and its Q is the N of the next certificate.
            var current = certificate;
            while (current.Method == PrimalityProofMethod.EllipticCurve)
            {
                if (current.Curve is null || current.Factors.Count != 0 || current.Lucas is not null
                    || current.Curve.Certificate is null || current.Curve.Certificate.N != current.Curve.Q
                    || !VerifyCurveStep(current.N, current.Curve))
                {
                    return false;
                }

                current = current.Curve.Certificate;
            }

            return current.Verify();
        }

        if (certificate.Curve is not null)
        {
            return false;
        }

        if (certificate.Method == PrimalityProofMethod.DeterministicMillerRabin)
        {
            return n >= 2 && n < ThirteenBaseLimit && certificate.Factors.Count == 0 && IsPrimeQuiet(n);
        }

        if (n < 3 || n.IsEven || certificate.Factors.Count == 0)
        {
            return false;
        }

        bool lucas = certificate.Method == PrimalityProofMethod.Morrison;
        if (lucas != (certificate.Lucas is not null))
        {
            return false;
        }

        if (certificate.Factors.Select(q => q.Prime).Distinct().Count() != certificate.Factors.Count)
        {
            return false;
        }

        BigInteger m = lucas ? n + 1 : n - 1, f = BigInteger.One;
        if (lucas)
        {
            var l = certificate.Lucas!;
            if (JacobiSymbol(l.P * l.P - 4 * l.Q, n) != -1)
            {
                return false;
            }

            if (!BigInteger.GreatestCommonDivisor(l.Q, n).IsOne)
            {
                return false;
            }

            if (!LucasU(l, n, m).IsZero)
            {
                return false;
            }
        }
        foreach (var q in certificate.Factors)
        {
            if (q.Prime < 2 || q.Exponent < 1 || q.Certificate is null || q.Certificate.N != q.Prime)
            {
                return false;
            }
            // Checked before recursing: q < n rules out certificates that contain themselves, the exponent bound huge powers
            if (q.Prime >= n || !(m % q.Prime).IsZero || q.Exponent > m.GetBitLength())
            {
                return false;
            }

            if (!q.Certificate.Verify())
            {
                return false;
            }

            f *= BigInteger.Pow(q.Prime, q.Exponent);
            if (lucas)
            {
                if (q.Witness != LucasU(certificate.Lucas!, n, m / q.Prime))
                {
                    return false;
                }

                if (!BigInteger.GreatestCommonDivisor(q.Witness, n).IsOne)
                {
                    return false;
                }

                continue;
            }
            BigInteger a = q.Witness;
            if (a < 2 || a >= n)
            {
                return false;
            }

            if (!BigInteger.ModPow(a, m, n).IsOne)
            {
                return false;
            }

            if (!BigInteger.GreatestCommonDivisor(BigInteger.ModPow(a, m / q.Prime, n) - 1, n).IsOne)
            {
                return false;
            }
        }
        if (!(m % f).IsZero)
        {
            return false;
        }

        return certificate.Method switch
        {
            PrimalityProofMethod.Pocklington => (f + 1) * (f + 1) > n,
            PrimalityProofMethod.BrillhartLehmerSelfridge =>
                BigInteger.Pow(f, 3) >= n && (f + 1) * (f + 1) <= n && BlsDiscriminantIsNonSquare(n, f),
            PrimalityProofMethod.Morrison => (f - 1) * (f - 1) > n,
            _ => false,
        };
    }
}
