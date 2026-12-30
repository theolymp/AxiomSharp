using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class ShortTimeFourierTests
{
    private static readonly Sequence X = Sequence.Of(1, -2, 3, new Rational(1, 3), 5, 0, -1, 2, 7, new Rational(-5, 4), 4);

    [Fact]
    public void FramesAndValuesAreThoseOfTheSums()
    {
        // two frames [1, 2] and [3, 4] without overlap; their two-point DFTs are (sum, difference)
        var stft = new ShortTimeFourier(2, 2, WindowType.Rectangular);
        var s = stft.Transform(Sequence.Of(1, 2, 3, 4));
        Assert.Equal(2, s.Frames);
        Assert.Equal(2, s.Bins);
        Assert.Equal(3, s[0, 0].ToRational());
        Assert.Equal(-1, s[0, 1].ToRational());
        Assert.Equal(7, s[1, 0].ToRational());
        Assert.Equal(-1, s[1, 1].ToRational());

        // four-point frame padded to M = 4 from N = 2: X[1] = 1 + 2 (-i)
        var padded = new ShortTimeFourier(2, 2, WindowType.Rectangular, fftLength: 4).Transform(Sequence.Of(1, 2));
        Assert.Equal(CyclotomicNumber.Of(1) - 2 * CyclotomicNumber.I, padded[0, 1]);
        Assert.Equal(-1, padded[0, 2].ToRational());
    }

    [Fact]
    public void EveryFrameThatOverlapsTheSignalIsTaken()
    {
        // N = 4, H = 2: starts -2, 0, 2 for three samples
        var stft = new ShortTimeFourier(4, 2, WindowType.Rectangular);
        Assert.Equal(3, stft.FrameCount(3));
        Assert.Equal([-2, 0, 2], Enumerable.Range(0, 3).Select(stft.FrameStart));
        var s = stft.Transform(Sequence.Of(1, 2, 3));
        // the DC value is the sum of the samples under the frame
        Assert.Equal([3, 6, 3], Enumerable.Range(0, 3).Select(m => s[m, 0].ToRational()));
    }

    [Fact]
    public void AToneAtABinHasItsPowerThere()
    {
        // cos(2 pi 2 n / 8): the DFT of a full period is N/2 = 4 at k = 2, so P = 2 |X|^2 / (fs N) = 2 * 16 / 8 = 4
        var tone = Sequence.Of(1, 0, -1, 0, 1, 0, -1, 0);
        var stft = new ShortTimeFourier(8, 8, WindowType.Rectangular);
        var s = stft.Transform(tone);
        Assert.Equal(4, s[0, 2].ToRational());
        var g = s.Spectrogram();
        Assert.True(g.IsExact);
        Assert.Equal(Sequence.Of(0, 0, 4, 0, 0), g.Power[0]);
        Assert.Equal(new Rational(1, 4), g.Frequency[2]);
        Assert.Equal(new Rational(7, 2), g.Time[0]);

        // at 8000 Hz: 2000 Hz and 4 / 8000 = 0.0005 per hertz
        var f = stft.Spectrogram(tone.ToDoubles(), 8000);
        Assert.Equal(2000, f.Frequency[2], 1e-9);
        Assert.Equal(0.0005, f.Power[0][2], 1e-12);
        Assert.Equal(0, f.Power[0][1], 1e-12);
    }

    [Fact]
    public void HannFrameHasTheValuesOfTheWindowedSum()
    {
        // Hann(5) = (0, 1/2, 1, 1/2, 0); on ones the DC value is 2 and the energy U is 3/2, so P0 = 4 / (3/2) = 8/3
        var stft = new ShortTimeFourier(5, 5);
        var s = stft.Transform(Sequence.Of(1, 1, 1, 1, 1));
        Assert.Equal(2, s[0, 0].ToRational());
        var g = s.Spectrogram();
        Assert.Equal(new Rational(8, 3), g.Power[0][0]);
        // cos(2 pi / 5) is irrational, so the other bins are rounded and the spectrogram says so
        Assert.False(g.IsExact);
    }

    [Theory]
    [InlineData(4, 1, WindowType.Hann, 4)]
    [InlineData(5, 3, WindowType.Hann, 8)]
    [InlineData(4, 4, WindowType.Rectangular, 4)]
    [InlineData(5, 2, WindowType.Bartlett, 5)]
    [InlineData(7, 5, WindowType.Hamming, 12)]
    [InlineData(7, 2, WindowType.Blackman, 7)]
    public void TheInverseReturnsTheSignalExactlyAndInFloatingPoint(int length, int hop, WindowType window, int fft)
    {
        var stft = new ShortTimeFourier(length, hop, window, fft);
        Assert.True(stft.IsInvertible);
        Assert.Equal(X, stft.Transform(X).Inverse());

        var back = stft.Transform(X.ToDoubles()).Inverse();
        Assert.Equal(X.Length, back.Length);
        for (int n = 0; n < back.Length; n++)
        {
            Assert.Equal(X[n].ToDouble(), back[n], 1e-9);
        }
    }

    [Fact]
    public void ShortAndEmptySignalsComeBack()
    {
        var stft = new ShortTimeFourier(16, 4);
        var one = Sequence.Of(3);
        var exact = new ShortTimeFourier(16, 4, WindowType.Rectangular);
        Assert.Equal(one, exact.Transform(one).Inverse());
        Assert.Equal(3, stft.Transform([3.0]).Inverse()[0], 1e-9);

        var empty = exact.Transform(Sequence.Of());
        Assert.Equal(0, empty.Frames);
        Assert.Equal(0, empty.Inverse().Length);
        var none = stft.Transform(ReadOnlySpan<double>.Empty);
        Assert.Equal(0, none.Frames);
        Assert.Empty(none.Inverse());
        Assert.Empty(none.Spectrogram().Power);
    }

    [Fact]
    public void AChangedSpectrumGivesTheChangedSignal()
    {
        var stft = new ShortTimeFourier(4, 2, WindowType.Rectangular, fftLength: 8);
        var s = stft.Transform(X);
        Assert.Equal(2 * X, s.Map((_, _, v) => 2 * v).Inverse());

        // removing bins with cos(pi/4) values leaves irrational samples
        var low = s.Map((_, k, v) => k <= 1 ? v : CyclotomicNumber.Zero);
        Assert.Throws<InvalidOperationException>(() => low.Inverse());
        var rounded = low.Inverse(20);
        var floating = stft.Transform(X.ToDoubles()).Map((_, k, v) => k <= 1 ? v : Complex.Zero).Inverse();
        for (int n = 0; n < floating.Length; n++)
        {
            Assert.Equal(floating[n], rounded[n].ToDouble(), 1e-9);
        }
    }

    [Fact]
    public void WindowsOfYourOwnAreTakenAsTheyAre()
    {
        var window = Sequence.Of(1, 2, 3);
        var stft = new ShortTimeFourier(window, 2);
        Assert.Equal(X, stft.Transform(X).Inverse());
        // frame 1 starts at sample 0: 1*1 + 2*(-2) + 3*3 = 6
        Assert.Equal(6, stft.Transform(X)[1, 0].ToRational());
    }

    [Fact]
    public void TheReconstructionConditionIsChecked()
    {
        // Hann is zero at both ends: with H = N - 1 the samples at those positions are under no window value
        Assert.False(new ShortTimeFourier(8, 7).IsInvertible);
        Assert.True(new ShortTimeFourier(8, 6).IsInvertible);
        Assert.False(new ShortTimeFourier(8, 9, WindowType.Rectangular).IsInvertible);
        Assert.True(new ShortTimeFourier(8, 8, WindowType.Rectangular).IsInvertible);
        Assert.False(new ShortTimeFourier(8, 7, WindowType.Blackman).IsInvertible);
        Assert.False(new ShortTimeFourier(2, 1).IsInvertible);
        Assert.False(new ShortTimeFourier(Sequence.Of(1, 0, 1, 0), 2).IsInvertible);

        var stft = new ShortTimeFourier(8, 7);
        Assert.Throws<InvalidOperationException>(() => stft.Transform([1.0, 2.0]).Inverse());
        Assert.Throws<InvalidOperationException>(() => new ShortTimeFourier(5, 5).Transform(Sequence.Of(1)).Inverse());
    }

    [Fact]
    public void InvalidArgumentsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShortTimeFourier(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShortTimeFourier((1 << 16) + 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShortTimeFourier(8, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShortTimeFourier(8, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShortTimeFourier(8, 4, fftLength: 7));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShortTimeFourier(Sequence.Of(), 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShortTimeFourier(8, 4, (WindowType)99));
        // Hann(8) has irrational values, 256 is past the exact transform length
        Assert.Throws<ArgumentException>(() => new ShortTimeFourier(8, 4).Transform(X));
        Assert.Throws<ArgumentException>(() => new ShortTimeFourier(8, 4, WindowType.Rectangular, 256).Transform(X));
        Assert.Throws<ArgumentException>(() => new ShortTimeFourier(64, 1, WindowType.Rectangular).Transform(Sequence.Step(1000)));
        var s = new ShortTimeFourier(4, 2).Transform([1.0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => s.Spectrogram(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.Spectrogram(double.NaN));
        var e = new ShortTimeFourier(5, 2).Transform(Sequence.Of(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => e.Spectrogram(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => e.Spectrogram(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => e.Inverse(501));
        Assert.Equal(Sequence.Of(1), e.Inverse(500));
    }
}
