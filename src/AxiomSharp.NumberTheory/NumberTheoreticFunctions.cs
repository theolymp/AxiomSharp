using AxiomSharp.Core.NumberSystems;
using System.Numerics;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.NumberTheory;

/// <summary>
/// Arithmetic functions: Euler's $\varphi$, M&#246;bius $\mu$, divisor functions $\tau, \sigma_k$, Carmichael $\lambda$,
/// Jordan $J_k$, partition numbers and related classifications (perfect, abundant, amicable).
/// </summary>
/// <remarks>
/// Functions whose result can exceed the range of <see cref="long"/> (σ, σ_k, J_k, partitions, powers) use
/// checked arithmetic and throw <see cref="OverflowException"/> instead of returning silently wrong values.
/// </remarks>
public static partial class NumberTheoreticFunctions
{
    /// <summary>
    /// Euler's totient function φ(n) - counts integers up to n that are coprime to n
    /// </summary>
    public static long EulerTotient(long n)
    {
        if (n <= 0)
        {
            return 0;
        }

        if (n == 1)
        {
            return 1;
        }

        long result = n;

        // φ(n) = n * ∏(1 - 1/p) for all prime p|n; divide first so nothing overflows
        // (result stays divisible by every not-yet-processed prime factor).
        foreach (var prime in PrimeNumbers.PrimeFactorization(n).Keys)
        {
            result = result / prime * (prime - 1);
        }

        return result;
    }

    /// <summary>
    /// Möbius function μ(n)
    /// Returns:
    ///   1 if n is square-free with even number of prime factors
    ///  -1 if n is square-free with odd number of prime factors
    ///   0 if n has a squared prime factor
    /// </summary>
    public static int MoebiusFunction(long n)
    {
        if (n <= 0)
        {
            return 0;
        }

        if (n == 1)
        {
            return 1;
        }

        var factors = PrimeNumbers.PrimeFactorization(n);

        // Check for squared factors
        foreach (var exponent in factors.Values)
        {
            if (exponent > 1)
            {
                return 0;
            }
        }

        // Count number of distinct prime factors
        return factors.Count % 2 == 0 ? 1 : -1;
    }

    /// <summary>
    /// Number of divisors function τ(n) or d(n)
    /// </summary>
    public static long DivisorCount(long n)
    {
        if (n <= 0)
        {
            return 0;
        }

        if (n == 1)
        {
            return 1;
        }

        var factors = PrimeNumbers.PrimeFactorization(n);
        long count = 1;

        // τ(n) = ∏(e_i + 1) where n = ∏p_i^e_i
        foreach (var exponent in factors.Values)
        {
            count *= (exponent + 1);
        }

        return count;
    }

    /// <summary>
    /// Sum of divisors function σ(n)
    /// </summary>
    /// <exception cref="OverflowException">σ(n) does not fit into a <see cref="long"/> (only possible for n above ~1.5·10^18).</exception>
    public static long DivisorSum(long n)
    {
        if (n <= 0)
        {
            return 0;
        }

        return checked((long)DivisorSumWide(n));
    }

    /// <summary>σ(n) as a 128-bit value (never overflows for 64-bit n).</summary>
    private static UInt128 DivisorSumWide(long n)
    {
        if (n == 1)
        {
            return 1;
        }

        UInt128 sum = 1;

        // σ(n) = ∏(1 + p + … + p^e)
        foreach (var (prime, exponent) in PrimeNumbers.PrimeFactorization(n))
        {
            UInt128 term = 1, primeSum = 1;
            for (int i = 0; i < exponent; i++)
            {
                term *= (ulong)prime;
                primeSum += term;
            }

            sum *= primeSum;
        }

        return sum;
    }

    /// <summary>
    /// Sum of kth powers of divisors σ_k(n)
    /// </summary>
    /// <exception cref="OverflowException">The result does not fit into a <see cref="long"/>.</exception>
    public static long DivisorSumPower(long n, int k)
    {
        if (n <= 0)
        {
            return 0;
        }

        if (n == 1)
        {
            return 1;
        }

        if (k < 0)
        {
            throw new ArgumentException("Exponent must be non-negative");
        }

        // Multiplicative: σ_k(n) = ∏ (1 + p^k + … + p^(k·e)); no divisor enumeration needed.
        long sum = 1;
        foreach (var (prime, exponent) in PrimeNumbers.PrimeFactorization(n))
        {
            long pk = Power(prime, k);
            long term = 1, primeSum = 1;
            for (int i = 0; i < exponent; i++)
            {
                term = checked(term * pk);
                primeSum = checked(primeSum + term);
            }

            sum = checked(sum * primeSum);
        }

        return sum;
    }

    /// <summary>
    /// Get all divisors of n
    /// </summary>
    /// <remarks>Built from the prime factorization (at most ~10^5 divisors for 64-bit n); result is sorted ascending.</remarks>
    public static List<long> GetDivisors(long n)
    {
        var divisors = new List<long>();
        if (n <= 0)
        {
            return divisors;
        }

        divisors.Add(1);
        foreach (var (prime, exponent) in PrimeNumbers.PrimeFactorization(n))
        {
            int existing = divisors.Count;
            long pk = 1;
            for (int e = 1; e <= exponent; e++)
            {
                pk *= prime; // divides n, cannot overflow
                for (int i = 0; i < existing; i++)
                {
                    divisors.Add(divisors[i] * pk);
                }
            }
        }

        divisors.Sort();
        return divisors;
    }

    /// <summary>
    /// Liouville function λ(n)
    /// Returns (-1)^Ω(n) where Ω(n) is the number of prime factors with multiplicity
    /// </summary>
    public static int LiouvilleFunction(long n)
    {
        if (n <= 0)
        {
            return 0;
        }

        if (n == 1)
        {
            return 1;
        }

        var factors = PrimeNumbers.PrimeFactorization(n);
        int totalFactors = 0;

        foreach (var exponent in factors.Values)
        {
            totalFactors += exponent;
        }

        return totalFactors % 2 == 0 ? 1 : -1;
    }

    /// <summary>$\Lambda(n)$ ($\ln p$ if $n$ is a power of the prime $p$, else $0$) to <paramref name="digits"/> decimal places.</summary>
    public static Rational VonMangoldtFunction(long n, int digits)
    {
        if (n <= 1)
        {
            return Rational.Zero;
        }

        long p = 2;
        while (p * p <= n && n % p != 0)
        {
            p++;
        }

        p = n % p == 0 ? p : n;
        for (long m = n; m > 1; m /= p)
        {
            if (m % p != 0)
            {
                return Rational.Zero;
            }
        }

        return RationalMath.Ln(p, digits);
    }

    /// <summary>
    /// Von Mangoldt function Λ(n)
    /// Returns log(p) if n = p^k for some prime p and k ≥ 1, otherwise 0
    /// </summary>
    public static double VonMangoldtFunction(long n)
    {
        if (n <= 1)
        {
            return 0;
        }

        var factors = PrimeNumbers.PrimeFactorization(n);

        // Check if n is a prime power
        if (factors.Count == 1)
        {
            var prime = factors.Keys.First();
            return Math.Log(prime);
        }

        return 0;
    }

    /// <summary>
    /// Checks if n is a perfect number (equals sum of proper divisors)
    /// </summary>
    public static bool IsPerfectNumber(long n)
    {
        if (n <= 1)
        {
            return false;
        }

        return DivisorSumWide(n) == 2 * (UInt128)(ulong)n;
    }

    /// <summary>
    /// Checks if n is an abundant number (sum of proper divisors > n)
    /// </summary>
    public static bool IsAbundantNumber(long n)
    {
        if (n <= 1)
        {
            return false;
        }

        return DivisorSumWide(n) > 2 * (UInt128)(ulong)n;
    }

    /// <summary>
    /// Checks if n is a deficient number (sum of proper divisors &lt; n)
    /// </summary>
    /// <remarks>1 is deficient (its sum of proper divisors is 0 &lt; 1); n ≤ 0 is not.</remarks>
    public static bool IsDeficientNumber(long n)
    {
        if (n <= 0)
        {
            return false;
        }

        if (n == 1)
        {
            return true;
        }

        return DivisorSumWide(n) < 2 * (UInt128)(ulong)n;
    }

    /// <summary>
    /// Carmichael's lambda function λ(n)
    /// </summary>
    public static long CarmichaelLambda(long n)
    {
        if (n <= 0)
        {
            return 0;
        }

        if (n == 1)
        {
            return 1;
        }

        var factors = PrimeNumbers.PrimeFactorization(n);
        long lambda = 1;

        foreach (var (prime, exponent) in factors)
        {
            long component;
            if (prime == 2 && exponent >= 3)
            {
                component = Power(2, exponent - 2);
            }
            else
            {
                component = Power(prime, exponent - 1) * (prime - 1);
            }
            lambda = LCM(lambda, component);
        }

        return lambda;
    }

    /// <summary>
    /// Partition function p(n) - number of ways to write n as sum of positive integers
    /// Uses Euler's pentagonal number theorem, O(n^1.5) instead of O(n^2).
    /// </summary>
    /// <exception cref="OverflowException">p(n) does not fit into a <see cref="long"/> (n ≥ 417 or so).</exception>
    public static long PartitionFunction(int n)
    {
        if (n < 0)
        {
            return 0;
        }

        if (n == 0)
        {
            return 1;
        }

        // p(m) = Σ_{k≥1} (-1)^(k+1) [ p(m - k(3k-1)/2) + p(m - k(3k+1)/2) ]
        var p = new long[n + 1];
        p[0] = 1;

        for (int m = 1; m <= n; m++)
        {
            Int128 sum = 0;
            for (int k = 1; ; k++)
            {
                long g1 = (long)k * (3 * k - 1) / 2;
                if (g1 > m)
                {
                    break;
                }

                Int128 term = p[(int)(m - g1)];
                long g2 = g1 + k;
                if (g2 <= m)
                {
                    term += p[(int)(m - g2)];
                }

                sum += (k & 1) != 0 ? term : -term;
            }

            p[m] = checked((long)sum);
        }

        return p[n];
    }

    /// <summary>
    /// Checks if two numbers are amicable (sum of divisors of each equals the other)
    /// </summary>
    public static bool AreAmicableNumbers(long a, long b)
    {
        if (a <= 0 || b <= 0 || a == b)
        {
            return false;
        }

        UInt128 sumA = DivisorSumWide(a) - (ulong)a; // Sum of proper divisors
        UInt128 sumB = DivisorSumWide(b) - (ulong)b;

        return sumA == (ulong)b && sumB == (ulong)a;
    }

    /// <summary>
    /// Finds amicable pairs up to n
    /// </summary>
    /// <remarks>
    /// For n up to 5·10^7 a divisor-sum sieve computes all proper-divisor sums in O(n log n) total;
    /// above that, factorization-based σ is used per candidate (memory-bounded).
    /// </remarks>
    public static List<(long, long)> FindAmicablePairs(long n)
    {
        var pairs = new List<(long, long)>();
        if (n < 2)
        {
            return pairs;
        }

        if (n <= 50_000_000)
        {
            int limit = (int)n;
            var s = new uint[limit + 1]; // s[i] = sum of proper divisors of i (< 5n, fits uint for n ≤ 5·10^7)
            for (int d = 1; d <= limit / 2; d++)
            {
                for (int m = 2 * d; m <= limit; m += d)
                {
                    s[m] += (uint)d;
                }
            }

            for (int i = 2; i <= limit; i++)
            {
                uint partner = s[i];
                if (partner > i && partner <= limit && s[partner] == i)
                {
                    pairs.Add((i, partner));
                }
            }

            return pairs;
        }

        for (long i = 2; i <= n; i++)
        {
            ulong sum = (ulong)(DivisorSumWide(i) - (ulong)i);
            if (sum > (ulong)i && sum <= (ulong)n && DivisorSumWide((long)sum) - sum == (ulong)i)
            {
                pairs.Add((i, (long)sum));
            }
        }

        return pairs;
    }

    /// <summary>
    /// Jordan's totient function J_k(n)
    /// Generalization of Euler's totient function
    /// </summary>
    /// <remarks>Computed as ∏ p^(k(e-1))·(p^k - 1); throws <see cref="OverflowException"/> if J_k(n) exceeds the long range.</remarks>
    public static long JordanTotient(long n, int k)
    {
        if (n <= 0)
        {
            return 0;
        }

        if (n == 1)
        {
            return 1;
        }

        if (k < 0)
        {
            throw new ArgumentException("Exponent must be non-negative");
        }

        long result = 1;

        foreach (var (prime, exponent) in PrimeNumbers.PrimeFactorization(n))
        {
            long pk = Power(prime, k);
            result = checked(result * Power(pk, exponent - 1) * (pk - 1));
        }

        return result;
    }

    private static readonly object TauLock = new();
    private static BigInteger[] _tauSeries = [];   // _tauSeries[k] = coefficient of q^k in prod (1 - q^m)^24

    /// <summary>
    /// Ramanujan's tau function $\tau(n)$, the coefficients of $\Delta(q) = q\prod_{m \ge 1}(1 - q^m)^{24} = \sum_{n \ge 1} \tau(n) q^n$
    /// ($\tau(1) = 1$, $\tau(2) = -24$, $\tau(3) = 252$, $\tau(4) = -1472$, ...), as an exact big integer.
    /// </summary>
    /// <remarks>
    /// By Jacobi's identity $\prod (1 - q^m)^3 = \sum_{k \ge 0} (-1)^k (2k+1) q^{k(k+1)/2}$ the product is the eighth
    /// power of a sparse series, which is formed by three truncated squarings. The coefficient table is cached
    /// and extended on demand; the cost is $O(n^2)$ big-integer operations for the first call with a given $n$.
    /// Results satisfy multiplicativity $\tau(mn) = \tau(m)\tau(n)$ for coprime $m, n$, the Hecke relation
    /// $\tau(p^{k+1}) = \tau(p)\tau(p^k) - p^{11}\tau(p^{k-1})$ and the congruence $\tau(n) \equiv \sigma_{11}(n) \pmod{691}$.
    /// </remarks>
    /// <returns>$\tau(n)$ for $n \ge 1$, and $0$ for $n \le 0$.</returns>
    public static BigInteger RamanujanTauBig(int n)
    {
        if (n <= 0)
        {
            return BigInteger.Zero;
        }

        lock (TauLock)
        {
            if (_tauSeries.Length < n)
            {
                _tauSeries = ComputeEtaPower24(Math.Max(n, 2 * _tauSeries.Length));
            }

            if (Steps.IsRecording)
            {
                Steps.AddValue($"Coefficient of q^{n} in q * prod (1 - q^m)^24", $@"\tau({n})", new AxiomSharp.Core.NumberSystems.Rational(_tauSeries[n - 1]));
            }

            return _tauSeries[n - 1];
        }
    }

    /// <summary>
    /// Ramanujan's tau function $\tau(n)$ as a <see cref="long"/>; see <see cref="RamanujanTauBig"/>.
    /// </summary>
    /// <exception cref="OverflowException">$\lvert\tau(n)\rvert$ does not fit into 63 bits (from about $n \approx 1500$ on).</exception>
    public static long RamanujanTau(int n)
    {
        return checked((long)RamanujanTauBig(n));
    }

    /// <summary>Coefficients of $\prod (1-q^m)^{24}$ up to and including $q^{count-1}$.</summary>
    private static BigInteger[] ComputeEtaPower24(int count)
    {
        // J = prod (1 - q^m)^3 = sum (-1)^k (2k+1) q^{k(k+1)/2}
        var j = new BigInteger[count];
        for (long k = 0; ; k++)
        {
            long e = k * (k + 1) / 2;
            if (e >= count)
            {
                break;
            }

            j[e] = (k & 1) == 0 ? 2 * k + 1 : -(2 * k + 1);
        }
        var j2 = MultiplyTruncated(j, j, count);
        var j4 = MultiplyTruncated(j2, j2, count);
        return MultiplyTruncated(j4, j4, count);
    }

    private static BigInteger[] MultiplyTruncated(BigInteger[] a, BigInteger[] b, int count)
    {
        var result = new BigInteger[count];
        for (int i = 0; i < count; i++)
        {
            if (a[i].IsZero)
            {
                continue;
            }

            for (int k = 0; i + k < count; k++)
            {
                if (!b[k].IsZero)
                {
                    result[i + k] += a[i] * b[k];
                }
            }
        }
        return result;
    }

    // Helper methods

    /// <summary>
    /// Greatest common divisor (Euclid on magnitudes; safe for long.MinValue)
    /// </summary>
    /// <exception cref="OverflowException">The result is 2^63 (only for GCD(long.MinValue, 0 or long.MinValue)).</exception>
    public static long GCD(long a, long b)
    {
        if (Steps.IsRecording)
        {
            return GcdWithSteps(a, b);
        }

        return checked((long)GcdU(Magnitude(a), Magnitude(b)));
    }

    /// <summary>Euclid's algorithm with one step per division with remainder: $a = q b + r$.</summary>
    private static long GcdWithSteps(long a, long b)
    {
        ulong x = Magnitude(a), y = Magnitude(b);
        while (y != 0)
        {
            Steps.AddFormula($"Divide {x} by {y}", $@"{x} = {x / y} \cdot {y} + {x % y}", rule: "Euclidean algorithm");
            (x, y) = (y, x % y);
        }
        Steps.AddFormula("The last non-zero remainder is the gcd", $@"\gcd({a}, {b}) = {x}", rule: "Euclidean algorithm");
        return checked((long)x);
    }

    private static ulong Magnitude(long v) => v < 0 ? (ulong)(-(v + 1)) + 1 : (ulong)v;

    /// <summary>Euclidean GCD on unsigned 64-bit values.</summary>
    /// <remarks>
    /// Measured against a binary (Stein) GCD built on <see cref="BitOperations.TrailingZeroCount(ulong)"/>:
    /// on current x64 CPUs (fast 64-bit hardware divider) plain Euclid with unsigned remainder was ~25% faster.
    /// </remarks>
    internal static ulong GcdU(ulong a, ulong b)
    {
        while (b != 0)
        {
            (a, b) = (b, a % b);
        }

        return a;
    }

    /// <summary>
    /// Least common multiple
    /// </summary>
    /// <exception cref="OverflowException">The result does not fit into a <see cref="long"/>.</exception>
    public static long LCM(long a, long b)
    {
        if (a == 0 || b == 0)
        {
            return 0;
        }
        // Divide first: a/gcd(a,b) * b, so only a genuinely too-large result overflows.
        return Math.Abs(checked(a / GCD(a, b) * b));
    }

    /// <summary>
    /// Power function for long integers (checked: throws <see cref="OverflowException"/> on overflow)
    /// </summary>
    private static long Power(long baseNum, int exp)
    {
        if (exp < 0)
        {
            throw new ArgumentException("Exponent must be non-negative");
        }

        long result = 1;
        while (true)
        {
            if ((exp & 1) != 0)
            {
                result = checked(result * baseNum);
            }

            exp >>= 1;
            if (exp == 0)
            {
                return result;
            }

            baseNum = checked(baseNum * baseNum); // skipped after the last bit, so no spurious overflow
        }
    }
}
