using System.Numerics;
using AxiomSharp.AlgebraicStructures;
using Xunit;

namespace AxiomSharp.AlgebraicStructures.Tests;

public class LinearCodeTests
{
    private static readonly FiniteField F2 = new(2);

    [Fact]
    public void HammingCodeIsPerfectWithDistanceThree()
    {
        var code = LinearCode<int>.Hamming(F2, 3);
        Assert.Equal((7, 4), (code.Length, code.Dimension));
        Assert.Equal(3, code.MinimumDistance());
        // [7,4] Hamming: 1 + 7 y^3 + 7 y^4 + y^7
        Assert.Equal(new BigInteger[] { 1, 0, 0, 7, 7, 0, 0, 1 }, code.WeightDistribution());
        // perfect: the sphere-packing bound is attained
        Assert.Equal(code.Size, CodeBounds.Hamming(2, 7, 3));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(5, 2)]
    public void HammingCodesOverLargerFields(int q, int r)
    {
        var code = LinearCode<int>.Hamming(new FiniteField(q), r);
        Assert.Equal(q + 1, code.Length);
        Assert.Equal(3, code.MinimumDistance());
        Assert.Equal(code.Size, CodeBounds.Hamming(q, code.Length, 3));
    }

    [Fact]
    public void MacWilliamsMatchesTheEnumeratedDualOverGF4()
    {
        var gf = new GaloisField(2, 2);
        var a = gf.Generator;
        var code = LinearCode<Polynomial<int>>.FromGenerator(gf, new[]
        {
            new[] { gf.One, gf.Zero, a, gf.One, a },
            new[] { gf.Zero, gf.One, gf.One, a, a },
        });
        var dual = code.Dual();
        Assert.Equal(3, dual.Dimension);
        Assert.Equal(dual.WeightDistribution(), CodeBounds.MacWilliams(code.WeightDistribution(), 4));
        foreach (var g in code.GeneratorMatrix)
        {
            Assert.True(dual.GeneratorMatrix.All(h => g.Zip(h, gf.Multiply).Aggregate(gf.Zero, gf.Add).IsZero));
        }

        Assert.Throws<ArgumentException>(() => CodeBounds.MacWilliams(new BigInteger[] { 1, 1, 0 }, 3));
    }

    [Fact]
    public void SyndromeDecodingCorrectsOneErrorAndReportsTies()
    {
        var code = LinearCode<int>.Hamming(F2, 3);
        var sent = code.Encode(new[] { 1, 0, 1, 1 });
        Assert.Equal(new[] { 1, 0, 1, 1 }, code.Message(sent));
        for (int i = 0; i < 7; i++)
        {
            var received = sent.ToArray();
            received[i] ^= 1;
            var result = code.SyndromeDecode(received);
            Assert.Equal(sent, result.Codeword);
            Assert.Equal((1, true), (result.Distance, result.IsUnique));
            Assert.Null(code.Message(received));
        }

        // repetition code of length 2: a single disagreement is a tie
        var repetition = LinearCode<int>.FromGenerator(F2, new[] { new[] { 1, 1 } });
        Assert.False(repetition.SyndromeDecode(new[] { 1, 0 }).IsUnique);
    }

    [Fact]
    public void Bounds()
    {
        Assert.Equal(32, CodeBounds.Singleton(2, 7, 3));
        Assert.Equal(16, CodeBounds.Hamming(2, 7, 3));
        Assert.Equal(5, CodeBounds.GilbertVarshamov(2, 7, 3)); // 128 / (1 + 7 + 21) rounded up
        Assert.Equal(4, CodeBounds.VarshamovDimension(2, 7, 3));
        Assert.Throws<ArgumentException>(() => CodeBounds.VarshamovDimension(6, 7, 3));
    }

    [Fact]
    public void ZeroAndFullCode()
    {
        var full = LinearCode<int>.FromParityCheck(F2, new[] { new[] { 0, 0, 0 } });
        Assert.Equal((3, 3, 1), (full.Length, full.Dimension, full.MinimumDistance()));
        var zero = full.Dual();
        Assert.Equal(0, zero.Dimension);
        Assert.Throws<InvalidOperationException>(() => zero.MinimumDistance());
        Assert.Equal(3, zero.Dual().Dimension);
    }
}
