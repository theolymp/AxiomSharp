using AxiomSharp.SignalProcessing;
using AxiomSharp.Streaming;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/signal-processing.md: signals that are not sound.</summary>
public class SignalSamplesExamples
{
    [Fact]
    public void Vibration()
    {
        #region Vibration
        // a machine at 2048 samples per second: 24 Hz rotation and a weak bearing tone at 157 Hz
        var shaft = SignalGenerator.Sine<double>(2048, 8192, 24);
        var bearing = SignalGenerator.Sine<double>(2048, 8192, 157, new Rational(1, 10));
        double[] x = [.. shaft.Zip(bearing, (a, b) => a + b)];
        var spectrum = SpectralEstimation.Welch(x, segmentLength: 2048, sampleRate: 2048);
        var highPass = EqualizerBand.HighPass(100, new Rational(7, 10)).Digital(2048, 12);
        var envelope = new BiquadCascade<double>(BiquadCoefficients.From(highPass));   // keep what is above 100 Hz
        double[] high = envelope.Run<double>(x);
        #endregion

        double tone = 0.01 / 2;                                                // mean square of amplitude 1/10
        Assert.Equal(tone, spectrum.BandMeanSquare(150, 165), 1e-5);
        // |H(f)|^2 is about r^4 / (1 + r^4) with r = f / 100: what is left of both tones has the RMS 0.077
        Assert.Equal(0.077, Rms.Of(high.AsSpan()[2048..]), 0.002);
    }

    [Fact]
    public void DailyTemperature()
    {
        #region DailyTemperature
        // one sample per day: the unit of the independent variable is the day, so frequencies are per day
        var year = SignalGenerator.Sine<double>(1, 1460, new Rational(1, 365), 8);
        var week = SignalGenerator.Sine<double>(1, 1460, new Rational(1, 7), 2);
        double[] temperature = [.. year.Zip(week, (a, b) => 10 + a + b)];
        var spectrum = SpectralEstimation.Periodogram(temperature.Select(t => t - 10).ToArray(), sampleRate: 1);
        var weekly = Array.IndexOf(spectrum.Power, spectrum.Power.Skip(100).Max());
        double period = 1 / spectrum.Frequency[weekly];                        // about 7 days
        var daily = new Resampler<double>(ResampleFilter.Design(1, new Rational(1, 7))).Run<double>(temperature);
        #endregion

        Assert.Equal(7.0, period, 0.05);
        Assert.InRange(daily.Length, 208, 215);                                // about one value per week
    }

    [Fact]
    public void SpatialRipple()
    {
        #region SpatialRipple
        var x = Expression.Variable("x");                                      // metres along a rail
        var height = 3 * Fn.Sin(2 * Fn.Pi * 4 * x) + Fn.Sin(2 * Fn.Pi * 25 * x) / 2;
        var spectrum = SpectralEstimation.Periodogram(height, x, 0, 4, sampleRate: 200);
        double meanSquare = spectrum.BandMeanSquare(20, 30);                   // the 4 cm ripple alone
        #endregion

        Assert.Equal(0.125, meanSquare, 1e-9);                                 // amplitude 1/2: (1/2)^2 / 2
    }

    [Fact]
    public void Generators()
    {
        #region SignalGenerator
        Sequence square = SignalGenerator.Square(8, 8, 1);                     // exact: 1 1 1 1 -1 -1 -1 -1
        Sequence phase = SignalGenerator.LinearSweepPhase(8, 8, 1, 3);         // exact, in periods
        double[] sweep = SignalGenerator.LinearSweep<double>(8, 8, 1, 3);      // sin(2 pi phase)
        float[] noise = SignalGenerator.WhiteNoise<float>(64, seed: 7);
        var buffer = new double[256];
        SignalGenerator.Sawtooth<double>(buffer, 1000, 10, jumps: JumpShape.PolyBlep);
        #endregion

        Assert.Equal(Sequence.Of(1, 1, 1, 1, -1, -1, -1, -1), square);
        Assert.Equal(new Rational(5, 4), phase[6] + new Rational(-1, 16));
        Assert.Equal(8, sweep.Length);
        Assert.Equal(64, noise.Length);
        Assert.InRange(buffer.Max(), 0.9, 1);
    }

    [Fact]
    public void Convolver()
    {
        #region FftConvolver
        var convolver = new FftConvolver<double>([1, 0.5, 0.25], partition: 64);
        double[] y = convolver.Run<double>([4, 0, 0, 2]);                      // as direct convolution
        #endregion

        double[] expected = [4, 2, 1, 2, 1, 0.5];
        Assert.Equal(expected.Length, y.Length);
        for (int n = 0; n < y.Length; n++)
        {
            Assert.Equal(expected[n], y[n], 1e-14);
        }
    }
}
