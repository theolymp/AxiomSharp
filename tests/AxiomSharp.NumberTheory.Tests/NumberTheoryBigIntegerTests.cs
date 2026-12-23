using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

/// <summary>Arbitrary-size integers: primality, factorization, modular arithmetic beyond the 64-bit range.</summary>
public class NumberTheoryBigIntegerTests
{
    private static readonly BigInteger M67 = BigInteger.Pow(2, 67) - 1;
    private static readonly BigInteger M89 = BigInteger.Pow(2, 89) - 1;
    private static readonly BigInteger M127 = BigInteger.Pow(2, 127) - 1;

    // ------------------------------------------------------------------ primality

    [Fact]
    public void IsPrime_MersennePrimesBeyond64Bit()
    {
        // 2^89 - 1 and 2^127 - 1 are Mersenne primes (Lucas–Lehmer); cross-check with the existing LucasLehmerTest.
        Assert.True(PrimeNumbers.LucasLehmerTest(89));
        Assert.True(PrimeNumbers.LucasLehmerTest(127));
        Assert.True(PrimeNumbers.IsPrime(M89));
        Assert.True(PrimeNumbers.IsPrime(M127));
        // 2^67 - 1 = 193707721 · 761838257287 is composite (Lucas–Lehmer fails for p = 67).
        Assert.False(PrimeNumbers.LucasLehmerTest(67));
        Assert.False(PrimeNumbers.IsPrime(M67));
    }

    [Fact]
    public void IsPrime_StrongPseudoprimesToManyBases_AreRejected()
    {
        // psi_12 = 318665857834031151167461 is a strong pseudoprime to all bases 2..37 but not to 41.
        var psi12 = BigInteger.Parse("318665857834031151167461");
        // psi_13 = 3317044064679887385961981 = 1287836182261 · 2575672364521 is a strong pseudoprime to all bases 2..41;
        // it lies at the limit of the 13-base test and must be caught by Baillie–PSW.
        var psi13 = BigInteger.Parse("3317044064679887385961981");
        Assert.Equal(psi13, new BigInteger(1287836182261) * 2575672364521);

        foreach (int a in new[] { 2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37 })
        {
            Assert.True(PrimeNumbers.IsStrongProbablePrime(psi12, a));
        }

        Assert.False(PrimeNumbers.IsStrongProbablePrime(psi12, 41));
        foreach (int a in new[] { 2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37, 41 })
        {
            Assert.True(PrimeNumbers.IsStrongProbablePrime(psi13, a));
        }

        Assert.False(PrimeNumbers.IsPrime(psi12));
        Assert.False(PrimeNumbers.IsPrime(psi13));
        Assert.False(PrimeNumbers.IsStrongLucasProbablePrime(psi13));
    }

    [Fact]
    public void IsPrime_BigIntegerOverload_AgreesWithLongOverload()
    {
        // 3215031751 = 151 · 751 · 28351 (strong pseudoprime to 2, 3, 5, 7) and
        // 3825123056546413051 = 149491 · 747451 · 34233211 (strong pseudoprime to all bases up to 31).
        long[] values = [2, 97, 561, 3_215_031_751L, 3_825_123_056_546_413_051L, long.MaxValue - 24, long.MaxValue];
        foreach (long v in values)
        {
            Assert.Equal(PrimeNumbers.IsPrime(v), PrimeNumbers.IsPrime((BigInteger)v));
        }

        Assert.Equal(new BigInteger(3_825_123_056_546_413_051L), new BigInteger(149491) * 747451 * 34233211);
    }

    [Fact]
    public void StrongLucas_SmallestPseudoprimes()
    {
        // 5459 = 53 · 103 and 5777 = 53 · 109 are the two smallest strong Lucas pseudoprimes (Selfridge parameters),
        // but they fail the strong test to base 2, so Baillie–PSW rejects them.
        Assert.True(PrimeNumbers.IsStrongLucasProbablePrime(5459));
        Assert.True(PrimeNumbers.IsStrongLucasProbablePrime(5777));
        Assert.False(PrimeNumbers.BailliePSW(5459));
        Assert.False(PrimeNumbers.BailliePSW(5777));
        // 2047 = 23 · 89 is the smallest strong pseudoprime to base 2; the Lucas part rejects it.
        Assert.True(PrimeNumbers.IsStrongProbablePrime(2047, 2));
        Assert.False(PrimeNumbers.IsStrongLucasProbablePrime(2047));
        Assert.False(PrimeNumbers.BailliePSW(2047));
    }

    [Fact]
    public void BailliePSW_MatchesTrialDivisionBelow20000()
    {
        // Independent check: naive trial division.
        static bool Naive(int n)
        {
            if (n < 2)
            {
                return false;
            }

            for (int d = 2; d * d <= n; d++)
            {
                if (n % d == 0)
                {
                    return false;
                }
            }

            return true;
        }
        for (int n = 0; n < 20000; n++)
        {
            Assert.True(Naive(n) == PrimeNumbers.BailliePSW(n), $"n = {n}");
        }
    }

    [Fact]
    public void NextPrime_AfterTwoPow64()
    {
        // 2^64 + 13 is the least prime above 2^64: 2^64 + 1 = 274177 · 67280421310721 (Fermat number F6), the even
        // offsets and 5, 9, 11 have the factors 2, 3, 5, 3, and 2^64 + 3, 2^64 + 7 fail Fermat's test 2^(m-1) = 1 mod m.
        var two64 = BigInteger.Pow(2, 64);
        Assert.Equal(two64 + 13, PrimeNumbers.NextPrime(two64));
        Assert.Equal(new BigInteger(274177) * 67280421310721, two64 + 1);
        for (int k = 1; k < 13; k += 2)
        {
            Assert.False(PrimeNumbers.IsPrime(two64 + k));
        }
    }

    // ------------------------------------------------------------------ factorization

    [Fact]
    public void PrimeFactorization_TwoPow67MinusOne()
    {
        // 2^67 - 1 = 193707721 · 761838257287 (classical factorization of the Mersenne number M67).
        var f = PrimeNumbers.PrimeFactorization(M67);
        Assert.Equal(new BigInteger[] { 193707721, 761838257287 }, f.Keys.ToArray());
        Assert.All(f.Values, e => Assert.Equal(1, e));
    }

    [Fact]
    public void PrimeFactorization_SmallFactorsPowersAndLargePrime()
    {
        // n = 2^5 · 3^2 · 101^3 · (2^89 - 1): multiplicities and a large prime cofactor.
        BigInteger n = 32 * 9 * BigInteger.Pow(101, 3) * M89;
        var f = PrimeNumbers.PrimeFactorization(n);
        Assert.Equal(new BigInteger[] { 2, 3, 101, M89 }, f.Keys.ToArray());
        Assert.Equal(new[] { 5, 2, 3, 1 }, f.Values.ToArray());
    }

    [Fact]
    public void PrimeFactorization_SquareOfLargePrime()
    {
        // (2^61 - 1)^2: the perfect-square check splits it immediately.
        BigInteger p = BigInteger.Pow(2, 61) - 1;
        var f = PrimeNumbers.PrimeFactorization(p * p);
        Assert.Single(f);
        Assert.Equal(2, f[p]);
    }

    [Fact]
    public void PollardRho_BigInteger_ReturnsProperDivisor()
    {
        BigInteger d = PrimeNumbers.PollardRho(M67);
        Assert.True(d > 1 && d < M67 && (M67 % d).IsZero);
        Assert.Equal(M89, PrimeNumbers.PollardRho(M89)); // prime: returns n
    }

    [Fact]
    public void PrimeFactorization_ReportsSplits()
    {
        var s = Steps.Capture(() => PrimeNumbers.PrimeFactorization(M67));
        Assert.Contains(s.Steps, st => st.Rule == "Pollard–Brent rho");
    }

    // ------------------------------------------------------------------ elliptic-curve method

    // 10^15 + 37, 10^17 + 3 and 10^19 + 51 are the smallest primes above these powers of ten
    // (checked independently with the 13-base Miller–Rabin test, exact below 3.3e24).
    private static readonly BigInteger P16 = BigInteger.Parse("1000000000000037");
    private static readonly BigInteger P18 = BigInteger.Parse("100000000000000003");
    private static readonly BigInteger P20 = BigInteger.Parse("10000000000000000051");

    [Fact]
    public void PrimeFactorization_SemiprimeWithSixteenDigitFactor_UsesTheQuadraticSieve()
    {
        // Pollard's rho would need about sqrt(10^15) = 3e7 iterations; the 34-digit product goes to the quadratic sieve.
        var n = P16 * P18;
        var s = Steps.Capture(() => PrimeNumbers.PrimeFactorization(n));
        Assert.Equal(2, s.Value.Count);
        Assert.Equal(1, s.Value[P16]);
        Assert.Equal(1, s.Value[P18]);
        Assert.Contains(s.Steps, st => st.Rule == "quadratic sieve");
    }

    [Fact]
    public void PrimeFactorization_ThirtySevenDigitSemiprime()
    {
        // 18-digit times 20-digit prime (37 digits), out of reach for rho alone.
        var f = PrimeNumbers.PrimeFactorization(P18 * P20);
        Assert.Equal([P18, P20], f.Keys.ToArray());
    }

    [Fact]
    public void EllipticCurveFactor_ReturnsProperDivisorOrN()
    {
        var n = P16 * P18;
        var d = PrimeNumbers.EllipticCurveFactor(n, b1: 2_000, curves: 200);
        Assert.True(d == P16 || d == P18);
        // a single curve with a tiny stage-1 bound and no stage 2 cannot split two 16+ digit primes
        Assert.Equal(n, PrimeNumbers.EllipticCurveFactor(n, b1: 100, curves: 1, b2: 100));
        Assert.Equal(new BigInteger(2), PrimeNumbers.EllipticCurveFactor(n * 2));
    }

    [Fact]
    public void EllipticCurveFactor_StageOneFindsSmoothGroupOrder()
    {
        // Every curve modulo a small prime p has a group order <= p + 1 + 2 sqrt p < 2000 for p = 1009, so with B1 = 2000
        // stage 1 alone (b2 = B1) already sees the neutral element modulo 1009 on the first curve.
        var n = new BigInteger(1009) * P20;
        Assert.Equal(new BigInteger(1009), PrimeNumbers.EllipticCurveFactor(n, b1: 2_000, curves: 1, b2: 2_000));
    }

    // ------------------------------------------------------------------ remaining BigInteger overloads

    [Fact]
    public void ModAddSubMul_BigInteger_MatchIndependentArithmetic()
    {
        // reference values computed with Python's arbitrary-precision integers
        var a = BigInteger.Pow(2, 100) + 7;
        var b = -BigInteger.Pow(3, 70);
        var m = BigInteger.Pow(10, 25) + 13;
        Assert.Equal(BigInteger.Parse("5606986628085927969573752"), ModularArithmetic.ModAdd(a, b, m));
        Assert.Equal(BigInteger.Parse("5593469830717065433541137"), ModularArithmetic.ModSub(a, b, m));
        Assert.Equal(BigInteger.Parse("1870986507593902771870947"), ModularArithmetic.ModMul(a, b, m));
        Assert.Throws<ArgumentException>(() => ModularArithmetic.ModMul(a, b, BigInteger.Zero));
    }

    [Fact]
    public void LegendreAndKronecker_BigInteger_AgreeWithLongOverloads()
    {
        for (long a = -30; a <= 30; a++)
        {
            foreach (long p in new long[] { 2, 3, 5, 13, 97 })
            {
                Assert.Equal(ModularArithmetic.LegendreSymbol(a, p), ModularArithmetic.LegendreSymbol((BigInteger)a, p));
            }

            foreach (long n in new long[] { -24, -7, -1, 0, 1, 2, 8, 12, 15, 45 })
            {
                Assert.Equal(ModularArithmetic.KroneckerSymbol(a, n), ModularArithmetic.KroneckerSymbol((BigInteger)a, n));
            }
        }
        // Euler's criterion for the Mersenne prime 2^127 - 1 (= 7 mod 8): 2 is a residue, -1 is not (p = 3 mod 4)
        Assert.Equal(1, ModularArithmetic.LegendreSymbol(2, M127));
        Assert.Equal(-1, ModularArithmetic.LegendreSymbol(-1, M127));
        Assert.Throws<ArgumentException>(() => ModularArithmetic.LegendreSymbol(2, M127 + 2));
    }

    [Fact]
    public void PerfectAbundantDeficient_BigInteger()
    {
        // Euclid–Euler: 2^(p-1)(2^p - 1) is perfect for the Mersenne prime 2^127 - 1
        var perfect = BigInteger.Pow(2, 126) * M127;
        Assert.True(NumberTheoreticFunctions.IsPerfectNumber(perfect));
        Assert.False(NumberTheoreticFunctions.IsPerfectNumber(3 * perfect));   // sigma(3) sigma(perfect) = 8 perfect > 6 perfect
        Assert.True(NumberTheoreticFunctions.IsAbundantNumber(3 * perfect));
        // 2^k is deficient (sigma = 2^(k+1) - 1); 12 * 2^100 is abundant (sigma(3) = 4 > 3 doubles the excess)
        Assert.True(NumberTheoreticFunctions.IsDeficientNumber(BigInteger.Pow(2, 100)));
        Assert.True(NumberTheoreticFunctions.IsAbundantNumber(12 * BigInteger.Pow(2, 100)));
        Assert.True(NumberTheoreticFunctions.IsDeficientNumber(BigInteger.One));
        Assert.False(NumberTheoreticFunctions.IsAbundantNumber(BigInteger.Zero));
    }

    // ------------------------------------------------------------------ gcd, inverse, powers

    [Fact]
    public void Gcd_BigInteger_HandlesLongMinValue()
    {
        // gcd(-2^63, 0) = 2^63, which the long overload cannot return.
        Assert.Equal(BigInteger.Pow(2, 63), NumberTheoreticFunctions.GCD((BigInteger)long.MinValue, BigInteger.Zero));
        Assert.Equal(new BigInteger(6), NumberTheoreticFunctions.GCD(new BigInteger(-12), new BigInteger(18)));
        Assert.Equal(new BigInteger(36), NumberTheoreticFunctions.LCM(new BigInteger(-12), new BigInteger(18)));
    }

    [Theory]
    [InlineData(-4, 6)]
    [InlineData(4, -6)]
    [InlineData(-4, -6)]
    [InlineData(0, -5)]
    [InlineData(240, 46)]
    public void ExtendedGcd_NonNegativeGcdAndBezoutIdentity(long a, long b)
    {
        // gcd is the non-negative generator of aZ + bZ; check the identity and the gcd from Euclid independently.
        var (g, x, y) = ModularArithmetic.ExtendedGCD((BigInteger)a, (BigInteger)b);
        Assert.Equal(BigInteger.GreatestCommonDivisor(a, b), g);
        Assert.Equal(g, a * x + b * y);

        var (gl, xl, yl) = ModularArithmetic.ExtendedGCD(a, b);
        Assert.Equal((long)g, gl);
        Assert.Equal(gl, a * xl + b * yl);
    }

    [Fact]
    public void ModInverse_AndModPow_BeyondLong()
    {
        // Fermat: 3^(p-1) = 1 mod p for the prime p = 2^127 - 1, hence 3^(p-2) is the inverse of 3.
        Assert.Equal(BigInteger.One, ModularArithmetic.ModPow(3, M127 - 1, M127));
        var inv = ModularArithmetic.ModInverse(3, M127)!.Value;
        Assert.Equal(ModularArithmetic.ModPow(3, M127 - 2, M127), inv);
        Assert.Equal(BigInteger.One, 3 * inv % M127);
        // Negative exponent: 3^-1 = 5 mod 7 (3 · 5 = 15 = 2 · 7 + 1), so 3^-2 = 25 = 4 mod 7.
        Assert.Equal(new BigInteger(4), ModularArithmetic.ModPow(new BigInteger(3), new BigInteger(-2), new BigInteger(7)));
        Assert.Null(ModularArithmetic.ModInverse(new BigInteger(6), new BigInteger(9)));
    }

    [Fact]
    public void JacobiSymbol_BigInteger_AgreesWithLong()
    {
        for (long n = 1; n < 60; n += 2)
        {
            for (long a = -30; a < 30; a++)
            {
                Assert.Equal(ModularArithmetic.JacobiSymbol(a, n), ModularArithmetic.JacobiSymbol((BigInteger)a, (BigInteger)n));
            }
        }
    }

    [Fact]
    public void EulerTotient_OfTwoPow67MinusOne()
    {
        // phi(pq) = (p - 1)(q - 1) for distinct primes p, q.
        Assert.Equal(new BigInteger(193707720) * 761838257286, NumberTheoreticFunctions.EulerTotient(M67));
    }

    // ------------------------------------------------------------------ congruences

    [Fact]
    public void SolveCongruences_NonCoprimeConsistent()
    {
        // x = 3 mod 4, x = 5 mod 6: x = 11 is the only solution in [0, 12) (check 11 = 2·4 + 3 = 6 + 5), lcm = 12.
        var c = ModularArithmetic.SolveCongruences([3, 5], [4, 6]);
        Assert.Equal(new CongruenceClass(11, 12), c);
    }

    [Fact]
    public void SolveCongruences_Inconsistent_ReturnsNull()
    {
        // x = 1 mod 4 makes x odd, x = 2 mod 6 makes x even: no solution.
        Assert.Null(ModularArithmetic.SolveCongruences([1, 2], [4, 6]));
    }

    [Fact]
    public void SolveCongruences_CoprimeBeyondLong()
    {
        // Moduli 2^61 - 1, 2^89 - 1, 2^127 - 1 (distinct primes); remainders 1, 2, 3. Verify by reduction.
        BigInteger m61 = BigInteger.Pow(2, 61) - 1;
        var c = ModularArithmetic.SolveCongruences([1, 2, 3], [m61, M89, M127])!;
        Assert.Equal(m61 * M89 * M127, c.Modulus);
        Assert.Equal(BigInteger.One, c.Residue % m61);
        Assert.Equal(new BigInteger(2), c.Residue % M89);
        Assert.Equal(new BigInteger(3), c.Residue % M127);
        // Sunzi's classic: x = 2 mod 3, 3 mod 5, 2 mod 7 gives x = 23 mod 105.
        Assert.Equal(new CongruenceClass(23, 105), ModularArithmetic.SolveCongruences([2, 3, 2], [3, 5, 7]));
    }

    [Fact]
    public void SolveLinearCongruence_BigInteger()
    {
        // 6x = 4 mod 10: gcd 2 | 4, reduce to 3x = 2 mod 5, x = 4 (3·4 = 12 = 2 mod 5).
        Assert.Equal(new CongruenceClass(4, 5), ModularArithmetic.SolveLinearCongruence(new BigInteger(6), 4, 10));
        Assert.Null(ModularArithmetic.SolveLinearCongruence(new BigInteger(6), 3, 10));
    }

    // ------------------------------------------------------------------ discrete logarithm

    [Fact]
    public void DiscreteLog_CompositeModulus()
    {
        // 3^7 = 2187 = 21·100 + 87, and 3^1..3^6 mod 100 are 3, 9, 27, 81, 43, 29 (none is 87).
        Assert.Equal(new BigInteger(7), ModularArithmetic.DiscreteLog(new BigInteger(3), 87, 100));
        // 7^x mod 10 cycles through 1, 7, 9, 3: 5 is never reached.
        Assert.Null(ModularArithmetic.DiscreteLog(new BigInteger(7), 5, 10));
    }

    [Fact]
    public void DiscreteLog_MatchesExhaustiveSearch()
    {
        // Prime p = 1000003; compare with a brute-force search for the least exponent.
        BigInteger p = 1000003, g = 2;
        foreach (BigInteger h in new BigInteger[] { 3, 12345, 999999 })
        {
            BigInteger? expected = null, v = 1;
            for (int x = 0; x < 1000003; x++, v = v * g % p)
            {
                if (v == h) { expected = x; break; }
            }

            Assert.Equal(expected, ModularArithmetic.DiscreteLog(g, h, p));
        }
    }

    [Fact]
    public void DiscreteLog_SmallOrderBoundIsRespected()
    {
        // 2 is a primitive root mod 101 and 2^50 = -1, so the only solution below 100 is 50
        Assert.Null(ModularArithmetic.DiscreteLog(new BigInteger(2), 100, 101, order: 40));
        Assert.Null(ModularArithmetic.DiscreteLog(new BigInteger(2), 100, 101, order: 49));
        Assert.Equal(new BigInteger(50), ModularArithmetic.DiscreteLog(new BigInteger(2), 100, 101, order: 50));
    }

    [Fact]
    public void DiscreteLog_BeyondLongWithOrderBound()
    {
        // For p = 2^89 - 1 the element 2 has order 89 (2^89 = 1 mod p); 2^77 is found with the order bound 89.
        BigInteger h = BigInteger.ModPow(2, 77, M89);
        Assert.Equal(new BigInteger(77), ModularArithmetic.DiscreteLog(new BigInteger(2), h, M89, order: 89));
    }

    [Fact]
    public void DiscreteLog_LargeOrderBoundThatIsNoMultiple_UsesGroupOrder()
    {
        // p = 2^127 - 1 has the smooth group order p - 1; the bound p - 2 is not a multiple of ord(3) (3^(p-2) = 3^-1 != 1)
        var p = BigInteger.Pow(2, 127) - 1;
        var x0 = BigInteger.Pow(10, 30);
        var h = BigInteger.ModPow(3, x0, p);
        var x = ModularArithmetic.DiscreteLog(new BigInteger(3), h, p, order: p - 2);
        Assert.NotNull(x);
        Assert.True(x <= x0);                                   // least solution is at most the known exponent
        Assert.Equal(h, BigInteger.ModPow(3, x!.Value, p));
        Assert.Equal(x, ModularArithmetic.DiscreteLog(new BigInteger(3), h, p));
        // a bound below the least solution has no solution
        Assert.Null(ModularArithmetic.DiscreteLog(new BigInteger(3), h, p, order: x.Value - 1 > (1L << 32) ? x.Value - 1 : (BigInteger)(1L << 33)));
    }

    [Fact]
    public void DiscreteLog_PohligHellman_SmoothGroupOrders()
    {
        // p = 2^89 - 1: p - 1 = 2 (2^88 - 1) has only prime factors below 3 * 10^9, so Pohlig-Hellman needs at most
        // about sqrt(3 * 10^9) = 55000 steps per prime instead of sqrt(p) = 2.5 * 10^13.
        // 3^x = 5 has a solution iff 5 lies in <3>; the result must satisfy the definition and be below ord(3).
        BigInteger order3 = ModularArithmetic.MultiplicativeOrder(new BigInteger(3), M89)!.Value;
        var x = ModularArithmetic.DiscreteLog(new BigInteger(3), 5, M89);
        Assert.NotNull(x);
        Assert.Equal(new BigInteger(5), BigInteger.ModPow(3, x!.Value, M89));
        Assert.True(x.Value >= 0 && x.Value < order3);

        // a known exponent: the least solution is x0 mod ord(g)
        BigInteger x0 = BigInteger.Parse("123456789012345678901234567");
        BigInteger hx = BigInteger.ModPow(3, x0, M89);
        Assert.Equal(x0 % order3, ModularArithmetic.DiscreteLog(new BigInteger(3), hx, M89));

        // p = 2^127 - 1, p - 1 = 2 * 3^3 * 7^2 * 19 * 43 * 73 * 127 * 337 * 5419 * 92737 * 649657 * 77158673929
        BigInteger m127 = BigInteger.Pow(2, 127) - 1;
        BigInteger y0 = BigInteger.Pow(10, 37) + 4711;
        BigInteger order7 = ModularArithmetic.MultiplicativeOrder(new BigInteger(7), m127)!.Value;
        Assert.Equal(y0 % order7, ModularArithmetic.DiscreteLog(new BigInteger(7), BigInteger.ModPow(7, y0, m127), m127));

        // composite modulus n = 101 * (2^89 - 1): phi(n) = 100 (2^89 - 2) is smooth as well
        BigInteger n = 101 * M89;
        BigInteger z0 = BigInteger.Pow(10, 25) + 3;
        BigInteger orderN = ModularArithmetic.MultiplicativeOrder(new BigInteger(3), n)!.Value;
        Assert.Equal(z0 % orderN, ModularArithmetic.DiscreteLog(new BigInteger(3), BigInteger.ModPow(3, z0, n), n));

        // h not in <g>: 4 = 2^2 has order dividing 89 modulo M89, so 3 (order > 89) is not a power of 4
        Assert.Null(ModularArithmetic.DiscreteLog(new BigInteger(4), 3, M89));
    }

    [Fact]
    public void DiscreteLog_LongOverload_LargePrime()
    {
        // p = 2^61 - 1 is prime and p - 1 = 2 * 3^2 * 5^2 * 7 * 11 * 13 * 31 * 41 * 61 * 151 * 331 * 1321 is smooth
        const long p = 2305843009213693951;
        const long x0 = 1234567890123456789;
        long h = (long)BigInteger.ModPow(37, x0, p);
        long order = ModularArithmetic.MultiplicativeOrder(37, p)!.Value;
        Assert.Equal(x0 % order, ModularArithmetic.DiscreteLog(37, h, p));
    }

    [Fact]
    public void DiscreteLog_IndexCalculus_SafePrime()
    {
        // p = 2q + 1 with q = 144115188075860453 prime (both checked by Miller-Rabin with 13 bases): the order of
        // g = 3 is q or 2q, so the subproblem of order q (about 1.4e17, beyond any baby-step table) needs index calculus.
        // The reference is the exponent the target was built from, x0 mod ord(g).
        var q = BigInteger.Parse("144115188075860453");
        var p = 2 * q + 1;
        var order = ModularArithmetic.MultiplicativeOrder(3, p)!.Value;
        Assert.Equal(0, (order % q).Sign);
        foreach (var x0 in new[] { BigInteger.Parse("123456789012345678"), BigInteger.Parse("98765432109876543"), BigInteger.One })
        {
            var h = BigInteger.ModPow(3, x0, p);
            Assert.Equal(x0 % order, ModularArithmetic.DiscreteLog(3, h, p));
        }
        // h outside <g>: g = 4 is a square, so its powers are quadratic residues; a non-residue (Euler's criterion
        // a^((p-1)/2) = -1) is not a power of 4
        var nonResidue = Enumerable.Range(2, 100).Select(i => new BigInteger(i))
            .First(a => BigInteger.ModPow(a, (p - 1) / 2, p) == p - 1);
        Assert.Null(ModularArithmetic.DiscreteLog(4, nonResidue, p));
    }

    [Fact]
    public void DiscreteLog_IndexCalculus_LargerPrime()
    {
        // p = 210 q + 1 = 968454063869751499111 (about 9.7e20) with q = 4611686018427388091 prime (about 2^62):
        // Pohlig-Hellman takes the factors 2, 3, 5, 7 by baby-step giant-step and q by index calculus.
        var q = BigInteger.Parse("4611686018427388091");
        var p = 210 * q + 1;
        var x0 = BigInteger.Parse("555555555555555555555");
        var g = new BigInteger(11);
        var order = ModularArithmetic.MultiplicativeOrder(g, p)!.Value;
        Assert.Equal(0, (order % q).Sign);
        var h = BigInteger.ModPow(g, x0, p);
        var solution = Steps.Capture(() => ModularArithmetic.DiscreteLog(g, h, p));
        Assert.Equal(x0 % order, solution.Value);
        Assert.Contains(solution.Steps, s => s.Rule == "index calculus");
    }

    // ------------------------------------------------------------------ continued fractions

    [Fact]
    public void ContinuedFraction_OfRationals()
    {
        // 415/93 = 4 + 43/93, 93/43 = 2 + 7/43, 43/7 = 6 + 1/7, 7 = 7: [4; 2, 6, 7].
        Assert.Equal(new BigInteger[] { 4, 2, 6, 7 }, ContinuedFractions.Expand(new Rational(415, 93)));
        // -7/3 = -3 + 2/3 and 3/2 = 1 + 1/2: [-3; 1, 2].
        Assert.Equal(new BigInteger[] { -3, 1, 2 }, ContinuedFractions.Expand(new Rational(-7, 3)));
        Assert.Equal(new Rational(415, 93), ContinuedFractions.Evaluate([4, 2, 6, 7]));
        Assert.Equal(new BigInteger[] { 5 }, ContinuedFractions.Expand(new Rational(5)));
    }

    [Fact]
    public void Convergents_OfSqrt2()
    {
        // sqrt 2 = [1; 2, 2, ...]: 1, 3/2, 7/5, 17/12, each with p^2 - 2 q^2 = ±1.
        var cf = ContinuedFractions.ExpandSquareRoot(2);
        Assert.Equal(new BigInteger[] { 2 }, cf.Period);
        Assert.Equal(new[] { new Rational(1), new Rational(3, 2), new Rational(7, 5), new Rational(17, 12) }, cf.Convergents(4));
    }

    [Theory]
    [InlineData(23, 4, new[] { 1, 3, 1, 8 })]       // sqrt 23 = 4.79...: [4; 1, 3, 1, 8]
    [InlineData(13, 3, new[] { 1, 1, 1, 1, 6 })]    // sqrt 13 = 3.60...: [3; 1, 1, 1, 1, 6]
    [InlineData(7, 2, new[] { 1, 1, 1, 4 })]        // sqrt 7 = 2.64...: [2; 1, 1, 1, 4]
    public void ExpandSquareRoot_Period(int d, int a0, int[] period)
    {
        var cf = ContinuedFractions.ExpandSquareRoot(d);
        Assert.Equal(new BigInteger(a0), cf.IntegerPart);
        Assert.Equal(period.Select(p => new BigInteger(p)), cf.Period);
    }

    [Fact]
    public void ExpandSquareRoot_PerfectSquare_HasNoPeriod()
    {
        var cf = ContinuedFractions.ExpandSquareRoot(49);
        Assert.Equal(new BigInteger(7), cf.IntegerPart);
        Assert.Empty(cf.Period);
    }

    // ------------------------------------------------------------------ Diophantine equations

    [Fact]
    public void SolveLinear_GeneralSolution()
    {
        // 12x + 42y = 30: gcd 6 | 30, reduced 2x + 7y = 5; 2x = 5 mod 7 gives x = 6 in [0, 7) and y = -1 (12 - 7 = 5).
        var s = DiophantineEquations.SolveLinear(12, 42, 30)!;
        Assert.Equal(new BigInteger(7), s.StepX);   // b/g = 42/6
        Assert.Equal(new BigInteger(-2), s.StepY);  // -a/g = -12/6
        Assert.True(s.X0 >= 0 && s.X0 < 7);
        Assert.Equal(new BigInteger(6), s.X0);
        Assert.Equal(new BigInteger(-1), s.Y0);
        for (int t = -3; t <= 3; t++)
        {
            var (x, y) = s.At(t);
            Assert.Equal(new BigInteger(30), 12 * x + 42 * y);
        }
        Assert.Null(DiophantineEquations.SolveLinear(12, 42, 31));
    }

    [Fact]
    public void SolveLinear_GeneralSolutionExpressions()
    {
        var t = Expression.Variable("t");
        var (x, y) = DiophantineEquations.SolveLinear(3, 5, 1)!.General(t);
        // 3·2 + 5·(-1) = 1, so x = 2 + 5t, y = -1 - 3t.
        Assert.Equal(new Rational(12), x.Evaluate(t.Is(2)));
        Assert.Equal(new Rational(-7), y.Evaluate(t.Is(2)));
    }

    [Theory]
    [InlineData(2, 3, 2)]                          // 9 - 8 = 1
    [InlineData(13, 649, 180)]                     // 421201 - 13 · 32400 = 1
    [InlineData(61, 1766319049, 226153980)]        // the classic large fundamental solution for D = 61
    [InlineData(94, 2143295, 221064)]              // period length 16 (even)
    public void SolvePell_Fundamental(int d, long x, long y)
    {
        var s = DiophantineEquations.SolvePell(d);
        Assert.Equal(new PellSolution(x, y), s);
        Assert.Equal(BigInteger.One, s.X * s.X - d * s.Y * s.Y);
    }

    [Fact]
    public void SolvePell_IsMinimal_BySearch()
    {
        // Independent: least y >= 1 with 1 + D y^2 a perfect square.
        foreach (int d in new[] { 2, 3, 5, 6, 7, 8, 10, 11, 12, 13, 14, 15, 17, 19, 21, 22, 23 })
        {
            long y = 1;
            while (true)
            {
                long v = 1 + d * y * y, r = (long)Math.Round(Math.Sqrt(v));
                if (r * r == v)
                {
                    break;
                }

                y++;
            }
            Assert.Equal(new BigInteger(y), DiophantineEquations.SolvePell(d).Y);
        }
    }

    [Fact]
    public void NegativePell()
    {
        // sqrt 13 has odd period 5: 18^2 - 13 · 5^2 = 324 - 325 = -1; then (18 + 5 sqrt 13)^2 = 649 + 180 sqrt 13.
        Assert.Equal(new PellSolution(18, 5), DiophantineEquations.SolveNegativePell(13));
        // sqrt 3 = [1; 1, 2] has even period: x^2 = -1 mod 3 is impossible anyway.
        Assert.Null(DiophantineEquations.SolveNegativePell(3));
        var neg = DiophantineEquations.PellSolutions(13, negative: true).Take(2).ToArray();
        Assert.Equal(new PellSolution(18, 5), neg[0]);
        // (18 + 5 sqrt 13)^3 = (18 + 5 sqrt 13)(649 + 180 sqrt 13) = 23382 + 6485 sqrt 13
        Assert.Equal(new PellSolution(23382, 6485), neg[1]);
        Assert.Equal(BigInteger.MinusOne, neg[1].X * neg[1].X - 13 * neg[1].Y * neg[1].Y);
    }

    [Fact]
    public void PellSolutions_Recurrence()
    {
        // D = 2: (3 + 2 sqrt 2)^k = 3+2√2, 17+12√2, 99+70√2.
        var s = DiophantineEquations.PellSolutions(2).Take(3).ToArray();
        Assert.Equal([new PellSolution(3, 2), new PellSolution(17, 12), new PellSolution(99, 70)], s);
        Assert.Throws<ArgumentException>(() => DiophantineEquations.SolvePell(16));
    }

    [Fact]
    public void Pell_ReportsSteps()
    {
        var s = Steps.Capture(() => DiophantineEquations.SolvePell(13));
        Assert.Contains(s.Steps, st => st.Rule == "continued fraction of a square root");
        Assert.Contains(s.Steps, st => st.Rule == "Pell equation");
    }
}
