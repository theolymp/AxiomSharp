using AxiomSharp.Core.NumberSystems;
using AxiomSharp.TestSupport;

namespace AxiomSharp.SignalProcessing.Tests;

/// <summary>Upper bounds for what the floating-point and exact transforms allocate.</summary>
public class AllocationTests
{
    // 1024 Complex are 16 KiB; before pooling the temporaries: 36 KB
    [Fact]
    public void RealFftAllocatesTheResultOnly()
    {
        var x = Samples(1024);
        _ = Fft.Transform((ReadOnlySpan<double>)x);
        Assert.InRange(Allocated.Bytes(() => _ = Fft.Transform((ReadOnlySpan<double>)x)), 0, 20_000);
    }

    // 1000 Complex are 16 KB; before: 81 KB
    [Fact]
    public void BluesteinFftAllocatesTheResultOnly()
    {
        var x = Samples(1000);
        _ = Fft.Transform((ReadOnlySpan<double>)x);
        Assert.InRange(Allocated.Bytes(() => _ = Fft.Transform((ReadOnlySpan<double>)x)), 0, 20_000);
    }

    // before: 24.6 KB
    [Fact]
    public void InverseFftAllocatesTheResultOnly()
    {
        var s = Fft.Transform((ReadOnlySpan<double>)Samples(1024));
        _ = Fft.Inverse(s);
        Assert.InRange(Allocated.Bytes(() => _ = Fft.Inverse(s)), 0, 20_000);
    }

    // 16 KiB complex and 8 KiB envelope; before: 70 KB
    [Fact]
    public void AnalyticSignalTransformsInPlace()
    {
        var x = Samples(1024);
        _ = Hilbert.Envelope((ReadOnlySpan<double>)x);
        Assert.InRange(Allocated.Bytes(() => _ = Hilbert.Envelope((ReadOnlySpan<double>)x)), 0, 30_000);
    }

    // about 65 frames of 129 bins; before: 544 KB
    [Fact]
    public void ShortTimeFourierTransformsEveryFrameInPlace()
    {
        var stft = new ShortTimeFourier(256, 128);
        var x = Samples(8192);
        _ = stft.Transform(x);
        Assert.InRange(Allocated.Bytes(() => _ = stft.Transform(x)), 0, 180_000);
    }

    // the 8192 samples and the overlap weights; before: 474 KB
    [Fact]
    public void InverseShortTimeFourierTransformsEveryFrameInPlace()
    {
        var spectrum = new ShortTimeFourier(256, 128).Transform(Samples(8192));
        _ = spectrum.Inverse();
        Assert.InRange(Allocated.Bytes(() => _ = spectrum.Inverse()), 0, 100_000);
    }

    // 16 exact values; before: 350 KB
    [Fact]
    public void ExactFourierSumsTheRootsOfUnityAtOnce()
    {
        var x = Enumerable.Range(0, 16).Select(i => new Rational(i - 8, 1 + i % 4)).ToArray();
        _ = Dft.Exact(x);
        Assert.InRange(Allocated.Bytes(() => _ = Dft.Exact(x)), 0, 20_000);
    }

    private static double[] Samples(int n) => [.. Enumerable.Range(0, n).Select(i => Math.Sin(i * 0.37) + 0.5 * Math.Cos(i * 1.9))];
}
