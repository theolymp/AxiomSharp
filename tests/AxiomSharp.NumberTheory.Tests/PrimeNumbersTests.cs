using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

public class PrimeNumbersTests
{
    [Theory]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(5, true)]
    [InlineData(17, true)]
    [InlineData(100, false)]
    [InlineData(101, true)]
    [InlineData(997, true)]
    public void IsPrime_CorrectlyIdentifiesPrimes(long n, bool expected)
    {
        Assert.Equal(expected, PrimeNumbers.IsPrime(n));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(17)]
    [InlineData(97)]
    [InlineData(541)]
    [InlineData(7919)]
    public void MillerRabin_CorrectlyIdentifiesPrimes(long prime)
    {
        Assert.True(PrimeNumbers.MillerRabin(prime));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(100)]
    [InlineData(561)] // Carmichael number
    public void MillerRabin_CorrectlyIdentifiesComposites(long composite)
    {
        Assert.False(PrimeNumbers.MillerRabin(composite));
    }

    [Fact]
    public void SieveOfEratosthenes_GeneratesPrimesUpToN()
    {
        var primes = PrimeNumbers.SieveOfEratosthenes(30);
        var expected = new List<long> { 2, 3, 5, 7, 11, 13, 17, 19, 23, 29 };

        Assert.Equal(expected, primes);
    }

    [Theory]
    [InlineData(12, new long[] { 2, 3 }, new int[] { 2, 1 })]
    [InlineData(60, new long[] { 2, 3, 5 }, new int[] { 2, 1, 1 })]
    [InlineData(100, new long[] { 2, 5 }, new int[] { 2, 2 })]
    [InlineData(17, new long[] { 17 }, new int[] { 1 })]
    public void PrimeFactorization_CorrectlyFactors(long n, long[] expectedPrimes, int[] expectedExponents)
    {
        var factors = PrimeNumbers.PrimeFactorization(n);

        Assert.Equal(expectedPrimes.Length, factors.Count);
        for (int i = 0; i < expectedPrimes.Length; i++)
        {
            Assert.True(factors.ContainsKey(expectedPrimes[i]));
            Assert.Equal(expectedExponents[i], factors[expectedPrimes[i]]);
        }
    }

    [Theory]
    [InlineData(45, 5)] // 45 = 3² × 5, returns a factor
    public void PollardRho_FindsFactor(long n, long expectedFactor)
    {
        var factor = PrimeNumbers.PollardRho(n);
        Assert.True(n % factor == 0);
        Assert.True(factor > 1 && factor < n); // any nontrivial factor (3 or 5 or 9 or 15)
    }

    [Theory]
    [InlineData(10, 4)] // π(10) = 4 (primes: 2, 3, 5, 7)
    [InlineData(25, 9)] // π(25) = 9
    [InlineData(100, 25)] // π(100) = 25
    public void PrimePi_CountsPrimesCorrectly(long n, long expected)
    {
        Assert.Equal(expected, PrimeNumbers.PrimePi(n));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(5, 11)]
    [InlineData(10, 29)]
    [InlineData(25, 97)]
    public void NthPrime_ReturnsCorrectPrime(int n, long expected)
    {
        Assert.Equal(expected, PrimeNumbers.NthPrime(n));
    }

    [Theory]
    [InlineData(6, 8, false)]
    [InlineData(9, 16, true)]
    [InlineData(15, 28, true)]
    [InlineData(6, 10, false)]
    public void AreCoprime_CorrectlyIdentifies(long a, long b, bool expected)
    {
        Assert.Equal(expected, PrimeNumbers.AreCoprime(a, b));
    }

    [Theory]
    [InlineData(10, 11)]
    [InlineData(20, 23)]
    [InlineData(100, 101)]
    public void NextPrime_FindsNext(long n, long expected)
    {
        Assert.Equal(expected, PrimeNumbers.NextPrime(n));
    }

    [Theory]
    [InlineData(10, 7)]
    [InlineData(20, 19)]
    [InlineData(100, 97)]
    public void PreviousPrime_FindsPrevious(long n, long expected)
    {
        Assert.Equal(expected, PrimeNumbers.PreviousPrime(n));
    }

    [Fact]
    public void TwinPrimes_FindsPairs()
    {
        var twins = PrimeNumbers.TwinPrimes(20);
        var expected = new List<(long, long)> { (3, 5), (5, 7), (11, 13), (17, 19) };

        Assert.Equal(expected, twins);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(7, true)]
    [InlineData(31, true)]
    [InlineData(127, true)]
    [InlineData(15, false)]
    [InlineData(63, false)]
    public void IsMersennePrime_CorrectlyIdentifies(long n, bool expected)
    {
        Assert.Equal(expected, PrimeNumbers.IsMersennePrime(n));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(5, true)]
    [InlineData(7, true)]
    [InlineData(11, false)] // 2^11 - 1 = 2047 = 23 × 89
    public void LucasLehmerTest_TestsMersennePrimes(int p, bool expected)
    {
        Assert.Equal(expected, PrimeNumbers.LucasLehmerTest(p));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(5, true)]
    [InlineData(17, true)]
    [InlineData(257, true)]
    [InlineData(7, false)]
    [InlineData(15, false)]
    public void IsFermatNumber_CorrectlyIdentifies(long n, bool expected)
    {
        Assert.Equal(expected, PrimeNumbers.IsFermatNumber(n));
    }

    [Theory]
    [InlineData(4, 2, 2)]
    [InlineData(6, 3, 3)]
    [InlineData(8, 3, 5)]
    [InlineData(10, 3, 7)]
    [InlineData(100, 3, 97)]
    public void GoldbachDecomposition_FindsValidPair(long n, long p1, long p2)
    {
        var result = PrimeNumbers.GoldbachDecomposition(n);

        Assert.NotNull(result);
        Assert.Equal(n, result.Value.Item1 + result.Value.Item2);
        Assert.True(PrimeNumbers.IsPrime(result.Value.Item1));
        Assert.True(PrimeNumbers.IsPrime(result.Value.Item2));

        // Check if it's the expected pair (order may vary)
        Assert.True(
            (result.Value.Item1 == p1 && result.Value.Item2 == p2) ||
            (result.Value.Item1 == p2 && result.Value.Item2 == p1)
        );
    }

    [Theory]
    [InlineData(3, null)] // Odd number
    [InlineData(2, null)] // Too small
    public void GoldbachDecomposition_ReturnsNullForInvalid(long n, (long, long)? expected)
    {
        Assert.Equal(expected, PrimeNumbers.GoldbachDecomposition(n));
    }
}
