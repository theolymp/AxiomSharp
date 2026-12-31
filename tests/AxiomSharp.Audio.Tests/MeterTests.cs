using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Audio.Tests;

public class MeterTests
{
    private static double[] Sine(int frames, double cyclesPerSample, double amplitude = 1, double phase = 0) =>
        [.. Enumerable.Range(0, frames).Select(n => amplitude * Math.Sin((2 * Math.PI * cyclesPerSample * n) + phase))];

    private static double[] Interleave(double[] left, double[] right) =>
        [.. left.SelectMany((v, n) => new[] { v, right[n] })];

    // loud, quiet, silent and loud parts, so that both gates of the integrated loudness and the range have work
    private static double[] Programme(int rate, int channels, int seed)
    {
        var random = new Random(seed);
        double[] levels = [0.5, 0.5, 0.02, 0, 0.9, 0.1, 0.00001, 0.3];
        var samples = new double[levels.Length * 2 * rate * channels];
        for (int i = 0; i < samples.Length; i++)
        {
            samples[i] = levels[i / channels / (2 * rate)] * ((2 * random.NextDouble()) - 1);
        }

        return samples;
    }

    private static void InBlocks(double[] samples, int block, Action<double[], int, int> process)
    {
        for (int at = 0; at < samples.Length; at += block)
        {
            process(samples, at, Math.Min(block, samples.Length - at));
        }
    }

    [Theory]
    [InlineData(8000, 1, 1)]
    [InlineData(8000, 2, 7)]
    [InlineData(11025, 2, 128)]
    [InlineData(48000, 2, 4096)]
    [InlineData(8000, 6, 1000000)]
    public void LiveLoudnessEqualsTheOfflineMeter(int rate, int channels, int blockFrames)
    {
        var samples = Programme(rate, channels, 5);
        var meter = new LiveLoudness(rate, channels);
        InBlocks(samples, blockFrames * channels, (x, at, n) => meter.Process<double>(x.AsSpan(at, n)));

        double[][] planar = [.. Enumerable.Range(0, channels)
            .Select(c => samples.Where((_, i) => i % channels == c).ToArray())];
        var expected = LoudnessMeter.Measure(planar, rate);
        var actual = meter.Report();

        Same(expected, actual);
        Assert.Equal(expected.Integrated, meter.Integrated, 1e-9);
        Assert.Equal(expected.Range!.Value, meter.Range!.Value, 1e-9);
        Assert.Equal(expected.Momentary[^1], meter.Momentary!.Value, 1e-9);
        Assert.Equal(expected.ShortTerm[^1], meter.ShortTerm!.Value, 1e-9);
        Assert.Equal(expected.MaxMomentary!.Value, meter.MaxMomentary!.Value, 1e-9);
        Assert.Equal(expected.MaxShortTerm!.Value, meter.MaxShortTerm!.Value, 1e-9);
        Assert.Equal(16, meter.Duration);
    }

    private static void Same(LoudnessReport expected, LoudnessReport actual)
    {
        Assert.Equal(expected.Integrated, actual.Integrated, 1e-9);
        Assert.Equal(expected.TruePeak, actual.TruePeak, 1e-9);
        Assert.Equal(expected.Range is null, actual.Range is null);
        Assert.Equal(expected.Range ?? 0, actual.Range ?? 0, 1e-9);
        Assert.Equal(expected.Momentary.Length, actual.Momentary.Length);
        Assert.Equal(expected.ShortTerm.Length, actual.ShortTerm.Length);
        foreach (var (e, a) in expected.Momentary.Zip(actual.Momentary).Concat(expected.ShortTerm.Zip(actual.ShortTerm)))
        {
            Assert.Equal(e, a, 1e-9);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(33)]
    [InlineData(100)]
    public void TruePeakOfShortSignalsIncludesTheEnd(int length)
    {
        // full scale at the very end: the interpolation rings beyond the last sample
        var samples = Enumerable.Range(0, length).Select(n => n % 2 == 0 ? 0.9 : -0.9).ToArray();
        var meter = new LiveLoudness(48000, 1);
        meter.Process<double>(samples);
        Assert.Equal(LoudnessMeter.TruePeak(samples), meter.Report().TruePeak, 1e-9);
        Assert.True(meter.MaxTruePeak <= meter.Report().TruePeak);
    }

    [Fact]
    public void LiveLoudnessBeforeTheFirstBlockSilenceAndReset()
    {
        var meter = new LiveLoudness(8000, 1, reserve: 0);
        Assert.Null(meter.Momentary);
        Assert.Null(meter.ShortTerm);
        Assert.Null(meter.Range);
        Assert.Equal(double.NegativeInfinity, meter.Integrated);
        Assert.Equal(double.NegativeInfinity, meter.Report().TruePeak);

        meter.Process<double>(new double[32000]);                       // the store grows beyond the reserve
        Assert.Equal(double.NegativeInfinity, meter.Momentary);
        Assert.Equal(double.NegativeInfinity, meter.Integrated);
        Assert.Null(meter.Range);

        meter.Process<double>(Sine(32000, 0.125));
        Assert.True(double.IsFinite(meter.Integrated));
        meter.Reset();
        Assert.Null(meter.Momentary);
        meter.Process<double>(Sine(32000, 0.125));
        Same(LoudnessMeter.Measure(Sine(32000, 0.125), 8000), meter.Report());
    }

    [Fact]
    public void LiveLoudnessTakesBuffersAndRejectsWrongShapes()
    {
        var left = Sine(8000, 0.125, 0.5);
        var buffer = AudioBuffer<double>.Stereo(8000, left, left);
        var meter = new LiveLoudness(8000);
        meter.Process(buffer);
        Same(LoudnessMeter.Measure([left, left], 8000), meter.Report());

        Assert.Throws<ArgumentException>(() => meter.Process<double>(new double[3]));
        Assert.Throws<ArgumentException>(() => new LiveLoudness(48000).Process(buffer));
        Assert.Throws<ArgumentException>(() => new LiveLoudness(48000, 3));
        Assert.Throws<ArgumentException>(() => new LiveLoudness(48000, 2, [1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LiveLoudness(48000, 1, [-1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LiveLoudness(4000));
    }

    [Fact]
    public void LevelMeterOfASine()
    {
        // 1 kHz at 48 kHz: samples hit the crests exactly, 0.3 s are 300 whole periods
        var meter = new LevelMeter(48000);
        meter.Process<double>(Interleave(Sine(48000, 1.0 / 48), Sine(48000, 1.0 / 48, 0.5)));
        var left = meter[0];
        Assert.Equal(1, left.SamplePeak, 1e-12);
        Assert.Equal(Math.Sqrt(0.5), left.Rms, 1e-12);
        Assert.Equal(Math.Sqrt(2), left.CrestFactor!.Value, 1e-12);
        Assert.Equal(-10 * Math.Log10(2), left.RmsDb, 1e-9);
        Assert.Equal(0.5, meter[1].SamplePeak, 1e-12);
        Assert.Equal(1, left.TruePeak, 0.01);
        Assert.Equal(1, left.HeldPeak, 1e-12);
    }

    [Fact]
    public void TruePeakFindsThePeakBetweenTheSamples()
    {
        // a quarter of the sample rate, 45 degrees off: every sample is 1/sqrt(2), the sine reaches 1
        var meter = new LevelMeter(48000, 1);
        var x = Sine(4800, 0.25, 1, Math.PI / 4);
        meter.Process<double>(x);
        Assert.Equal(Math.Sqrt(0.5), meter[0].SamplePeak, 1e-12);
        Assert.InRange(meter[0].TruePeak, 0.99, 1.2);                   // the abrupt start rings
    }

    [Fact]
    public void HeldPeakHoldsAndFalls()
    {
        // 8000 Hz, hold 1/2 s, fall 12 dB/s: one click, then silence
        var meter = new LevelMeter(8000, 1, hold: new Rational(1, 2), fallRate: 12);
        meter.Process<double>([1]);
        meter.Process<double>(new double[4000]);
        Assert.Equal(0, meter[0].HeldPeakDb, 1e-9);
        meter.Process<double>(new double[8000]);                        // one second of falling
        Assert.Equal(-12, meter[0].HeldPeakDb, 1e-9);
        Assert.Equal(0, meter[0].SamplePeakDb, 1e-9);
        Assert.Null(meter[0].CrestFactor);                              // the click left the window
        Assert.Equal(double.NegativeInfinity, meter[0].RmsDb);
    }

    [Fact]
    public void ClipCounterAndNonFiniteSamples()
    {
        var meter = new LevelMeter(8000, 1, clipLevel: new Rational(1, 2));
        meter.Process<float>([0.25f, 0.5f, -0.75f, float.NaN, float.PositiveInfinity]);
        Assert.Equal(2, meter[0].Clipped);
        Assert.Equal(0.75, meter[0].SamplePeak);
        meter.Reset();
        Assert.Equal(new ChannelLevels(0, 0, 0, 0, null, 0), meter[0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => new LevelMeter(8000, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LevelMeter(8000, hold: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LevelMeter(8000, fallRate: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LevelMeter(8000, clipLevel: 0));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(13)]
    [InlineData(1024)]
    public void MetersDoNotDependOnTheBlockSize(int blockFrames)
    {
        var samples = Programme(8000, 2, 9).AsSpan(0, 2 * 12345).ToArray();
        var (whole, parts) = (new LevelMeter(8000), new LevelMeter(8000));
        var (stereo, pieces) = (new StereoMeter(8000), new StereoMeter(8000));
        whole.Process<double>(samples);
        stereo.Process<double>(samples);
        InBlocks(samples, 2 * blockFrames, (x, at, n) =>
        {
            parts.Process<double>(x.AsSpan(at, n));
            pieces.Process<double>(x.AsSpan(at, n));
        });
        Assert.Equal(whole[0], parts[0]);
        Assert.Equal(whole[1], parts[1]);
        Assert.Equal(stereo.Read(), pieces.Read());

        var buffer = AudioBuffer<double>.FromInterleaved(8000, ChannelLayout.Stereo, samples);
        var planar = new LevelMeter(8000);
        planar.Process(buffer);
        var pair = new StereoMeter(8000);
        pair.Process(buffer);
        Assert.Equal(whole[1], planar[1]);
        Assert.Equal(stereo.Read(), pair.Read());
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(90, 0)]
    [InlineData(180, -1)]
    public void StereoCorrelation(int degrees, double expected)
    {
        var meter = new StereoMeter(48000);
        meter.Process<double>(Interleave(Sine(24000, 1.0 / 48), Sine(24000, 1.0 / 48, 1, degrees * Math.PI / 180)));
        Assert.Equal(expected, meter.Read().Correlation!.Value, 1e-12);
        Assert.Equal(0, meter.Read().Balance!.Value, 1e-9);
    }

    [Fact]
    public void BalanceMidAndSide()
    {
        var meter = new StereoMeter(48000);
        var left = Sine(24000, 1.0 / 48);
        meter.Process<double>(Interleave(left, [.. left.Select(v => v / 2)]));
        var reading = meter.Read();
        Assert.Equal(-20 * Math.Log10(2), reading.Balance!.Value, 1e-9);
        // mid 3/4 and side 1/4 of a sine with RMS 1/sqrt(2)
        Assert.Equal(20 * Math.Log10(0.75 * Math.Sqrt(0.5)), reading.Mid, 1e-9);
        Assert.Equal(20 * Math.Log10(0.25 * Math.Sqrt(0.5)), reading.Side, 1e-9);
    }

    [Fact]
    public void StereoSilence()
    {
        var meter = new StereoMeter(8000);
        meter.Process<double>(new double[100]);
        Assert.Equal(new StereoReading(null, null, double.NegativeInfinity, double.NegativeInfinity), meter.Read());
        meter.Process<double>([1, 0]);
        Assert.Null(meter.Read().Correlation);
        Assert.Equal(double.NegativeInfinity, meter.Read().Balance);
        meter.Reset();
        Assert.Null(meter.Read().Balance);
        Assert.Throws<ArgumentException>(() => meter.Process<double>(new double[3]));
    }

    [Fact]
    public void CompressorReportsItsGainReduction()
    {
        // full scale is 20 dB above the threshold: at 4:1 the output stays 5 dB above it, 15 dB less than the input
        var curve = DynamicsCurve.Compressor(-20, 4, makeupGain: 6);
        var compressor = new DynamicsProcessor<double>(8000, curve, attack: 0, release: 0);
        Assert.Equal(0, compressor.GainReduction);
        var output = new double[2];
        compressor.Process([1, 1], output);
        Assert.Equal(15, compressor.GainReduction, 1e-9);
        compressor.Process([0.01, 0.01], output);                       // below the threshold
        Assert.Equal(0, compressor.GainReduction);
        Assert.Equal(15, compressor.ReadMaxGainReduction(), 1e-9);      // largest since the last read
        Assert.Equal(0, compressor.ReadMaxGainReduction());
        compressor.Process([1], output);
        compressor.Reset();
        Assert.Equal((0, 0), (compressor.GainReduction, compressor.ReadMaxGainReduction()));
    }

    [Fact]
    public void UnlinkedStereoReportsTheLargerReduction()
    {
        var curve = DynamicsCurve.Limiter(-20);
        var limiter = new DynamicsProcessor<double>(8000, curve, 0, 0, channels: 2, linked: false);
        var output = new double[2];
        limiter.Process([0.01, 1], output);
        Assert.Equal(20, limiter.GainReduction, 1e-9);
    }

    [Fact]
    public void LimiterReportsItsGainReduction()
    {
        var limiter = new LookAheadLimiter<double>(8000, ceilingDb: -6, lookAhead: new(1, 1000), release: 0);
        var block = Enumerable.Repeat(1.0, 64).ToArray();
        var output = new double[64];
        limiter.Process(block, output);
        Assert.Equal(6, limiter.GainReduction, 1e-9);
        limiter.Process(new double[64], output);
        Assert.Equal(0, limiter.GainReduction, 1e-9);
        Assert.Equal(6, limiter.ReadMaxGainReduction(), 1e-9);
        Assert.IsAssignableFrom<IGainReduction>(limiter);
    }

    [Fact]
    public void ProcessingDoesNotAllocate()
    {
        var samples = Programme(8000, 2, 1).AsSpan(0, 2 * 40000).ToArray();
        var output = new double[samples.Length];
        var loudness = new LiveLoudness(8000);
        var levels = new LevelMeter(8000);
        var stereo = new StereoMeter(8000);
        var compressor = new DynamicsProcessor<double>(8000, DynamicsCurve.Compressor(-20, 4), 0, 0, 2);
        var limiter = new LookAheadLimiter<double>(8000, -6, new(1, 1000), 0, 2);
        void Run()
        {
            loudness.Process<double>(samples);
            levels.Process<double>(samples);
            stereo.Process<double>(samples);
            compressor.Process(samples, output);
            limiter.Process(samples, output);
            _ = loudness.Integrated + loudness.Range + levels[0].Rms + stereo.Read().Mid + compressor.ReadMaxGainReduction();
        }

        Run();
        long before = GC.GetAllocatedBytesForCurrentThread();
        Run();
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }
}
