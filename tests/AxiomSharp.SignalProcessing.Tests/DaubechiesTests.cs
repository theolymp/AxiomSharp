using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class DaubechiesTests
{
    private static Rational Tiny(int digits) => new(1, BigInteger.Pow(10, digits));

    private static Rational Sum(IEnumerable<Rational> values) => values.Aggregate(Rational.Zero, (a, b) => a + b);

    // The defining equations of the filter with N vanishing moments and 2N taps: sum h = sqrt2, sum_n h[n] h[n+2k] = delta_k,
    // and sum (-1)^n n^m h[2N-1-n] = 0 for m < N.
    [Theory]
    [InlineData(WaveletFamily.Haar, 1)]
    [InlineData(WaveletFamily.Daubechies4, 2)]
    [InlineData(WaveletFamily.Daubechies6, 3)]
    [InlineData(WaveletFamily.Daubechies8, 4)]
    public void FiltersSatisfyTheDefiningEquations(WaveletFamily family, int moments)
    {
        var h = Wavelets.LowPass(family, 60).ToArray();
        var g = Wavelets.HighPass(family, 60).ToArray();
        Assert.Equal(2 * moments, h.Length);
        Assert.True(Rational.Abs(Sum(h) - RationalMath.Sqrt(2, 70)) < Tiny(58));
        for (int shift = 0; shift < moments; shift++)
        {
            var product = Sum(Enumerable.Range(0, h.Length - 2 * shift).Select(n => h[n] * h[n + 2 * shift]));
            Assert.True(Rational.Abs(product - (shift == 0 ? 1 : 0)) < Tiny(58));
        }

        // the moments vanish exactly, because the factor (1 + x)^N is multiplied out in rational arithmetic
        for (int m = 0; m < moments; m++)
        {
            Assert.Equal(Rational.Zero, Sum(g.Select((c, n) => c * Rational.Pow(n, m))));
        }

        Assert.NotEqual(Rational.Zero, Sum(g.Select((c, n) => c * Rational.Pow(n, moments))));
    }

    [Theory]
    [InlineData(WaveletFamily.Haar)]
    [InlineData(WaveletFamily.Daubechies4)]
    [InlineData(WaveletFamily.Daubechies6)]
    [InlineData(WaveletFamily.Daubechies8)]
    public void RadicalFormsHaveTheValuesOfTheFilter(WaveletFamily family)
    {
        var context = EvaluationContext.Empty.WithDigits(60);
        var h = Wavelets.LowPass(family, 50).ToArray();
        var g = Wavelets.HighPass(family, 50).ToArray();
        Assert.Equal(h.Length, Wavelets.ScalingFilter(family).Count);
        for (int n = 0; n < h.Length; n++)
        {
            Assert.True(Rational.Abs(Wavelets.ScalingFilter(family)[n].Evaluate(context) - h[n]) < Tiny(45));
            Assert.True(Rational.Abs(Wavelets.WaveletFilter(family)[n].Evaluate(context) - g[n]) < Tiny(45));
        }
    }

    // Daubechies-6 is sqrt2/32 (b_0, ..., b_5) with b in Q(s), s = sqrt(5 + 2 sqrt10). s^2 = 5 + 2 sqrt10 gives (s^2 - 5)^2 = 40,
    // so s^4 = 10 s^2 + 15 and sqrt10 = (s^2 - 5)/2. Elements are coefficient vectors over 1, s, s^2, s^3; the equations
    // sum h h_shifted = delta, i.e. sum b b_shifted = 512 delta, and the three moments are then decided exactly.
    [Fact]
    public void Daubechies6IsOrthonormalExactly()
    {
        Rational[] one = [1, 0, 0, 0], s = [0, 1, 0, 0];
        Rational[] root10 = [new(-5, 2), 0, new(1, 2), 0];
        Rational[] Lin(int a, int b, int c) => [.. Enumerable.Range(0, 4).Select(i => a * one[i] + b * root10[i] + c * s[i])];
        Rational[][] b = [Lin(1, 1, 1), Lin(5, 1, 3), Lin(10, -2, 2), Lin(10, -2, -2), Lin(5, 1, -3), Lin(1, 1, -1)];

        static Rational[] Times(Rational[] x, Rational[] y)
        {
            var p = new Rational[7];
            Array.Fill(p, Rational.Zero);
            for (int i = 0; i < 4; i++)
            {
                for (int j = 0; j < 4; j++)
                {
                    p[i + j] += x[i] * y[j];
                }
            }

            for (int k = 6; k >= 4; k--)
            {
                p[k - 2] += 10 * p[k];
                p[k - 4] += 15 * p[k];
            }

            return p[..4];
        }

        for (int shift = 0; shift < 3; shift++)
        {
            var sum = Enumerable.Range(0, 6 - 2 * shift).Select(n => Times(b[n], b[n + 2 * shift]))
                .Aggregate(new Rational[] { 0, 0, 0, 0 }, (x, y) => [x[0] + y[0], x[1] + y[1], x[2] + y[2], x[3] + y[3]]);
            Assert.Equal([shift == 0 ? 512 : 0, 0, 0, 0], sum);
        }

        for (int m = 0; m < 3; m++)
        {
            for (int i = 0; i < 4; i++)
            {
                Assert.Equal(Rational.Zero, Sum(b.Select((v, n) => (n % 2 == 0 ? 1 : -1) * Rational.Pow(n, m) * v[i])));
            }
        }

        // and these are the filter of the library
        var sqrt10 = RationalMath.Sqrt(10, 70);
        var root = RationalMath.Sqrt(5 + 2 * sqrt10, 70);
        var h = Wavelets.LowPass(WaveletFamily.Daubechies6, 60);
        for (int n = 0; n < 6; n++)
        {
            var value = (b[n][0] + b[n][1] * root + b[n][2] * root * root) * RationalMath.Sqrt(2, 70) * new Rational(1, 32);
            Assert.True(Rational.Abs(value - h[n]) < Tiny(58));
        }
    }

    // N vanishing moments: the details of a polynomial of degree N - 1 vanish away from the wrap-around, those of degree N do not
    [Theory]
    [InlineData(WaveletFamily.Daubechies6, 3)]
    [InlineData(WaveletFamily.Daubechies8, 4)]
    public void DetailsOfLowDegreePolynomialsVanishAndReconstructionHolds(WaveletFamily family, int moments)
    {
        var x = Sequence.From(Enumerable.Range(0, 16).Select(n => Rational.Pow(n, moments - 1) + 3).ToArray());
        var (_, d) = Wavelets.Forward(x, family);
        for (int k = 0; k <= (16 - 2 * moments) / 2; k++)
        {
            Assert.Equal(Rational.Zero, d[k]);
        }

        var (_, above) = Wavelets.Forward(Sequence.From(Enumerable.Range(0, 16).Select(n => Rational.Pow(n, moments)).ToArray()), family);
        Assert.NotEqual(Rational.Zero, above[0]);

        var y = Sequence.Of(3, -1, 4, 1, -5, 9, 2, 6, 5, 3, 5, -8, 9, 7, 9, 3);
        var levels = Wavelets.Decompose(y, family, 4);
        var back = Wavelets.Reconstruct(levels, family);
        var energy = Sum(levels.Details.SelectMany(band => band.Values.ToArray()).Concat(levels.Approximation.Values.ToArray()).Select(v => v * v));
        Assert.True(Rational.Abs(energy - Sum(y.Values.ToArray().Select(v => v * v))) < Tiny(25));
        for (int n = 0; n < y.Length; n++)
        {
            Assert.True(Rational.Abs(back[n] - y[n]) < Tiny(28));
        }

        var doubles = y.Values.ToArray().Select(v => v.ToDouble()).ToArray();
        var again = Wavelets.Reconstruct(Wavelets.Decompose(doubles, family, 2), family);
        for (int n = 0; n < doubles.Length; n++)
        {
            Assert.Equal(doubles[n], again[n], 10);
        }
    }

    // (2,2,2,2,2,2,2,2): each split of a constant multiplies it by sqrt2 and gives details that are exactly 0 in Q(s)
    [Fact]
    public void Daubechies6BestBasisDecidesZerosExactly()
    {
        var x = Sequence.Of(2, 2, 2, 2, 2, 2, 2, 2);
        var basis = WaveletPackets.BestBasis(x, WaveletFamily.Daubechies6, 3, WaveletCost.Nonzero);
        Assert.Equal(["aaa", "aad", "ad", "d"], basis.Nodes.Select(n => n.Path));
        Assert.Equal((Rational)1, basis.Cost);
        var back = WaveletPackets.Reconstruct(basis, WaveletFamily.Daubechies6);
        for (int n = 0; n < 8; n++)
        {
            Assert.True(Rational.Abs(back[n] - 2) < Tiny(28));
        }
    }

    // as for Daubechies-6: details of a constant are exactly 0, now in the field of degree 24 of the Daubechies-8 filter
    [Fact]
    public void Daubechies8BestBasisDecidesZerosExactly()
    {
        var x = Sequence.Of(2, 2, 2, 2, 2, 2, 2, 2);
        var basis = WaveletPackets.BestBasis(x, WaveletFamily.Daubechies8, 3, WaveletCost.Nonzero);
        Assert.Equal(["aaa", "aad", "ad", "d"], basis.Nodes.Select(n => n.Path));
        Assert.Equal((Rational)1, basis.Cost);
        var back = WaveletPackets.Reconstruct(basis, WaveletFamily.Daubechies8);
        for (int n = 0; n < 8; n++)
        {
            Assert.True(Rational.Abs(back[n] - 2) < Tiny(28));
        }
    }

    // independent reference: the five bases of a two-level tree with the numeric transform at 60 digits
    [Fact]
    public void Daubechies8BestBasisHasTheLeastMagnitude()
    {
        var x = Sequence.Of(3, -1, 4, 1, -5, 9, 2, 6, 5, 3, 5, -8, 9, 7, 9, 3);
        var (a, d) = Wavelets.Forward(x, WaveletFamily.Daubechies8, 60);
        var (aa, ad) = Wavelets.Forward(a, WaveletFamily.Daubechies8, 60);
        var (da, dd) = Wavelets.Forward(d, WaveletFamily.Daubechies8, 60);
        static Rational Cost(params Sequence[] bands) => Sum(bands.SelectMany(b => b.Values.ToArray()).Select(Rational.Abs));
        var least = new[] { Cost(x), Cost(a, d), Cost(aa, ad, d), Cost(a, da, dd), Cost(aa, ad, da, dd) }.Min();
        var basis = WaveletPackets.BestBasis(x, WaveletFamily.Daubechies8, 2, WaveletCost.Magnitude);
        Assert.True(Rational.Abs(basis.Cost - least) < Tiny(28));
        Assert.True(Rational.Abs(Cost([.. basis.Nodes.Select(n => n.Coefficients)]) - least) < Tiny(28));
        var back = WaveletPackets.Reconstruct(basis, WaveletFamily.Daubechies8);
        for (int n = 0; n < x.Length; n++)
        {
            Assert.True(Rational.Abs(back[n] - x[n]) < Tiny(27));
        }

        // the other costs run through the same field arithmetic
        foreach (var cost in new[] { WaveletCost.Above(3), WaveletCost.Entropy(20) })
        {
            var other = WaveletPackets.BestBasis(x, WaveletFamily.Daubechies8, 2, cost);
            var again = WaveletPackets.Reconstruct(other, WaveletFamily.Daubechies8);
            Assert.True(Rational.Abs(again[5] - x[5]) < Tiny(27));
        }
    }
}
