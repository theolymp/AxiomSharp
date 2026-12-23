using System.Numerics;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

/// <summary>
/// Regression tests for 64-bit overflow, deterministic Miller-Rabin and the sieve/factorization rewrites.
/// </summary>
public class NumberTheoryLargeValueTests
{
    private const long TwoPow61Minus1 = (1L << 61) - 1;     // Mersenne prime M61
    private const long TwoPow62Minus57 = (1L << 62) - 57;   // largest prime below 2^62
    private const long TwoPow63Minus25 = long.MaxValue - 24; // largest prime below 2^63

    public static IEnumerable<object[]> LargeModuli() =>
    [
        [(1L << 62) - 57],
        [1L << 62],
        [(1L << 62) + 1],
        [long.MaxValue],
        [long.MaxValue - 24],
        [3_037_000_500L],        // smallest m with m^2 > long.MaxValue
        [4_294_967_311L],        // first prime > 2^32
        [4_294_967_296L],        // 2^32 (even, boundary of the 64-bit fast path)
        [4_294_967_295L],        // 2^32 - 1
    ];

    [Theory]
    [MemberData(nameof(LargeModuli))]
    public void ModMul_MatchesBigInteger_ForLargeModuli(long m)
    {
        long[] values = [0, 1, 2, m - 1, m / 2, m / 3 + 12345, -1, -m + 1, long.MaxValue, long.MinValue + 1, 6_074_000_999L];
        foreach (long a in values)
        {
            foreach (long b in values)
            {
                BigInteger bm = m;
                var expected = (long)(((a % bm + bm) % bm) * ((b % bm + bm) % bm) % bm);
                Assert.Equal(expected, ModularArithmetic.ModMul(a, b, m));
            }
        }
    }

    [Fact]
    public void ModMul_OldOverflowCase_IsFixed()
    {
        // (2^62 - 57 - 1)^2 mod (2^62 - 57) = 1; the old 64-bit product wrapped to garbage.
        long m = TwoPow62Minus57;
        Assert.Equal(1, ModularArithmetic.ModMul(m - 1, m - 1, m));
        Assert.Equal(1, ModularArithmetic.ModMul(-1, -1, m));
    }

    [Theory]
    [MemberData(nameof(LargeModuli))]
    public void ModPow_MatchesBigInteger_ForLargeModuli(long m)
    {
        long[] bases = [0, 1, 2, 3, m - 1, m / 2 + 1, 123_456_789_012_345L % m, -7];
        long[] exps = [0, 1, 2, 3, 65537, m - 1, m - 2, long.MaxValue];
        foreach (long b in bases)
        {
            foreach (long e in exps)
            {
                var bb = BigInteger.Remainder(b, m);
                if (bb.Sign < 0)
                {
                    bb += m;
                }

                var expected = (long)BigInteger.ModPow(bb, e, m);
                Assert.Equal(expected, ModularArithmetic.ModPow(b, e, m));
            }
        }
    }

    [Fact]
    public void ModPow_FermatLittleTheorem_HoldsForLargePrimes()
    {
        foreach (long p in new[] { TwoPow61Minus1, TwoPow62Minus57, TwoPow63Minus25 })
        {
            Assert.Equal(1, ModularArithmetic.ModPow(2, p - 1, p));
        }
    }

    [Fact]
    public void ModAddSub_DoNotOverflow_ForHugeModulus()
    {
        long m = long.MaxValue;
        Assert.Equal(m - 2, ModularArithmetic.ModAdd(m - 1, m - 1, m));
        Assert.Equal(1, ModularArithmetic.ModSub(m - 1, m - 2, m));
        Assert.Equal(m - 1, ModularArithmetic.ModSub(0, 1, m));
        Assert.Equal(m - 1, ModularArithmetic.ModAdd(-1, 0, m));
    }

    [Fact]
    public void ModInverse_LargeModulus()
    {
        long m = TwoPow62Minus57;
        long a = 1_234_567_890_123_456_789L;
        long inv = ModularArithmetic.ModInverse(a, m)!.Value;
        Assert.Equal(1, ModularArithmetic.ModMul(a, inv, m));
        Assert.Equal(inv, ModularArithmetic.ModInverse(a - m, m)!.Value);
    }

    [Fact]
    public void SolveLinearCongruence_LargeModulus_SolutionsAreValid()
    {
        long m = TwoPow62Minus57;
        var sol = ModularArithmetic.SolveLinearCongruence(-3, 5, m);
        Assert.NotNull(sol);
        Assert.Single(sol!);
        Assert.Equal(ModularArithmetic.ModAdd(5, 0, m), ModularArithmetic.ModMul(-3, sol[0], m));
    }

    [Fact]
    public void ChineseRemainderTheorem_LargeModuli()
    {
        long[] moduli = [1_000_000_007L, 998_244_353L, 3L]; // product ~ 3e18 < 2^63
        long[] rem = [123_456_789, 987_654_321, 2];
        long x = ModularArithmetic.ChineseRemainderTheorem(rem, moduli)!.Value;
        for (int i = 0; i < moduli.Length; i++)
        {
            Assert.Equal(rem[i] % moduli[i], x % moduli[i]);
        }
    }

    [Fact]
    public void ChineseRemainderTheorem_ProductOverflow_ThrowsInsteadOfWrongAnswer()
    {
        long[] moduli = [4_294_967_291L, 4_294_967_279L, 4_294_967_231L];
        Assert.Throws<OverflowException>(() => ModularArithmetic.ChineseRemainderTheorem([1, 2, 3], moduli));
    }

    [Fact]
    public void ModSqrt_LargePrimes()
    {
        foreach (long p in new[] { TwoPow61Minus1, TwoPow62Minus57 })
        {
            long x = 123_456_789_123L % p;
            long a = ModularArithmetic.ModMul(x, x, p);
            long r = ModularArithmetic.ModSqrt(a, p)!.Value;
            Assert.Equal(a, ModularArithmetic.ModMul(r, r, p));
        }
        // p ≡ 1 (mod 4) with a large 2-adic valuation exercises the Tonelli-Shanks loop
        long ts = 4_179_340_454_199_820_289L; // 29 · 2^57 + 1 (prime)
        Assert.True(PrimeNumbers.IsPrime(ts));
        long y = 987_654_321L;
        long sq = ModularArithmetic.ModMul(y, y, ts);
        long root = ModularArithmetic.ModSqrt(sq, ts)!.Value;
        Assert.Equal(sq, ModularArithmetic.ModMul(root, root, ts));
    }

    [Fact]
    public void ModSqrt_Zero_IsZero() => Assert.Equal(0, ModularArithmetic.ModSqrt(0, 13));

    [Fact]
    public void JacobiSymbol_NegativeA_UsesResidue()
    {
        // (-1/p) = 1 iff p ≡ 1 mod 4
        Assert.Equal(1, ModularArithmetic.JacobiSymbol(-1, 13));
        Assert.Equal(-1, ModularArithmetic.JacobiSymbol(-1, 7));
        Assert.Equal(ModularArithmetic.JacobiSymbol(20, 21), ModularArithmetic.JacobiSymbol(-1, 21));
    }

    [Fact]
    public void DiscreteLog_ReturnsSmallestSolution_AndWorksForMediumPrime()
    {
        const long p = 1_000_000_007;
        long x = 123_456;
        long h = ModularArithmetic.ModPow(5, x, p);
        long log = ModularArithmetic.DiscreteLog(5, h, p)!.Value;
        Assert.Equal(h, ModularArithmetic.ModPow(5, log, p));
        Assert.True(log <= x);
    }

    [Fact]
    public void MultiplicativeOrder_MatchesBruteForce_AndLargeModulus()
    {
        for (long n = 2; n < 200; n++)
        {
            for (long a = 1; a < n; a++)
            {
                if (NumberTheoreticFunctions.GCD(a, n) != 1) { Assert.Null(ModularArithmetic.MultiplicativeOrder(a, n)); continue; }
                long k = 1, v = a % n;
                while (v != 1) { v = v * a % n; k++; }
                Assert.Equal(k, ModularArithmetic.MultiplicativeOrder(a, n));
            }
        }

        long p = TwoPow61Minus1;
        long ord = ModularArithmetic.MultiplicativeOrder(2, p)!.Value;
        Assert.Equal(61, ord); // 2^61 ≡ 1 (mod 2^61 - 1)
    }

    [Fact]
    public void PrimitiveRoot_LargePrime()
    {
        long p = 1_000_000_007;
        Assert.Equal(5, ModularArithmetic.PrimitiveRoot(p));
    }

    // ---------------------------------------------------------------- primality

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(97)]
    [InlineData(1_000_000_007L)]
    [InlineData(4_294_967_311L)]
    [InlineData((1L << 61) - 1)]
    [InlineData((1L << 62) - 57)]
    [InlineData(long.MaxValue - 24)] // largest prime below 2^63
    [InlineData(9_223_372_036_854_775_783L)] // same number, literal form
    public void IsPrimeAndMillerRabin_AcceptKnownLargePrimes(long p)
    {
        Assert.True(PrimeNumbers.IsPrime(p));
        Assert.True(PrimeNumbers.MillerRabin(p));
    }

    [Theory]
    [InlineData(561)]                      // Carmichael
    [InlineData(1105)]
    [InlineData(1729)]
    [InlineData(41041)]
    [InlineData(825265)]
    [InlineData(321197185)]
    [InlineData(3_215_031_751L)]           // strong pseudoprime to bases 2,3,5,7
    [InlineData(2_152_302_898_747L)]       // strong pseudoprime to bases 2,3,5,7,11
    [InlineData(3_474_749_660_383L)]       // ... 2..13
    [InlineData(341_550_071_728_321L)]     // ... 2..17
    [InlineData(3_825_123_056_546_413_051L)] // strong pseudoprime to bases 2..23
    [InlineData(4_759_123_141L)]           // 3-base boundary, composite (= 48781 * 97561)
    [InlineData(1_122_004_669_633L)]       // strong pseudoprime to 2,13,23,1662803
    [InlineData(long.MaxValue)]            // 7^2 · 73 · 127 · 337 · 92737 · 649657
    [InlineData(4_611_686_014_132_420_609L)] // (2^31 - 1)^2, square of a Mersenne prime
    [InlineData(9_223_372_030_926_249_001L)] // 3037000499^2
    public void IsPrimeAndMillerRabin_RejectCompositesAndPseudoprimes(long n)
    {
        Assert.False(PrimeNumbers.IsPrime(n));
        Assert.False(PrimeNumbers.MillerRabin(n));
    }

    [Fact]
    public void MillerRabin_IsDeterministic_AndIgnoresK()
    {
        for (int i = 0; i < 50; i++)
        {
            Assert.True(PrimeNumbers.MillerRabin(TwoPow62Minus57, 1));
            Assert.True(PrimeNumbers.MillerRabin(TwoPow62Minus57, 100));
            Assert.False(PrimeNumbers.MillerRabin(3_215_031_751L, 1));
        }
    }

    [Fact]
    public void MillerRabin_SmallValues()
    {
        Assert.False(PrimeNumbers.MillerRabin(long.MinValue));
        Assert.False(PrimeNumbers.MillerRabin(-7));
        Assert.False(PrimeNumbers.MillerRabin(0));
        Assert.False(PrimeNumbers.MillerRabin(1));
        Assert.True(PrimeNumbers.MillerRabin(2));
        Assert.True(PrimeNumbers.MillerRabin(3));
        Assert.False(PrimeNumbers.MillerRabin(4));
        for (long n = 0; n < 5000; n++)
        {
            Assert.Equal(TrialDivisionIsPrime(n), PrimeNumbers.MillerRabin(n));
        }
    }

    private static bool TrialDivisionIsPrime(long n)
    {
        if (n < 2)
        {
            return false;
        }

        for (long i = 2; i * i <= n; i++)
        {
            if (n % i == 0)
            {
                return false;
            }
        }

        return true;
    }

    [Fact]
    public void Sieve_AgreesWithIsPrime_UpTo100000()
    {
        var primes = PrimeNumbers.SieveOfEratosthenes(100_000);
        var set = new HashSet<long>(primes);
        Assert.Equal(9592, primes.Count);
        for (long n = 0; n <= 100_000; n++)
        {
            Assert.Equal(set.Contains(n), PrimeNumbers.IsPrime(n));
        }

        Assert.Equal(primes.OrderBy(x => x), primes);
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 2)]
    [InlineData(10, 4)]
    [InlineData(100, 25)]
    [InlineData(1_000, 168)]
    [InlineData(1_000_000, 78_498)]
    [InlineData(10_000_000, 664_579)]
    public void PrimePi_KnownValues(long n, long expected)
    {
        Assert.Equal(expected, PrimeNumbers.PrimePi(n));
    }

    [Fact]
    public void PrimePi_MatchesSieveCount_AcrossSegmentBoundaries()
    {
        foreach (long n in new long[] { 262_143, 262_144, 262_145, 262_146, 262_147, 524_287, 524_289, 777_777 })
        {
            Assert.Equal(PrimeNumbers.SieveOfEratosthenes(n).Count, PrimeNumbers.PrimePi(n));
        }
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    [InlineData(5, 11)]
    [InlineData(6, 13)]
    [InlineData(100, 541)]
    [InlineData(1_000, 7_919)]
    [InlineData(10_000, 104_729)]
    [InlineData(100_000, 1_299_709)]
    [InlineData(1_000_000, 15_485_863)]
    public void NthPrime_KnownValues(int n, long expected)
    {
        Assert.Equal(expected, PrimeNumbers.NthPrime(n));
    }

    [Fact]
    public void NthPrime_MatchesSieve_ForAllSmallN()
    {
        var primes = PrimeNumbers.SieveOfEratosthenes(20_000);
        for (int n = 1; n <= primes.Count; n++)
        {
            Assert.Equal(primes[n - 1], PrimeNumbers.NthPrime(n));
        }
    }

    [Fact]
    public void NextAndPreviousPrime_LargeValues()
    {
        Assert.Equal(TwoPow62Minus57, PrimeNumbers.NextPrime(TwoPow62Minus57 - 1));
        Assert.Equal(TwoPow62Minus57, PrimeNumbers.PreviousPrime(TwoPow62Minus57 + 1));
        Assert.Equal(TwoPow63Minus25, PrimeNumbers.NextPrime(TwoPow63Minus25 - 1));
        Assert.Throws<OverflowException>(() => PrimeNumbers.NextPrime(TwoPow63Minus25));
    }

    // ---------------------------------------------------------------- factorization

    [Fact]
    public void PrimeFactorization_ProductIsInput_AndFactorsArePrime_ForLargeSemiprimes()
    {
        long[] inputs =
        [
            1_000_000_007L * 998_244_353L,           // ~1e18, two 30-bit primes
            2_147_483_647L * 2_147_483_629L,         // two ~31-bit primes
            3_037_000_493L * 3_037_000_453L,         // near 2^63
            TwoPow61Minus1,
            TwoPow62Minus57,
            long.MaxValue,
            1L << 62,
            999_999_999_989L * 1_000_003L,
            4_611_686_014_132_420_609L,
            9_223_372_030_926_249_001L,
            600_851_475_143L,
        ];

        foreach (long n in inputs)
        {
            var f = PrimeNumbers.PrimeFactorization(n);
            BigInteger prod = 1;
            foreach (var (p, e) in f)
            {
                Assert.True(PrimeNumbers.IsPrime(p), $"{p} (factor of {n}) is not prime");
                prod *= BigInteger.Pow(p, e);
            }
            Assert.Equal((BigInteger)n, prod);
            Assert.Equal(f.Keys.OrderBy(x => x), f.Keys); // ascending insertion order
        }

        Assert.Equal(new Dictionary<long, int> { [7] = 2, [73] = 1, [127] = 1, [337] = 1, [92737] = 1, [649657] = 1 },
            PrimeNumbers.PrimeFactorization(long.MaxValue));
    }

    [Fact]
    public void PrimeFactorization_MatchesTrialDivision_UpTo20000()
    {
        for (long n = 2; n <= 20_000; n++)
        {
            var expected = new Dictionary<long, int>();
            long m = n;
            for (long d = 2; d * d <= m; d++)
            {
                while (m % d == 0) { expected[d] = expected.GetValueOrDefault(d) + 1; m /= d; }
            }

            if (m > 1)
            {
                expected[m] = expected.GetValueOrDefault(m) + 1;
            }

            Assert.Equal(expected, PrimeNumbers.PrimeFactorization(n));
        }
    }

    [Fact]
    public void PollardRho_ReturnsNontrivialFactor_Deterministically()
    {
        long n = 1_000_000_007L * 998_244_353L;
        long d = PrimeNumbers.PollardRho(n);
        Assert.True(d > 1 && d < n && n % d == 0);
        Assert.Equal(d, PrimeNumbers.PollardRho(n));

        Assert.Equal(2, PrimeNumbers.PollardRho(1000));
        Assert.Equal(TwoPow61Minus1, PrimeNumbers.PollardRho(TwoPow61Minus1)); // prime -> itself
        Assert.Equal(1, PrimeNumbers.PollardRho(1));
        long sq = 1_000_003L * 1_000_003L;
        Assert.Equal(1_000_003L, PrimeNumbers.PollardRho(sq));
    }

    [Fact]
    public void LucasLehmer_KnownExponents()
    {
        int[] mersenneExponents = [2, 3, 5, 7, 13, 17, 19, 31, 61, 89, 107, 127];
        for (int p = 2; p <= 130; p++)
        {
            Assert.Equal(mersenneExponents.Contains(p), PrimeNumbers.LucasLehmerTest(p));
        }
    }

    [Fact]
    public void Goldbach_And_Mersenne_Fermat_Unchanged()
    {
        Assert.Equal((2L, 2L), PrimeNumbers.GoldbachDecomposition(4));
        Assert.Equal((3L, 3L), PrimeNumbers.GoldbachDecomposition(6));
        Assert.Equal((3L, 97L), PrimeNumbers.GoldbachDecomposition(100));
        Assert.True(PrimeNumbers.IsMersennePrime(TwoPow61Minus1));
        Assert.False(PrimeNumbers.IsMersennePrime(long.MaxValue));
        Assert.True(PrimeNumbers.IsFermatNumber(65537));
        Assert.False(PrimeNumbers.IsFermatNumber(257 + 2));
    }

    // ---------------------------------------------------------------- number theoretic functions

    [Fact]
    public void EulerTotient_LargeValues_DoNotOverflow()
    {
        Assert.Equal(TwoPow62Minus57 - 1, NumberTheoreticFunctions.EulerTotient(TwoPow62Minus57));
        long n = 1_000_000_007L * 998_244_353L;
        Assert.Equal(1_000_000_006L * 998_244_352L, NumberTheoreticFunctions.EulerTotient(n));
        Assert.Equal(1L << 61, NumberTheoreticFunctions.EulerTotient(1L << 62));
    }

    [Fact]
    public void DivisorFunctions_LargeValues()
    {
        Assert.Equal(TwoPow61Minus1 + 1, NumberTheoreticFunctions.DivisorSum(TwoPow61Minus1));
        Assert.Equal(2, NumberTheoreticFunctions.DivisorCount(TwoPow61Minus1));
        Assert.Equal(63, NumberTheoreticFunctions.DivisorCount(1L << 62));

        // multiple of 720720 (σ(n)/n ≈ 4.5): σ(n) ≈ 4·10^19 exceeds long, but abundance is still decided correctly
        long highlyAbundant = 9_000_000_000_000_000_000L / 720_720 * 720_720;
        Assert.Throws<OverflowException>(() => NumberTheoreticFunctions.DivisorSum(highlyAbundant));
        Assert.True(NumberTheoreticFunctions.IsAbundantNumber(highlyAbundant));
        Assert.False(NumberTheoreticFunctions.IsDeficientNumber(highlyAbundant));
    }

    [Fact]
    public void GetDivisors_MatchesBruteForce_AndHandlesLargeValues()
    {
        for (long n = 1; n <= 3000; n++)
        {
            var expected = Enumerable.Range(1, (int)n).Where(d => n % d == 0).Select(d => (long)d).ToList();
            Assert.Equal(expected, NumberTheoreticFunctions.GetDivisors(n));
        }

        var big = NumberTheoreticFunctions.GetDivisors(TwoPow62Minus57);
        Assert.Equal(new long[] { 1, TwoPow62Minus57 }, big);
        Assert.Equal(96, NumberTheoreticFunctions.GetDivisors(long.MaxValue).Count); // 3 · 2^5
    }

    [Fact]
    public void DivisorSumPower_MatchesDivisorEnumeration()
    {
        for (long n = 1; n <= 500; n++)
        {
            for (int k = 0; k <= 3; k++)
            {
                Assert.Equal(NumberTheoreticFunctions.GetDivisors(n).Sum(d => (long)Math.Pow(d, k)),
                    NumberTheoreticFunctions.DivisorSumPower(n, k));
            }
        }

        Assert.Throws<OverflowException>(() => NumberTheoreticFunctions.DivisorSumPower(1L << 40, 3));
    }

    [Fact]
    public void JordanTotient_MatchesDefinition()
    {
        Assert.Equal(NumberTheoreticFunctions.EulerTotient(360), NumberTheoreticFunctions.JordanTotient(360, 1));
        Assert.Equal(7, NumberTheoreticFunctions.JordanTotient(2, 3)); // J3(2) = 2^3 - 1
        // J2(12) = 12^2 (1-1/4)(1-1/9) = 144 * 3/4 * 8/9 = 96
        Assert.Equal(96, NumberTheoreticFunctions.JordanTotient(12, 2));
        Assert.Throws<OverflowException>(() => NumberTheoreticFunctions.JordanTotient(long.MaxValue, 2));
    }

    [Fact]
    public void GcdLcm_BinaryGcd_AndOverflowSafety()
    {
        Assert.Equal(6, NumberTheoreticFunctions.GCD(-48, 18));
        Assert.Equal(7, NumberTheoreticFunctions.GCD(0, -7));
        Assert.Equal(0, NumberTheoreticFunctions.GCD(0, 0));
        Assert.Equal(1L << 62, NumberTheoreticFunctions.GCD(1L << 62, long.MinValue));
        Assert.Equal(long.MaxValue, NumberTheoreticFunctions.GCD(long.MaxValue, 0));

        var rng = new Random(12345);
        for (int i = 0; i < 2000; i++)
        {
            long a = rng.NextInt64(), b = rng.NextInt64();
            Assert.Equal((long)BigInteger.GreatestCommonDivisor(a, b), NumberTheoreticFunctions.GCD(a, b));
        }

        // a*b overflows, but lcm fits: lcm(2^40, 2^41) = 2^41
        Assert.Equal(1L << 41, NumberTheoreticFunctions.LCM(1L << 40, 1L << 41));
        Assert.Equal(3_000_000_000L * 4, NumberTheoreticFunctions.LCM(3_000_000_000L, 12_000_000_000L));
        Assert.Equal(12, NumberTheoreticFunctions.LCM(-4, 6));
        Assert.Equal(0, NumberTheoreticFunctions.LCM(0, 5));
        Assert.Throws<OverflowException>(() => NumberTheoreticFunctions.LCM(long.MaxValue, long.MaxValue - 1));
    }

    [Fact]
    public void PartitionFunction_KnownValues_AndOverflow()
    {
        long[] expected = [1, 1, 2, 3, 5, 7, 11, 15, 22, 30, 42];
        for (int n = 0; n < expected.Length; n++)
        {
            Assert.Equal(expected[n], NumberTheoreticFunctions.PartitionFunction(n));
        }

        Assert.Equal(190_569_292L, NumberTheoreticFunctions.PartitionFunction(100));
        Assert.Throws<OverflowException>(() => NumberTheoreticFunctions.PartitionFunction(1000));
    }

    [Fact]
    public void FindAmicablePairs_FindsClassicPairs()
    {
        var pairs = NumberTheoreticFunctions.FindAmicablePairs(70_000);
        Assert.Equal(
            new List<(long, long)> { (220, 284), (1184, 1210), (2620, 2924), (5020, 5564), (6232, 6368), (10744, 10856), (12285, 14595), (17296, 18416), (66928, 66992), (63020, 76084) }
                .Where(p => p.Item2 <= 70_000).OrderBy(p => p.Item1).ToList(),
            pairs);
        Assert.Equal(new List<(long, long)> { (220, 284) }, NumberTheoreticFunctions.FindAmicablePairs(300));
        Assert.Empty(NumberTheoreticFunctions.FindAmicablePairs(1));
        Assert.True(NumberTheoreticFunctions.AreAmicableNumbers(220, 284));
    }

    [Fact]
    public void PerfectAbundantDeficient_Large()
    {
        Assert.True(NumberTheoreticFunctions.IsPerfectNumber(8_589_869_056L)); // 2^16 (2^17 - 1)
        Assert.True(NumberTheoreticFunctions.IsPerfectNumber(2_305_843_008_139_952_128L)); // 2^30 (2^31 - 1)
        Assert.True(NumberTheoreticFunctions.IsDeficientNumber(1));
        Assert.False(NumberTheoreticFunctions.IsDeficientNumber(0));
    }

    [Fact]
    public void CarmichaelLambda_LargeValue()
    {
        long n = 1_000_000_007L * 998_244_353L;
        Assert.Equal(NumberTheoreticFunctions.LCM(1_000_000_006L, 998_244_352L), NumberTheoreticFunctions.CarmichaelLambda(n));
    }
}
