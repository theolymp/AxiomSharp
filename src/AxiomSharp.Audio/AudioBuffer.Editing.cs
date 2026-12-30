using System.Numerics;
using System.Numerics.Tensors;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Audio;

/// <summary>The gain curve of fades and crossfades.</summary>
public enum FadeShape
{
    /// <summary>Gains $1 - t$ and $t$: they add up to 1, right for correlated signals.</summary>
    Linear,

    /// <summary>Gains $\cos(\pi t/2)$ and $\sin(\pi t/2)$: their squares add up to 1, right for uncorrelated signals.</summary>
    EqualPower,
}

#pragma warning disable CA1000 // the factories belong to the sample type
public sealed partial class AudioBuffer<T>
{
    /// <summary>This buffer without the frames of the range (the cut).</summary>
    public AudioBuffer<T> Remove(int start, int count)
    {
        CheckRange(start, count);
        return Slice(0, start).Concat(Slice(start + count, Frames - start - count));
    }

    /// <summary>This buffer followed by another one with the same rate and number of channels.</summary>
    public AudioBuffer<T> Concat(AudioBuffer<T> next)
    {
        CheckSame(next);
        var data = new T[Channels][];
        for (int c = 0; c < Channels; c++)
        {
            data[c] = new T[checked(Frames + next.Frames)];
            this[c].CopyTo(data[c]);
            next[c].CopyTo(data[c].AsSpan(Frames));
        }

        return With(data, Layout);
    }

    /// <summary>Inserts another buffer before the frame <paramref name="position"/>.</summary>
    public AudioBuffer<T> Insert(int position, AudioBuffer<T> other)
    {
        CheckRange(position, 0);
        return Slice(0, position).Concat(other).Concat(Slice(position, Frames - position));
    }

    /// <summary>The frames in reverse order.</summary>
    public AudioBuffer<T> Reverse()
    {
        var data = CopyData();
        foreach (var channel in data)
        {
            Array.Reverse(channel);
        }

        return With(data, Layout);
    }

    /// <summary>All samples times <paramref name="factor"/> (a negative factor inverts the polarity).</summary>
    public AudioBuffer<T> Gain(double factor)
    {
        CheckFinite(factor, nameof(factor));
        var k = T.CreateTruncating(factor);
        var data = CopyData();
        foreach (var channel in data)
        {
            TensorPrimitives.Multiply(channel, k, channel);
        }

        return With(data, Layout);
    }

    /// <summary>The sum of signals with gains; shorter ones count as silence behind their end.</summary>
    /// <example><code>var mix = AudioBuffer&lt;float&gt;.Mix((voice, 1.0), (music, 0.25));</code></example>
    public static AudioBuffer<T> Mix(params ReadOnlySpan<(AudioBuffer<T> Buffer, double Gain)> inputs)
    {
        if (inputs.IsEmpty)
        {
            throw new ArgumentException("Nothing to mix.", nameof(inputs));
        }

        var first = inputs[0].Buffer;
        int frames = 0;
        foreach (var (buffer, gain) in inputs)
        {
            first.CheckSame(buffer);
            CheckFinite(gain, nameof(inputs));
            frames = Math.Max(frames, buffer.Frames);
        }

        var data = new T[first.Channels][];
        for (int c = 0; c < data.Length; c++)
        {
            data[c] = new T[frames];
            foreach (var (buffer, gain) in inputs)
            {
                var head = data[c].AsSpan(0, buffer.Frames);
                TensorPrimitives.MultiplyAdd(buffer[c], T.CreateTruncating(gain), head, head);
            }
        }

        return first.With(data, first.Layout);
    }

    /// <summary>A new set of channels, output channel $o$ being $\sum_i m_{oi} x_i$.</summary>
    public AudioBuffer<T> MapChannels(double[,] matrix, ChannelLayout layout)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        if (matrix.GetLength(0) != layout.Count || matrix.GetLength(1) != Channels)
        {
            throw new ArgumentException("The matrix needs one row per output channel and one column per input channel.", nameof(matrix));
        }

        var data = new T[layout.Count][];
        for (int o = 0; o < data.Length; o++)
        {
            data[o] = new T[Frames];
            for (int i = 0; i < Channels; i++)
            {
                CheckFinite(matrix[o, i], nameof(matrix));
                if (matrix[o, i] != 0)
                {
                    TensorPrimitives.MultiplyAdd(this[i], T.CreateTruncating(matrix[o, i]), data[o], data[o]);
                }
            }
        }

        return With(data, layout);
    }

    /// <summary>The average of all channels; of a mid/side signal the mid channel, which is the average of left and right.</summary>
    public AudioBuffer<T> ToMono()
    {
        if (Layout.IsMidSide)
        {
            return MapChannels(new double[,] { { 1, 0 } }, ChannelLayout.Mono);
        }

        var matrix = new double[1, Channels];
        for (int i = 0; i < Channels; i++)
        {
            matrix[0, i] = 1.0 / Channels;
        }

        return MapChannels(matrix, ChannelLayout.Mono);
    }

    /// <summary>A mono signal on both sides; a stereo or mid/side signal as left and right.</summary>
    public AudioBuffer<T> ToStereo() => (Channels, Layout.IsMidSide) switch
    {
        (1, _) => MapChannels(new double[,] { { 1 }, { 1 } }, ChannelLayout.Stereo),
        (2, true) => MapChannels(new double[,] { { 1, 1 }, { 1, -1 } }, ChannelLayout.Stereo),
        (2, false) => this,
        _ => throw new InvalidOperationException("Only mono, stereo and mid/side convert to stereo."),
    };

    /// <summary>Mid $(L+R)/2$ and side $(L-R)/2$ of a stereo signal.</summary>
    public AudioBuffer<T> ToMidSide() => Channels == 2 && !Layout.IsMidSide
        ? MapChannels(new[,] { { 0.5, 0.5 }, { 0.5, -0.5 } }, ChannelLayout.MidSide)
        : throw new InvalidOperationException("Mid/side needs a left/right pair.");

    /// <summary>A fade from silence over the first <paramref name="frames"/> frames.</summary>
    public AudioBuffer<T> FadeIn(int frames, FadeShape shape = FadeShape.Linear) => Fade(frames, shape, true);

    /// <summary>A fade to silence over the last <paramref name="frames"/> frames.</summary>
    public AudioBuffer<T> FadeOut(int frames, FadeShape shape = FadeShape.Linear) => Fade(frames, shape, false);

    private AudioBuffer<T> Fade(int frames, FadeShape shape, bool fadeIn)
    {
        CheckRange(0, frames);
        var data = CopyData();
        foreach (var channel in data)
        {
            for (int k = 0; k < frames; k++)
            {
                var gain = T.CreateTruncating(FadeGain((double)k / frames, shape));
                channel[fadeIn ? k : Frames - 1 - k] *= gain;
            }
        }

        return With(data, Layout);
    }

    /// <summary>
    /// Joins two signals overlapping by <paramref name="frames"/> frames: this one fades out while <paramref name="next"/> fades in,
    /// with $t = (k+1)/(n+1)$ at the $k$-th of the $n$ frames.
    /// </summary>
    public AudioBuffer<T> Crossfade(AudioBuffer<T> next, int frames, FadeShape shape = FadeShape.EqualPower)
    {
        CheckSame(next);
        CheckRange(0, frames);
        next.CheckRange(0, frames);
        int start = Frames - frames;
        var data = new T[Channels][];
        for (int c = 0; c < Channels; c++)
        {
            data[c] = new T[checked(start + next.Frames)];
            this[c][..start].CopyTo(data[c]);
            next[c][frames..].CopyTo(data[c].AsSpan(Frames));
            for (int k = 0; k < frames; k++)
            {
                double t = (k + 1.0) / (frames + 1);
                data[c][start + k] = this[c][start + k] * T.CreateTruncating(FadeGain(1 - t, shape))
                    + next[c][k] * T.CreateTruncating(FadeGain(t, shape));
            }
        }

        return With(data, Layout);
    }

    private static double FadeGain(double t, FadeShape shape) => shape == FadeShape.Linear ? t : Math.Sin(Math.PI / 2 * t);

    /// <summary>The largest magnitude over all channels.</summary>
    public double Peak()
    {
        double peak = 0;
        for (int c = 0; c < Channels && Frames > 0; c++)
        {
            peak = Math.Max(peak, Math.Abs(double.CreateTruncating(TensorPrimitives.MaxMagnitude(this[c]))));
        }

        return peak;
    }

    /// <summary>Scales so that the sample peak is <paramref name="dbfs"/> decibels relative to full scale; silence stays.</summary>
    public AudioBuffer<T> NormalizePeak(double dbfs = 0)
    {
        CheckFinite(dbfs, nameof(dbfs));
        double peak = Peak();
        return !double.IsFinite(peak) ? throw new InvalidOperationException("The signal holds a sample that is not finite.")
            : peak == 0 ? this : Gain(Math.Pow(10, dbfs / 20) / peak);
    }

    /// <summary>Scales to the integrated loudness <paramref name="lufs"/> measured by <see cref="LoudnessMeter"/>.</summary>
    /// <remarks>Peaks are not limited: the result can exceed full scale.</remarks>
    /// <exception cref="InvalidOperationException">The loudness cannot be measured (silence or less than 400 ms).</exception>
    public AudioBuffer<T> NormalizeLoudness(double lufs)
    {
        CheckFinite(lufs, nameof(lufs));
        var channels = new double[Channels][];
        for (int c = 0; c < Channels; c++)
        {
            channels[c] = new double[Frames];
            TensorPrimitives.ConvertTruncating<T, double>(this[c], channels[c]);
        }

        var gain = LoudnessMeter.Measure(channels, SampleRate.ToDouble()).GainTo(lufs)
            ?? throw new InvalidOperationException("The loudness of this signal cannot be measured.");
        return Gain(Math.Pow(10, gain / 20));
    }

    /// <summary>Subtracts the mean of every channel.</summary>
    public AudioBuffer<T> RemoveDc()
    {
        var data = CopyData();
        foreach (var channel in data)
        {
            if (channel.Length > 0)
            {
                double sum = 0;
                foreach (var v in channel)
                {
                    sum += double.CreateTruncating(v);
                }

                TensorPrimitives.Subtract(channel, T.CreateTruncating(sum / channel.Length), channel);
            }
        }

        return With(data, Layout);
    }

    /// <summary>
    /// The ranges of at least <paramref name="minFrames"/> frames in which every channel stays at or below
    /// <paramref name="thresholdDbfs"/> decibels relative to full scale.
    /// </summary>
    public IReadOnlyList<(int Start, int Length)> FindSilence(double thresholdDbfs = -60, int minFrames = 1)
    {
        if (double.IsNaN(thresholdDbfs))
        {
            throw new ArgumentOutOfRangeException(nameof(thresholdDbfs), thresholdDbfs, "The threshold must be a number.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(minFrames, 1);
        double limit = Math.Pow(10, thresholdDbfs / 20);
        var found = new List<(int, int)>();
        int start = 0;
        for (int n = 0; n <= Frames; n++)
        {
            bool quiet = n < Frames;
            for (int c = 0; quiet && c < Channels; c++)
            {
                quiet = Math.Abs(double.CreateTruncating(this[c][n])) <= limit;
            }

            if (!quiet)
            {
                if (n - start >= minFrames)
                {
                    found.Add((start, n - start));
                }

                start = n + 1;
            }
        }

        return found;
    }

    /// <summary>Removes the silence at the beginning and the end (shares the data).</summary>
    public AudioBuffer<T> TrimSilence(double thresholdDbfs = -60)
    {
        var silence = FindSilence(thresholdDbfs);
        int first = silence.Count > 0 && silence[0].Start == 0 ? silence[0].Length : 0;
        int end = silence.Count > 0 && silence[^1].Start + silence[^1].Length == Frames ? silence[^1].Start : Frames;
        return Slice(first, Math.Max(0, end - first));
    }

    private void CheckSame(AudioBuffer<T> other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (other.SampleRate != SampleRate || other.Channels != Channels || other.Layout.IsMidSide != Layout.IsMidSide)
        {
            throw new ArgumentException("Both signals need the same sample rate and channels.", nameof(other));
        }
    }

    private static void CheckFinite(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(name, value, "The value must be finite.");
        }
    }
}
