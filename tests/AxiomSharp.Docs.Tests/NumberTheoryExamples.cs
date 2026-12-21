using AxiomSharp.Core.Expressions;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/number-theory.md (number theory goes beyond the classical formula canon).</summary>
public class NumberTheoryExamples
{
    [Fact]
    public void PrimalityAndFactorization()
    {
        #region PrimalityAndFactorization
        // Deterministic Miller–Rabin: exact for every 64-bit input
        bool prime = 1_000_000_007.IsPrime;                                     // true
        bool largest = 9_223_372_036_854_775_783L.IsPrime;                      // largest prime below 2^63
        bool carmichael = 561.IsPrime;                                          // false (Carmichael number)
        bool strongPseudoprime = 3_215_031_751L.IsPrime;                        // false (passes bases 2, 3, 5, 7)
        bool explicitForm = PrimeNumbers.IsPrime(1_000_000_007);                // the static form behind n.IsPrime

        // Factorization of a 60-bit semiprime: Brent's variant of Pollard's rho
        long n = 1_000_000_007L * 998_244_353L;
        Dictionary<long, int> factors = n.Factorize();                          // { 998244353: 1, 1000000007: 1 }
        long smallFactor = PrimeNumbers.PollardRho(8051);                       // 83 (8051 = 83 · 97)
        var typed = PrimeNumbers.Factor(-360);                                  // unit -1, factors 2^3 · 3^2 · 5
        foreach (var (p, e) in typed.Factors) { /* (2, 3), (3, 2), (5, 1) */ }
        #endregion

        Assert.True(prime);
        Assert.True(explicitForm);
        Assert.Equal(factors, PrimeNumbers.PrimeFactorization(n));
        Assert.True(largest);
        Assert.False(carmichael);
        Assert.False(strongPseudoprime);
        Assert.Equal(new long[] { 998_244_353, 1_000_000_007 }, factors.Keys.ToArray());
        Assert.All(factors.Values, e => Assert.Equal(1, e));
        Assert.Equal(83, smallFactor);
        // -360 = -(2^3 · 3^2 · 5)
        Assert.Equal(-1, typed.Unit);
        Assert.Equal([(2L, 3), (3L, 2), (5L, 1)], typed.Factors.Select(f => (f.Factor, f.Multiplicity)));
        Assert.All(typed.Factors, f => Assert.True(f.IsIrreducible));
        Assert.Equal(360, PrimeNumbers.PrimeFactorization(360).Aggregate(1L, (acc, kv) => acc * (long)Math.Pow(kv.Key, kv.Value)));
    }

    [Fact]
    public void PrimeGeneration()
    {
        #region PrimeGeneration
        List<long> upTo50 = PrimeNumbers.SieveOfEratosthenes(50);   // 2, 3, 5, ..., 47 (odd-only sieve)
        long countBelowMillion = PrimeNumbers.PrimePi(1_000_000);   // π(10^6) = 78498, segmented sieve
        long thousandth = PrimeNumbers.NthPrime(1000);              // 7919
        long next = 100.NextPrime;                                  // 101
        var twins = PrimeNumbers.TwinPrimes(30);                    // (3,5), (5,7), (11,13), (17,19)

        // Mersenne primes 2^p - 1: Lucas–Lehmer test, s_0 = 4, s_{k+1} = s_k^2 - 2 (mod 2^p - 1)
        bool m31 = PrimeNumbers.LucasLehmerTest(31);                // true: 2^31 - 1 is prime
        bool m11 = PrimeNumbers.LucasLehmerTest(11);                // false: 2047 = 23 · 89
        #endregion

        Assert.Equal(15, upTo50.Count);
        Assert.Equal(47, upTo50[^1]);
        Assert.Equal(78498, countBelowMillion);
        Assert.Equal(7919, thousandth);
        Assert.Equal(101, next);
        Assert.Equal(new[] { (3L, 5L), (5L, 7L), (11L, 13L), (17L, 19L) }, twins.ToArray());
        Assert.True(m31);
        Assert.False(m11);
    }

    [Fact]
    public void GcdAndCongruences()
    {
        #region GcdAndCongruences
        // Extended Euclid: a·x + b·y = gcd(a, b)
        var (gcd, x, y) = ModularArithmetic.ExtendedGCD(240, 46);       // gcd = 2, 240·(-9) + 46·47 = 2

        long? inverse = 3.ModInverse(11);                               // 4, since 3·4 = 12 ≡ 1 (mod 11)
        long? none = 2.ModInverse(4);                                   // null: gcd(2, 4) ≠ 1
        long g = 252.Gcd(105);                                          // 21; also a.Lcm(b), and (-1).Mod(5) = 4 (never negative)
        int residue = (-7).Mod(5);                                      // 3

        // 6x ≡ 4 (mod 10): gcd(6,10) = 2 divides 4, hence two solutions modulo 10
        List<long>? solutions = ModularArithmetic.SolveLinearCongruence(6, 4, 10);   // 4, 9

        // Chinese remainder theorem: x ≡ 2 (3), x ≡ 3 (5), x ≡ 2 (7)  ->  x = 23 (mod 105)
        long? crt = ModularArithmetic.ChineseRemainderTheorem([2, 3, 2], [3, 5, 7]);
        // moduli with common factors: x ≡ 1 (4), x ≡ 3 (6) is consistent (2 | 3 − 1)  ->  x = 9 (mod 12)
        long? general = ModularArithmetic.ChineseRemainderTheorem([1, 3], [4, 6]);
        #endregion

        Assert.Equal((2L, -9L, 47L), (gcd, x, y));
        Assert.Equal(240 * x + 46 * y, gcd);
        Assert.Equal(4, inverse);
        Assert.Equal(4, ModularArithmetic.ModInverse(3, 11));
        Assert.Equal(21, g);
        Assert.Equal(NumberTheoreticFunctions.GCD(252, 105), g);
        Assert.Equal(3, residue);
        Assert.Null(none);
        Assert.Equal(new long[] { 4, 9 }, solutions!.ToArray());
        Assert.Equal(23, crt);
        Assert.Equal(9, general);
    }

    [Fact]
    public void FermatAndEuler()
    {
        #region FermatAndEuler
        // Fermat's little theorem: a^(p-1) ≡ 1 (mod p) for p prime and p ∤ a
        long fermat = 3.ModPow(1_000_000_006, 1_000_000_007);                           // 1

        // Euler's theorem: a^φ(n) ≡ 1 (mod n) for gcd(a, n) = 1
        long phi = 20.Totient;                                                          // 8
        long euler = 7.ModPow(phi, 20);                                                 // 1

        // The multiplicative order divides φ(n); a primitive root has order φ(n)
        long? order = ModularArithmetic.MultiplicativeOrder(2, 7);                      // 3
        long? root = ModularArithmetic.PrimitiveRoot(7);                                // 3

        // Discrete logarithm (baby-step giant-step): 3^x ≡ 13 (mod 17)
        long? log = ModularArithmetic.DiscreteLog(3, 13, 17);                           // 4
        #endregion

        Assert.Equal(1, fermat);
        Assert.Equal(1, ModularArithmetic.ModPow(3, 1_000_000_006, 1_000_000_007));
        Assert.Equal(NumberTheoreticFunctions.EulerTotient(20), phi);
        Assert.Equal(8, phi);
        Assert.Equal(1, euler);
        Assert.Equal(3, order);
        Assert.Equal(3, root);
        Assert.Equal(4, log);
        Assert.Equal(13, ModularArithmetic.ModPow(3, log!.Value, 17));
    }

    [Fact]
    public void QuadraticResidues()
    {
        #region QuadraticResidues
        // Legendre symbol (a/p) = a^((p-1)/2) mod p ∈ {1, -1, 0} (Euler's criterion)
        int two = ModularArithmetic.LegendreSymbol(2, 7);       // 1:  3² = 9 ≡ 2 (mod 7)
        int three = ModularArithmetic.LegendreSymbol(3, 7);     // -1: no square root
        int zero = ModularArithmetic.LegendreSymbol(14, 7);     // 0:  7 | 14

        // Jacobi symbol: product of Legendre symbols over the prime factors of an odd n
        int jacobi = ModularArithmetic.JacobiSymbol(2, 15);     // (2/3)·(2/5) = (-1)(-1) = 1

        // Tonelli–Shanks: x² ≡ a (mod p)
        long? root = ModularArithmetic.ModSqrt(10, 13);         // 7, since 49 = 3·13 + 10
        long? missing = ModularArithmetic.ModSqrt(5, 13);       // null: 5 is a non-residue
        #endregion

        Assert.Equal(1, two);
        Assert.Equal(-1, three);
        Assert.Equal(0, zero);
        Assert.Equal(1, jacobi);
        Assert.Equal(10, 7 * 7 % 13);
        Assert.True(root is 6 or 7);
        Assert.Null(missing);
    }

    [Fact]
    public void ArithmeticFunctions()
    {
        #region ArithmeticFunctions
        long phi = 36.Totient;                                         // φ(36) = 36·(1 - 1/2)(1 - 1/3) = 12
        long explicitPhi = NumberTheoreticFunctions.EulerTotient(36);  // the static form behind n.Totient
        int mu = NumberTheoreticFunctions.MoebiusFunction(30);         // μ(2·3·5) = (-1)^3 = -1
        long tau = 360.DivisorCount;                                   // 360 = 2³·3²·5: (3+1)(2+1)(1+1) = 24
        long sigma = NumberTheoreticFunctions.DivisorSum(360);         // (1+2+4+8)(1+3+9)(1+5) = 1170
        var divisors = 36.Divisors();                                  // 1, 2, 3, 4, 6, 9, 12, 18, 36

        bool perfect = NumberTheoreticFunctions.IsPerfectNumber(496);          // σ(n) = 2n
        bool amicable = NumberTheoreticFunctions.AreAmicableNumbers(220, 284);
        long p100 = NumberTheoreticFunctions.PartitionFunction(100);           // 190569292
        #endregion

        Assert.Equal(12, phi);
        Assert.Equal(phi, explicitPhi);
        Assert.Equal(-1, mu);
        Assert.Equal(24, tau);
        Assert.Equal(1170, sigma);
        Assert.Equal(new long[] { 1, 2, 3, 4, 6, 9, 12, 18, 36 }, divisors.ToArray());
        Assert.True(perfect);
        Assert.True(amicable);
        Assert.Equal(190_569_292, p100);
        // Σ_{d | n} φ(d) = n
        Assert.Equal(36, divisors.Sum(NumberTheoreticFunctions.EulerTotient));
    }

    [Fact]
    public void RamanujanTau()
    {
        #region RamanujanTau
        long t2 = NumberTheoreticFunctions.RamanujanTau(2);     // -24
        long t4 = NumberTheoreticFunctions.RamanujanTau(4);     // -1472 = tau(2)^2 - 2^11
        long t6 = NumberTheoreticFunctions.RamanujanTau(6);     // tau(2) * tau(3) = -24 * 252 = -6048
        System.Numerics.BigInteger t100 = NumberTheoreticFunctions.RamanujanTauBig(100);   // = tau(4) * tau(25) = -1472 * (-25499225)
        #endregion

        Assert.Equal(-24, t2);
        Assert.Equal(-1472, t4);
        Assert.Equal(-6048, t6);
        Assert.Equal(t2 * t2 - 2048, t4);
        Assert.Equal(-6048, t2 * NumberTheoreticFunctions.RamanujanTau(3));
        Assert.Equal(37534859200, t100);   // tau(4) * tau(25), tau(25) = tau(5)^2 - 5^11
    }

    [Fact]
    public void NumberTheorySteps()
    {
        #region NumberTheorySteps
        // Euclid: one step per division with remainder
        Solution<long> gcd = Steps.Capture(() => NumberTheoreticFunctions.GCD(252, 105));
        // 252 = 2·105 + 42,  105 = 2·42 + 21,  42 = 2·21 + 0   =>   21

        // Chinese remainder theorem: x = 2 (mod 3), x = 3 (mod 5), x = 2 (mod 7)
        Solution<long?> crt = Steps.Capture(() => ModularArithmetic.ChineseRemainderTheorem([2, 3, 2], [3, 5, 7]));
        // one section per congruence with M_i, y_i and the summand; result 23

        // Square and multiply: 4^13 mod 497
        Solution<long> power = Steps.Capture(() => ModularArithmetic.ModPow(4, 13, 497));   // 445
        #endregion

        Assert.Equal(21, gcd.Value);
        Assert.Equal(4, gcd.Steps.Count);
        Assert.Equal(23, crt.Value);
        Assert.Equal(445, power.Value);
        Assert.True(power.Steps.Count >= 5);
    }
}
