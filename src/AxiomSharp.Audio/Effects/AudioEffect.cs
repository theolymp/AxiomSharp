using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;

namespace AxiomSharp.Audio;

/// <summary>
/// An effect with state over interleaved frames of one or two channels, for real-time use: no allocation while processing, the
/// block sizes (whole frames) do not change the result. Parameters are exact (<see cref="Rational"/>); changes made while running
/// are reached by a linear ramp over <see cref="SmoothingTime"/>. Not thread-safe.
/// </summary>
/// <remarks>
/// The output is delayed by <see cref="Latency"/> frames: <c>Process</c> returns one frame per input frame, <c>Flush</c> the
/// latency. <see cref="Tail"/> is the number of further frames in which the effect still sounds after the input ends.
/// </remarks>
public abstract class AudioEffect<T> : IBlockProcessor<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private protected const int Chunk = 256;
    private Rational _smoothing = new(1, 100);
    private T[]? _zeros;

    private protected AudioEffect(Rational sampleRate, int inputChannels, int outputChannels)
    {
        if (!sampleRate.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate must be positive.");
        }

        (SampleRate, InputChannels, OutputChannels) = (sampleRate, inputChannels, outputChannels);
        RampFrames = Frames(_smoothing);
    }

    /// <summary>Frames per second.</summary>
    public Rational SampleRate { get; }

    /// <summary>1 (mono) or 2 (stereo).</summary>
    public int InputChannels { get; }

    /// <summary>1 (mono) or 2 (stereo).</summary>
    public int OutputChannels { get; }

    /// <summary>The delay of the output in frames that the computation needs (not the delay that is the effect).</summary>
    public virtual int Latency => 0;

    /// <summary>The frames after the end of the input in which the output has not yet died away (documented per effect).</summary>
    public virtual int Tail => 0;

    /// <summary>The duration of a parameter change, 10 ms by default.</summary>
    public virtual Rational SmoothingTime
    {
        get => _smoothing;
        set
        {
            RampFrames = Frames(value);
            _smoothing = value;
        }
    }

    private protected int RampFrames { get; private set; }

    private protected int Frames(Rational seconds) => seconds.IsNegative
        ? throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "A time must not be negative.")
        : checked((int)Rational.Floor((seconds * SampleRate) + new Rational(1, 2)).Numerator);

    /// <inheritdoc/>
    public int OutputCount(int inputSamples)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(inputSamples);
        if (inputSamples % InputChannels != 0)
        {
            throw new ArgumentException("A block holds whole frames.", nameof(inputSamples));
        }

        return checked(inputSamples / InputChannels * OutputChannels);
    }

    /// <summary>
    /// Processes whole frames. Input and output may be the same memory only if the channel counts are equal.
    /// </summary>
    public int Process(ReadOnlySpan<T> input, Span<T> output)
    {
        int count = OutputCount(input.Length);
        if (output.Length < count)
        {
            throw new ArgumentException("The output is shorter than OutputCount.", nameof(output));
        }

        Core(input, output[..count], input.Length / InputChannels);
        return count;
    }

    private protected abstract void Core(ReadOnlySpan<T> input, Span<T> output, int frames);

    /// <inheritdoc/>
    public int FlushCount => Latency * OutputChannels;

    /// <inheritdoc/>
    public int Flush(Span<T> output)
    {
        int count = FlushCount;
        if (output.Length < count)
        {
            throw new ArgumentException("The output is shorter than FlushCount.", nameof(output));
        }

        _zeros ??= new T[Chunk * InputChannels];
        for (int left = Latency, at = 0; left > 0;)
        {
            int frames = Math.Min(left, Chunk);
            at += Process(_zeros.AsSpan(0, frames * InputChannels), output[at..]);
            left -= frames;
        }

        Reset();
        return count;
    }

    /// <inheritdoc/>
    public abstract void Reset();

    /// <summary>
    /// The effect on a whole signal of interleaved frames: reset, then the output aligned with the input (latency removed) and
    /// longer by <see cref="Tail"/> frames.
    /// </summary>
    public T[] Render(ReadOnlySpan<T> input)
    {
        Reset();
        var padded = new T[checked(input.Length + ((Latency + Tail) * InputChannels))];
        input.CopyTo(padded);
        var output = new T[OutputCount(padded.Length)];
        Process(padded, output);
        var result = output[(Latency * OutputChannels)..];
        Reset();
        return result;
    }

    /// <summary>This effect followed by <paramref name="next"/>.</summary>
    public AudioEffect<T> Then(AudioEffect<T> next) => new EffectChain<T>(this, next);

    /// <summary>This effect followed by a mono processor that returns one sample per sample, for example a biquad cascade.</summary>
    public AudioEffect<T> Then(IBlockProcessor<T> next) => new EffectChain<T>(this, Effects.From(SampleRate, next));

    /// <summary>
    /// $(1-w)$ times the input plus $w$ times this effect, the dry path delayed by the latency. Needs equal channel counts,
    /// or one input and two outputs: then the dry signal goes to both sides.
    /// </summary>
    public EffectParallel<T> Mix(Rational wet) => EffectParallel<T>.DryWet(this, wet);
}

/// <summary>A value that moves linearly to its target.</summary>
internal struct Ramp
{
    private double _target;
    private double _step;
    private int _left;

    public Ramp(double value) => (Value, _target) = (value, value);

    public double Value { get; private set; }

    public readonly bool Moving => _left > 0;

    public void Set(double target, int frames)
    {
        _target = target;
        _left = frames;
        if (frames == 0)
        {
            Value = target;
        }
        else
        {
            _step = (target - Value) / frames;
        }
    }

    public double Next()
    {
        if (_left > 0)
        {
            Value = --_left == 0 ? _target : Value + _step;
        }

        return Value;
    }

    public void Finish() => (Value, _left) = (_target, 0);
}

internal static class Checks
{
    public static void WholeFrames(int samples, int channels)
    {
        if (samples % channels != 0)
        {
            throw new ArgumentException("A block holds whole frames.", nameof(samples));
        }
    }

    public static void Matches<T>(AudioBuffer<T> buffer, Rational sampleRate, int channels)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (buffer.SampleRate != sampleRate || buffer.Channels != channels)
        {
            throw new ArgumentException("The sample rate and channel count of the buffer must be those of the meter.", nameof(buffer));
        }
    }

    public static Rational In(Rational value, Rational low, Rational high, string name) => value >= low && value <= high
        ? value
        : throw new ArgumentOutOfRangeException(name, value, $"The value must lie between {low} and {high}.");

    public static Rational Inside(Rational value, string name) => Rational.Abs(value) <= new Rational(999_999, 1_000_000)
        ? value
        : throw new ArgumentOutOfRangeException(name, value, "The magnitude must be at most 0.999999: from 1 on the loop is not stable.");
}
