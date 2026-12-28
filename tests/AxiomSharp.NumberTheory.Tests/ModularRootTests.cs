using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

public class ModularRootTests
{
    [Fact]
    public void ModularRootsMatchSearch()
    {
        for (var m = 1; m <= 200; m++)
        {
            foreach (var k in new[] { 1, 2, 3, 4, 6, 10 })
            {
                var table = Enumerable.Range(0, m).ToLookup(x => (int)BigInteger.ModPow(x, k, m));
                for (var a = 0; a < m; a++)
                {
                    var roots = ModularArithmetic.ModularRoots(a, k, m);
                    Assert.True(table[a].SequenceEqual(roots.Select(r => (int)r)), $"x^{k} = {a} mod {m}: {string.Join(",", roots)}");
                }
            }
        }

        var p = BigInteger.Parse("1000000000000000000000007");
        p = PrimeNumbers.NextPrime(p);
        foreach (var x in ModularArithmetic.ModularRoots(BigInteger.ModPow(5, 6, p), 6, p)) { Assert.Equal(BigInteger.ModPow(5, 6, p), BigInteger.ModPow(x, 6, p)); }
        Assert.Throws<NotSupportedException>(() => ModularArithmetic.ModularRoots(0, 2, BigInteger.Pow(2, 40)));
    }

    [Fact]
    public void UnsolvableFactorWinsOverTheSolutionLimit()
    {
        // 2^41 = 2 (mod 3) is no square, although there are very many roots modulo 2^41.
        var two = BigInteger.Pow(2, 41);
        Assert.Empty(ModularArithmetic.ModularRoots(two, 2, 3 * two));
        Assert.Throws<NotSupportedException>(() => ModularArithmetic.ModularRoots(0, 2, 3 * two));
    }
}
