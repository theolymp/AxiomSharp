using System.Numerics;
using AxiomSharp.Audio;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using AxiomSharp.TestSupport;

namespace AxiomSharp.Audio.Tests;

public class RoomReverbTests
{
    private static readonly Rational Fs = 48000;
    private static readonly Rational T16 = new(8, 5);

    private static (double[] Left, double[] Right) Impulse(RoomReverb<double> reverb, int frames)
    {
        var x = new double[frames];
        x[0] = 1;
        var y = new double[2 * frames];
        reverb.Process(x, y);
        return ([.. y.Where((_, i) => i % 2 == 0)], [.. y.Where((_, i) => i % 2 == 1)]);
    }

    private static double Energy(IEnumerable<double> y) => y.Sum(v => v * v);

    // Share of samples outside one standard deviation in a 20 ms window, divided by that share erfc(1/sqrt 2) of a Gaussian.
    private static double Density(double[] y, int milliseconds)
    {
        int centre = milliseconds * 48;
        var window = y[(centre - 480)..(centre + 480)];
        double mean = window.Average();
        double deviation = Math.Sqrt(window.Average(v => (v - mean) * (v - mean)));
        const double gaussian = 0.31731050786291415;
        return deviation == 0 ? 0 : window.Count(v => Math.Abs(v) > deviation) / (double)window.Length / gaussian;
    }

    // Decay time of a band: energies of 50 ms blocks, least squares line through their levels from 0.1 to 1.5 s.
    private static double DecayTime(double[] y, double low, double high)
    {
        const int size = 1 << 19;
        var padded = new double[size];
        y.CopyTo(padded, 0);
        var spectrum = Fft.Transform(padded);
        for (int k = 0; k < size; k++)
        {
            double f = Math.Max(1, Math.Min(k, size - k) * 48000.0 / size);
            double octaves = Math.Log2(f / Math.Sqrt(low * high)) / (Math.Log2(high / low) / 2);
            spectrum[k] *= Math.Exp(-Math.Pow(octaves, 4));
        }

        var band = Fft.Inverse(spectrum);
        var points = new List<(double Time, double Level)>();
        for (int block = 2; block < 30; block++)
        {
            double sum = 0;
            for (int i = block * 2400; i < (block + 1) * 2400; i++)
            {
                sum += band[i].Real * band[i].Real;
            }

            points.Add((block * 0.05, 10 * Math.Log10(sum)));
        }

        double t = points.Average(p => p.Time), l = points.Average(p => p.Level);
        double slope = points.Sum(p => (p.Time - t) * (p.Level - l)) / points.Sum(p => (p.Time - t) * (p.Time - t));
        return -60 / slope;
    }

    // |H(e^jw)| = 1, so by Parseval the energy of the impulse response is 1; 0.6^(2*400) is far below rounding
    [Fact]
    public void AllPassKeepsTheEnergy()
    {
        var allPass = new SchroederAllPass(5, 0.6);
        var h = Enumerable.Range(0, 2000).Select(n => allPass.Next(n == 0 ? 1 : 0)).ToArray();
        Assert.Equal(-0.6, h[0], 1e-15);
        Assert.Equal(1 - (0.6 * 0.6), h[5], 1e-15);
        Assert.Equal(1.0, Energy(h), 1e-12);
    }

    // T = 2 s, Th = 1/2 s, line 0 of 601 samples: g = 10^(-1803/96000), gh = 10^(-1803/24000), p = (g - gh)/(g + gh)
    [Fact]
    public void GainsAndPoleFollowTheDecayTimes()
    {
        var reverb = new RoomReverb<double>(Fs, 2, new Rational(1, 2));
        Assert.Equal([601, 811, 1009, 1201, 1409, 1613, 1811, 1999], reverb.Delays);
        Assert.Equal([229, 173, 613, 449], reverb.AllPassDelays);
        for (int i = 0; i < 8; i++)
        {
            double g = Math.Pow(10, -3.0 * reverb.Delays[i] / 96000);
            double gh = Math.Pow(10, -3.0 * reverb.Delays[i] / 24000);
            Assert.Equal(g, reverb.LineGain(i).Evaluate().ToDouble(), 1e-12);
            Assert.Equal(gh, reverb.HighLineGain(i).Evaluate().ToDouble(), 1e-12);
            Assert.Equal((g - gh) / (g + gh), reverb.LinePole(i).Evaluate().ToDouble(), 1e-12);
        }

        var flat = new RoomReverb<double>(Fs, 2, 2);
        Assert.Equal(Expression.Constant(0), flat.LinePole(3));
        Assert.Equal(new Rational(2, 3), new RoomReverb<double>(Fs, 2).HighDecayTime);
    }

    [Fact]
    public void DecayTimeIsKeptInTheMiddleBand()
    {
        var (left, _) = Impulse(new RoomReverb<double>(Fs, T16, T16, 0), 4 * 48000);
        Assert.Equal(1.6, DecayTime(left, 500, 2000), 0.08);
    }

    [Fact]
    public void HighFrequenciesDecayFasterWithAShorterHighTime()
    {
        var (left, _) = Impulse(new RoomReverb<double>(Fs, T16, new Rational(1, 2), 0), 4 * 48000);
        double low = DecayTime(left, 125, 500), high = DecayTime(left, 4000, 8000), top = DecayTime(left, 10000, 16000);
        Assert.True(high < 0.8 * low && top < high, $"{low} {high} {top}");
    }

    [Fact]
    public void EchoesBecomeDenseQuicklyUnlikeTheSparseNetwork()
    {
        var (left, _) = Impulse(new RoomReverb<double>(Fs, T16, preDelay: 0), 48000);
        Assert.InRange(Density(left, 100), 0.8, 1.3);
        var network = new FdnReverb<double>(Fs, T16);
        var x = new double[48000];
        x[0] = 1;
        var y = new double[48000];
        network.Process(x, y);
        Assert.True(Density(y, 100) < 0.2);
    }

    [Fact]
    public void ChannelsAreUncorrelatedAndTheirMeanDoesNotCancel()
    {
        var (left, right) = Impulse(new RoomReverb<double>(Fs, T16), 4 * 48000);
        var (l, r) = (left[4800..], right[4800..]);
        double ml = l.Average(), mr = r.Average();
        double cross = l.Zip(r, (a, b) => (a - ml) * (b - mr)).Sum();
        double correlation = cross / Math.Sqrt(l.Sum(a => (a - ml) * (a - ml)) * r.Sum(b => (b - mr) * (b - mr)));
        Assert.InRange(Math.Abs(correlation), 0, 0.2);

        // uncorrelated channels of equal energy E give a mean of energy E/2
        double mono = Energy(left.Zip(right, (a, b) => (a + b) / 2));
        double each = (Energy(left) + Energy(right)) / 2;
        Assert.InRange(mono / each, 0.4, 0.6);
    }

    // the level rule: each channel has the energy of FdnReverb with the same T, here within 1 dB also away from the
    // calibration point T = 1.6 s at 48 kHz
    [Theory]
    [InlineData(48000, 1, 1)]
    [InlineData(48000, 3, 1)]
    [InlineData(48000, 10, 1)]
    [InlineData(44100, 8, 5)]
    [InlineData(96000, 8, 5)]
    public void LevelMatchesTheNetworkReverb(int rate, int numerator, int denominator)
    {
        var t = new Rational(numerator, denominator);
        var (left, right) = Impulse(new RoomReverb<double>(rate, t, t), 6 * rate);
        var x = new double[6 * rate];
        x[0] = 1;
        var y = new double[x.Length];
        new FdnReverb<double>(rate, t).Process(x, y);
        Assert.InRange(10 * Math.Log10(Energy(left) / Energy(y)), -1, 1);
        Assert.InRange(10 * Math.Log10(Energy(right) / Energy(y)), -1, 1);
    }

    // the numbers quoted in the documentation: the lines of FdnReverb are longer, so short times differ, and damping lowers
    // the energy
    [Theory]
    [InlineData(1, 2, false, -1.14)]
    [InlineData(1, 10, false, -11.8)]
    [InlineData(8, 5, true, -2.9)]
    public void LevelDifferencesAsDocumented(int numerator, int denominator, bool damped, double decibels)
    {
        var t = new Rational(numerator, denominator);
        var (left, right) = Impulse(new RoomReverb<double>(Fs, t, damped ? null : t, 0), 6 * 48000);
        var x = new double[6 * 48000];
        x[0] = 1;
        var y = new double[x.Length];
        new FdnReverb<double>(Fs, t).Process(x, y);
        Assert.Equal(decibels, 10 * Math.Log10((Energy(left) + Energy(right)) / 2 / Energy(y)), 0.1);
    }

    private static void BlockSizesAndReset<T>()
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        var random = new Random(3);
        var x = Enumerable.Range(0, 9000).Select(_ => T.CreateTruncating((random.NextDouble() * 2) - 1)).ToArray();
        var reverb = new RoomReverb<T>(44100, 1);
        var whole = new T[2 * x.Length];
        reverb.Process(x, whole);
        Assert.All(whole, v => Assert.True(T.IsFinite(v)));
        foreach (int size in (int[])[1, 7, 64, 4096])
        {
            reverb.Reset();
            var y = new T[2 * x.Length];
            for (int i = 0; i < x.Length; i += size)
            {
                int n = Math.Min(size, x.Length - i);
                reverb.Process(x.AsSpan(i, n), y.AsSpan(2 * i));
            }

            Assert.True(whole.SequenceEqual(y), $"block {size}");
        }

        reverb.Reset();
        var silence = new T[2 * x.Length];
        reverb.Process(new T[x.Length], silence);
        Assert.All(silence, v => Assert.Equal(T.Zero, v));
        Assert.True(Allocated.Bytes(() => reverb.Process(x, silence)) == 0);
    }

    [Fact]
    public void BlocksResetAndSilenceInBothSampleTypes()
    {
        BlockSizesAndReset<float>();
        BlockSizesAndReset<double>();
    }

    // after the tail the reverberation has fallen by more than 60 dB; the short and the very long time stay bounded
    [Theory]
    [InlineData(44100, 1, 10)]
    [InlineData(48000, 60, 1)]
    [InlineData(96000, 1, 10)]
    [InlineData(96000, 60, 1)]
    public void StableForShortAndLongTimes(int rate, int numerator, int denominator)
    {
        var reverb = new RoomReverb<double>(rate, new Rational(numerator, denominator));
        var (left, right) = Impulse(reverb, 8 * rate);
        Assert.All(left, v => Assert.InRange(v, -1, 1));
        Assert.All(right, v => Assert.InRange(v, -1, 1));
        Assert.True(Energy(left[(7 * rate)..]) < Energy(left[..rate]));
        if (denominator == 10)
        {
            Assert.True(Energy(left[reverb.Tail..]) < 1e-6 * Energy(left));
        }
    }

    // 0.01 s are 480 frames; the first output is the first echo of the shortest line, 601 samples later
    [Fact]
    public void PreDelayShiftsTheResponse()
    {
        var (with, _) = Impulse(new RoomReverb<double>(Fs, 1), 3000);
        var (without, _) = Impulse(new RoomReverb<double>(Fs, 1, preDelay: 0), 3000);
        Assert.Equal(601, Array.FindIndex(without, v => v != 0));
        Assert.Equal(1081, Array.FindIndex(with, v => v != 0));
        Assert.Equal(without[..2000], with[480..2480]);
    }

    // 10 ms of smoothing: after it, a changed reverberator equals a new one (both start from silence)
    [Fact]
    public void ParametersChangeAtRunTime()
    {
        var reverb = new RoomReverb<double>(Fs, 2, 1);
        reverb.DecayTime = 1;
        Assert.Equal(new Rational(1, 2), reverb.HighDecayTime);
        reverb.HighDecayTime = new Rational(1, 4);
        reverb.PreDelay = 0;
        reverb.Process(new double[480], new double[960]);
        var (left, _) = Impulse(reverb, 6000);
        var (expected, _) = Impulse(new RoomReverb<double>(Fs, 1, new Rational(1, 4), 0), 6000);
        Assert.Equal(expected, left);
    }

    [Fact]
    public void BadParametersAreRefusedAndChangeNothing()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoomReverb<double>(Fs, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoomReverb<double>(Fs, 1001));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoomReverb<double>(Fs, 1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoomReverb<double>(Fs, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoomReverb<double>(Fs, 1, new Rational(1, 1000)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoomReverb<double>(Fs, 1, preDelay: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoomReverb<double>(Fs, 1, preDelay: 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RoomReverb<double>(1 << 23, 1));
        var reverb = new RoomReverb<double>(Fs, 2, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => reverb.HighDecayTime = 3);
        Assert.Throws<ArgumentOutOfRangeException>(() => reverb.DecayTime = 0);
        Assert.Equal((2, 1), (reverb.DecayTime, reverb.HighDecayTime));
    }

    // dry 3/4 to both sides plus 1/4 of the wet signal, which is silent for the first 480 + 601 frames
    [Fact]
    public void MixPutsTheDrySignalOnBothSides()
    {
        var x = new double[3000];
        x[0] = 1;
        var mix = new RoomReverb<double>(Fs, 1).Mix(new Rational(1, 4));
        var y = mix.Render(x);
        var (left, right) = Impulse(new RoomReverb<double>(Fs, 1), x.Length);
        Assert.Equal(0.75, y[0], 1e-15);
        Assert.Equal(0.75, y[1], 1e-15);
        for (int n = 1; n < x.Length; n++)
        {
            Assert.Equal(0.25 * left[n], y[2 * n], 1e-15);
            Assert.Equal(0.25 * right[n], y[(2 * n) + 1], 1e-15);
        }
    }
}
