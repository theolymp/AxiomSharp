using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class Cdf97FamilyTests
{
    private static Rational Tiny(int digits) => new(1, BigInteger.Pow(10, digits));

    // denominators 1 to 4, so 12 x is an integer sequence
    private static Sequence Signal(int length) =>
        Sequence.From(Enumerable.Range(0, length).Select(n => new Rational((n * n * 7) % 13 - 5, n % 4 + 1)).ToArray());

    // CDF 9/7 has a low-pass of DC gain 1 in this normalisation (s2(1) = K, divided by K) and vanishing moments: constants give
    // approximation = the constant and zero details, here up to the rounding of the steps.
    [Theory]
    [InlineData(4)]
    [InlineData(30)]
    public void ConstantSignalKeepsItsValueAndHasNoDetails(int digits)
    {
        var (s, d) = BiorthogonalWavelets.Forward(Sequence.Of(1, 1, 1, 1), BiorthogonalFamily.Cdf97, digits: digits);
        for (int k = 0; k < 2; k++)
        {
            Assert.True(Rational.Abs(s[k] - 1) < Tiny(digits - 1));
            Assert.True(Rational.Abs(d[k]) < Tiny(digits - 1));
        }
    }

    [Theory]
    [InlineData(BoundaryExtension.Periodic)]
    [InlineData(BoundaryExtension.Symmetric)]
    public void Cdf97FamilyReconstructsExactlyInEveryTransform(BoundaryExtension boundary)
    {
        const BiorthogonalFamily f = BiorthogonalFamily.Cdf97;
        foreach (int digits in new[] { 1, 30 })
        {
            var x = Signal(16);
            var (s, d) = BiorthogonalWavelets.Forward(x, f, boundary, digits);
            Assert.Equal(x, BiorthogonalWavelets.Inverse(s, d, f, boundary, digits));
            var tree = BiorthogonalWavelets.Decompose(x, f, 4, boundary, digits);
            Assert.Equal(x, BiorthogonalWavelets.Reconstruct(tree, f, boundary, digits));
            var packet = WaveletPackets.Decompose(x, f, 3, boundary, digits);
            Assert.Equal(8, packet.Bands.Count);
            Assert.Equal(x, WaveletPackets.Reconstruct(packet, f, boundary, digits));
            var basis = WaveletPackets.BestBasis(x, f, 3, WaveletCost.Magnitude, boundary, digits);
            Assert.Equal(x, WaveletPackets.Reconstruct(basis, f, boundary, digits));
        }
    }

    // the cost of the best basis is the least one of the five bases of a two-level tree, compared directly
    [Fact]
    public void Cdf97BestBasisHasTheLeastCost()
    {
        var x = Signal(16);
        static Rational Cost(params Sequence[] bands) =>
            bands.SelectMany(b => b.Values.ToArray()).Aggregate(Rational.Zero, (sum, v) => sum + Rational.Abs(v));
        var (a, d) = BiorthogonalWavelets.Forward(x, BiorthogonalFamily.Cdf97);
        var (aa, ad) = BiorthogonalWavelets.Forward(a, BiorthogonalFamily.Cdf97);
        var (da, dd) = BiorthogonalWavelets.Forward(d, BiorthogonalFamily.Cdf97);
        var least = new[] { Cost(x), Cost(a, d), Cost(aa, ad, d), Cost(a, da, dd), Cost(aa, ad, da, dd) }.Min();
        Assert.Equal(least, WaveletPackets.BestBasis(x, BiorthogonalFamily.Cdf97, 2, WaveletCost.Magnitude).Cost);
    }

    // Each step adds a dyadic rational (at most 124 bits at 30 digits), so at any depth the only odd factors of a denominator are those of
    // the signal (12 x is an integer) and the length stays bounded. The family differs from Cdf97Forward only by the rounding.
    [Fact]
    public void Cdf97FamilyDenominatorsStayBoundedAndAgreeWithCdf97Forward()
    {
        var x = Signal(32);
        foreach (int levels in new[] { 1, 3, 5 })
        {
            var deep = BiorthogonalWavelets.Decompose(x, BiorthogonalFamily.Cdf97, levels);
            foreach (var v in deep.Details.Append(deep.Approximation).SelectMany(band => band.Values.ToArray()))
            {
                Assert.True(v.Denominator.GetBitLength() <= 124 + 4);
            }

            Assert.Equal(x, BiorthogonalWavelets.Reconstruct(deep, BiorthogonalFamily.Cdf97));
        }

        var tree = BiorthogonalWavelets.Decompose(x, BiorthogonalFamily.Cdf97, 3);
        var other = BiorthogonalWavelets.Cdf97Decompose(x, 3);
        for (int n = 0; n < other.Approximation.Length; n++)
        {
            Assert.True(Rational.Abs(tree.Approximation[n] - other.Approximation[n]) < Tiny(26));
        }

        // cubic polynomials have details of the size of the rounding away from the ends
        var cubic = Sequence.From(Enumerable.Range(0, 32).Select(n => Rational.Pow(n, 3)).ToArray());
        var (_, detail) = BiorthogonalWavelets.Forward(cubic, BiorthogonalFamily.Cdf97);
        for (int k = 2; k < 13; k++)
        {
            Assert.True(Rational.Abs(detail[k]) < Tiny(24));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => BiorthogonalWavelets.Forward(x, BiorthogonalFamily.Cdf97, digits: 0));
    }
}
