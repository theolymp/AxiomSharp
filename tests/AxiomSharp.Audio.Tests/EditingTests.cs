using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Audio.Tests;

public class EditingTests
{
    private static AudioBuffer<double> Mono(params double[] x) => AudioBuffer<double>.Mono(8000, x);

    [Fact]
    public void BuffersAreExactInTimeAndSliceWithoutCopying()
    {
        var a = AudioBuffer<float>.FromInterleaved(44100, ChannelLayout.Stereo, [1, 2, 3, 4, 5, 6]);
        Assert.Equal(new Rational(3, 44100), a.Duration);
        Assert.Equal([2f, 4f, 6f], a[1].ToArray());
        var s = a.Slice(1, 2);
        Assert.True(s.Memory(0).Span.Overlaps(a.Memory(0).Span));
        Assert.Equal([3f, 5f], s[0].ToArray());
        var back = new float[4];
        s.CopyInterleaved(back);
        Assert.Equal([3f, 4f, 5f, 6f], back);
        Assert.Equal([3.0, 5.0], s.ConvertTo<double>()[0].ToArray());
        Assert.Equal(new Rational(3, 1), s.ToSequence()[0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => a.Slice(2, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => AudioBuffer<float>.Create(0, ChannelLayout.Mono, 1));
        Assert.Throws<ArgumentException>(() => AudioBuffer<float>.Stereo(8000, [1], []));
    }

    [Fact]
    public void CutConcatenateInsertReverse()
    {
        var a = Mono(1, 2, 3, 4);
        Assert.Equal([1.0, 4], a.Remove(1, 2)[0].ToArray());
        Assert.Equal([1.0, 2, 9, 3, 4], a.Insert(2, Mono(9))[0].ToArray());
        Assert.Equal([4.0, 3, 2, 1], a.Reverse()[0].ToArray());
        Assert.Equal([1.0, 2, 3, 4], a[0].ToArray());
        Assert.Throws<ArgumentException>(() => a.Concat(AudioBuffer<double>.Mono(9000, [1.0])));
    }

    [Fact]
    public void MixingAndChannelMapping()
    {
        var mix = AudioBuffer<double>.Mix((Mono(1, 2, 3), 0.5), (Mono(4), 1.0));
        Assert.Equal([4.5, 1, 1.5], mix[0].ToArray());
        var lr = AudioBuffer<double>.Stereo(8000, [0.5, 0.25], [-0.5, 0.75]);
        var ms = lr.ToMidSide();
        Assert.True(ms.Layout.IsMidSide);
        Assert.Equal([0.0, 0.5], ms[0].ToArray());
        Assert.Equal([0.5, -0.25], ms[1].ToArray());
        var again = ms.ToStereo();
        Assert.Equal(lr[0].ToArray(), again[0].ToArray());
        Assert.Equal(lr[1].ToArray(), again[1].ToArray());
        Assert.Equal([0.0, 0.5], lr.ToMono()[0].ToArray());
        // the mid channel is (L + R)/2, so the way through mid/side gives the same mono signal
        Assert.Equal(lr.ToMono()[0].ToArray(), lr.ToMidSide().ToMono()[0].ToArray());
        Assert.Equal([1.0, 2], Mono(1, 2).ToStereo()[1].ToArray());
        Assert.Throws<InvalidOperationException>(() => Mono(1).ToMidSide());
    }

    [Fact]
    public void FadesAndCrossfades()
    {
        var one = Mono(1, 1, 1, 1);
        Assert.Equal([0.0, 0.25, 0.5, 0.75], one.FadeIn(4)[0].ToArray());
        Assert.Equal([1.0, 1, 0.5, 0], one.FadeOut(2)[0].ToArray());
        var cross = one.Crossfade(one, 3, FadeShape.Linear);
        Assert.Equal(5, cross.Frames);
        Assert.All(cross[0].ToArray(), v => Assert.Equal(1, v, 1e-15));
        var power = Mono(1, 1, 1).Crossfade(Mono(0, 0, 0), 3);
        var complement = Mono(0, 0, 0).Crossfade(Mono(1, 1, 1), 3);
        for (int k = 0; k < 3; k++)
        {
            Assert.Equal(1, power[0][k] * power[0][k] + complement[0][k] * complement[0][k], 1e-12);
        }
    }

    [Fact]
    public void Normalising()
    {
        var a = Mono(0.25, -0.5);
        Assert.Equal([0.5, -1], a.NormalizePeak()[0].ToArray());
        Assert.Equal(Math.Pow(10, -0.3), a.NormalizePeak(-6).Peak(), 1e-12);
        Assert.Equal(0, Mono(0, 0).NormalizePeak().Peak());

        var tone = ToneGenerator.Sine(48000, 48000, 997, 0.1).NormalizeLoudness(-23);
        Assert.Equal(-23, LoudnessMeter.Measure(tone[0], 48000).Integrated, 1e-6);
        Assert.Throws<InvalidOperationException>(() => AudioBuffer<double>.Create(48000, ChannelLayout.Mono, 48000).NormalizeLoudness(-23));
    }

    [Fact]
    public void DcAndSilence()
    {
        Assert.Equal([-1.0, 1], Mono(2, 4).RemoveDc()[0].ToArray());
        var a = Mono(0, 0.0005, 0.5, 0, 0, 0, 0.5, 0);
        Assert.Equal([(0, 2), (3, 3), (7, 1)], a.FindSilence(-60));
        Assert.Equal([(3, 3)], a.FindSilence(-60, 3));
        Assert.Equal([0.5, 0, 0, 0, 0.5], a.TrimSilence()[0].ToArray());
        Assert.Equal(0, Mono(0, 0).TrimSilence().Frames);
    }
}
