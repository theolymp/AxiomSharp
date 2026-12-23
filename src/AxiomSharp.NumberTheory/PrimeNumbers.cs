using System.Numerics;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.NumberTheory;

/// <summary>
/// Primes: deterministic primality testing, factorization, prime counting and generation.
/// </summary>
public static partial class PrimeNumbers
{
    // All primes up to 317; every composite below 331^2 = 109561 has a factor in this table.
    private static ReadOnlySpan<ushort> SmallPrimes =>
    [
        2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37, 41, 43, 47, 53, 59, 61, 67, 71,
        73, 79, 83, 89, 97, 101, 103, 107, 109, 113, 127, 131, 137, 139, 149, 151,
        157, 163, 167, 173, 179, 181, 191, 193, 197, 199, 211, 223, 227, 229, 233,
        239, 241, 251, 257, 263, 269, 271, 277, 281, 283, 293, 307, 311, 313, 317
    ];

    private const long NoSmallFactorPrimeBound = 331L * 331L;

    // Deterministic Miller-Rabin witnesses: the first 12 primes are sufficient for all n < 3.186e23 (> 2^64).
    private static ReadOnlySpan<ulong> Witnesses => [2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37];

    // Jaeschke / Sorenson-Webster: bases {2, 7, 61} are exact for all n < 4,759,123,141.
    private static ReadOnlySpan<ulong> WitnessesBelow2Pow32 => [2, 7, 61];
    private const long ThreeBaseLimit = 4_759_123_141L;

    /// <summary>
    /// Checks if a number is prime
    /// </summary>
    /// <remarks>
    /// Trial division by the primes up to 317, then the deterministic <see cref="MillerRabin"/> test
    /// (exact for every 64-bit value) instead of O(√n) trial division.
    /// </remarks>
    public static bool IsPrime(long n)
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

        if (n < NoSmallFactorPrimeBound)
        {
            return true;
        }

        return IsStrongProbablePrimeToAllBases(n);
    }

    /// <summary>
    /// Miller-Rabin primality test
    /// </summary>
    /// <param name="n">Number to test.</param>
    /// <param name="k">
    /// Kept for API compatibility and ignored: for 64-bit integers the test is run with a fixed witness set
    /// ({2,3,5,7,11,13,17,19,23,29,31,37}) that is proven sufficient, so the result is deterministic and exact
    /// (no random witnesses, no error probability).
    /// </param>
    public static bool MillerRabin(long n, int k = 5)
    {
        if (n <= 1)
        {
            return false;
        }

        foreach (ulong p in Witnesses)
        {
            if ((ulong)n == p)
            {
                return true;
            }

            if ((ulong)n % p == 0)
            {
                return false;
            }
        }

        return IsStrongProbablePrimeToAllBases(n);
    }

    /// <summary>Miller-Rabin for odd n having no prime factor ≤ 37 (so every witness is in (1, n)).</summary>
    private static bool IsStrongProbablePrimeToAllBases(long nSigned)
    {
        ulong n = (ulong)nSigned;
        var mont = new ModularArithmetic.Montgomery(n);

        ulong nm1 = n - 1;
        int r = BitOperations.TrailingZeroCount(nm1);
        ulong d = nm1 >> r;

        ulong one = mont.One;
        ulong minusOne = n - one;

        ReadOnlySpan<ulong> bases = n < (ulong)ThreeBaseLimit ? WitnessesBelow2Pow32 : Witnesses;
        foreach (ulong a in bases)
        {
            ulong am = mont.ToMont(a % n);
            if (am == 0)
            {
                continue;
            }

            // x = a^d (Montgomery form)
            ulong x = one;
            ulong b = am;
            for (ulong e = d; e != 0; e >>= 1)
            {
                if ((e & 1) != 0)
                {
                    x = mont.Mul(x, b);
                }

                if (e > 1)
                {
                    b = mont.Mul(b, b);
                }
            }

            if (x == one || x == minusOne)
            {
                continue;
            }

            bool composite = true;
            for (int i = 1; i < r; i++)
            {
                x = mont.Mul(x, x);
                if (x == minusOne) { composite = false; break; }
            }

            if (composite)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Sieve of Eratosthenes for generating primes up to n
    /// </summary>
    /// <remarks>Odd-only sieve (half the memory); supports n up to about 4.29·10^9.</remarks>
    public static List<long> SieveOfEratosthenes(long n)
    {
        if (n < 2)
        {
            return new List<long>();
        }

        var sieve = OddSieve(n); // sieve[k] <=> 2k+1 is prime
        long kMax = (n - 1) / 2;

        var primes = new List<long>(EstimatePrimeCount(n)) { 2 };
        var words = sieve.Words;
        for (int w = 0; w < words.Length; w++)
        {
            ulong bits = words[w];
            while (bits != 0)
            {
                int bit = System.Numerics.BitOperations.TrailingZeroCount(bits);
                bits &= bits - 1;
                long k = ((long)w << 6) + bit;
                if (k != 0)
                {
                    primes.Add(2 * k + 1);
                }
            }
        }

        return primes;
    }

    /// <summary>Upper bound for π(n) (Rosser-Schoenfeld: π(n) &lt; 1.25506 n / ln n for n ≥ 17).</summary>
    private static int EstimatePrimeCount(long n)
    {
        if (n < 17)
        {
            return 8;
        }

        double est = 1.25506 * n / Math.Log(n) + 8;
        return est > Array.MaxLength ? Array.MaxLength : (int)est;
    }

    /// <summary>Odd-only sieve as a bit set: bit k is set iff 2k+1 is prime (k ≥ 1); bit 0 (the number 1) is clear, bits above kMax are clear.</summary>
    private static OddSieveBits OddSieve(long n)
    {
        long kMax = (n - 1) / 2;
        if (kMax + 1 > Array.MaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "n is too large for an in-memory sieve; use PrimePi to count primes.");
        }

        long length = kMax + 1;
        var words = new ulong[(length + 63) >> 6];
        words.AsSpan().Fill(ulong.MaxValue);
        words[0] &= ~1UL;
        if ((length & 63) != 0)
        {
            words[^1] &= (1UL << (int)(length & 63)) - 1;
        }

        for (long k = 1; ; k++)
        {
            long p = 2 * k + 1;
            long start = (p * p - 1) / 2;
            if (start > kMax)
            {
                break;
            }

            if ((words[k >> 6] >> (int)(k & 63) & 1) == 0)
            {
                continue;
            }

            for (long j = start; j <= kMax; j += p)
            {
                words[j >> 6] &= ~(1UL << (int)(j & 63));
            }
        }

        return new OddSieveBits(words, length);
    }

    private readonly record struct OddSieveBits(ulong[] Words, long Length)
    {
        public bool this[long k] => (Words[k >> 6] >> (int)(k & 63) & 1) != 0;
    }

    /// <summary>
    /// The factorisation $n = \pm p_1^{e_1} \cdots p_k^{e_k}$ as a <see cref="Factored{R, U}"/>: unit $\pm 1$ (the sign of
    /// $n$), primes in ascending order, all marked irreducible (the same factors as <see cref="PrimeFactorization(long)"/>).
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="n"/> is 0 or <see cref="long.MinValue"/>.</exception>
    public static Factored<long, int> Factor(long n)
    {
        if (n == 0)
        {
            throw new ArgumentException("0 has no factorisation.", nameof(n));
        }

        if (n == long.MinValue)
        {
            throw new ArgumentException("|n| must fit into a long; use the BigInteger overload.", nameof(n));
        }

        return new(Math.Sign(n), [.. PrimeFactorization(Math.Abs(n)).Select(kv => new FactorPower<long>(kv.Key, kv.Value, true))]);
    }

    /// <summary>
    /// Prime factorization
    /// </summary>
    /// <remarks>
    /// Trial division by small primes, then Miller-Rabin and Pollard-Brent rho for the cofactor, so
    /// 64-bit semiprimes are factored in milliseconds instead of O(√n). Keys are inserted in ascending order.
    /// </remarks>
    public static Dictionary<long, int> PrimeFactorization(long n)
    {
        var factors = new Dictionary<long, int>();

        if (n <= 1)
        {
            return factors;
        }

        var found = new List<long>(8);

        int tz = BitOperations.TrailingZeroCount(n);
        for (int i = 0; i < tz; i++)
        {
            found.Add(2);
        }

        n >>= tz;

        foreach (int p in SmallPrimes[1..])
        {
            if ((long)p * p > n)
            {
                break;
            }

            while (n % p == 0)
            {
                found.Add(p);
                n /= p;
            }
        }

        if (n > 1)
        {
            FactorLarge(n, found);
        }

        found.Sort();
        foreach (long f in found)
        {
            factors[f] = factors.GetValueOrDefault(f, 0) + 1;
        }

        return factors;
    }

    /// <summary>Recursively splits n (no prime factor ≤ 317, or prime) into primes.</summary>
    private static void FactorLarge(long n, List<long> primes)
    {
        if (n == 1)
        {
            return;
        }

        if (IsPrime(n))
        {
            primes.Add(n);
            return;
        }

        long d = PollardRho(n);
        FactorLarge(d, primes);
        FactorLarge(n / d, primes);
    }

    /// <summary>
    /// Pollard's rho algorithm for factorization
    /// </summary>
    /// <remarks>
    /// Returns a nontrivial factor of composite n, 2 for even n, and n itself for n ≤ 1 or prime n.
    /// Uses Brent's cycle detection with batched gcds and Montgomery arithmetic (no overflow for any 64-bit n);
    /// deterministic (fixed start value, polynomial constants c = 1, 2, 3, …).
    /// </remarks>
    public static long PollardRho(long n)
    {
        if (n <= 1)
        {
            return n;
        }

        if ((n & 1) == 0)
        {
            return 2;
        }

        foreach (int p in SmallPrimes[1..])
        {
            if (n == p)
            {
                return n;
            }

            if (n % p == 0)
            {
                return p;
            }
        }

        if (n < NoSmallFactorPrimeBound)
        {
            return n;
        }

        if (IsStrongProbablePrimeToAllBases(n))
        {
            return n;
        }

        long root = ISqrt(n);
        if (root * root == n)
        {
            return root;
        }

        var mont = new ModularArithmetic.Montgomery((ulong)n);
        for (ulong c = 1; ; c++)
        {
            ulong d = BrentRho(mont, mont.ToMont(c));
            if (d != 1 && d != (ulong)n)
            {
                return (long)d;
            }
        }
    }

    private static ulong BrentRho(in ModularArithmetic.Montgomery mont, ulong c)
    {
        const int batch = 128;
        ulong n = mont.N;
        ulong y = mont.ToMont(2), x = y, ys = y, q = mont.One, g = 1;
        long r = 1;

        do
        {
            x = y;
            for (long i = 0; i < r; i++)
            {
                y = mont.Add(mont.Mul(y, y), c);
            }

            long k = 0;
            do
            {
                ys = y;
                long steps = Math.Min(batch, r - k);
                for (long i = 0; i < steps; i++)
                {
                    y = mont.Add(mont.Mul(y, y), c);
                    q = mont.Mul(q, x > y ? x - y : y - x);
                }

                g = NumberTheoreticFunctions.GcdU(q, n);
                k += batch;
            } while (k < r && g == 1);

            r <<= 1;
        } while (g == 1);

        if (g == n)
        {
            // The batched product hit a multiple of n: redo the last batch one step at a time.
            do
            {
                ys = mont.Add(mont.Mul(ys, ys), c);
                g = NumberTheoreticFunctions.GcdU(x > ys ? x - ys : ys - x, n);
            } while (g == 1);
        }

        return g;
    }

    /// <summary>Floor of the square root of n (n ≥ 0), exact for all longs.</summary>
    private static long ISqrt(long n)
    {
        long r = (long)Math.Sqrt(n);
        while ((ulong)r * (ulong)r > (ulong)n)
        {
            r--;
        }

        while ((ulong)(r + 1) * (ulong)(r + 1) <= (ulong)n)
        {
            r++;
        }

        return r;
    }

    /// <summary>
    /// Counts the number of primes less than or equal to n
    /// </summary>
    /// <remarks>
    /// Segmented odd-only sieve that counts as it goes: no List&lt;long&gt; is materialized and memory stays
    /// at O(√n), so n is not limited by array sizes.
    /// </remarks>
    public static long PrimePi(long n)
    {
        if (n < 2)
        {
            return 0;
        }

        if (n < 3)
        {
            return 1;
        }

        const int segmentSize = 1 << 17; // 128 KiB of flags, L2-resident

        long kMax = (n - 1) / 2;
        long sqrtN = ISqrt(n);

        // Odd base primes up to √n
        var small = OddSieve(sqrtN);
        var basePrimes = new List<long>();
        for (long k = 1; k < small.Length; k++)
        {
            if (small[k])
            {
                basePrimes.Add(2 * k + 1);
            }
        }

        long count = 1; // the prime 2
        var seg = new bool[segmentSize];

        for (long k0 = 1; k0 <= kMax; k0 += segmentSize)
        {
            int len = (int)Math.Min(segmentSize, kMax - k0 + 1);
            Span<bool> s = seg.AsSpan(0, len);
            s.Fill(true);

            long lowV = 2 * k0 + 1;
            long highV = 2 * (k0 + len - 1) + 1;

            foreach (long p in basePrimes)
            {
                long pp = p * p;
                if (pp > highV)
                {
                    break;
                }

                long v = pp;
                if (v < lowV)
                {
                    v = (lowV + p - 1) / p * p;
                    if ((v & 1) == 0)
                    {
                        v += p;
                    }
                }

                for (long j = (v - 1) / 2 - k0; j < len; j += p)
                {
                    s[(int)j] = false;
                }
            }

            count += s.Count(true);
        }

        return count;
    }

    /// <summary>
    /// Gets the nth prime number
    /// </summary>
    public static long NthPrime(int n)
    {
        if (n <= 0)
        {
            throw new ArgumentException("n must be positive");
        }

        if (n == 1)
        {
            return 2;
        }

        // Rosser: p_n < n (ln n + ln ln n) for n ≥ 6, so one sieve is always enough.
        long upperBound = n < 6 ? 13 : (long)(n * (Math.Log(n) + Math.Log(Math.Log(n)))) + 3;

        var sieve = OddSieve(upperBound);
        int remaining = n - 1; // the prime 2 is the first
        for (long k = 1; k < sieve.Length; k++)
        {
            if (sieve[k] && --remaining == 0)
            {
                return 2 * k + 1;
            }
        }

        throw new InvalidOperationException("Prime bound too small."); // unreachable
    }

    /// <summary>
    /// Checks if two numbers are coprime (relatively prime)
    /// </summary>
    public static bool AreCoprime(long a, long b)
    {
        return NumberTheoreticFunctions.GCD(a, b) == 1;
    }

    /// <summary>
    /// Finds the next prime after n
    /// </summary>
    /// <exception cref="OverflowException">There is no prime above n that fits into a <see cref="long"/>.</exception>
    public static long NextPrime(long n)
    {
        if (n < 2)
        {
            return 2;
        }

        long candidate = checked(n + 1);
        if (candidate % 2 == 0)
        {
            candidate = checked(candidate + 1);
        }

        while (!IsPrime(candidate))
        {
            candidate = checked(candidate + 2);
        }

        return candidate;
    }

    /// <summary>
    /// Finds the previous prime before n
    /// </summary>
    public static long? PreviousPrime(long n)
    {
        if (n <= 2)
        {
            return null;
        }

        if (n == 3)
        {
            return 2;
        }

        long candidate = n - 1;
        if (candidate % 2 == 0)
        {
            candidate--;
        }

        while (candidate >= 2 && !IsPrime(candidate))
        {
            candidate -= 2;
        }

        return candidate >= 2 ? candidate : null;
    }

    /// <summary>
    /// Generates twin primes up to n
    /// Twin primes are pairs (p, p+2) where both are prime
    /// </summary>
    public static List<(long, long)> TwinPrimes(long n)
    {
        var twins = new List<(long, long)>();
        var primes = SieveOfEratosthenes(n);

        for (int i = 0; i < primes.Count - 1; i++)
        {
            if (primes[i + 1] - primes[i] == 2)
            {
                twins.Add((primes[i], primes[i + 1]));
            }
        }

        return twins;
    }

    /// <summary>
    /// Checks if n is a Mersenne prime (2^p - 1 where p is prime)
    /// </summary>
    public static bool IsMersennePrime(long n)
    {
        if (!IsPrime(n))
        {
            return false;
        }

        // Check if n + 1 is a power of 2 (n < long.MaxValue here: long.MaxValue = 7^2·73·… is composite)
        long m = n + 1;
        return (m & (m - 1)) == 0;
    }

    /// <summary>
    /// Lucas-Lehmer test for Mersenne primes
    /// Tests if 2^p - 1 is prime for prime p
    /// </summary>
    /// <remarks>Exact for any exponent: 64-bit arithmetic for p ≤ 62, BigInteger beyond.</remarks>
    public static bool LucasLehmerTest(int p)
    {
        if (p == 2)
        {
            return true;
        }

        if (!IsPrime(p))
        {
            return false;
        }

        if (p <= 62)
        {
            ulong M = (1UL << p) - 1; // 2^p - 1
            ulong s = 4;

            for (int i = 0; i < p - 2; i++)
            {
                s = ModularArithmetic.MulMod(s, s, M) + M - 2; // < 2M
                if (s >= M)
                {
                    s -= M;
                }
            }

            return s == 0;
        }
        else
        {
            BigInteger M = (BigInteger.One << p) - 1;
            BigInteger s = 4;

            for (int i = 0; i < p - 2; i++)
            {
                s = s * s - 2;
                if (s.Sign < 0)
                {
                    s += M;
                }
                // reduce modulo 2^p - 1 by folding
                s = (s & M) + (s >> p);
                s = (s & M) + (s >> p);
                if (s >= M)
                {
                    s -= M;
                }
            }

            return s.IsZero;
        }
    }

    /// <summary>
    /// Checks if n is a Fermat number (2^(2^k) + 1)
    /// </summary>
    public static bool IsFermatNumber(long n)
    {
        if (n <= 2)
        {
            return false;
        }

        long m = n - 1;
        // m must be a power of two, 2^e ...
        if ((m & (m - 1)) != 0)
        {
            return false;
        }

        // ... whose exponent e is itself a power of two
        int e = BitOperations.TrailingZeroCount(m);
        return (e & (e - 1)) == 0;
    }

    /// <summary>
    /// Goldbach decomposition - expresses even n > 2 as sum of two primes
    /// </summary>
    public static (long, long)? GoldbachDecomposition(long n)
    {
        if (n <= 2 || n % 2 != 0)
        {
            return null;
        }

        if (n == 4)
        {
            return (2, 2);
        }

        // n even > 4: both primes are odd, so only odd p need to be tried
        for (long p = 3; p <= n / 2; p += 2)
        {
            if (IsPrime(p) && IsPrime(n - p))
            {
                return (p, n - p);
            }
        }

        return null; // Should never happen for even n > 2 (Goldbach's conjecture)
    }
}
