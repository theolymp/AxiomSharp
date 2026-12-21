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
}

/// <summary>One prime power $q^e$ of the factored part of $N - 1$ with its Pocklington witness $a$.</summary>
/// <param name="Prime">The prime $q$.</param>
/// <param name="Exponent">The exponent $e$ of $q$ in $N - 1$.</param>
/// <param name="Witness">A base $a$ with $a^{N-1} \equiv 1$ and $\gcd\bigl(a^{(N-1)/q} - 1, N\bigr) = 1$.</param>
/// <param name="Certificate">The certificate that $q$ is prime.</param>
public sealed record PocklingtonFactor(BigInteger Prime, int Exponent, BigInteger Witness, PrimalityCertificate Certificate);

/// <summary>
/// A primality certificate: a proof that <see cref="N"/> is prime that <see cref="Verify"/> checks without any
/// factorization or search (see <see cref="PrimeNumbers.ProvePrime"/>).
/// </summary>
/// <param name="N">The prime.</param>
/// <param name="Method">The theorem the proof uses.</param>
/// <param name="Factors">The prime powers of the factored part $F$ of $N - 1$ (empty for the Miller–Rabin method).</param>
public sealed record PrimalityCertificate(BigInteger N, PrimalityProofMethod Method, IReadOnlyList<PocklingtonFactor> Factors)
{
    /// <summary>The factored part $F = \prod q^e$ of $N - 1$.</summary>
    public BigInteger FactoredPart
    {
        get
        {
            BigInteger f = BigInteger.One;
            foreach (var q in Factors) f *= BigInteger.Pow(q.Prime, q.Exponent);
            return f;
        }
    }

    /// <summary>Checks the certificate and, recursively, the certificates of the primes in $F$.</summary>
    public bool Verify() => PrimeNumbers.VerifyPrimalityCertificate(this);
}

public static partial class PrimeNumbers
{
    /// <summary>
    /// Proves that <paramref name="n"/> is prime and returns the certificate, or <c>null</c> if <paramref name="n"/> is
    /// composite or $n - 1$ does not factor far enough for the proof.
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
    /// The method needs a factored part of at least $n^{1/3}$; numbers whose $n - 1$ has two large prime factors are
    /// out of reach (an elliptic-curve primality proof would be needed). The witnesses are $a = 2, 3, 5, \dots$, so the
    /// certificate is deterministic.
    /// </para>
    /// </remarks>
    public static PrimalityCertificate? ProvePrime(BigInteger n)
    {
        var cert = ProvePrimeCore(n);
        if (cert is null)
            Steps.AddFormula("No primality proof", $@"{n}", rule: "n - 1 primality proof");
        return cert;
    }

    private static PrimalityCertificate? ProvePrimeCore(BigInteger n)
    {
        if (n < 2) return null;
        if (n < ThirteenBaseLimit)
        {
            if (!IsPrimeQuiet(n)) return null;
            return new PrimalityCertificate(n, PrimalityProofMethod.DeterministicMillerRabin, []);
        }
        if (n.IsEven || !IsPrimeQuiet(n)) return null;

        BigInteger m = n - 1;
        var primes = new List<(BigInteger Q, PrimalityCertificate Cert)>();
        BigInteger rest = m, f = BigInteger.One;

        void Take(BigInteger q, PrimalityCertificate cert)
        {
            primes.Add((q, cert));
            while ((rest % q).IsZero) { rest /= q; f *= q; }
        }

        foreach (int p in ProofTrialPrimes.Value)
            if ((rest % p).IsZero) Take(p, new PrimalityCertificate(p, PrimalityProofMethod.DeterministicMillerRabin, []));

        bool Enough() => BigInteger.Pow(f, 3) >= n;
        bool Complete() => (f + 1) * (f + 1) > n;

        // Factor on until Pocklington applies; once F^3 >= n (enough for Brillhart–Lehmer–Selfridge) only cheap steps.
        var work = new Stack<BigInteger>();
        if (!rest.IsOne) work.Push(rest);
        while (!Complete() && work.Count > 0)
        {
            var c = work.Pop();
            c = RemoveKnown(c, primes);
            if (c.IsOne) continue;
            if (IsPrimeQuiet(c))
            {
                var sub = ProvePrimeCore(c);
                if (sub is not null) Take(c, sub);
                continue;
            }
            var d = SplitForProof(c, cheap: Enough());
            if (d.IsOne || d == c) continue;   // cofactor out of reach
            work.Push(c / d);
            work.Push(d);
        }
        if (!Enough()) return null;

        // Witnesses: the factored part may contain more than needed; keep it, all factors are proven.
        primes.Sort((x, y) => x.Q.CompareTo(y.Q));
        var factors = new List<PocklingtonFactor>();
        foreach (var (q, cert) in primes)
        {
            int e = 0;
            for (BigInteger t = m; (t % q).IsZero; t /= q) e++;
            BigInteger? witness = null;
            for (int a = 2; a < 10_000; a++)
            {
                if (!BigInteger.ModPow(a, m, n).IsOne) return null;   // Fermat: n is composite
                var g = BigInteger.GreatestCommonDivisor(BigInteger.ModPow(a, m / q, n) - 1, n);
                if (g.IsOne) { witness = a; break; }
                if (g != n) return null;                                  // proper factor of n
            }
            if (witness is null) return null;
            factors.Add(new PocklingtonFactor(q, e, witness.Value, cert));
        }

        bool pocklington = (f + 1) * (f + 1) > n;
        if (!pocklington && !BlsDiscriminantIsNonSquare(n, f)) return null;   // n = (aF+1)(bF+1)
        var certificate = new PrimalityCertificate(n,
            pocklington ? PrimalityProofMethod.Pocklington : PrimalityProofMethod.BrillhartLehmerSelfridge, factors);
        if (Steps.IsRecording)
            Steps.AddFormula(pocklington ? "Pocklington's theorem: every prime factor is 1 mod F and F + 1 > sqrt(n)"
                    : "Brillhart–Lehmer–Selfridge: F^3 >= n and c1^2 - 4 c2 is not a square",
                $@"n - 1 = F R,\ F = {string.Join(@" \cdot ", factors.Select(q => q.Exponent == 1 ? $"{q.Prime}" : $"{q.Prime}^{{{q.Exponent}}}"))}\ \Rightarrow\ {n} \text{{ is prime}}",
                rule: "n - 1 primality proof");
        return certificate;
    }

    private static BigInteger RemoveKnown(BigInteger c, List<(BigInteger Q, PrimalityCertificate Cert)> primes)
    {
        foreach (var (q, _) in primes)
            while ((c % q).IsZero) c /= q;
        return c;
    }

    private static readonly Lazy<int[]> ProofTrialPrimes = new(() => PrimesUpTo(100_000));

    /// <summary>A factor of the composite c found with bounded effort, or c itself.</summary>
    private static BigInteger SplitForProof(BigInteger c, bool cheap)
    {
        if (c <= long.MaxValue) return PollardRho((long)c);
        var root = RationalMath.IntegerSqrt(c);
        if (root * root == c) return root;
        var d = BrentRho(c, 1, cheap ? 1 << 12 : RhoStepBudget);
        if (cheap || (!d.IsOne && d != c)) return d;
        if (c.ToString().Length <= 60) return SplitWithoutSmallFactors(c);
        long sigma = 6;
        for (int level = 0; level < 2; level++)
        {
            var (b1, curves) = EcmLevels[level];
            d = EllipticCurveFactor(c, b1, curves, 0, sigma);
            if (d != c) return d;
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
        if (disc.Sign < 0) return true;
        var s = RationalMath.IntegerSqrt(disc);
        return s * s != disc;
    }

    /// <summary>
    /// Checks a <see cref="PrimalityCertificate"/>: the Miller–Rabin range, or $F \mid N - 1$, the witness conditions for
    /// every prime power of $F$, the certificates of its primes, and $(F + 1)^2 &gt; N$ (Pocklington) or $F^3 \ge N$ with
    /// $c_1^2 - 4c_2$ not a square (Brillhart–Lehmer–Selfridge).
    /// </summary>
    public static bool VerifyPrimalityCertificate(PrimalityCertificate certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        BigInteger n = certificate.N;
        if (certificate.Method == PrimalityProofMethod.DeterministicMillerRabin)
            return n >= 2 && n < ThirteenBaseLimit && certificate.Factors.Count == 0 && IsPrimeQuiet(n);
        if (n < 3 || n.IsEven || certificate.Factors.Count == 0) return false;

        BigInteger m = n - 1, f = BigInteger.One;
        foreach (var q in certificate.Factors)
        {
            if (q.Prime < 2 || q.Exponent < 1 || q.Certificate is null || q.Certificate.N != q.Prime) return false;
            if (!q.Certificate.Verify()) return false;
            f *= BigInteger.Pow(q.Prime, q.Exponent);
            BigInteger a = q.Witness;
            if (a < 2 || a >= n) return false;
            if (!BigInteger.ModPow(a, m, n).IsOne) return false;
            if (!BigInteger.GreatestCommonDivisor(BigInteger.ModPow(a, m / q.Prime, n) - 1, n).IsOne) return false;
        }
        if (!(m % f).IsZero) return false;
        return certificate.Method switch
        {
            PrimalityProofMethod.Pocklington => (f + 1) * (f + 1) > n,
            PrimalityProofMethod.BrillhartLehmerSelfridge =>
                BigInteger.Pow(f, 3) >= n && (f + 1) * (f + 1) <= n && BlsDiscriminantIsNonSquare(n, f),
            _ => false,
        };
    }
}
