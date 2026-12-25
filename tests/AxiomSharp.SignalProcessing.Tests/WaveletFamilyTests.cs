using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class WaveletFamilyTests
{
    private static Sequence Impulse(int length, int at) =>
        Sequence.From(Enumerable.Range(0, length).Select(n => n == at ? Rational.One : Rational.Zero).ToArray());

    private static Rational Moment(Rational[] filter, int order) =>
        filter.Select((c, n) => c * Rational.Pow(n - 33, order)).Aggregate(Rational.Zero, (a, b) => a + b);

    [Theory]
    [InlineData(BiorthogonalFamily.Cdf13, 1, 3)]
    [InlineData(BiorthogonalFamily.Cdf53, 2, 2)]
    [InlineData(BiorthogonalFamily.Cdf93, 2, 4)]
    [InlineData(BiorthogonalFamily.DeslauriersDubuc42, 4, 2)]
    [InlineData(BiorthogonalFamily.DeslauriersDubuc44, 4, 4)]
    public void VanishingMomentsOfTheAnalysisAndSynthesisWavelets(BiorthogonalFamily family, int analysis, int synthesis)
    {
        // the filters read off the transform itself: g[n] = d[16] of the impulse at n, psi = the inverse of the detail impulse
        var g = Enumerable.Range(0, 64).Select(n => BiorthogonalWavelets.Forward(Impulse(64, n), family).Detail[16]).ToArray();
        var psi = BiorthogonalWavelets.Inverse(Sequence.From(new Rational[32]), Impulse(32, 16), family).ToArray();
        for (int m = 0; m < analysis; m++)
        {
            Assert.Equal(Rational.Zero, Moment(g, m));
        }

        for (int m = 0; m < synthesis; m++)
        {
            Assert.Equal(Rational.Zero, Moment(psi, m));
        }

        Assert.NotEqual(Rational.Zero, Moment(g, analysis));
        Assert.NotEqual(Rational.Zero, Moment(psi, synthesis));
        // the low-pass has unit DC gain: a constant is its own approximation
        var (a, d) = BiorthogonalWavelets.Forward(Sequence.Of(7, 7, 7, 7, 7, 7), family);
        Assert.Equal(Sequence.Of(7, 7, 7), a);
        Assert.Equal(Sequence.Of(0, 0, 0), d);
    }

    // Cdf53 has zero detail and the same value for a constant: the signal of 8 ones has 8 nonzero values, each split halves them,
    // so three splits leave aaa = (1) and zero details
    [Fact]
    public void BestBasisOfAConstantSplitsTheApproximationOnly()
    {
        var x = Sequence.Of(1, 1, 1, 1, 1, 1, 1, 1);
        var basis = WaveletPackets.BestBasis(x, BiorthogonalFamily.Cdf53, 3, WaveletCost.Nonzero);
        Assert.Equal(["aaa", "aad", "ad", "d"], basis.Nodes.Select(n => n.Path));
        Assert.Equal((Rational)1, basis.Cost);
        Assert.Equal(x, WaveletPackets.Reconstruct(basis, BiorthogonalFamily.Cdf53));
    }

    // every basis of the two-level tree is one of: signal; (a, d); (aa, ad, d); (a, da, dd); (aa, ad, da, dd). Their costs are enumerated directly.
    [Theory]
    [InlineData(BiorthogonalFamily.Cdf13)]
    [InlineData(BiorthogonalFamily.Cdf53)]
    [InlineData(BiorthogonalFamily.DeslauriersDubuc44)]
    public void BestBasisHasTheLeastCostOfAllBases(BiorthogonalFamily family)
    {
        var x = Sequence.Of(3, -1, 4, 1, -5, 9, 2, 6, 5, 3, 5, -8, 9, 7, 9, 3);
        var (a, d) = BiorthogonalWavelets.Forward(x, family);
        var (aa, ad) = BiorthogonalWavelets.Forward(a, family);
        var (da, dd) = BiorthogonalWavelets.Forward(d, family);
        Sequence[][] bases = [[x], [a, d], [aa, ad, d], [a, da, dd], [aa, ad, da, dd]];
        (WaveletCost Cost, Func<Rational, Rational> Of)[] costs =
        [
            (WaveletCost.Magnitude, Rational.Abs),
            (WaveletCost.Above(2), v => Rational.Abs(v) > 2 ? 1 : 0),
            (WaveletCost.Of(v => v * v), v => v * v),
        ];
        foreach (var (cost, of) in costs)
        {
            var best = WaveletPackets.BestBasis(x, family, 2, cost);
            var expected = bases.Min(b => b.Aggregate(Rational.Zero, (sum, band) => band.Values.ToArray().Aggregate(sum, (s, v) => s + of(v))));
            Assert.Equal(expected, best.Cost);
            Assert.Equal(x, WaveletPackets.Reconstruct(best, family));
        }
    }

    [Fact]
    public void EntropyBestBasisReconstructsExactly()
    {
        var x = Sequence.Of(1, 1, 1, 1, -1, -1, -1, -1);
        var basis = WaveletPackets.BestBasis(x, BiorthogonalFamily.Cdf53, 3, WaveletCost.Entropy(20));
        Assert.Equal(x, WaveletPackets.Reconstruct(basis, BiorthogonalFamily.Cdf53));
        // the signal itself has only values +-1, whose terms v^2 ln v^2 vanish
        Assert.True(basis.Cost <= 0);

        // both values 2 cost -4 ln 4 each; the split (a = 2, d = 0) would cost only -4 ln 4, so the signal is kept: -8 ln 4
        var two = WaveletPackets.BestBasis(Sequence.Of(2, 2), BiorthogonalFamily.Cdf53, 1, WaveletCost.Entropy(20));
        Assert.True(Rational.Abs(two.Cost + 8 * RationalMath.Ln(4, 30)) < new Rational(1, 1_000_000_000_000_000));
    }

    // The five bases of the two-level tree are enumerated with costs taken from the orthonormal Decompose at 40 digits (closed forms
    // with sqrt2 and sqrt3), an independent path to the exact comparison inside BestBasis.
    [Theory]
    [InlineData(WaveletFamily.Haar)]
    [InlineData(WaveletFamily.Daubechies4)]
    [InlineData(WaveletFamily.Daubechies6)]
    public void OrthogonalBestBasisHasTheLeastCostOfAllBases(WaveletFamily family)
    {
        var tolerance = new Rational(1, System.Numerics.BigInteger.Pow(10, 20));
        (WaveletCost Cost, Func<Rational, Rational> Of)[] costs =
        [
            (WaveletCost.Magnitude, Rational.Abs),
            (WaveletCost.Above(2), v => Rational.Abs(v) > 2 ? 1 : 0),
            (WaveletCost.Nonzero, v => Rational.Abs(v) < new Rational(1, 1_000_000_000) ? 0 : 1),
            (WaveletCost.Entropy(30), v => Rational.Abs(v) < new Rational(1, 1_000_000_000) ? 0 : -(v * v * RationalMath.Ln(v * v, 40))),
        ];
        for (int seed = 0; seed < 6; seed++)
        {
            var x = Sequence.From(Enumerable.Range(0, 8).Select(n => new Rational((n * n * (seed + 3) + 5 * n + seed) % 11 - 5, 1 + seed % 3)).ToArray());
            var (a, d) = Wavelets.Forward(x, family, 40);
            var (aa, ad) = Wavelets.Forward(a, family, 40);
            var (da, dd) = Wavelets.Forward(d, family, 40);
            Sequence[][] bases = [[x], [a, d], [aa, ad, d], [a, da, dd], [aa, ad, da, dd]];
            foreach (var (cost, of) in costs)
            {
                var best = WaveletPackets.BestBasis(x, family, 2, cost);
                var expected = bases.Min(b => b.Aggregate(Rational.Zero, (sum, band) => band.Values.ToArray().Aggregate(sum, (s, v) => s + of(v))));
                Assert.True(Rational.Abs(best.Cost - expected) < tolerance);
                var back = WaveletPackets.Reconstruct(best, family);
                for (int n = 0; n < x.Length; n++)
                {
                    Assert.True(Rational.Abs(back[n] - x[n]) < tolerance);
                }
            }
        }
    }

    // Haar of eight ones: aaa = 8 / 2^(3/2) = 2 sqrt2, every detail exactly 0, so one nonzero value
    [Fact]
    public void HaarBestBasisOfAConstant()
    {
        var x = Sequence.Of(1, 1, 1, 1, 1, 1, 1, 1);
        var basis = WaveletPackets.BestBasis(x, WaveletFamily.Haar, 3, WaveletCost.Nonzero);
        Assert.Equal(["aaa", "aad", "ad", "d"], basis.Nodes.Select(n => n.Path));
        Assert.Equal((Rational)1, basis.Cost);
        Assert.True(Rational.Abs(basis.Nodes[0].Coefficients[0] - 2 * RationalMath.Sqrt(2, 40)) < new Rational(1, System.Numerics.BigInteger.Pow(10, 29)));
    }

    // (1,1,1,1): the second level has aa = 4/2 = 2 exactly. |2| > 2 is false, so no band of any basis counts and the signal is kept.
    [Fact]
    public void ThresholdsAreDecidedExactly()
    {
        var basis = WaveletPackets.BestBasis(Sequence.Of(2, 2, 2, 2), WaveletFamily.Haar, 2, WaveletCost.Above(4));
        Assert.Equal(Rational.Zero, basis.Cost);
        Assert.Equal([""], basis.Nodes.Select(n => n.Path));
        // own cost: four values 3 > 2; aa = 6, the rest 0, so one value above 2 after splitting
        var split = WaveletPackets.BestBasis(Sequence.Of(3, 3, 3, 3), WaveletFamily.Haar, 2, WaveletCost.Above(2));
        Assert.Equal((Rational)1, split.Cost);
        Assert.Throws<ArgumentException>(() => WaveletPackets.BestBasis(Sequence.Of(1, 2), WaveletFamily.Haar, 1, WaveletCost.Of(v => v)));
        Assert.Throws<ArgumentOutOfRangeException>(() => WaveletPackets.BestBasis(Sequence.Of(1, 2), (WaveletFamily)9, 1, WaveletCost.Nonzero));
    }

    // Whole-sample symmetry continues x0..x3 as ... x2 x1 | x0 x1 x2 x3 | x2 x1 ... . Cdf53 of (0, 1, 2, 3):
    // d0 = 1 - (0 + 2)/2 = 0, d1 = 3 - (2 + x4)/2 with x4 = x2 = 2, so d1 = 1;
    // s0 = 0 + (d(-1) + d0)/4 with d(-1) the detail at position -1, which mirrors to position 1: d0, so s0 = 0; s1 = 2 + (0 + 1)/4 = 9/4.
    // With periodic boundaries x4 = x0 = 0 gives d1 = 2 instead.
    [Fact]
    public void SymmetricBoundaryMirrorsAboutTheEndSamples()
    {
        var (a, d) = BiorthogonalWavelets.Forward(Sequence.Of(0, 1, 2, 3), BiorthogonalFamily.Cdf53, BoundaryExtension.Symmetric);
        Assert.Equal(Sequence.Of(0, new Rational(9, 4)), a);
        Assert.Equal(Sequence.Of(0, 1), d);
        Assert.Equal(Sequence.Of(0, 2), BiorthogonalWavelets.Forward(Sequence.Of(0, 1, 2, 3), BiorthogonalFamily.Cdf53).Detail);
    }

    [Theory]
    [InlineData(BiorthogonalFamily.Cdf13)]
    [InlineData(BiorthogonalFamily.Cdf53)]
    [InlineData(BiorthogonalFamily.Cdf93)]
    [InlineData(BiorthogonalFamily.DeslauriersDubuc42)]
    [InlineData(BiorthogonalFamily.DeslauriersDubuc44)]
    public void SymmetricBoundaryReconstructsExactly(BiorthogonalFamily family)
    {
        const BoundaryExtension symmetric = BoundaryExtension.Symmetric;
        // lengths 16 (bands down to 2) and 2 (every index wraps several times)
        foreach (var (length, levels) in new[] { (16, 3), (2, 1), (24, 2) })
        {
            var x = Sequence.From(Enumerable.Range(0, length).Select(n => new Rational((n * n * 7) % 13 - 5, n % 4 + 1)).ToArray());
            Assert.Equal(x, BiorthogonalWavelets.Reconstruct(BiorthogonalWavelets.Decompose(x, family, levels, symmetric), family, symmetric));
            Assert.Equal(x, WaveletPackets.Reconstruct(WaveletPackets.Decompose(x, family, levels, symmetric), family, symmetric));
            var basis = WaveletPackets.BestBasis(x, family, levels, WaveletCost.Magnitude, symmetric);
            Assert.Equal(x, WaveletPackets.Reconstruct(basis, family, symmetric));
        }

        // a constant stays its own approximation
        var (a, d) = BiorthogonalWavelets.Forward(Sequence.Of(7, 7, 7, 7), family, symmetric);
        Assert.Equal(Sequence.Of(7, 7), a);
        Assert.Equal(Sequence.Of(0, 0), d);
        Assert.Throws<ArgumentOutOfRangeException>(() => BiorthogonalWavelets.Forward(Sequence.Of(1, 2), family, (BoundaryExtension)7));
    }

    [Fact]
    public void BasisReconstructionRejectsGaps()
    {
        var one = Sequence.Of(1);
        Assert.Throws<ArgumentException>(() => WaveletPackets.Reconstruct(new WaveletPacketBasis([new(1, 0, one)], 0), BiorthogonalFamily.Cdf53));
        Assert.Throws<ArgumentException>(() => WaveletPackets.Reconstruct(new WaveletPacketBasis([new(1, 1, one), new(1, 0, one)], 0), BiorthogonalFamily.Cdf53));
        Assert.Throws<ArgumentException>(() => WaveletPackets.Reconstruct(new WaveletPacketBasis([], 0), BiorthogonalFamily.Cdf53));
        Assert.Throws<ArgumentOutOfRangeException>(() => WaveletCost.Above(-1));
    }

    [Theory]
    [InlineData(BiorthogonalFamily.Cdf13)]
    [InlineData(BiorthogonalFamily.Cdf53)]
    [InlineData(BiorthogonalFamily.Cdf93)]
    [InlineData(BiorthogonalFamily.DeslauriersDubuc42)]
    [InlineData(BiorthogonalFamily.DeslauriersDubuc44)]
    public void ReconstructionIsExact(BiorthogonalFamily family)
    {
        var x = Sequence.From(Enumerable.Range(0, 16).Select(n => new Rational((n * n * 7) % 13 - 5, n % 4 + 1)).ToArray());
        Assert.Equal(x, BiorthogonalWavelets.Reconstruct(BiorthogonalWavelets.Decompose(x, family, 3), family));
        var packet = WaveletPackets.Decompose(x, family, 3);
        Assert.Equal(8, packet.Bands.Count);
        Assert.Equal(x, WaveletPackets.Reconstruct(packet, family));
        // the shortest signal wraps every index
        var (a, d) = BiorthogonalWavelets.Forward(Sequence.Of(3, -8), family);
        Assert.Equal(Sequence.Of(3, -8), BiorthogonalWavelets.Inverse(a, d, family));
    }

    [Fact]
    public void Cdf53SequenceFormAgreesWithTheSpanForm()
    {
        var x = Sequence.Of(2, -1, 5, 3, 0, 4);
        var (s, d) = BiorthogonalWavelets.Cdf53Forward(x.Values);
        var (a, b) = BiorthogonalWavelets.Forward(x, BiorthogonalFamily.Cdf53);
        Assert.Equal(Sequence.Of(s), a);
        Assert.Equal(Sequence.Of(d), b);
    }

    [Fact]
    public void HaarPacketsSplitTheDetailsToo()
    {
        // (1,2,3,4): a = (3, 7)/sqrt2, d = (-1, -1)/sqrt2; split again: aa = 10/2, ad = -4/2, da = -2/2, dd = 0
        var x = Sequence.Of(1, 2, 3, 4);
        var packet = WaveletPackets.Decompose(x, WaveletFamily.Haar, 2);
        Rational[] expected = [5, -2, -1, 0];
        var tolerance = new Rational(1, System.Numerics.BigInteger.Pow(10, 28));
        for (int i = 0; i < 4; i++)
        {
            Assert.True(Rational.Abs(packet.Bands[i][0] - expected[i]) < tolerance);
        }

        foreach (var family in new[] { WaveletFamily.Haar, WaveletFamily.Daubechies4 })
        {
            var back = WaveletPackets.Reconstruct(WaveletPackets.Decompose(x, family, 2), family);
            for (int n = 0; n < 4; n++)
            {
                Assert.True(Rational.Abs(back[n] - x[n]) < tolerance);
            }
        }
    }

    [Fact]
    public void PacketsCheckTheirArguments()
    {
        Assert.Throws<ArgumentException>(() => WaveletPackets.Decompose(Sequence.Of(1, 2, 3), BiorthogonalFamily.Cdf53, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => WaveletPackets.Decompose(Sequence.Of(1, 2), WaveletFamily.Haar, 0));
        Assert.Throws<ArgumentException>(() => WaveletPackets.Reconstruct(new WaveletPacket([Sequence.Of(1)]), BiorthogonalFamily.Cdf53));
        Assert.Throws<ArgumentException>(() => BiorthogonalWavelets.Decompose(Sequence.Of(1, 2), BiorthogonalFamily.Cdf93, 2));
    }
}
