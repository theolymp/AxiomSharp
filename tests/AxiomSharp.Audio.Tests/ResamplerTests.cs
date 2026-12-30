using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using AxiomSharp.Streaming;
using AxiomSharp.TestSupport;
using Xunit.Abstractions;

namespace AxiomSharp.Audio.Tests;

public class ResamplerTests(ITestOutputHelper output)
{
    // largest deviation from 1 in the pass band and largest magnitude in the stop band (both relative to DC), in dB
    private static (double Ripple, double Attenuation) Measure(ResampleFilter filter, int points)
    {
        double pass = filter.PassbandEdge.ToDouble(), stop = filter.StopbandEdge.ToDouble();
        double end = filter.InputRate.ToDouble() * filter.Up / 2;
        // the ripples next to the edges are the largest: sample densely there
        double width = 40 * (stop - pass);
        double deviation = 0, leak = 0;
        for (int i = 0; i <= points; i++)
        {
            double t = (double)i / points;
            deviation = Math.Max(deviation, Math.Abs(filter.Magnitude(t * pass) - 1));
            leak = Math.Max(leak, filter.Magnitude(stop + t * Math.Min(width, end - stop)));
            leak = Math.Max(leak, filter.Magnitude(stop + t * (end - stop)));
        }

        return (20 * Math.Log10(1 + deviation), -20 * Math.Log10(leak));
    }

    [Theory]
    [InlineData(44100, 48000, 100)]
    [InlineData(48000, 44100, 100)]
    [InlineData(48000, 8000, 80)]
    [InlineData(8000, 48000, 60)]
    [InlineData(96000, 48000, 120)]
    public void MeasuredRippleAndAttenuation(int from, int to, double attenuation)
    {
        var filter = ResampleFilter.Design(from, to, attenuation);
        var (ripple, measured) = Measure(filter, 600);
        output.WriteLine($"{from} -> {to}, {attenuation} dB: L/M {filter.Up}/{filter.Down}, {filter.Length} taps, ripple {ripple:E2} dB, attenuation {measured:F2} dB");
        Assert.InRange(measured, attenuation - 1.5, double.PositiveInfinity);
        Assert.InRange(ripple, 0, 20 * Math.Log10(1 + 1.2 * Math.Pow(10, -attenuation / 20)));
    }

    [Fact]
    public void DesignIsExactInItsNumbers()
    {
        var filter = ResampleFilter.Design(44100, 48000);
        Assert.Equal((160, 147), (filter.Up, filter.Down));
        Assert.Equal((Rational)22050, filter.StopbandEdge);
        Assert.Equal((Rational)19845, filter.PassbandEdge);
        Assert.Equal(filter.Delay / (Rational)(44100 * 160), filter.DelaySeconds);
        Assert.Equal(1, filter.Length % 2);
        Assert.Equal(1.0, filter.Magnitude(0), 1e-12);
        Assert.Equal(480, filter.OutputLength(441));
        Assert.Equal(2, filter.OutputLength(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ResampleFilter.Design(8000, 16000, 10));
        Assert.Throws<ArgumentException>(() => ResampleFilter.Design(1_000_000, 999_999));
        Assert.Throws<ArgumentException>(() => ResampleFilter.Design(8000, 16000, 100, 4000, 3000));
    }

    [Fact]
    public void ExactSequencesAgreeWithTheMultirateConvolutionAndTheDoubleConverter()
    {
        var filter = ResampleFilter.Design(3, 2, 40, new Rational(1, 2), 1);
        var x = Sequence.Of(1, -2, 3, 5, -7, 11, 13, -17, 19, 23);
        var exact = filter.Apply(x);
        Assert.Equal((int)filter.OutputLength(x.Length), exact.Length);

        // Multirate.Resample convolves fully; with delay compensation it starts at the same instant
        var reference = Multirate.Resample(x, filter.Up, filter.Down, filter.ToSequence(), compensateDelay: true);
        for (int m = 0; m < Math.Min(exact.Length, reference.Length); m++)
        {
            Assert.Equal(reference[m], exact[m]);
        }

        var converted = new Resampler<double>(filter).Run(x.ToDoubles());
        for (int m = 0; m < exact.Length; m++)
        {
            Assert.Equal(exact[m].ToDouble(), converted[m], 1e-12);
        }
    }

    private static double[] Tone(double frequency, double rate, int frames) =>
        [.. Enumerable.Range(0, frames).Select(n => Math.Sin(2 * Math.PI * frequency * n / rate))];

    private static double Error(double[] y, double frequency, double rate, int skip)
    {
        double worst = 0;
        for (int n = skip; n < y.Length - skip; n++)
        {
            worst = Math.Max(worst, Math.Abs(y[n] - Math.Sin(2 * Math.PI * frequency * n / rate)));
        }

        return worst;
    }

    [Theory]
    [InlineData(44100, 48000)]
    [InlineData(48000, 44100)]
    [InlineData(48000, 16000)]
    public void ASineKeepsItsPhaseAndAmplitude(int from, int to)
    {
        var converter = new Resampler<double>(ResampleFilter.Design(from, to));
        var y = converter.Run<double>(Tone(1000, from, from / 4));
        double error = Error(y, 1000, to, 1000);
        output.WriteLine($"{from} -> {to}: sine error {error:E2}");
        Assert.InRange(error, 0, 3e-5);
        var single = new Resampler<float>(converter.Filter).Run<float>([.. Tone(1000, from, from / 4).Select(v => (float)v)]);
        Assert.InRange(Error([.. single.Select(v => (double)v)], 1000, to, 1000), 0, 3e-5);
    }

    [Theory]
    [InlineData(48000.0 / 44100)]
    [InlineData(0.5)]
    [InlineData(1.2345678)]
    [InlineData(32)]
    [InlineData(1.0 / 32)]
    public void ArbitraryRatiosKeepASine(double ratio)
    {
        const double rate = 48000;
        double frequency = 500 * Math.Min(1, ratio * 4);
        var converter = new ArbitraryResampler<double>(ratio);
        var y = converter.Run<double>(Tone(frequency, rate, 24000));
        Assert.InRange(y.Length, (int)(24000 * ratio) - 1, (int)Math.Ceiling(24000 * ratio) + 1);
        double error = Error(y, frequency, rate * ratio, (int)(200 * Math.Max(1, ratio)));
        output.WriteLine($"ratio {ratio}: sine error {error:E2}");
        Assert.InRange(error, 0, 3e-5);
    }

    [Fact]
    public void ArbitraryDownsamplingSuppressesWhatWouldAlias()
    {
        // ratio 1/2: a tone at 0.3 cycles per input sample lies above the new Nyquist frequency of 0.25
        var y = new ArbitraryResampler<double>(0.5).Run<double>(Tone(0.3, 1, 24000));
        double worst = y[500..^500].Max(Math.Abs);
        output.WriteLine($"alias level {20 * Math.Log10(worst):F1} dB");
        Assert.InRange(worst, 0, 2e-5);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BlockSizesDoNotChangeTheResult(bool rational)
    {
        SampleConverter<float> Create() => rational
            ? new Resampler<float>(ResampleFilter.Design(44100, 48000))
            : new ArbitraryResampler<float>(0.7071);
        float[] x = [.. ToneGenerator.WhiteNoise(44100, 20000, 7).ConvertTo<float>()[0].ToArray()];
        var whole = Create().Run<float>(x);
        var random = new Random(2);
        var converter = Create();
        var pieces = new List<float>();
        var block = new float[40000];
        for (int at = 0; at < x.Length;)
        {
            int size = Math.Min(x.Length - at, random.Next(3) == 0 ? random.Next(3) : random.Next(9000));
            int expected = converter.OutputCount(size);
            Assert.Equal(expected, converter.Process(x.AsSpan(at, size), block));
            pieces.AddRange(block.AsSpan(0, expected));
            at += size;
        }

        int tail = converter.Flush(block);
        pieces.AddRange(block.AsSpan(0, tail));
        Assert.Equal(whole, pieces);
    }

    [Fact]
    public void ProcessingDoesNotAllocate()
    {
        SampleConverter<float>[] converters = [new Resampler<float>(ResampleFilter.Design(44100, 48000)), new ArbitraryResampler<float>(1.1)];
        var input = new float[960];
        var result = new float[2000];
        foreach (var converter in converters)
        {
            converter.Process(input, result);
            converter.Process(input, result);
            Assert.Equal(0, Allocated.Bytes(() =>
            {
                for (int i = 0; i < 20; i++)
                {
                    converter.Process(input, result);
                }
            }));
        }
    }

    [Fact]
    public void BuffersConvertAllChannels()
    {
        var a = AudioBuffer<double>.Stereo(8000, Tone(100, 8000, 800), Tone(200, 8000, 800));
        var b = a.Resample(12000);
        Assert.Equal(((Rational)12000, 1200, 2), (b.SampleRate, b.Frames, b.Channels));
        Assert.Equal(a.Duration, b.Duration);
        Assert.Equal(a[0].ToArray(), a.Resample(8000)[0].ToArray());
        Assert.Throws<ArgumentException>(() => a.Resample(ResampleFilter.Design(9000, 8000)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ArbitraryResampler<double>(double.NaN));
    }
}
