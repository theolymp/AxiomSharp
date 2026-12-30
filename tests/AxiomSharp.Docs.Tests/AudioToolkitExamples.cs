using AxiomSharp.Audio;
using AxiomSharp.SignalProcessing;
using AxiomSharp.Streaming;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/audio.md.</summary>
public class AudioToolkitExamples
{
    [Fact]
    public void Spectra()
    {
        #region Spectra
        var buffer = ToneGenerator.Sine(8000, 8000, 1000, 0.5);      // one second of 1 kHz
        var welch = buffer.Welch(1024);                              // frequencies in hertz, mix of the channels
        var whole = buffer.Periodogram(channel: 0);
        var picture = buffer.Spectrogram(new(256, 128));             // Power[frame][bin]
        ReadOnlyMemory<double> samples = buffer.Memory(0);           // one channel, to keep
        #endregion

        Assert.Equal(1000, welch.Frequency[Array.IndexOf(welch.Power, welch.Power.Max())], 1e-9);
        // a sine of amplitude 1/2 has the mean square 1/8
        Assert.Equal(0.125, welch.BandMeanSquare(), 1e-6);
        Assert.Equal(0.125, whole.BandMeanSquare(), 1e-6);
        Assert.Equal(1000, picture.Frequency[32], 1e-9);
        Assert.Equal(8000, samples.Length);
    }

    [Fact]
    public void Buffers()
    {
        #region Buffers
        var tone = ToneGenerator.Sine(48000, 4800, 1000, 0.5);
        var duration = tone.Duration;                 // exactly 1/10 s
        var half = tone.Slice(0, 2400);               // a view, no copy
        #endregion

        Assert.Equal(new Rational(1, 10), duration);
        Assert.Equal(2400, half.Frames);
    }

    [Fact]
    public void Editing()
    {
        #region Editing
        var a = AudioBuffer<double>.Mono(8000, [0.25, -0.5, 0.25, -0.5]);
        var loud = a.NormalizePeak();                 // 0.5, -1, 0.5, -1
        var faded = a.FadeIn(2);                      // 0, -0.25, 0.25, -0.5
        var stereo = a.ToStereo().Gain(0.5);
        #endregion

        Assert.Equal([0.5, -1, 0.5, -1], loud[0].ToArray());
        Assert.Equal([0.0, -0.25, 0.25, -0.5], faded[0].ToArray());
        Assert.Equal(2, stereo.Channels);
    }

    [Fact]
    public void Files()
    {
        #region Files
        var tone = ToneGenerator.Sine(8000, 80, 1000, 0.5);
        var bytes = Wav.ToBytes(tone, SampleFormat.Int24);
        var read = Wav.Read<double>(bytes);
        var pcm = Wav.ReadPcm(new MemoryStream(bytes));
        var peak = pcm[0, 2];                         // exactly 1/2
        #endregion

        Assert.Equal(80, read.Frames);
        Assert.Equal(new Rational(1, 2), peak);
    }

    [Fact]
    public void Resampling()
    {
        #region Resampling
        var filter = ResampleFilter.Design(44100, 48000);   // L/M = 160/147, 100 dB
        var tone = ToneGenerator.Sine(44100, 441, 1000);
        var converted = tone.Resample(filter);              // 480 frames at 48000 Hz
        #endregion

        Assert.Equal((160, 147), (filter.Up, filter.Down));
        Assert.Equal(480, converted.Frames);
        Assert.Equal((Rational)48000, converted.SampleRate);
    }

    [Fact]
    public void Biquads()
    {
        #region Biquads
        var section = BiquadCoefficients.From(DigitalFilter.Of([new Rational(1, 2)], [1, new Rational(-1, 2)]));
        var cascade = new BiquadCascade<double>(section);
        double[] block = [1, 0, 0];
        cascade.Process(block);                             // 0.5, 0.25, 0.125
        cascade.SetCoefficients([BiquadCoefficients.Identity], rampSamples: 480);
        #endregion

        Assert.Equal([0.5, 0.25, 0.125], block);
    }
}
