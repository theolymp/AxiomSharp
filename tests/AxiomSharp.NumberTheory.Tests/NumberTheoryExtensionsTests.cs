using System.Numerics;

namespace AxiomSharp.NumberTheory.Tests;

/// <summary>The short forms must agree with the static engines they forward to.</summary>
public class NumberTheoryExtensionsTests
{
    [Fact]
    public void PrimalityAndFactors()
    {
        Assert.True(1_000_000_007.IsPrime);
        Assert.False(561.IsPrime);                              // Carmichael number
        Assert.True(9_223_372_036_854_775_783L.IsPrime);        // largest prime below 2^63
        Assert.Equal(101, 100.NextPrime);
        Assert.Equal(new Dictionary<long, int> { [2] = 3, [3] = 2, [5] = 1 }, 360.Factorize());
        Assert.Equal(12, 36.Totient);                           // 36 (1 - 1/2)(1 - 1/3)
        Assert.Equal(24, 360L.DivisorCount);                    // (3+1)(2+1)(1+1)
        Assert.Equal(new long[] { 1, 2, 3, 4, 6, 9, 12, 18, 36 }, 36.Divisors());
        Assert.True((BigInteger.Pow(2, 127) - 1).IsPrime);      // Mersenne prime M127
        Assert.Equal(new BigInteger(12), new BigInteger(36).Totient);
    }

    [Fact]
    public void GcdLcmAndResidues()
    {
        Assert.Equal(21, 252.Gcd(105));                         // Euclid: 252 = 2*105 + 42, 105 = 2*42 + 21
        Assert.Equal(24, 12.Lcm(8));
        Assert.Equal(4, (-1).Mod(5));                           // -1 = -1*5 + 4
        Assert.Equal(-1, -1 % 5);                               // C# remainder differs
        Assert.Equal(2L, (-8L).Mod(5L));                        // -8 = -2*5 + 2
        Assert.Equal(0, 10.Mod(5));
        Assert.Throws<ArgumentOutOfRangeException>(() => 3.Mod(0));
        Assert.Equal(new BigInteger(3), new BigInteger(-12).Mod(5));   // -12 = -3*5 + 3
    }

    [Fact]
    public void ModularPowerAndInverse()
    {
        Assert.Equal(1, 3.ModPow(1_000_000_006, 1_000_000_007));   // Fermat
        Assert.Equal(445, 4.ModPow(13, 497));                       // value of the worked example in the docs
        Assert.Equal((long)BigInteger.ModPow(4, 13, 497), 4.ModPow(13, 497));
        Assert.Equal(4, 3.ModInverse(11));                          // 3*4 = 12 = 1 (mod 11)
        Assert.Null(2.ModInverse(4));                               // gcd(2, 4) = 2
        Assert.Equal(new BigInteger(4), new BigInteger(3).ModInverse(11));
        Assert.Equal(new BigInteger(1), new BigInteger(3).ModPow(10, 11));   // Fermat: 3^10 = 1 (mod 11)
    }
}
