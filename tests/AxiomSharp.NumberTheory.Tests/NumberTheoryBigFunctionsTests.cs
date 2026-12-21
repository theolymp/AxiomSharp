using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

/// <summary>Arithmetic functions, square roots, orders and primitive roots for integers beyond 64 bits.</summary>
public class NumberTheoryBigFunctionsTests
{
    private static readonly BigInteger M89 = BigInteger.Pow(2, 89) - 1;
    private static readonly BigInteger M127 = BigInteger.Pow(2, 127) - 1;
    // The prime p = 2^64 - 2^32 + 1 (above long.MaxValue): p - 1 = 2^32 (2^32 - 1) = 2^32 · 3 · 5 · 17 · 257 · 65537.
    private static readonly BigInteger Goldilocks = BigInteger.Pow(2, 64) - BigInteger.Pow(2, 32) + 1;

    [Fact]
    public void MultiplicativeFunctions_ProductOfThreePrimes()
    {
        // n = 3 · 5 · M89 with the Mersenne prime M89 = 2^89 - 1: square-free with three prime factors.
        BigInteger n = 15 * M89;
        Assert.Equal(-1, NumberTheoreticFunctions.MoebiusFunction(n));                     // (-1)^3
        Assert.Equal(new BigInteger(8), NumberTheoreticFunctions.DivisorCount(n));          // 2 · 2 · 2
        // sigma(n) = (1 + 3)(1 + 5)(1 + M89) = 24 · 2^89
        Assert.Equal(24 * BigInteger.Pow(2, 89), NumberTheoreticFunctions.DivisorSum(n));
        // sigma_2(n) = 10 · 26 · (1 + M89^2)
        Assert.Equal(260 * (1 + M89 * M89), NumberTheoreticFunctions.DivisorSumPower(n, 2));
        // J_2(n) = (9 - 1)(25 - 1)(M89^2 - 1)
        Assert.Equal(192 * (M89 * M89 - 1), NumberTheoreticFunctions.JordanTotient(n, 2));
        // lambda(n) = lcm(2, 4, M89 - 1) with M89 - 1 = 2 (2^88 - 1), 2^88 - 1 odd  =>  4 (2^88 - 1) = 2^90 - 4
        Assert.Equal(BigInteger.Pow(2, 90) - 4, NumberTheoreticFunctions.CarmichaelLambda(n));
        // a square factor gives mu = 0
        Assert.Equal(0, NumberTheoreticFunctions.MoebiusFunction(9 * M89));
    }

    [Fact]
    public void MultiplicativeFunctions_PowersOfTwoBeyond64Bit()
    {
        BigInteger n = BigInteger.Pow(2, 70);
        Assert.Equal(new BigInteger(71), NumberTheoreticFunctions.DivisorCount(n));                    // exponents 0..70
        Assert.Equal(BigInteger.Pow(2, 71) - 1, NumberTheoreticFunctions.DivisorSum(n));               // geometric sum
        Assert.Equal(BigInteger.Pow(2, 68), NumberTheoreticFunctions.CarmichaelLambda(n));             // 2^(e-2), e >= 3
        Assert.Equal(BigInteger.Pow(2, 69), NumberTheoreticFunctions.JordanTotient(n, 1));             // = phi(2^70)
        Assert.Equal(NumberTheoreticFunctions.EulerTotient(n), NumberTheoreticFunctions.JordanTotient(n, 1));
    }

    [Theory]
    [InlineData(360)]
    [InlineData(997)]
    [InlineData(1001)]
    [InlineData(65536)]
    [InlineData(720720)]
    public void BigOverloads_AgreeWithLongOverloads(long n)
    {
        var b = new BigInteger(n);
        Assert.Equal(NumberTheoreticFunctions.MoebiusFunction(n), NumberTheoreticFunctions.MoebiusFunction(b));
        Assert.Equal(new BigInteger(NumberTheoreticFunctions.DivisorCount(n)), NumberTheoreticFunctions.DivisorCount(b));
        Assert.Equal(new BigInteger(NumberTheoreticFunctions.DivisorSum(n)), NumberTheoreticFunctions.DivisorSum(b));
        Assert.Equal(new BigInteger(NumberTheoreticFunctions.DivisorSumPower(n, 3)), NumberTheoreticFunctions.DivisorSumPower(b, 3));
        Assert.Equal(new BigInteger(NumberTheoreticFunctions.JordanTotient(n, 2)), NumberTheoreticFunctions.JordanTotient(b, 2));
        Assert.Equal(new BigInteger(NumberTheoreticFunctions.CarmichaelLambda(n)), NumberTheoreticFunctions.CarmichaelLambda(b));
    }

    [Fact]
    public void ModSqrt_TonelliShanks_PrimeWithLargeTwoPower()
    {
        // p - 1 is divisible by 2^32, the hardest case for Tonelli–Shanks (up to 32 rounds).
        BigInteger x = 123456789012345678;
        BigInteger a = x * x % Goldilocks;
        BigInteger r = ModularArithmetic.ModSqrt(a, Goldilocks)!.Value;
        Assert.True(r == x || r == Goldilocks - x);
        Assert.Equal(a, r * r % Goldilocks);

        // 7 generates the unit group (see PrimitiveRoot test), so it is a non-residue: the Jacobi symbol is -1.
        Assert.Equal(-1, ModularArithmetic.JacobiSymbol(7, Goldilocks));
        Assert.Null(ModularArithmetic.ModSqrt(7, Goldilocks));
    }

    [Fact]
    public void ModSqrt_PrimeThreeModFour()
    {
        // M127 = 2^127 - 1 is 3 mod 4; the root is a^((p+1)/4).
        BigInteger x = BigInteger.Pow(10, 30) + 7;
        BigInteger a = x * x % M127;
        BigInteger r = ModularArithmetic.ModSqrt(a, M127)!.Value;
        Assert.True(r == x || r == M127 - x);
        Assert.Throws<ArgumentException>(() => ModularArithmetic.ModSqrt(4, M89 * 3));
    }

    [Fact]
    public void ModSqrt_ReportsTonelliShanksSteps()
    {
        // 10 is a square mod 13 (6^2 = 36 = 10, 7^2 = 49 = 10); 13 - 1 = 3 · 2^2 needs the general algorithm.
        var solution = Steps.Capture(() => ModularArithmetic.ModSqrt(new BigInteger(10), 13));
        Assert.Contains(solution.Value!.Value, new BigInteger[] { 6, 7 });
        Assert.Contains(solution.Steps, s => s.Rule == "Tonelli-Shanks");
    }

    [Fact]
    public void MultiplicativeOrder_OfTwoModuloMersennePrime()
    {
        // 2^89 = 1 (mod M89) and 89 is prime, so the order of 2 is 89.
        Assert.Equal(new BigInteger(89), ModularArithmetic.MultiplicativeOrder(2, M89));
        // 2^96 = -1 (mod p) because 2^96 = 2^32 · 2^64 and 2^64 = 2^32 - 1, so 2^96 = 2^64 - 2^32 = -1;  order 192.
        Assert.Equal(new BigInteger(192), ModularArithmetic.MultiplicativeOrder(2, Goldilocks));
        Assert.Null(ModularArithmetic.MultiplicativeOrder(3, 3 * M89));
        Assert.Equal(new BigInteger(6), ModularArithmetic.MultiplicativeOrder(new BigInteger(10), 7));  // 1/7 has period 6
    }

    [Fact]
    public void PrimitiveRoot_BeyondLong()
    {
        // With p - 1 = 2^32 · 3 · 5 · 17 · 257 · 65537: 2 and 4 have order 192; 3 and 6 are quadratic residues
        // (3 by reciprocity since p = 1 mod 3 and mod 4; 2 because its order 192 divides (p - 1)/2); 5^((p-1)/3) = 1.
        // 7 is the least generator.
        Assert.Equal(new BigInteger(7), ModularArithmetic.PrimitiveRoot(Goldilocks));
        // n = 2 p^1 also has a primitive root; 7 is odd and coprime to 2, so it is one modulo 2p as well.
        Assert.Equal(new BigInteger(7), ModularArithmetic.PrimitiveRoot(2 * Goldilocks));
        Assert.Null(ModularArithmetic.PrimitiveRoot(15 * M89));                          // two odd primes: none
        Assert.Null(ModularArithmetic.PrimitiveRoot(BigInteger.Pow(2, 70)));             // 2^e, e >= 3: none
        Assert.Equal(new BigInteger(3), ModularArithmetic.PrimitiveRoot(new BigInteger(7)));
    }
}
