using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using AxiomSharp.Streaming;

namespace AxiomSharp.Audio.Tests;

public class BufferProcessingTests
{
    private static double[] Tone(double frequency, double rate, int frames) =>
        [.. Enumerable.Range(0, frames).Select(n => Math.Sin(2 * Math.PI * frequency * n / rate))];

    [Fact]
    public void FilterRunsEveryChannelThroughACascade()
    {
        var section = new BiquadCoefficients(0.25, 0.5, 0.25, -0.2, 0.1);
        var x = SignalGenerator.WhiteNoise<double>(3000, 5);
        Assert.Equal(new BiquadCascade<double>(section).Run<double>(x), AudioBuffer<double>.Mono(48000, x).Filter(section)[0].ToArray());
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
    }
}
