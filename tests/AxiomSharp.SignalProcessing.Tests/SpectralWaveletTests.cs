using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class SpectralWaveletTests
{
    private static void AssertClose(double[] expected, double[] actual, int precision)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], actual[i], precision);
        }
    }

    private static double[] Cosine(int n, int k0) => [.. Enumerable.Range(0, n).Select(i => Math.Cos(2 * Math.PI * k0 * i / n))];

    [Fact]
    public void PeriodogramOfCosineOnABinIsAnalytic()
    {
        // x = cos(2 pi n/8), rectangular window, fs = 1: X_1 = 4 (magnitude 8/2), so P_1 = 2 * 16 / (1 * 8) = 4 and the other bins are 0
        var s = SpectralEstimation.Periodogram(Cosine(8, 1));
        Assert.Equal([0.0, 0.125, 0.25, 0.375, 0.5], s.Frequency.ToArray());
        Assert.Equal([0.0, 4, 0, 0, 0], s.Power.Select(p => Math.Round(p, 9)));
        // Parseval: sum P_k * df = mean square 1/2
        Assert.Equal(0.5, s.Power.Sum() * 0.125, 9);
    }

    [Fact]
    public void PeriodogramScalesWithSampleRate()
    {
        // P_k = |X_k|^2 / (fs U): doubling fs halves the power, the frequencies double
        var a = SpectralEstimation.Periodogram(Cosine(8, 1), 1);
        var b = SpectralEstimation.Periodogram(Cosine(8, 1), 2);
        Assert.Equal(a.Power[1] / 2, b.Power[1], 12);
        Assert.Equal(2 * a.Frequency[1], b.Frequency[1], 12);
    }

    [Fact]
    public void WelchOfPeriodicSignalEqualsPeriodogramOfSegment()
    {
        // two identical periods of length 8 with 0 % overlap: both segments give the same periodogram, so the average does too
        var x = Cosine(8, 1).Concat(Cosine(8, 1)).ToArray();
        var w = SpectralEstimation.Welch(x, 8, 0, 1, WindowType.Rectangular);
        var p = SpectralEstimation.Periodogram(Cosine(8, 1));
        AssertClose([.. p.Power], [.. w.Power], 12);
    }

    [Fact]
    public void WelchSegmentCountWithOverlap()
    {
        // length 16, segment 8, 50 % overlap: hop 4, segments at 0, 4, 8: three segments, all of the same cosine period -> same spectrum
        var x = Cosine(16, 2);
        var w = SpectralEstimation.Welch(x, 8, 0.5, 1, WindowType.Rectangular);
        // inside a segment of 8 the signal is cos(2 pi m/8 + phase), i.e. bin 1 for every offset: P_1 = 4 as in the periodogram test
        Assert.Equal(4, w.Power[1], 9);
        Assert.Equal(0, w.Power[2], 9);
    }

    [Fact]
    public void PeriodogramOfAnyLength()
    {
        // unit impulse, rectangular window: U = sum w^2 = 6 and |X_k|^2 = 1, so P_k = |X_k|^2 / U = 1/6 at k = 0,
        // doubled (folded) at k = 1, 2 to 1/3, and not doubled at N/2 = 3
        var x = new double[6];
        x[0] = 1;
        var p = SpectralEstimation.Periodogram(x);
        Assert.Equal(1.0 / 6, p.Power[0], 12);
        Assert.Equal(1.0 / 3, p.Power[1], 12);
        Assert.Equal(1.0 / 3, p.Power[2], 12);
        Assert.Equal(1.0 / 6, p.Power[3], 12);
    }

    [Fact]
    public void SpectralInputsAreValidated()
    {
        Assert.Throws<ArgumentException>(() => SpectralEstimation.Periodogram(new double[0]));
        Assert.Throws<ArgumentException>(() => SpectralEstimation.Welch(new double[4], 8));
        Assert.Throws<ArgumentException>(() => SpectralEstimation.Welch(new double[16], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SpectralEstimation.Welch(new double[16], 8, 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SpectralEstimation.Periodogram(new double[8], 0));
    }

    [Fact]
    public void HaarOnFourSamples()
    {
        // a = (1+2, 3+4)/sqrt2 = (3/sqrt2, 7/sqrt2); d = (1-2, 3-4)/sqrt2 = (-1/sqrt2, -1/sqrt2)
        var (a, d) = Wavelets.Forward([1, 2, 3, 4], WaveletFamily.Haar);
        double r = Math.Sqrt(2);
        AssertClose([3 / r, 7 / r], a, 12);
        AssertClose([-1 / r, -1 / r], d, 12);
        AssertClose([1, 2, 3, 4], Wavelets.Inverse(a, d, WaveletFamily.Haar), 12);
    }

    [Fact]
    public void Daubechies4VanishesOnConstantsAndLinearRamps()
    {
        // constant c: detail 0 and approximation sqrt(2) c (sum of the low-pass taps is sqrt2)
        var (a, d) = Wavelets.Forward([5, 5, 5, 5, 5, 5, 5, 5], WaveletFamily.Daubechies4);
        Assert.All(d, v => Assert.Equal(0, v, 12));
        Assert.All(a, v => Assert.Equal(5 * Math.Sqrt(2), v, 12));
        // ramp 0..7: two vanishing moments make the details zero at the interior positions k = 0, 1 (no wrap-around yet)
        var (_, dr) = Wavelets.Forward([0, 1, 2, 3, 4, 5, 6, 7], WaveletFamily.Daubechies4);
        Assert.Equal(0, dr[0], 12);
        Assert.Equal(0, dr[1], 12);
    }

    [Theory]
    [InlineData(WaveletFamily.Haar)]
    [InlineData(WaveletFamily.Daubechies4)]
    public void TransformIsOrthogonalAndInvertible(WaveletFamily family)
    {
        double[] x = [3, -1, 4, 1, -5, 9, 2, -6, 5, 3, 5, -8, 9, 7, 9, -3];
        var d = Wavelets.Decompose(x, family, 3);
        // energy is preserved over all levels (orthogonal transform)
        double energy = x.Sum(v => v * v);
        double coeffs = d.Approximation.Sum(v => v * v) + d.Details.Sum(level => level.Sum(v => v * v));
        Assert.Equal(energy, coeffs, 9);
        Assert.Equal(16 / 8, d.Approximation.Length);
        AssertClose(x, Wavelets.Reconstruct(d, family), 9);
    }

    [Fact]
    public void FilterPairsHaveUnitNorm()
    {
        // sum h^2 = 1 for the orthonormal pair, and sum g = 0 (the high-pass blocks the constant)
        foreach (var family in new[] { WaveletFamily.Haar, WaveletFamily.Daubechies4 })
        {
            var h = Wavelets.LowPass(family);
            var g = Wavelets.HighPass(family);
            Assert.Equal(1, h.Sum(v => v * v), 12);
            Assert.Equal(0, g.Sum(), 12);
        }
    }

    [Fact]
    public void WaveletLengthAndLevelsAreValidated()
    {
        Assert.Throws<ArgumentException>(() => Wavelets.Forward(new double[3], WaveletFamily.Haar));
        Assert.Throws<ArgumentException>(() => Wavelets.Decompose(new double[12], WaveletFamily.Haar, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => Wavelets.Decompose(new double[8], WaveletFamily.Haar, 0));
    }

    [Fact]
    public void NlmsOneTapStepIsExact()
    {
        // desired = 0.5 x with x = +-1 (u^2 = 1): with eps = 0 and mu = 1 the weight jumps to 0.5 in one step
        double[] x = [1, -1, 1, -1];
        double[] d = [0.5, -0.5, 0.5, -0.5];
        var r = AdaptiveFilter.Nlms(x, d, 1, 1, 0);
        Assert.Equal(0.5, r.Weights[0], 12);
        Assert.Equal(0, r.Output[0], 12);
        // second sample: y = 0.5 * (-1) = -0.5 = d, so the error is zero and the weight stays
        Assert.Equal(-0.5, r.Output[1], 12);
    }

    [Fact]
    public void LmsOneTapErrorContractsGeometrically()
    {
        // x = +-1, u^2 = 1: e[n] = 0.5 - w[n], w[n+1] = w[n] + mu e[n]. With mu = 0.5 and w[0] = 0:
        // w after k steps is 0.5 (1 - 0.5^k): 0.25, 0.375, 0.4375, ...
        double[] x = [1, -1, 1, -1, 1, -1];
        double[] d = x.Select(v => 0.5 * v).ToArray();
        var r = AdaptiveFilter.Lms(x, d, 1, 0.5);
        Assert.Equal(0.5 * (1 - Math.Pow(0.5, 6)), r.Weights[0], 12);
    }

    [Fact]
    public void NlmsIdentifiesATwoTapSystem()
    {
        // desired = x[n] - 0.5 x[n-1] from a pseudo-random +-1 input (fixed LCG seed): the weights converge to (1, -0.5)
        var rng = new Random(12345);
        var x = Enumerable.Range(0, 4000).Select(_ => rng.Next(2) == 0 ? 1.0 : -1.0).ToArray();
        var d = new double[x.Length];
        for (int n = 0; n < x.Length; n++)
        {
            d[n] = x[n] - (n > 0 ? 0.5 * x[n - 1] : 0);
        }

        var r = AdaptiveFilter.Nlms(x, d, 2, 0.5);
        Assert.Equal(1, r.Weights[0], 6);
        Assert.Equal(-0.5, r.Weights[1], 6);
        var l = AdaptiveFilter.Lms(x, d, 2, 0.05);
        Assert.Equal(1, l.Weights[0], 2);
        Assert.Equal(-0.5, l.Weights[1], 2);
    }

    [Fact]
    public void AdaptiveInputsAreValidated()
    {
        Assert.Throws<ArgumentException>(() => AdaptiveFilter.Lms(new double[3], new double[2], 1, 0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => AdaptiveFilter.Lms(new double[3], new double[3], 0, 0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => AdaptiveFilter.Nlms(new double[3], new double[3], 1, 2));
        Assert.Throws<ArgumentException>(() => AdaptiveFilter.Lms(new double[1 << 20], new double[1 << 20], 64, 0.5));
    }

    [Fact]
    public void LmsReportsDivergenceInsteadOfReturningInfinities()
    {
        // constant input and desired 1 with two taps: R = [[1, 1], [1, 1]] has eigenvalue 2, and the sum s of the weights obeys
        // s[n+1] - 1 = (1 - 2 mu) (s[n] - 1) = -2 (s[n] - 1) for mu = 1.5. The deviation doubles per sample, so the weights overflow
        // after about 1100 samples; the first sample already starts with deviation -1.
        var x = Enumerable.Repeat(1.0, 3000).ToArray();
        var d = Enumerable.Repeat(1.0, 3000).ToArray();
        var ex = Assert.Throws<InvalidOperationException>(() => AdaptiveFilter.Lms(x, d, 2, 1.5));
        Assert.Contains("diverged", ex.Message);
        // the same signal with mu = 0.5 has factor 1 - 2 * 0.5 = 0 and reaches the fixed point after one sample
        var r = AdaptiveFilter.Lms(x, d, 2, 0.5);
        Assert.All(r.Error, e => Assert.True(double.IsFinite(e)));
    }

    [Fact]
    public void RlsWithConstantInputHasTheRunningMeanAsWeight()
    {
        // input 1, desired 1, one tap, forgetting 1 and delta 1: P_n = 1/(n+1) and the gain k_n = P_n/(1 + P_n) give w_n = n/(n+1)
        // exactly (after one sample w = 1/2). Here w_n is the running mean of the desired values with the prior weight 0.
        var ones = Enumerable.Repeat(1.0, 50).ToArray();
        var r = AdaptiveFilter.Rls(ones, ones, 1, 1.0, 1.0);
        Assert.Equal(50.0 / 51.0, r.Weights[0], 12);
        Assert.Equal(0.5, AdaptiveFilter.Rls(ones.AsSpan(0, 1), ones.AsSpan(0, 1), 1).Weights[0], 12);
    }

    [Fact]
    public void RlsIdentifiesATwoTapSystemQuickly()
    {
        // same system as the NLMS test: the noiseless least-squares problem has the exact solution (1, -0.5), and the
        // regularisation delta = 1e-3 only biases the early estimates by about delta / n
        var rng = new Random(12345);
        var x = Enumerable.Range(0, 4000).Select(_ => rng.Next(2) == 0 ? 1.0 : -1.0).ToArray();
        var d = new double[x.Length];
        for (int n = 0; n < x.Length; n++)
        {
            d[n] = x[n] - (n > 0 ? 0.5 * x[n - 1] : 0);
        }

        var r = AdaptiveFilter.Rls(x, d, 2, 1.0, 1e-3);
        Assert.Equal(1, r.Weights[0], 6);
        Assert.Equal(-0.5, r.Weights[1], 6);
    }

    [Fact]
    public void RlsIsValidated()
    {
        double[] x = [1, 2];
        Assert.Throws<ArgumentOutOfRangeException>(() => AdaptiveFilter.Rls(x, x, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => AdaptiveFilter.Rls(x, x, AdaptiveFilter.MaxRlsTaps + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => AdaptiveFilter.Rls(x, x, 1, 1.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => AdaptiveFilter.Rls(x, x, 1, 1.0, 0));
        Assert.Throws<ArgumentException>(() => AdaptiveFilter.Rls(x, new double[3], 1));
    }
}
