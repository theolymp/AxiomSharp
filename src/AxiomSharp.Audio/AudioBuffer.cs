using System.Numerics;
using System.Runtime.InteropServices;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Audio;

/// <summary>Fills the samples of one channel of a new <see cref="AudioBuffer{T}"/>.</summary>
public delegate void AudioFill<T>(int channel, Span<T> samples);

/// <summary>
/// An immutable block of audio: a sample rate (a <see cref="Rational"/>, in hertz), a channel layout and one array of samples
/// per channel (planar). Full scale is $\pm 1$. Slices share the data, every other operation returns a new buffer.
/// </summary>
/// <typeparam name="T"><see cref="float"/>, <see cref="double"/> or another IEEE binary floating-point type.</typeparam>
/// <example><code>
/// var buffer = AudioBuffer&lt;float&gt;.Stereo(48000, left, right);
/// var first = buffer.Slice(0, 480);   // 10 ms, no copy
/// </code></example>
#pragma warning disable CA1000 // the factories belong to the sample type
public sealed partial class AudioBuffer<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly T[][] _data;
    private readonly int _offset;

    // takes ownership of the arrays
    internal AudioBuffer(Rational sampleRate, ChannelLayout layout, T[][] data, int offset, int frames) =>
        (SampleRate, Layout, _data, _offset, Frames) = (sampleRate, layout, data, offset, frames);

    /// <summary>The sample rate in hertz.</summary>
    public Rational SampleRate { get; }

    /// <summary>The meaning of the channels.</summary>
    public ChannelLayout Layout { get; }

    /// <summary>The number of channels.</summary>
    public int Channels => _data.Length;

    /// <summary>The number of samples per channel.</summary>
    public int Frames { get; }

    /// <summary>The exact duration in seconds, frames divided by the sample rate.</summary>
    public Rational Duration => Frames / SampleRate;

    /// <summary>The samples of a channel.</summary>
    public ReadOnlySpan<T> this[int channel] => _data[channel].AsSpan(_offset, Frames);

    /// <summary>The samples of a channel as memory, without copying.</summary>
    public ReadOnlyMemory<T> Memory(int channel) => _data[channel].AsMemory(_offset, Frames);

    /// <summary>A new buffer whose channels are written by <paramref name="fill"/> (silence without it).</summary>
    public static AudioBuffer<T> Create(Rational sampleRate, ChannelLayout layout, int frames, AudioFill<T>? fill = null)
    {
        Check(sampleRate, layout);
        ArgumentOutOfRangeException.ThrowIfNegative(frames);
        var data = new T[layout.Count][];
        for (int c = 0; c < data.Length; c++)
        {
            data[c] = new T[frames];
            fill?.Invoke(c, data[c]);
        }

        return new(sampleRate, layout, data, 0, frames);
    }

    /// <summary>A mono buffer with a copy of <paramref name="samples"/>.</summary>
    public static AudioBuffer<T> Mono(Rational sampleRate, ReadOnlySpan<T> samples)
    {
        Check(sampleRate, ChannelLayout.Mono);
        return new(sampleRate, ChannelLayout.Mono, [samples.ToArray()], 0, samples.Length);
    }

    /// <summary>A stereo buffer with copies of two channels of equal length.</summary>
    public static AudioBuffer<T> Stereo(Rational sampleRate, ReadOnlySpan<T> left, ReadOnlySpan<T> right)
    {
        Check(sampleRate, ChannelLayout.Stereo);
        if (left.Length != right.Length)
        {
            throw new ArgumentException("The channels must have the same length.", nameof(right));
        }

        return new(sampleRate, ChannelLayout.Stereo, [left.ToArray(), right.ToArray()], 0, left.Length);
    }

    /// <summary>A buffer from interleaved samples (frame after frame).</summary>
    public static AudioBuffer<T> FromInterleaved(Rational sampleRate, ChannelLayout layout, ReadOnlySpan<T> samples)
    {
        Check(sampleRate, layout);
        int channels = layout.Count;
        if (samples.Length % channels != 0)
        {
            throw new ArgumentException("The number of samples must be a multiple of the number of channels.", nameof(samples));
        }

        var data = new T[channels][];
        for (int c = 0; c < channels; c++)
        {
            var channel = data[c] = new T[samples.Length / channels];
            for (int n = 0, i = c; n < channel.Length; n++, i += channels)
            {
                channel[n] = samples[i];
            }
        }

        return new(sampleRate, layout, data, 0, samples.Length / channels);
    }

    /// <summary>Writes the samples frame after frame.</summary>
    public void CopyInterleaved(Span<T> destination)
    {
        if (destination.Length < (long)Frames * Channels)
        {
            throw new ArgumentException("The destination is too short.", nameof(destination));
        }

        for (int c = 0; c < Channels; c++)
        {
            var source = this[c];
            for (int n = 0, i = c; n < source.Length; n++, i += Channels)
            {
                destination[i] = source[n];
            }
        }
    }

    /// <summary>The frames from <paramref name="start"/> on, sharing the data.</summary>
    public AudioBuffer<T> Slice(int start, int count)
    {
        CheckRange(start, count);
        return new(SampleRate, Layout, _data, _offset + start, count);
    }

    /// <summary>The samples converted to another floating-point type.</summary>
    public AudioBuffer<TOther> ConvertTo<TOther>()
        where TOther : unmanaged, IBinaryFloatingPointIeee754<TOther>
    {
        var data = new TOther[Channels][];
        for (int c = 0; c < Channels; c++)
        {
            data[c] = new TOther[Frames];
            System.Numerics.Tensors.TensorPrimitives.ConvertTruncating<T, TOther>(this[c], data[c]);
        }

        return new(SampleRate, Layout, data, 0, Frames);
    }

    /// <summary>A channel as an exact sequence: every sample is the exact binary value of the floating-point number.</summary>
    /// <exception cref="ArgumentException">The channel is longer than <see cref="Sequence.MaxLength"/> or holds NaN or infinity.</exception>
    public Sequence ToSequence(int channel = 0)
    {
        var samples = this[channel];
        if (samples.Length > Sequence.MaxLength)
        {
            throw new ArgumentException($"A sequence is limited to {Sequence.MaxLength} values.", nameof(channel));
        }

        var values = new Rational[samples.Length];
        for (int n = 0; n < values.Length; n++)
        {
            double v = double.CreateTruncating(samples[n]);
            values[n] = double.IsFinite(v) ? Rational.FromDouble(v, 0) : throw new ArgumentException("A sample is not finite.", nameof(channel));
        }

        return Sequence.From(values);
    }

    private T[][] CopyData()
    {
        var data = new T[Channels][];
        for (int c = 0; c < Channels; c++)
        {
            data[c] = this[c].ToArray();
        }

        return data;
    }

    private AudioBuffer<T> With(T[][] data, ChannelLayout layout) => new(SampleRate, layout, data, 0, data[0].Length);

    private void CheckRange(int start, int count)
    {
        if ((uint)start > (uint)Frames)
        {
            throw new ArgumentOutOfRangeException(nameof(start), start, "The start must lie inside the buffer.");
        }

        if ((uint)count > (uint)(Frames - start))
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "The range must lie inside the buffer.");
        }
    }

    private static void Check(Rational sampleRate, ChannelLayout layout)
    {
        if (sampleRate <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), "The sample rate must be positive.");
        }

        if (layout.Count < 1)
        {
            throw new ArgumentException("The layout has no channels.", nameof(layout));
        }
    }
}
