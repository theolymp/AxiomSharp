using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Audio.Tests;

public class SpectraTests
{
    // cos(2 pi 2 n / 8), a tone of 2000 Hz at 8000 Hz
    private static readonly float[] Tone = [1, 0, -1, 0, 1, 0, -1, 0];
    private static readonly float[] Zero = new float[8];

    [Fact]
    public void SpectraUseTheRateOfTheBuffer()
    {
        // |X[2]| = N/2 = 4, so P = 2 * 16 / (8000 * 8) = 0.0005 per hertz
        var buffer = AudioBuffer<float>.Mono(8000, Tone);
        var p = buffer.Periodogram();
        Assert.Equal(2000, p.Frequency[2], 1e-9);
        Assert.Equal(0.0005, p.Power[2], 1e-12);
        Assert.Equal(p.Power.ToArray(), buffer.Periodogram(channel: 0).Power.ToArray());

        // half the mean square of a unit cosine over the whole band
        Assert.Equal(0.5, p.BandMeanSquare(), 1e-9);
        var w = buffer.Welch(8, window: WindowType.Rectangular);
        Assert.Equal(0.0005, w.Power[2], 1e-12);

        var g = buffer.Spectrogram(new(8, 8, WindowType.Rectangular));
        Assert.Equal(0.0005, g.Power[0][2], 1e-12);
        Assert.Equal(3.5 / 8000, g.Time[0], 1e-12);
    }

    [Fact]
    public void ChannelsAndTheMix()
    {
        var buffer = AudioBuffer<float>.Stereo(8000, Tone, Zero);
        Assert.Equal(0.0005, buffer.Periodogram(channel: 0).Power[2], 1e-12);
        Assert.Equal(0, buffer.Periodogram(channel: 1).Power[2], 1e-12);
        // the mix is half the tone: a quarter of the power
        Assert.Equal(0.000125, buffer.Periodogram().Power[2], 1e-12);
        Assert.Equal(0.000125, buffer.Welch(8, window: WindowType.Rectangular).Power[2], 1e-12);
        Assert.Equal(0.0005, buffer.Spectrogram(new(8, 8, WindowType.Rectangular), channel: 0).Power[0][2], 1e-12);

        // mid/side: the mix of left and right is the mid channel, here half the tone
        var midSide = buffer.ToMidSide();
        Assert.Equal(0.000125, midSide.Periodogram().Power[2], 1e-12);

        // a stored channel outlives the call and shares the samples
        ReadOnlyMemory<float> left = buffer.Memory(0);
        Assert.Equal(Tone, left.ToArray());

        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Periodogram(channel: 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Welch(8, channel: -1));
    }

    [Fact]
    public void ShortAndEmptyBuffers()
    {
        var empty = AudioBuffer<double>.Mono(8000, []);
        Assert.Throws<ArgumentException>(() => empty.Periodogram());
        Assert.Throws<ArgumentException>(() => empty.Welch(8));
        Assert.Empty(empty.Spectrogram(new(8, 4)).Power);

        var shortBuffer = AudioBuffer<double>.Mono(8000, [1, 2]);
        Assert.Throws<ArgumentException>(() => shortBuffer.Welch(8));
        Assert.Equal(3, shortBuffer.Periodogram().Frequency.Length + shortBuffer.Periodogram().Power.Length - 1);
        Assert.Throws<ArgumentNullException>(() => shortBuffer.Spectrogram(null!));
    }
}
