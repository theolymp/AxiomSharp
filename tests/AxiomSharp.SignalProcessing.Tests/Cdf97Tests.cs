using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

// The (9,7) lifting steps d += alpha (s_k + s_k+1), s += beta (d_k-1 + d_k), d += gamma (s_k + s_k+1), s += delta (d_k-1 + d_k)
// act on an input e^(i w n) with c = cos w as d1 = 1 + 2 alpha c, s1 = 1 + 2 beta c d1, d2 = d1 + 2 gamma c s1, s2 = s1 + 2 delta c d2.
// Four vanishing moments on both sides mean that d2 has a double zero at c = 1 and s2 one at c = -1. Solving gives
// alpha = (t-1)/2, beta = -1/(4t^2), gamma = -t^2/(2t-1), delta = (2t-1)(2t^2-t+2)/(16t^3) with 2t^3 + 3t^2 - 2t + 2 = 0,
// and the DC gain s2(1) = 1 - 1/(2t).
public class Cdf97Tests
{
    private static Rational Tiny(int digits) => new(1, BigInteger.Pow(10, digits));

    private static Sequence Signal(int length) =>
        Sequence.From(Enumerable.Range(0, length).Select(n => new Rational((n * n * 7) % 13 - 5, n % 4 + 1)).ToArray());

    private static Sequence Impulse(int length, int at) =>
        Sequence.From(Enumerable.Range(0, length).Select(n => n == at ? Rational.One : Rational.Zero).ToArray());

    private static Rational Moment(Rational[] filter, int order) =>
        filter.Select((c, n) => c * Rational.Pow(n - 33, order)).Aggregate(Rational.Zero, (a, b) => a + b);

    [Fact]
    public void LiftingConstantsSolveTheDefiningEquations()
    {
        var k = BiorthogonalWavelets.Cdf97Lifting(40);
        var (a, b, g, d) = (k.Alpha, k.Beta, k.Gamma, k.Delta);
        var t = 1 + 2 * a;
        Assert.True(Rational.Abs(2 * t * t * t + 3 * t * t - 2 * t + 2) < Tiny(38));
        Rational D2(Rational c) => 1 + 2 * a * c + 2 * g * c * (1 + 2 * b * c * (1 + 2 * a * c));
        Rational S2(Rational c) => 1 + 2 * b * c * (1 + 2 * a * c) + 2 * d * c * D2(c);
        // exact for the rounded root: d2(1) = 0 and d2'(1) = 2 alpha + 2 gamma + 8 beta gamma + 24 alpha beta gamma = 0, s2(-1) = 0
        Assert.Equal(Rational.Zero, D2(1));
        Assert.Equal(Rational.Zero, 2 * a + 2 * g + 8 * b * g + 24 * a * b * g);
        Assert.Equal(Rational.Zero, S2(-1));
        // s2'(-1) = 0 holds for the root itself: a central difference of the quartic
        var h = Tiny(30);
        Assert.True(Rational.Abs((S2(-1 + h) - S2(-1 - h)) / (2 * h)) < Tiny(28));
        Assert.Equal(S2(1), k.Scale);

        var exact = BiorthogonalWavelets.Cdf97Lifting();
        var context = EvaluationContext.Empty.WithDigits(60);
        foreach (var (e, v) in new[] { (exact.Alpha, a), (exact.Beta, b), (exact.Gamma, g), (exact.Delta, d), (exact.Scale, k.Scale) })
        {
            Assert.True(Rational.Abs(e.Evaluate(context) - v) < Tiny(38));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => BiorthogonalWavelets.Cdf97Lifting(0));
    }

    [Theory]
    [InlineData(BoundaryExtension.Periodic)]
    [InlineData(BoundaryExtension.Symmetric)]
    public void Cdf97ReconstructsExactlyWithAnyNumberOfDigits(BoundaryExtension boundary)
    {
        foreach (int digits in new[] { 1, 30 })
        {
            foreach (var (length, levels) in new[] { (16, 3), (2, 1), (24, 2) })
            {
                var x = Signal(length);
                var (s, d) = BiorthogonalWavelets.Cdf97Forward(x, digits, boundary);
                Assert.Equal(x, BiorthogonalWavelets.Cdf97Inverse(s, d, digits, boundary));
                var tree = BiorthogonalWavelets.Cdf97Decompose(x, levels, digits, boundary);
                Assert.Equal(x, BiorthogonalWavelets.Cdf97Reconstruct(tree, digits, boundary));
            }
        }

        Assert.Throws<ArgumentException>(() => BiorthogonalWavelets.Cdf97Forward(Sequence.Of(1, 2, 3)));
        Assert.Throws<ArgumentException>(() => BiorthogonalWavelets.Cdf97Decompose(Sequence.Of(1, 2), 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => BiorthogonalWavelets.Cdf97Forward(Sequence.Of(1, 2), 30, (BoundaryExtension)7));
    }

    // the filters read off the transform: h[n] and g[n] are the coefficients number 16 of the impulse at n
    [Fact]
    public void FiltersAreSymmetricWithNineAndSevenTapsAndFourVanishingMoments()
    {
        var outputs = Enumerable.Range(0, 64).Select(n => BiorthogonalWavelets.Cdf97Forward(Impulse(64, n))).ToArray();
        var low = outputs.Select(o => o.Approximation[16]).ToArray();
        var high = outputs.Select(o => o.Detail[16]).ToArray();
        // the approximation 16 sits on sample 32, the detail 16 on sample 33
        foreach (var (filter, centre, half) in new[] { (low, 32, 4), (high, 33, 3) })
        {
            for (int n = 0; n < 64; n++)
            {
                Assert.Equal(Math.Abs(n - centre) <= half, !filter[n].IsZero);
                Assert.Equal(filter[n], filter[((2 * centre - n) % 64 + 64) % 64]);
            }
        }

        Assert.Equal(Rational.One, Moment(low, 0));
        for (int m = 0; m < 4; m++)
        {
            Assert.Equal(Rational.Zero, Moment(high, m));
        }

        Assert.NotEqual(Rational.Zero, Moment(high, 4));

        var psi = BiorthogonalWavelets.Cdf97Inverse(Sequence.From(new Rational[32]), Impulse(32, 16)).ToArray();
        Assert.Equal(Rational.Zero, Moment(psi, 0));
        Assert.Equal(Rational.Zero, Moment(psi, 1));
        Assert.True(Rational.Abs(Moment(psi, 2)) < Tiny(25));
        Assert.True(Rational.Abs(Moment(psi, 3)) < Tiny(22));
        Assert.True(Rational.Abs(Moment(psi, 4)) > Tiny(1));
    }

    [Fact]
    public void ConstantsAndCubicsHaveExactlyZeroDetails()
    {
        var (s, d) = BiorthogonalWavelets.Cdf97Forward(Sequence.Of(7, 7, 7, 7, 7, 7));
        Assert.Equal(Sequence.Of(7, 7, 7), s);
        Assert.Equal(Sequence.Of(0, 0, 0), d);
        var cubic = Sequence.From(Enumerable.Range(0, 16).Select(n => Rational.Pow(n, 3)).ToArray());
        var (_, details) = BiorthogonalWavelets.Cdf97Forward(cubic);
        for (int k = 1; k <= 5; k++)
        {
            Assert.Equal(Rational.Zero, details[k]);
        }
    }

    // whole-sample symmetry: the transform of x with mirrored ends is the first half of the periodic transform of one period
    // x0 ... x(N-1) x(N-2) ... x1 of the mirrored signal
    [Fact]
    public void SymmetricBoundaryIsThePeriodicTransformOfTheMirroredSignal()
    {
        var x = Signal(8).Values.ToArray();
        var mirrored = Sequence.From([.. x, .. x[1..^1].Reverse()]);
        var (s, d) = BiorthogonalWavelets.Cdf97Forward(Sequence.From(x), boundary: BoundaryExtension.Symmetric);
        var (ps, pd) = BiorthogonalWavelets.Cdf97Forward(mirrored);
        for (int k = 0; k < 4; k++)
        {
            Assert.Equal(ps[k], s[k]);
            Assert.Equal(pd[k], d[k]);
        }
    }
}
