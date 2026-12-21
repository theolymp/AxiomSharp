using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

public class ModularArithmeticTests
{
    [Theory]
    [InlineData(5, 3, 7, 1)]
    [InlineData(10, 15, 12, 1)]
    [InlineData(99, 99, 100, 98)]
    public void ModAdd_ComputesCorrectly(long a, long b, long m, long expected)
    {
        Assert.Equal(expected, ModularArithmetic.ModAdd(a, b, m));
    }

    [Theory]
    [InlineData(5, 3, 7, 2)]
    [InlineData(3, 5, 7, 5)]
    [InlineData(10, 15, 12, 7)]
    public void ModSub_ComputesCorrectly(long a, long b, long m, long expected)
    {
        Assert.Equal(expected, ModularArithmetic.ModSub(a, b, m));
    }

    [Theory]
    [InlineData(5, 3, 7, 1)]
    [InlineData(4, 3, 5, 2)]
    [InlineData(10, 15, 12, 6)]
    public void ModMul_ComputesCorrectly(long a, long b, long m, long expected)
    {
        Assert.Equal(expected, ModularArithmetic.ModMul(a, b, m));
    }

    [Theory]
    [InlineData(2, 10, 1023, 1)]
    [InlineData(3, 4, 5, 1)]
    [InlineData(2, 8, 17, 1)]
    public void ModPow_ComputesCorrectly(long baseNum, long exp, long m, long expected)
    {
        Assert.Equal(expected, ModularArithmetic.ModPow(baseNum, exp, m));
    }

    [Theory]
    [InlineData(3, 7, 5)]
    [InlineData(5, 11, 9)]
    [InlineData(2, 5, 3)]
    public void ModInverse_ComputesCorrectly(long a, long m, long expected)
    {
        var inverse = ModularArithmetic.ModInverse(a, m);
        Assert.NotNull(inverse);
        Assert.Equal(expected, inverse.Value);

        // Verify: a * a^(-1) ≡ 1 (mod m)
        Assert.Equal(1, ModularArithmetic.ModMul(a, inverse.Value, m));
    }

    [Theory]
    [InlineData(2, 4, null)] // gcd(2, 4) = 2, no inverse
    [InlineData(6, 9, null)] // gcd(6, 9) = 3, no inverse
    public void ModInverse_ReturnsNullWhenNoInverse(long a, long m, long? expected)
    {
        Assert.Equal(expected, ModularArithmetic.ModInverse(a, m));
    }

    [Theory]
    [InlineData(15, 9, 3, 1)]
    [InlineData(12, 4, 4, 0)]
    public void ExtendedGCD_ComputesCorrectly(long a, long b, long expectedGcd, long expectedX)
    {
        var (gcd, x, y) = ModularArithmetic.ExtendedGCD(a, b);

        Assert.Equal(expectedGcd, Math.Abs(gcd));
        // Verify: ax + by = gcd
        Assert.Equal(Math.Abs(gcd), Math.Abs(a * x + b * y));
    }

    [Fact]
    public void SolveLinearCongruence_SingleSolution()
    {
        // 3x ≡ 6 (mod 9)
        var solutions = ModularArithmetic.SolveLinearCongruence(3, 6, 9);

        Assert.NotNull(solutions);
        Assert.Equal(3, solutions!.Count); // gcd(3, 9) = 3 solutions

        // Verify each solution
        foreach (var x in solutions)
        {
            Assert.Equal(6 % 9, (3 * x) % 9);
        }
    }

    [Fact]
    public void SolveLinearCongruence_NoSolution()
    {
        // 2x ≡ 3 (mod 4) has no solution since gcd(2, 4) = 2 doesn't divide 3
        var solutions = ModularArithmetic.SolveLinearCongruence(2, 3, 4);
        Assert.Null(solutions);
    }

    [Fact]
    public void ChineseRemainderTheorem_SolvesSystem()
    {
        // x ≡ 2 (mod 3)
        // x ≡ 3 (mod 5)
        // x ≡ 2 (mod 7)
        var remainders = new long[] { 2, 3, 2 };
        var moduli = new long[] { 3, 5, 7 };

        var solution = ModularArithmetic.ChineseRemainderTheorem(remainders, moduli);

        Assert.NotNull(solution);
        Assert.Equal(23, solution.Value); // 23 satisfies all congruences

        // Verify
        Assert.Equal(2, solution.Value % 3);
        Assert.Equal(3, solution.Value % 5);
        Assert.Equal(2, solution.Value % 7);
    }

    [Fact]
    public void ChineseRemainderTheorem_NonCoprimeModuli()
    {
        // x = 1 (mod 4) makes x odd, x = 2 (mod 6) makes x even: inconsistent (gcd(4, 6) = 2 does not divide 2 - 1)
        Assert.Null(ModularArithmetic.ChineseRemainderTheorem([1, 2], [4, 6]));
        // x = 1 (mod 4), x = 3 (mod 6): consistent (2 | 3 - 1); the candidates 1, 5, 9 (mod 12) give 9 = 3 (mod 6)
        Assert.Equal(9L, ModularArithmetic.ChineseRemainderTheorem([1, 3], [4, 6]));
        // x = 2 (mod 6), x = 8 (mod 10), x = 3 (mod 5)? 8 = 3 (mod 5) is consistent: lcm = 30, x = 8
        Assert.Equal(8L, ModularArithmetic.ChineseRemainderTheorem([2, 8, 3], [6, 10, 5]));
    }

    [Theory]
    [InlineData(1, 7, true)]
    [InlineData(2, 7, true)]
    [InlineData(4, 7, true)]
    [InlineData(3, 7, false)]
    [InlineData(5, 7, false)]
    [InlineData(6, 7, false)]
    public void IsQuadraticResidue_ChecksCorrectly(long a, long p, bool expected)
    {
        Assert.Equal(expected, ModularArithmetic.IsQuadraticResidue(a, p));
    }

    [Theory]
    [InlineData(2, 7, 1)]
    [InlineData(3, 7, -1)]
    [InlineData(7, 7, 0)]
    [InlineData(4, 13, 1)]
    [InlineData(5, 13, -1)]
    public void LegendreSymbol_ComputesCorrectly(long a, long p, int expected)
    {
        Assert.Equal(expected, ModularArithmetic.LegendreSymbol(a, p));
    }

    [Theory]
    [InlineData(2, 15, 1)]
    [InlineData(4, 15, 1)]
    [InlineData(7, 15, -1)]
    [InlineData(8, 21, -1)]
    public void JacobiSymbol_ComputesCorrectly(long a, long n, int expected)
    {
        Assert.Equal(expected, ModularArithmetic.JacobiSymbol(a, n));
    }

    [Theory]
    [InlineData(4, 7, 2)] // 2² ≡ 4 (mod 7)
    [InlineData(2, 7, 4)] // 4² ≡ 2 (mod 7) or 3² ≡ 2 (mod 7)
    [InlineData(9, 11, 3)] // 3² ≡ 9 (mod 11)
    public void ModSqrt_FindsSquareRoot(long a, long p, long expectedRoot)
    {
        var root = ModularArithmetic.ModSqrt(a, p);

        Assert.NotNull(root);
        // Verify: root² ≡ a (mod p)
        var squared = ModularArithmetic.ModMul(root.Value, root.Value, p);
        Assert.Equal(a % p, squared);

        // Check if it's the expected root or its complement
        Assert.True(root.Value == expectedRoot || root.Value == p - expectedRoot);
    }

    [Theory]
    [InlineData(3, 7, null)] // 3 is not a QR mod 7
    [InlineData(2, 11, null)] // 2 is not a QR mod 11 (5 = 4² is one)
    public void ModSqrt_ReturnsNullForNonResidue(long a, long p, long? expected)
    {
        Assert.Equal(expected, ModularArithmetic.ModSqrt(a, p));
    }

    [Theory]
    [InlineData(7, 3)] // 3 is a primitive root mod 7
    [InlineData(11, 2)] // 2 is a primitive root mod 11
    [InlineData(13, 2)] // 2 is a primitive root mod 13
    public void PrimitiveRoot_FindsSmallest(long n, long expected)
    {
        var root = ModularArithmetic.PrimitiveRoot(n);

        Assert.NotNull(root);
        Assert.Equal(expected, root.Value);

        // Verify it's primitive: order should be φ(n)
        var phi = NumberTheoreticFunctions.EulerTotient(n);
        var order = ModularArithmetic.MultiplicativeOrder(root.Value, n);
        Assert.Equal(phi, order);
    }

    [Theory]
    [InlineData(12, null)] // 12 = 2² × 3, no primitive roots
    [InlineData(15, null)] // 15 = 3 × 5, no primitive roots
    public void PrimitiveRoot_ReturnsNullWhenNone(long n, long? expected)
    {
        Assert.Equal(expected, ModularArithmetic.PrimitiveRoot(n));
    }

    [Theory]
    [InlineData(2, 2, 7, 1)] // 2¹ ≡ 2 (mod 7)
    [InlineData(3, 5, 11, 3)] // 3³ = 27 ≡ 5 (mod 11)
    public void DiscreteLog_FindsLogarithm(long g, long h, long p, long expected)
    {
        var log = ModularArithmetic.DiscreteLog(g, h, p);

        Assert.NotNull(log);
        Assert.Equal(expected, log.Value);

        // Verify: g^log ≡ h (mod p)
        Assert.Equal(h, ModularArithmetic.ModPow(g, log.Value, p));
    }

    [Theory]
    [InlineData(2, 7, 3)] // ord₇(2) = 3
    [InlineData(3, 7, 6)] // ord₇(3) = 6
    [InlineData(2, 11, 10)] // ord₁₁(2) = 10
    public void MultiplicativeOrder_ComputesCorrectly(long a, long n, long expected)
    {
        var order = ModularArithmetic.MultiplicativeOrder(a, n);

        Assert.NotNull(order);
        Assert.Equal(expected, order.Value);

        // Verify: a^order ≡ 1 (mod n)
        Assert.Equal(1, ModularArithmetic.ModPow(a, order.Value, n));
    }
}
