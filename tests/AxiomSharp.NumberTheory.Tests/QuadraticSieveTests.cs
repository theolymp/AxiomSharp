using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

/// <summary>Self-initialising quadratic sieve: semiprimes built from known primes.</summary>
public class QuadraticSieveTests
{
    // p and q are the first primes after 3·10^(dp-1) and 7·10^(dq-1), so the expected factors are known by construction.
    private static (BigInteger P, BigInteger Q) Semiprime(int dp, int dq) =>
        (PrimeNumbers.NextPrime(BigInteger.Pow(10, dp - 1) * 3), PrimeNumbers.NextPrime(BigInteger.Pow(10, dq - 1) * 7));

    [Theory]
    [InlineData(10, 11)]
    [InlineData(13, 14)]
    [InlineData(16, 17)]
    [InlineData(20, 20)]
    [InlineData(23, 23)]
    [InlineData(25, 25)]
    public void QuadraticSieveFactor_SplitsBalancedSemiprimes(int dp, int dq)
    {
        var (p, q) = Semiprime(dp, dq);
        var d = PrimeNumbers.QuadraticSieveFactor(p * q);
        Assert.True(d == p || d == q, $"{d} is not a prime factor of {p * q}");
    }

    [Fact]
    public void QuadraticSieveFactor_TrivialInputs()
    {
        // primes and n <= 3 are returned unchanged, small and perfect-power factors directly
        var p = PrimeNumbers.NextPrime(BigInteger.Pow(10, 30));
        Assert.Equal(p, PrimeNumbers.QuadraticSieveFactor(p));
        Assert.Equal(new BigInteger(3), PrimeNumbers.QuadraticSieveFactor(3));
        Assert.Equal(new BigInteger(7), PrimeNumbers.QuadraticSieveFactor(7 * p));
        Assert.Equal(p, PrimeNumbers.QuadraticSieveFactor(p * p * p));
    }

    [Fact]
    public void PrimeFactorization_SemiprimeOfTwo30DigitPrimes_UsesTheSieve()
    {
        // 60 digits, two 30-digit primes: hours for ECM, seconds for the sieve.
        var (p, q) = Semiprime(30, 30);
        var result = Steps.Capture(() => PrimeNumbers.PrimeFactorization(p * q * 101));
        Assert.Equal([new BigInteger(101), p, q], result.Value.Keys.ToArray());
        Assert.All(result.Value.Values, e => Assert.Equal(1, e));
        Assert.Contains(result.Steps, s => s.Rule == "quadratic sieve");
    }
}
