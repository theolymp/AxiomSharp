using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberTheory;

/// <summary>Primality and factorization of arbitrary-size integers (<see cref="BigInteger"/>).</summary>
public static partial class PrimeNumbers
{
    // The first 13 primes are strong-pseudoprime-free witnesses for every n below this bound
    // (the bound itself is the smallest strong pseudoprime to all bases 2, 3, ..., 41).
    private static readonly BigInteger ThirteenBaseLimit = BigInteger.Parse("3317044064679887385961981");

    private static ReadOnlySpan<int> Witnesses13 => [2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37, 41];

    /// <summary>
    /// Decides whether an integer of any size is prime.
    /// </summary>
    /// <remarks>
    /// Values in the <see cref="long"/> range use <see cref="IsPrime(long)"/>. Larger values are trial-divided by the
    /// primes up to 317; below $3.317 \cdot 10^{24}$ the Miller–Rabin test with the 13 bases $2, 3, \dots, 41$ is then
    /// exact. Beyond that bound the Baillie–PSW test (<see cref="BailliePSW"/>) is used: a strong probable-prime test to
    /// base 2 followed by a strong Lucas test. No composite number passing Baillie–PSW is known, but it is not proven
    /// that none exists. Each test reports a step.
    /// </remarks>
    public static bool IsPrime(BigInteger n)
    {
        if (n < 2)
        {
            return false;
        }

        if (n <= long.MaxValue)
        {
            return IsPrime((long)n);
        }

        foreach (int p in SmallPrimes)
        {
            if (n % p == 0)
            {
                Steps.AddFormula("Trial division finds a factor", $@"{p} \mid {n}", rule: "trial division");
                return false;
            }
        }

        if (n < ThirteenBaseLimit)
        {
            foreach (int a in Witnesses13)
            {
                if (!IsStrongProbablePrimeCore(n, a))
                {
                    Steps.AddFormula($"Base {a} is a witness of compositeness", $@"{n} \text{{ is composite}}", rule: "Miller–Rabin test");
                    return false;
                }
            }
            Steps.AddFormula("All 13 bases 2, ..., 41 pass; the test is exact below 3.317e24", $@"{n} \text{{ is prime}}", rule: "Miller–Rabin test");
            return true;
        }

        return BailliePSW(n);
    }

    /// <summary>
    /// Strong probable-prime test (one round of Miller–Rabin) of the odd number <paramref name="n"/> &gt; 2 to the base
    /// <paramref name="a"/>: with $n - 1 = 2^r d$, $d$ odd, it returns true iff $a^d \equiv \pm 1$ or
    /// $a^{2^i d} \equiv -1 \pmod n$ for some $0 &lt; i &lt; r$.
    /// </summary>
    public static bool IsStrongProbablePrime(BigInteger n, BigInteger a)
    {
        if (n < 2)
        {
            return false;
        }

        if (n == 2)
        {
            return true;
        }

        if (n.IsEven)
        {
            return false;
        }

        a = ModularArithmetic.Mod(a, n);
        if (a.IsZero)
        {
            return true; // a ≡ 0 gives no information
        }

        return IsStrongProbablePrimeCore(n, a);
    }

    private static bool IsStrongProbablePrimeCore(BigInteger n, BigInteger a)
    {
        BigInteger nm1 = n - 1;
        int r = 0;
        BigInteger d = nm1;
        while (d.IsEven) { d >>= 1; r++; }

        BigInteger x = BigInteger.ModPow(a % n, d, n);
        if (x.IsOne || x == nm1)
        {
            return true;
        }

        for (int i = 1; i < r; i++)
        {
            x = x * x % n;
            if (x == nm1)
            {
                return true;
            }

            if (x.IsOne)
            {
                return false;
            }
        }
        return false;
    }

    /// <summary>
    /// Strong Lucas probable-prime test with Selfridge's parameters: $D$ is the first of $5, -7, 9, -11, \dots$ with
    /// Jacobi symbol $\left(\frac{D}{n}\right) = -1$, $P = 1$, $Q = (1 - D)/4$. With $n + 1 = 2^s d$, $d$ odd, the odd
    /// number $n$ passes iff $U_d \equiv 0$ or $V_{2^r d} \equiv 0 \pmod n$ for some $0 \le r &lt; s$.
    /// </summary>
    /// <remarks>Perfect squares are rejected first (they have no $D$ with symbol $-1$).</remarks>
    public static bool IsStrongLucasProbablePrime(BigInteger n)
    {
        if (n < 2)
        {
            return false;
        }

        if (n == 2)
        {
            return true;
        }

        if (n.IsEven)
        {
            return false;
        }

        BigInteger root = RationalMath.IntegerSqrt(n);
        if (root * root == n)
        {
            return false;
        }

        // Selfridge's method A
        BigInteger D = 5;
        while (true)
        {
            int j = ModularArithmetic.JacobiSymbol(D, n);
            if (j == -1)
            {
                break;
            }

            if (j == 0 && BigInteger.Abs(D) != n)
            {
                return false; // gcd(D, n) is a proper factor
            }

            D = D.Sign > 0 ? -(D + 2) : -D + 2;
        }
        BigInteger P = 1, Q = (1 - D) / 4;

        BigInteger d = n + 1;
        int s = 0;
        while (d.IsEven) { d >>= 1; s++; }

        // Left-to-right binary Lucas chain for U_d, V_d and Q^d
        BigInteger U = 1, V = P, Qk = ModularArithmetic.Mod(Q, n);
        BigInteger Qm = Qk, Dm = ModularArithmetic.Mod(D, n);
        for (int bit = (int)d.GetBitLength() - 2; bit >= 0; bit--)
        {
            U = U * V % n;                                       // U_2k = U_k V_k
            V = ModularArithmetic.Mod(V * V - 2 * Qk, n);        // V_2k = V_k^2 - 2 Q^k
            Qk = Qk * Qk % n;
            if (!((d >> bit) & 1).IsZero)
            {
                BigInteger u2 = P * U + V, v2 = Dm * U + P * V;  // U_2k+1 = (P U + V)/2, V_2k+1 = (D U + P V)/2
                U = Half(u2 % n, n);
                V = Half(v2 % n, n);
                Qk = Qk * Qm % n;
            }
        }

        if (U.IsZero || V.IsZero)
        {
            return true;
        }

        for (int r = 1; r < s; r++)
        {
            V = ModularArithmetic.Mod(V * V - 2 * Qk, n);        // V_2k = V_k^2 - 2 Q^k
            if (V.IsZero)
            {
                return true;
            }

            Qk = Qk * Qk % n;
        }
        return false;
    }

    /// <summary>x / 2 modulo the odd number n for 0 ≤ x &lt; n.</summary>
    private static BigInteger Half(BigInteger x, BigInteger n) => (x.IsEven ? x : x + n) >> 1;

    /// <summary>
    /// Baillie–PSW primality test: trial division by small primes, a strong probable-prime test to base 2 and a
    /// strong Lucas test (<see cref="IsStrongLucasProbablePrime"/>). It is exact for all $n &lt; 2^{64}$; no
    /// counterexample is known above.
    /// </summary>
    public static bool BailliePSW(BigInteger n)
    {
        if (n < 2)
        {
            return false;
        }

        foreach (int p in SmallPrimes)
        {
            if (n == p)
            {
                return true;
            }

            if (n % p == 0)
            {
                return false;
            }
        }

        bool base2 = IsStrongProbablePrimeCore(n, 2);
        Steps.AddFormula("Strong probable-prime test to base 2", base2 ? @"\text{passed}" : @"\text{failed: composite}", rule: "Baillie–PSW test");
        if (!base2)
        {
            return false;
        }

        bool lucas = IsStrongLucasProbablePrime(n);
        Steps.AddFormula("Strong Lucas test with Selfridge's parameters", lucas ? @"\text{passed: probable prime}" : @"\text{failed: composite}", rule: "Baillie–PSW test");
        return lucas;
    }

    /// <summary>The smallest prime greater than <paramref name="n"/>.</summary>
    public static BigInteger NextPrime(BigInteger n)
    {
        if (n < 2)
        {
            return 2;
        }

        BigInteger c = n.IsEven ? n + 1 : n + 2;
        while (!IsPrimeQuiet(c))
        {
            c += 2;
        }

        Steps.AddFormula("Next prime", $@"p = {c}", rule: "primality test");
        return c;
    }

    private static bool IsPrimeQuiet(BigInteger n) => Steps.IsRecording ? Steps.Capture(() => IsPrime(n)).Value : IsPrime(n);

    /// <summary>
    /// The factorisation $n = \pm p_1^{e_1} \cdots p_k^{e_k}$ as a <see cref="Factored{R, U}"/>: unit $\pm 1$ (the sign of
    /// $n$), primes in ascending order, all marked irreducible (computed by <see cref="PrimeFactorization(BigInteger)"/>).
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="n"/> is 0.</exception>
    public static Factored<BigInteger, int> Factor(BigInteger n)
    {
        if (n.IsZero)
        {
            throw new ArgumentException("0 has no factorisation.", nameof(n));
        }

        return new(n.Sign, [.. PrimeFactorization(BigInteger.Abs(n)).OrderBy(kv => kv.Key).Select(kv => new FactorPower<BigInteger>(kv.Key, kv.Value, true))]);
    }

    /// <summary>
    /// Prime factorization of an integer of any size: dictionary prime → exponent with keys in ascending order.
    /// </summary>
    /// <remarks>
    /// Values in the <see cref="long"/> range use <see cref="PrimeFactorization(long)"/>. Larger values are trial-divided
    /// by the primes up to 317; the cofactor is split recursively until every part is prime (<see cref="IsPrime(BigInteger)"/>)
    /// or fits into a <see cref="long"/>: perfect squares by the integer square root, then Brent's variant of Pollard's rho
    /// for $2^{17}$ iterations (prime factors up to about $10^{10}$). A cofactor of up to 45 digits then goes to the
    /// self-initialising quadratic sieve (<see cref="QuadraticSieveFactor"/>); up to 95 digits a short run of Lenstra's
    /// elliptic-curve method (<see cref="EllipticCurveFactor"/>, factors up to 15 or 20 digits) comes first. Larger cofactors
    /// use ECM with growing bounds $B_1 = 2000, 11000, 50000, \dots$, whose running time grows like
    /// $\exp\bigl(\sqrt{2\ln p\,\ln\ln p}\bigr)$ in the second-largest prime factor $p$. The sieve's time depends only on the
    /// size of the cofactor: 50 digits take about a second, 60 digits about ten seconds, 70 digits a few minutes.
    /// Every split is reported as a step.
    /// </remarks>
    public static Dictionary<BigInteger, int> PrimeFactorization(BigInteger n)
    {
        var result = new Dictionary<BigInteger, int>();
        if (n <= 1)
        {
            return result;
        }

        if (n <= long.MaxValue)
        {
            foreach (var (p, e) in PrimeFactorization((long)n))
            {
                result[p] = e;
            }

            return result;
        }

        var found = new List<BigInteger>();
        foreach (int p in SmallPrimes)
        {
            while ((n % p).IsZero)
            {
                found.Add(p);
                n /= p;
            }
        }
        if (found.Count > 0 && Steps.IsRecording)
        {
            Steps.AddFormula("Trial division by the primes up to 317", $@"\text{{cofactor }} {n}", rule: "trial division");
        }

        FactorLarge(n, found);
        found.Sort();
        foreach (var f in found)
        {
            result[f] = result.GetValueOrDefault(f) + 1;
        }

        return result;
    }

    private static void FactorLarge(BigInteger n, List<BigInteger> primes)
    {
        if (n.IsOne)
        {
            return;
        }

        if (n <= long.MaxValue)
        {
            foreach (var (p, e) in PrimeFactorization((long)n))
            {
                for (int i = 0; i < e; i++)
                {
                    primes.Add(p);
                }
            }

            return;
        }
        if (IsPrimeQuiet(n))
        {
            Steps.AddFormula("Prime factor", $@"{n} \text{{ is prime}}", rule: "primality test");
            primes.Add(n);
            return;
        }

        BigInteger root = RationalMath.IntegerSqrt(n);
        BigInteger d;
        if (root * root == n)
        {
            d = root;
            Steps.AddFormula("Perfect square", $@"{n} = {root}^2", rule: "integer square root");
        }
        else if ((d = BrentRho(n, 1, RhoStepBudget)) != n && !d.IsOne)
        {
            Steps.AddFormula("Split by Pollard's rho method", $@"{n} = {d} \cdot {n / d}", rule: "Pollard–Brent rho");
        }
        else
        {
            d = SplitWithoutSmallFactors(n);   // reports its own step
        }
        FactorLarge(d, primes);
        FactorLarge(n / d, primes);
    }

    // Above this size the quadratic sieve needs days; only ECM is tried.
    private const int SiqsMaxDigits = 95;

    /// <summary>
    /// Splits a composite without prime factors up to about 10^10: the quadratic sieve directly for up to 45 digits,
    /// a short elliptic-curve run for factors up to 15 (from 60 digits: 20) digits followed by the sieve up to 95 digits,
    /// and ECM with growing bounds beyond.
    /// </summary>
    private static BigInteger SplitWithoutSmallFactors(BigInteger n)
    {
        int digits = n.ToString().Length;
        if (digits <= SiqsMaxDigits)
        {
            if (digits > 45)
            {
                int levels = digits > 60 ? 2 : 1;
                long sigma = 6;
                for (int level = 0; level < levels; level++)
                {
                    var (b1, curves) = EcmLevels[level];
                    var e = EllipticCurveFactor(n, b1, curves, 0, sigma);
                    if (e != n)
                    {
                        return e;
                    }

                    sigma += curves;
                }
            }
            var d = QuadraticSieveFactor(n);
            if (d != n)
            {
                return d;
            }
        }
        return EcmSplit(n);
    }

    /// <summary>
    /// Pollard's rho method with Brent's cycle detection for an integer of any size: a nontrivial factor of a composite
    /// <paramref name="n"/>, 2 for even <paramref name="n"/>, and <paramref name="n"/> itself for $n \le 1$ or a prime.
    /// </summary>
    /// <remarks>
    /// Iterates $x \mapsto x^2 + c \bmod n$ (start value 2, constants $c = 1, 2, \dots$) and takes
    /// $\gcd\bigl(\prod \lvert x - y \rvert, n\bigr)$ over batches of 128 steps, so the result is deterministic.
    /// </remarks>
    public static BigInteger PollardRho(BigInteger n)
    {
        if (n <= long.MaxValue)
        {
            return n < 0 ? n : PollardRho((long)n);
        }

        if (n.IsEven)
        {
            return 2;
        }

        foreach (int p in SmallPrimes)
        {
            if ((n % p).IsZero)
            {
                return p;
            }
        }

        if (IsPrimeQuiet(n))
        {
            return n;
        }

        BigInteger root = RationalMath.IntegerSqrt(n);
        if (root * root == n)
        {
            return root;
        }

        for (int c = 1; ; c++)
        {
            BigInteger d = BrentRho(n, c);
            if (!d.IsOne && d != n)
            {
                return d;
            }
        }
    }

    // Brent's rho finds prime factors up to about 10^10 within this many iterations; beyond, ECM is faster.
    private const long RhoStepBudget = 1L << 17;

    private static BigInteger BrentRho(BigInteger n, BigInteger c, long maxSteps = long.MaxValue)
    {
        const int batch = 128;
        BigInteger y = 2, x = y, ys = y, q = 1, g = 1;
        long r = 1;
        do
        {
            x = y;
            for (long i = 0; i < r; i++)
            {
                y = (y * y + c) % n;
            }

            long k = 0;
            do
            {
                ys = y;
                long steps = Math.Min(batch, r - k);
                for (long i = 0; i < steps; i++)
                {
                    y = (y * y + c) % n;
                    q = q * BigInteger.Abs(x - y) % n;
                }
                g = BigInteger.GreatestCommonDivisor(q, n);
                k += batch;
            } while (k < r && g.IsOne);
            r <<= 1;
            if (g.IsOne && r > maxSteps)
            {
                return BigInteger.One;
            }
        } while (g.IsOne);

        if (g == n)
        {
            do
            {
                ys = (ys * ys + c) % n;
                g = BigInteger.GreatestCommonDivisor(BigInteger.Abs(x - ys), n);
            } while (g.IsOne);
        }
        return g;
    }
}
