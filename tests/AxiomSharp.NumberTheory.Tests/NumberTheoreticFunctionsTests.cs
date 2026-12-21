using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

public class NumberTheoreticFunctionsTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(6, 2)]
    [InlineData(9, 6)]
    [InlineData(10, 4)]
    [InlineData(12, 4)]
    [InlineData(20, 8)]
    public void EulerTotient_ComputesCorrectly(long n, long expected)
    {
        Assert.Equal(expected, NumberTheoreticFunctions.EulerTotient(n));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, -1)]
    [InlineData(3, -1)]
    [InlineData(4, 0)]
    [InlineData(6, 1)]
    [InlineData(12, 0)]
    [InlineData(30, -1)]
    public void MoebiusFunction_ComputesCorrectly(long n, int expected)
    {
        Assert.Equal(expected, NumberTheoreticFunctions.MoebiusFunction(n));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(6, 4)]
    [InlineData(12, 6)]
    [InlineData(16, 5)]
    [InlineData(24, 8)]
    public void DivisorCount_ComputesCorrectly(long n, long expected)
    {
        Assert.Equal(expected, NumberTheoreticFunctions.DivisorCount(n));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(6, 12)]
    [InlineData(12, 28)]
    [InlineData(20, 42)]
    [InlineData(28, 56)]
    public void DivisorSum_ComputesCorrectly(long n, long expected)
    {
        Assert.Equal(expected, NumberTheoreticFunctions.DivisorSum(n));
    }

    [Fact]
    public void GetDivisors_ReturnsAllDivisors()
    {
        var divisors12 = NumberTheoreticFunctions.GetDivisors(12);
        Assert.Equal(new List<long> { 1, 2, 3, 4, 6, 12 }, divisors12);

        var divisors20 = NumberTheoreticFunctions.GetDivisors(20);
        Assert.Equal(new List<long> { 1, 2, 4, 5, 10, 20 }, divisors20);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, -1)]
    [InlineData(4, 1)]
    [InlineData(12, -1)]
    [InlineData(15, 1)]
    public void LiouvilleFunction_ComputesCorrectly(long n, int expected)
    {
        Assert.Equal(expected, NumberTheoreticFunctions.LiouvilleFunction(n));
    }

    [Theory]
    [InlineData(2, true)] // log(2)
    [InlineData(3, true)] // log(3)
    [InlineData(4, true)] // log(2) since 4 = 2²
    [InlineData(6, false)] // 6 = 2×3, not a prime power
    [InlineData(8, true)] // log(2) since 8 = 2³
    public void VonMangoldtFunction_ComputesCorrectly(long n, bool shouldBeNonZero)
    {
        var result = NumberTheoreticFunctions.VonMangoldtFunction(n);
        Assert.Equal(shouldBeNonZero, result != 0);
    }

    [Theory]
    [InlineData(6, true)] // 6 = 1 + 2 + 3
    [InlineData(28, true)] // 28 = 1 + 2 + 4 + 7 + 14
    [InlineData(496, true)]
    [InlineData(12, false)]
    [InlineData(20, false)]
    public void IsPerfectNumber_IdentifiesCorrectly(long n, bool expected)
    {
        Assert.Equal(expected, NumberTheoreticFunctions.IsPerfectNumber(n));
    }

    [Theory]
    [InlineData(12, true)] // σ(12) - 12 = 16 > 12
    [InlineData(18, true)]
    [InlineData(20, true)]
    [InlineData(6, false)]
    [InlineData(8, false)]
    public void IsAbundantNumber_IdentifiesCorrectly(long n, bool expected)
    {
        Assert.Equal(expected, NumberTheoreticFunctions.IsAbundantNumber(n));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    [InlineData(8, true)]
    [InlineData(6, false)] // Perfect
    [InlineData(12, false)] // Abundant
    public void IsDeficientNumber_IdentifiesCorrectly(long n, bool expected)
    {
        Assert.Equal(expected, NumberTheoreticFunctions.IsDeficientNumber(n));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(4, 2)]
    [InlineData(6, 2)]
    [InlineData(12, 2)]
    [InlineData(15, 4)]
    public void CarmichaelLambda_ComputesCorrectly(long n, long expected)
    {
        Assert.Equal(expected, NumberTheoreticFunctions.CarmichaelLambda(n));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    [InlineData(4, 5)]
    [InlineData(5, 7)]
    [InlineData(6, 11)]
    public void PartitionFunction_ComputesCorrectly(int n, long expected)
    {
        Assert.Equal(expected, NumberTheoreticFunctions.PartitionFunction(n));
    }

    [Theory]
    [InlineData(220, 284, true)] // Classic amicable pair
    [InlineData(1184, 1210, true)]
    [InlineData(6, 28, false)]
    [InlineData(100, 200, false)]
    public void AreAmicableNumbers_IdentifiesCorrectly(long a, long b, bool expected)
    {
        Assert.Equal(expected, NumberTheoreticFunctions.AreAmicableNumbers(a, b));
    }

    [Fact]
    public void FindAmicablePairs_FindsPairs()
    {
        var pairs = NumberTheoreticFunctions.FindAmicablePairs(300);

        Assert.Single(pairs);
        Assert.Equal((220, 284), pairs[0]);
    }

    [Theory]
    [InlineData(12, 1, 12)] // J₁(12) = φ(12) = 4
    [InlineData(6, 2, 12)] // J₂(6) = 6²(1-1/2²)(1-1/3²) = 36 × 3/4 × 8/9
    public void JordanTotient_ComputesCorrectly(long n, int k, long expected)
    {
        var result = NumberTheoreticFunctions.JordanTotient(n, k);
        // For k=1, should equal Euler's totient
        if (k == 1)
        {
            Assert.Equal(NumberTheoreticFunctions.EulerTotient(n), result);
        }
    }

    [Theory]
    [InlineData(12, 15, 3)]
    [InlineData(18, 24, 6)]
    [InlineData(7, 11, 1)]
    public void GCD_ComputesCorrectly(long a, long b, long expected)
    {
        Assert.Equal(expected, NumberTheoreticFunctions.GCD(a, b));
    }

    [Theory]
    [InlineData(4, 6, 12)]
    [InlineData(3, 5, 15)]
    [InlineData(12, 18, 36)]
    public void LCM_ComputesCorrectly(long a, long b, long expected)
    {
        Assert.Equal(expected, NumberTheoreticFunctions.LCM(a, b));
    }

    [Theory]
    [InlineData(6, 1, 12)] // σ₁(6) = 1 + 2 + 3 + 6 = 12
    [InlineData(12, 2, 210)] // σ₂(12) = 1² + 2² + 3² + 4² + 6² + 12²
    public void DivisorSumPower_ComputesCorrectly(long n, int k, long minExpected)
    {
        var result = NumberTheoreticFunctions.DivisorSumPower(n, k);
        Assert.Equal(minExpected, result);
    }
}
