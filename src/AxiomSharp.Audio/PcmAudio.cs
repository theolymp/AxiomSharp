using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Audio;

/// <summary>
/// Integer (PCM) samples as they are stored: a $b$-bit value $v$ stands for the exact rational $v / 2^{b-1}$,
/// so full scale is $[-1, 1)$. Nothing is rounded.
/// </summary>
/// <example><code>
/// var pcm = Wav.ReadPcm(stream);
/// Rational first = pcm[0, 0];              // e.g. -1/32768
/// Sequence left = pcm.ToSequence(0);       // exact DSP with SignalProcessing
/// </code></example>
public sealed class PcmAudio
{
    private readonly int[][] _data;

    internal PcmAudio(Rational sampleRate, ChannelLayout layout, int bits, int[][] data) =>
        (SampleRate, Layout, BitsPerSample, _data) = (sampleRate, layout, bits, data);

    /// <summary>Copies integer samples, one array per channel.</summary>
    /// <exception cref="ArgumentException">The channels differ in number or length, or a value does not fit into the bits.</exception>
    public static PcmAudio Of(Rational sampleRate, ChannelLayout layout, int bitsPerSample, params ReadOnlySpan<int[]> channels)
    {
        if (sampleRate <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), "The sample rate must be positive.");
        }

        if (bitsPerSample is < 2 or > 32)
        {
            throw new ArgumentOutOfRangeException(nameof(bitsPerSample), bitsPerSample, "The bits per sample must be between 2 and 32.");
        }

        if (channels.Length != layout.Count || channels.Length == 0)
        {
            throw new ArgumentException("One array per channel of the layout is needed.", nameof(channels));
        }

        long max = (1L << (bitsPerSample - 1)) - 1;
        var data = new int[channels.Length][];
        for (int c = 0; c < data.Length; c++)
        {
            data[c] = (int[])channels[c].Clone();
            if (data[c].Length != channels[0].Length || data[c].Any(v => v > max || v < -max - 1))
            {
                throw new ArgumentException("The channels need equal length and values inside the bit depth.", nameof(channels));
            }
        }

        return new(sampleRate, layout, bitsPerSample, data);
    }

    /// <summary>The sample rate in hertz.</summary>
    public Rational SampleRate { get; }

    /// <summary>The meaning of the channels.</summary>
    public ChannelLayout Layout { get; }

    /// <summary>The bit depth of the stored values.</summary>
    public int BitsPerSample { get; }

    /// <summary>The number of channels.</summary>
    public int Channels => _data.Length;

    /// <summary>The number of samples per channel.</summary>
    public int Frames => _data[0].Length;

    /// <summary>The exact duration in seconds.</summary>
    public Rational Duration => Frames / SampleRate;

    /// <summary>The stored integers of a channel.</summary>
    public ReadOnlySpan<int> Values(int channel) => _data[channel];

    /// <summary>The exact sample $v / 2^{b-1}$.</summary>
    public Rational this[int channel, int frame] => new(_data[channel][frame], 1L << (BitsPerSample - 1));

    /// <summary>A channel as an exact sequence.</summary>
    /// <exception cref="ArgumentException">The channel is longer than <see cref="Sequence.MaxLength"/>.</exception>
    public Sequence ToSequence(int channel = 0)
    {
        if (Frames > Sequence.MaxLength)
        {
            throw new ArgumentException($"A sequence is limited to {Sequence.MaxLength} values.", nameof(channel));
        }

        var values = new Rational[Frames];
        for (int n = 0; n < values.Length; n++)
        {
            values[n] = this[channel, n];
        }

        return Sequence.From(values);
    }

    /// <summary>The samples as floating-point audio (exact for up to 24 bits in <see cref="float"/> and 32 bits in <see cref="double"/>).</summary>
    public AudioBuffer<T> ToBuffer<T>()
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        var scale = T.CreateTruncating(Math.ScaleB(1, 1 - BitsPerSample));
        return AudioBuffer<T>.Create(SampleRate, Layout, Frames, (c, samples) =>
        {
            for (int n = 0; n < samples.Length; n++)
            {
                samples[n] = T.CreateTruncating(_data[c][n]) * scale;
            }
        });
    }
}
