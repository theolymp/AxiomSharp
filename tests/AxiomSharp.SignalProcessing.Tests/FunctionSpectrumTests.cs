using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class FunctionSpectrumTests
{
    private static readonly VariableExpression T = Expression.Variable("t");

    [Fact]
    public void AFunctionIsSampledOnTheHalfOpenInterval()
    {
        // 64 samples per metre over 2 m; a ripple of 4 cycles per metre with amplitude 3: mean square 9/2
        var s = SpectralEstimation.Periodogram(x => 3 * Math.Cos(2 * Math.PI * 4 * x), 0, 2, 64);
        Assert.Equal(65, s.Frequency.Length);
        Assert.Equal(4.0, s.Frequency[8], 1e-12);
        Assert.Equal(4.5, s.Power[8] * (s.Frequency[1] - s.Frequency[0]), 1e-10);
        var e = SpectralEstimation.Periodogram(3 * Fn.Cos(8 * Fn.Pi * T), T, 0, 2, 64);
        Assert.Equal(s.Power[8], e.Power[8], 1e-9);
    }

    [Fact]
    public void WelchAndSpectrogramAgreeWithTheSamples()
    {
        Func<double, double> f = t => Math.Sin(2 * Math.PI * t * t);
        var samples = Enumerable.Range(0, 256).Select(n => f(1 + n / 32.0)).ToArray();
        var welch = SpectralEstimation.Welch(f, 1, 9, 32, 64);
        Assert.Equal(SpectralEstimation.Welch(samples, 64, 0.5, 32).Power.ToArray(), welch.Power.ToArray());
        var transform = new ShortTimeFourier(64, 16);
        var direct = transform.Spectrogram(samples, 32);
        var sampled = transform.Spectrogram(f, 1, 9, 32);
        Assert.Equal(direct.Frequency.ToArray(), sampled.Frequency.ToArray());
        Assert.Equal(direct.Power[5].ToArray(), sampled.Power[5].ToArray());
        // the time axis is that of the function
        Assert.Equal(direct.Time[5] + 1, sampled.Time[5], 1e-12);
    }

    [Fact]
    public void BadRequestsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SpectralEstimation.Periodogram(x => x, 0, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SpectralEstimation.Periodogram(x => x, 1, 1, 8));
        Assert.Throws<ArgumentException>(() => SpectralEstimation.Periodogram(x => 1 / x, 0, 1, 8));
        Assert.Throws<ArgumentException>(() => SpectralEstimation.Periodogram(x => x, 0, 1_000_000, 1000));
    }
}
