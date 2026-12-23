using System.Numerics;
using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.NumberTheory.Tests;

public class RamanujanAndSymbolsTests
{
    // First coefficients of q * prod (1 - q^m)^24, from the expansion of the product.
    private static readonly long[] KnownTau =
        [1, -24, 252, -1472, 4830, -6048, -16744, 84480, -113643, -115920, 534612, -370944, -577738, 401856, 1217160, 987136];

    [Fact]
    public void RamanujanTau_KnownValues()
    {
        for (int n = 1; n <= KnownTau.Length; n++)
        {
            Assert.Equal(KnownTau[n - 1], NumberTheoreticFunctions.RamanujanTau(n));
        }

        Assert.Equal(0, NumberTheoreticFunctions.RamanujanTau(0));
        Assert.Equal(new BigInteger(-6048), NumberTheoreticFunctions.RamanujanTauBig(6));
    }

    [Fact]
    public void RamanujanTau_IsMultiplicative()
    {
        foreach (var (m, n) in new[] { (2, 3), (3, 5), (4, 9), (7, 8), (5, 11), (13, 4) })
        {
            Assert.Equal(NumberTheoreticFunctions.RamanujanTau(m) * NumberTheoreticFunctions.RamanujanTau(n),
                NumberTheoreticFunctions.RamanujanTauBig(m * n));
        }
    }

    [Fact]
    public void RamanujanTau_SatisfiesHeckeRecurrenceAtPrimePowers()
    {
        // tau(p^{k+1}) = tau(p) tau(p^k) - p^11 tau(p^{k-1})
        foreach (int p in new[] { 2, 3, 5 })
        {
            BigInteger p11 = BigInteger.Pow(p, 11);
            int pk = p;
            for (int k = 1; pk * p <= 600; k++)
            {
                var lhs = NumberTheoreticFunctions.RamanujanTauBig(pk * p);
                var rhs = NumberTheoreticFunctions.RamanujanTauBig(p) * NumberTheoreticFunctions.RamanujanTauBig(pk)
                          - p11 * NumberTheoreticFunctions.RamanujanTauBig(pk / p);
                Assert.Equal(rhs, lhs);
                pk *= p;
            }
        }
    }

    [Fact]
    public void RamanujanTau_CongruentToDivisorSumModulo691()
    {
        // tau(n) = sigma_11(n) (mod 691), an independent identity
        for (int n = 1; n <= 200; n++)
        {
            BigInteger sigma = 0;
            for (int d = 1; d <= n; d++)
            {
                if (n % d == 0)
                {
                    sigma += BigInteger.Pow(d, 11);
                }
            }

            var diff = NumberTheoreticFunctions.RamanujanTauBig(n) - sigma;
            Assert.True((diff % 691).IsZero, $"n = {n}");
        }
    }

    [Fact]
    public void RamanujanTau_LongOverflowIsReported()
    {
        Assert.Throws<OverflowException>(() => NumberTheoreticFunctions.RamanujanTau(4000));
    }

    [Fact]
    public void LegendreSymbolAtTwo_IsKroneckerSymbol()
    {
        // (a/2): 0 for even a, +1 for a = +-1 (mod 8), -1 for a = +-3 (mod 8)
        Assert.Equal(0, ModularArithmetic.LegendreSymbol(4, 2));
        Assert.Equal(1, ModularArithmetic.LegendreSymbol(1, 2));
        Assert.Equal(-1, ModularArithmetic.LegendreSymbol(3, 2));
        Assert.Equal(-1, ModularArithmetic.LegendreSymbol(5, 2));
        Assert.Equal(1, ModularArithmetic.LegendreSymbol(7, 2));
        Assert.Equal(1, ModularArithmetic.LegendreSymbol(-1, 2));
        Assert.True(ModularArithmetic.IsQuadraticResidue(1, 2));
        Assert.False(ModularArithmetic.IsQuadraticResidue(0, 2));
    }

    [Fact]
    public void KroneckerSymbol_ExtendsJacobiAndIsMultiplicative()
    {
        for (long a = -20; a <= 20; a++)
        {
            foreach (long n in new long[] { 1, 3, 5, 7, 9, 15, 21 })
            {
                Assert.Equal(ModularArithmetic.JacobiSymbol(a, n), ModularArithmetic.KroneckerSymbol(a, n));
            }
        }

        for (long a = -12; a <= 12; a++)
        {
            foreach (var (m, n) in new[] { (2L, 3L), (4L, 5L), (6L, 7L), (2L, 15L), (8L, 9L), (-1L, 7L), (-2L, 3L) })
            {
                Assert.Equal(ModularArithmetic.KroneckerSymbol(a, m) * ModularArithmetic.KroneckerSymbol(a, n),
                    ModularArithmetic.KroneckerSymbol(a, m * n));
            }
        }

        Assert.Equal(1, ModularArithmetic.KroneckerSymbol(17, 0 + 8)); // 17 = 1 (mod 8)
        Assert.Equal(-1, ModularArithmetic.KroneckerSymbol(3, 2));
    }

    [Fact]
    public void Euclid_RecordsOneStepPerDivision()
    {
        var s = Steps.Capture(() => NumberTheoreticFunctions.GCD(252, 105));
        Assert.Equal(21, s.Value);
        // 252 = 2*105 + 42, 105 = 2*42 + 21, 42 = 2*21 + 0, conclusion
        Assert.Equal(4, s.Steps.Count);
        Assert.Contains(@"252 = 2 \cdot 105 + 42", s.Steps[0].Formula);
    }

    [Fact]
    public void ExtendedEuclid_ReportsBezoutIdentity()
    {
        var s = Steps.Capture(() => ModularArithmetic.ExtendedGCD(240, 46));
        var (g, x, y) = s.Value;
        Assert.Equal(2, g);
        Assert.Equal(2, 240 * x + 46 * y);
        Assert.Contains("Bezout identity", s.Steps[^1].Description);
    }

    [Fact]
    public void ModPow_StepsAgreeWithResult()
    {
        var s = Steps.Capture(() => ModularArithmetic.ModPow(4, 13, 497)); // classic example: 445
        Assert.Equal(445, s.Value);
        Assert.Equal(ModularArithmetic.ModPow(4, 13, 497), s.Value);
        Assert.True(s.Steps.Count >= 5);
        Assert.Equal(0, ModularArithmetic.ModPow(5, 3, 1));
        Assert.Equal(1, Steps.Capture(() => ModularArithmetic.ModPow(7, 0, 13)).Value);
    }

    [Fact]
    public void Crt_RecordsConstructionWithoutChangingTheResult()
    {
        long[] a = [2, 3, 2];
        long[] m = [3, 5, 7];
        var s = Steps.Capture(() => ModularArithmetic.ChineseRemainderTheorem(a, m));
        Assert.Equal(23, s.Value);
        Assert.Equal(ModularArithmetic.ChineseRemainderTheorem(a, m), s.Value);
        Assert.Contains(s.Steps, st => st.Description.StartsWith("Congruence x = 3 mod 5"));
        Assert.DoesNotContain(s.Steps, st => st.Description.StartsWith("Divide")); // inverses are computed quietly
    }
}
