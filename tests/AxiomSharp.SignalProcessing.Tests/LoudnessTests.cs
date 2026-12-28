using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using Xunit;

namespace AxiomSharp.SignalProcessing.Tests;

public class LoudnessTests
{
    private static double[] Sine(double amplitude, double frequency, double seconds, double fs = 48000) =>
        [.. Enumerable.Range(0, (int)(seconds * fs)).Select(n => amplitude * Math.Sin(2 * Math.PI * frequency * n / fs))];

    [Fact]
    public void FullScaleSineAt997Hz()
    {
        // a full-scale 997 Hz sine in one front channel reads -3.01 LUFS; once from the filter response, once from samples
        var power = KWeighting.PowerGain(997, 48000, 30) / 2;
        Assert.Equal(-3.01, Loudness.Of(power).ToDouble(), 1e-2);
        var report = LoudnessMeter.Measure(Sine(1, 997, 5), 48000);
        Assert.Equal(Loudness.Of(power).ToDouble(), report.Integrated, 1e-2);
        Assert.Equal(report.Integrated, report.MaxMomentary!.Value, 1e-2);
        Assert.Equal(report.Integrated, report.MaxShortTerm!.Value, 1e-2);
        Assert.Equal(0, report.Range!.Value, 1e-3);
        Assert.Equal(-23 - report.Integrated, report.GainTo(-23)!.Value, 1e-12);
        // two channels: 3.01 LU more; the LFE of 5.1 is left out
        var x = Sine(1, 997, 2);
        Assert.Equal(report.Integrated + 10 * Math.Log10(2), LoudnessMeter.Measure([x, x], 48000).Integrated, 1e-2);
        var silent = new double[x.Length];
        Assert.Equal(double.NegativeInfinity, LoudnessMeter.Measure([silent, silent, silent, x, silent, silent], 48000).Integrated);
    }

    [Theory]
    [InlineData(44100)]
    [InlineData(96000)]
    public void OtherSampleRates(int fs)
    {
        var report = LoudnessMeter.Measure(Sine(1, 997, 2, fs), fs);
        Assert.Equal(-3.01, report.Integrated, 1e-1);
        Assert.Equal(Loudness.Of(KWeighting.PowerGain(997, fs, 30) / 2).ToDouble(), report.Integrated, 1e-2);
    }

    [Fact]
    public void DerivationReproducesThePublishedCoefficients()
    {
        // 48001 Hz is derived; it must be close to the table at 48000 Hz
        var table = KWeighting.Shelf(48000);
        var derived = KWeighting.Shelf(new Rational(48000000001, 1000000), 30);
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(table.Numerator[i].ToDouble(), derived.Numerator[i].ToDouble(), 1e-6);
            Assert.Equal(table.Denominator[i].ToDouble(), derived.Denominator[i].ToDouble(), 1e-6);
            Assert.Equal(KWeighting.HighPass(48000).Denominator[i].ToDouble(),
                KWeighting.HighPass(new Rational(48000000001, 1000000), 30).Denominator[i].ToDouble(), 6);
        }
    }

    [Fact]
    public void ExactBlockAgainstTheFloatingPointFilters()
    {
        var x = Sequence.Of([.. Enumerable.Range(0, 64).Select(n => new Rational(n % 8 - 4, 5))]);
        var exact = KWeighting.Loudness([x], ChannelWeights.Mono);
        var y = Enumerable.Range(0, 64).Select(n => x[n].ToDouble()).ToArray();
        var filtered = KWeighting.Apply(x, 48000);
        // the recursions of the meter at 48 kHz, on the same samples
        double[] published =
        [
            1.53512485958697, -2.69169618940638, 1.19839281085285, -1.69065929318241, 0.73248077421585,
            1, -2, 1, -1.99004745483398, 0.99007225036621,
        ];
        for (int stage = 0; stage < 2; stage++)
        {
            var c = published.AsSpan(5 * stage, 5);
            double s1 = 0, s2 = 0;
            for (int n = 0; n < y.Length; n++)
            {
                double input = y[n];
                double output = c[0] * input + s1;
                s1 = c[1] * input - c[3] * output + s2;
                s2 = c[2] * input - c[4] * output;
                y[n] = output;
            }
        }

        for (int n = 0; n < 64; n++)
        {
            Assert.Equal(filtered[n].ToDouble(), y[n], 1e-9);
        }

        Assert.Equal(-0.691 + 10 * Math.Log10(y.Sum(v => v * v) / 64), exact.ToDouble(), 1e-9);
        Assert.True(KWeighting.Loudness([Sequence.Of(0, 0)], ChannelWeights.Mono).IsSilent);
        Assert.Throws<ArgumentException>(() => KWeighting.Apply(Sequence.Of(new Rational[513]), 48000));
    }

    [Fact]
    public void GatingOfBlockPowers()
    {
        var loud = new Rational(1, 100);                                 // -20.7 LUFS
        var quiet = new Rational(1, 100_000);                            // -50.7 LUFS, 30 LU below
        Rational[] blocks = [loud, loud, quiet, quiet, quiet, Rational.Zero];
        Assert.Equal(Loudness.Of(loud).Evaluate(20), LoudnessGating.Integrated(blocks).Evaluate(20));
        // all quiet blocks: the relative gate is relative
        Assert.Equal(Loudness.Of(quiet).Evaluate(20), LoudnessGating.Integrated([quiet, quiet]).Evaluate(20));
        Assert.True(LoudnessGating.Integrated([Rational.Zero, new Rational(1, 100_000_000)]).IsSilent);
        Assert.True(LoudnessGating.Integrated([]).IsSilent);
        // the absolute gate at -70 LUFS is 10^(-6.9309) = 1.17249...e-7
        Assert.True(LoudnessGating.Integrated([new Rational(11724, 100_000_000_000)]).IsSilent);
        Assert.False(LoudnessGating.Integrated([new Rational(11726, 100_000_000_000)]).IsSilent);
        // range: half at p, half at 4p is 6.02 LU
        Rational[] windows = [.. Enumerable.Repeat(loud, 10), .. Enumerable.Repeat(4 * loud, 10)];
        Assert.Equal(20 * Math.Log10(2), LoudnessGating.Range(windows)!.ToDouble(), 1e-12);
        Assert.Null(LoudnessGating.Range([Rational.Zero]));
        // LUFS and LU
        var a = Loudness.Of(4 * loud);
        var b = Loudness.Of(loud);
        Assert.Equal(10 * Math.Log10(4), (a - b).ToDouble(), 1e-12);
        Assert.Equal(-23 - b.ToDouble(), b.GainTo(-23)!.ToDouble(), 1e-12);
        Assert.Equal(b.ToDouble() - 3, (b + (Rational)(-3)).ToDouble(), 1e-12);
        Assert.Null(Loudness.Silence.GainTo(-23));
        Assert.Throws<InvalidOperationException>(() => a - Loudness.Silence);
        Assert.Equal(Math.Pow(10, b.GainTo(-23)!.ToDouble() / 20), b.GainTo(-23)!.SampleFactor(20).ToDouble(), 1e-12);
    }

    [Fact]
    public void LoudAndSilentParts()
    {
        double[] x = [.. Sine(0.1, 997, 10), .. new double[48000 * 10]];
        var report = LoudnessMeter.Measure(x, 48000);
        Assert.Equal(-23.01, report.Integrated, 1e-0);
        Assert.Equal(double.NegativeInfinity, report.Momentary[^1]);
    }

    [Fact]
    public void TruePeakBetweenTheSamples()
    {
        // fs/4 at 45 degrees: the samples are +-0.707, the underlying sine reaches 1; faded to avoid edge ripple
        var x = new double[2000];
        for (int n = 0; n < x.Length; n++)
        {
            double fade = Math.Min(1, Math.Min(n, x.Length - 1 - n) / 200.0);
            x[n] = fade * Math.Sin(Math.PI / 2 * n + Math.PI / 4);
        }

        Assert.Equal(Math.Sqrt(0.5), Rms.Peak(x), 1e-12);
        Assert.Equal(0, LoudnessMeter.TruePeak(x), 1e-1);
        Assert.Equal(double.NegativeInfinity, LoudnessMeter.TruePeak(new double[10]));
        Assert.Equal(double.NegativeInfinity, LoudnessMeter.TruePeak([]));
    }

    [Fact]
    public void ShortAndInvalidInput()
    {
        var one = LoudnessMeter.Measure([1.0], 48000);
        Assert.Equal(double.NegativeInfinity, one.Integrated);
        Assert.Null(one.MaxMomentary);
        Assert.Null(one.Range);
        Assert.Equal(0, one.TruePeak, 1e-1);
        Assert.Null(one.GainTo(-23));
        Assert.Equal(double.NegativeInfinity, LoudnessMeter.Measure([], 48000).TruePeak);
        Assert.Throws<ArgumentOutOfRangeException>(() => LoudnessMeter.Measure([1.0], 0));
        Assert.Throws<ArgumentException>(() => LoudnessMeter.Measure([new double[1], new double[2]], 48000));
        Assert.Throws<ArgumentException>(() => LoudnessMeter.Measure([new double[1], new double[1], new double[1]], 48000));
        Assert.Throws<ArgumentOutOfRangeException>(() => KWeighting.Shelf(100));
        Assert.Throws<ArgumentOutOfRangeException>(() => KWeighting.PowerGain(30000, 48000));
    }
}
