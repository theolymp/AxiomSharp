using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Audio.Tests;

public class GeneratorTests
{
    [Fact]
    public void SineHasNoPhaseDrift()
    {
        var x = ToneGenerator.Sine(48000, 480001, 1000);
        Assert.Equal(1, x[0][12], 1e-15);
        Assert.Equal(x[0][12], x[0][480000 - 36]);
        Assert.Throws<ArgumentOutOfRangeException>(() => ToneGenerator.Sine(8000, 1, 4001));
    }

    [Fact]
    public void SweepsFollowTheirFrequency()
    {
        // count sign changes: half a second at a mean of 300 Hz (linear) has 300 of them
        static int Crossings(ReadOnlySpan<double> x)
        {
            int count = 0;
            for (int n = 1; n < x.Length; n++)
            {
                count += x[n] >= 0 != x[n - 1] >= 0 ? 1 : 0;
            }

            return count;
        }

        Assert.InRange(Crossings(ToneGenerator.LinearSweep(48000, 24000, 100, 500)[0]), 298, 302);
        // exponential: mean frequency (f1 - f0) / ln(f1/f0) = 400/ln 5 = 248.5 Hz
        Assert.InRange(Crossings(ToneGenerator.ExponentialSweep(48000, 24000, 100, 500)[0]), 246, 251);
        Assert.Throws<ArgumentOutOfRangeException>(() => ToneGenerator.ExponentialSweep(48000, 10, 0, 500));
    }

    [Fact]
    public void BandLimitedWavesAliasLessThanNaiveOnes()
    {
        // 5 kHz at 48 kHz in a window of whole periods; 13 kHz is the alias of the 7th harmonic (35 kHz)
        const int n = 48000;
        static double At(ReadOnlySpan<double> x, int hertz)
        {
            double re = 0, im = 0;
            for (int i = 0; i < x.Length; i++)
            {
                re += x[i] * Math.Cos(2 * Math.PI * hertz * (double)i / n);
                im += x[i] * Math.Sin(2 * Math.PI * hertz * (double)i / n);
            }

            return 2 * Math.Sqrt(re * re + im * im) / n;
        }

        double[] naive = [.. Enumerable.Range(0, n).Select(i => 2 * (5000.0 * i / n % 1) - 1)];
        var saw = ToneGenerator.Sawtooth(n, n, 5000);
        Assert.InRange(At(saw[0], 13000), 0, At(naive, 13000) / 2);
        var square = ToneGenerator.Square(n, n, 5000);
        Assert.InRange(At(square[0], 5000), 1.0, 4 / Math.PI);
        Assert.InRange(saw.Peak(), 0, 1);
        Assert.InRange(square.Peak(), 0, 1);
        double mean = 0;
        foreach (var v in square[0])
        {
            mean += v / n;
        }

        Assert.Equal(0, mean, 1e-3);
    }

    [Fact]
    public void NoiseIsReproducible()
    {
        var a = ToneGenerator.WhiteNoise(48000, 1000, 42);
        Assert.Equal(a[0].ToArray(), ToneGenerator.WhiteNoise(48000, 1000, 42)[0].ToArray());
        Assert.NotEqual(a[0].ToArray(), ToneGenerator.WhiteNoise(48000, 1000, 43)[0].ToArray());
        // first output of SplitMix64 for the seed 0 is 0xE220A8397B1DCDAF
        Assert.Equal((0xE220A8397B1DCDAF >> 11) / Math.Pow(2, 52) - 1, ToneGenerator.WhiteNoise(1, 1, 0)[0][0]);
        var white = ToneGenerator.WhiteNoise(48000, 100000, 1)[0];
        Assert.Equal(1.0 / Math.Sqrt(3), Rms.Of(white), 0.01);
    }

    [Fact]
    public void PinkNoiseFallsByThreeDecibelsPerOctave()
    {
        const int size = 4096, blocks = 200;
        var x = ToneGenerator.PinkNoise(48000, size * blocks, 3, 0.5);
        Assert.Equal(0.5, x.Peak(), 1e-12);
        var power = new double[size / 2];
        var block = new double[size];
        for (int b = 0; b < blocks; b++)
        {
            x[0].Slice(b * size, size).CopyTo(block);
            var spectrum = Fft.Transform(block);
            for (int k = 0; k < power.Length; k++)
            {
                power[k] += spectrum[k].Real * spectrum[k].Real + spectrum[k].Imaginary * spectrum[k].Imaginary;
            }
        }

        // mean density per octave relative to 1/f: flat within 1.5 dB from bin 8 (94 Hz) to bin 1024 (12 kHz)
        double[] level = [.. Enumerable.Range(3, 7).Select(o => 10 * Math.Log10(Enumerable.Range(1 << o, 1 << o).Average(k => power[k] * k)))];
        Assert.InRange(level.Max() - level.Min(), 0, 1.5);
    }
}
