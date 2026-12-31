using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;

namespace AxiomSharp.Audio;

/// <summary>Effects in series; latencies and tails add.</summary>
public sealed class EffectChain<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly AudioEffect<T>[] _stages;
    private T[] _a = new T[Chunk * 2];
    private T[] _b = new T[Chunk * 2];

    /// <summary>The stages in the order in which a sample passes them.</summary>
    public EffectChain(params ReadOnlySpan<AudioEffect<T>> stages)
        : base(First(stages).SampleRate, First(stages).InputChannels, stages[^1].OutputChannels)
    {
        _stages = stages.ToArray();
        for (int i = 1; i < _stages.Length; i++)
        {
            if (_stages[i].InputChannels != _stages[i - 1].OutputChannels || _stages[i].SampleRate != SampleRate)
            {
                throw new ArgumentException("Channel counts and sample rates of neighbouring stages must match.", nameof(stages));
            }
        }

        if (_stages.Distinct().Count() != _stages.Length)
        {
            throw new ArgumentException("A stage has state and can appear only once.", nameof(stages));
        }
    }

    /// <summary>The stages.</summary>
    public IReadOnlyList<AudioEffect<T>> Stages => _stages;

    /// <inheritdoc/>
    public override int Latency => _stages.Sum0(static s => s.Latency);

    /// <inheritdoc/>
    public override int Tail => _stages.Sum0(static s => s.Tail);

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        for (int done = 0; done < frames; done += Chunk)
        {
            int n = Math.Min(Chunk, frames - done);
            input.Slice(done * InputChannels, n * InputChannels).CopyTo(_a);
            int channels = InputChannels;
            foreach (var stage in _stages)
            {
                stage.Process(_a.AsSpan(0, n * channels), _b);
                channels = stage.OutputChannels;
                (_a, _b) = (_b, _a);
            }

            _a.AsSpan(0, n * channels).CopyTo(output[(done * OutputChannels)..]);
        }
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        foreach (var stage in _stages)
        {
            stage.Reset();
        }
    }

    private static AudioEffect<T> First(ReadOnlySpan<AudioEffect<T>> stages) => stages.IsEmpty
        ? throw new ArgumentException("At least one stage is needed.", nameof(stages))
        : stages[0];
}

/// <summary>
/// Branches on the same input, added with one gain each; shorter branches are delayed to the longest latency. A branch may be the
/// dry signal; in a mix from one to two channels it goes to both sides.
/// </summary>
public sealed class EffectParallel<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly AudioEffect<T>?[] _branches;
    private readonly Ramp[] _gains;
    private readonly Rational[] _exact;
    private readonly double[][] _delay;
    private readonly int[] _at;
    private readonly T[] _in = new T[Chunk * 2];
    private readonly T[] _out = new T[Chunk * 2];
    private readonly double[] _sum = new double[Chunk * 2];

    internal EffectParallel(AudioEffect<T>?[] branches, Rational[] gains, AudioEffect<T> first)
        : base(first.SampleRate, first.InputChannels, first.OutputChannels)
    {
        foreach (var branch in branches)
        {
            if (branch is { } b && (b.InputChannels != InputChannels || b.OutputChannels != OutputChannels || b.SampleRate != SampleRate))
            {
                throw new ArgumentException("The branches need the same channel counts and sample rate.", nameof(branches));
            }

            if (branch is null && InputChannels > OutputChannels)
            {
                throw new ArgumentException("A dry path cannot have fewer outputs than inputs.", nameof(branches));
            }
        }

        var effects = branches.Where(b => b is not null).ToArray();
        if (effects.Distinct().Count() != effects.Length)
        {
            throw new ArgumentException("A branch has state and can appear only once.", nameof(branches));
        }

        _branches = branches;
        _exact = gains;
        _gains = [.. gains.Select(g => new Ramp(g.ToDouble()))];
        _delay = [.. branches.Select(b => new double[(Latency - (b?.Latency ?? 0)) * OutputChannels])];
        _at = new int[branches.Length];
    }

    internal static EffectParallel<T> DryWet(AudioEffect<T> effect, Rational wet)
    {
        ArgumentNullException.ThrowIfNull(effect);
        Checks.In(wet, 0, 1, nameof(wet));
        return new([null, effect], [1 - wet, wet], effect);
    }

    /// <inheritdoc/>
    public override int Latency => _branches.Max(b => b?.Latency ?? 0);

    /// <inheritdoc/>
    public override int Tail => _branches.Max(b => b?.Tail ?? 0);

    /// <summary>The gain of branch <paramref name="index"/>.</summary>
    public Rational Gain(int index) => _exact[index];

    /// <summary>A new gain, reached over the smoothing time.</summary>
    public void SetGain(int index, Rational gain)
    {
        _gains[index].Set(gain.ToDouble(), RampFrames);
        _exact[index] = gain;
    }

    /// <summary>For a dry/wet mix: the gain of the second branch; the first gets $1-w$.</summary>
    public Rational Wet
    {
        get => _branches.Length == 2 && _branches[0] is null ? _exact[1] : throw new InvalidOperationException("Not a dry/wet mix.");
        set
        {
            _ = Wet;
            Checks.In(value, 0, 1, nameof(value));
            SetGain(0, 1 - value);
            SetGain(1, value);
        }
    }

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        for (int done = 0; done < frames; done += Chunk)
        {
            int n = Math.Min(Chunk, frames - done);
            int length = n * OutputChannels;
            input.Slice(done * InputChannels, n * InputChannels).CopyTo(_in);
            var sum = _sum.AsSpan(0, length);
            sum.Clear();
            for (int k = 0; k < _branches.Length; k++)
            {
                if (_branches[k] is { } branch)
                {
                    branch.Process(_in.AsSpan(0, n * InputChannels), _out);
                }
                else if (InputChannels == OutputChannels)
                {
                    _in.AsSpan(0, length).CopyTo(_out);
                }
                else
                {
                    for (int i = 0; i < n; i++)
                    {
                        _out[2 * i] = _out[(2 * i) + 1] = _in[i];
                    }
                }

                var line = _delay[k];
                double gain = _gains[k].Value;
                for (int i = 0; i < length; i++)
                {
                    double v = double.CreateTruncating(_out[i]);
                    if (line.Length > 0)
                    {
                        (v, line[_at[k]]) = (line[_at[k]], v);
                        _at[k] = _at[k] + 1 == line.Length ? 0 : _at[k] + 1;
                    }

                    if (i % OutputChannels == 0)
                    {
                        gain = _gains[k].Next();
                    }

                    sum[i] += gain * v;
                }
            }

            for (int i = 0; i < length; i++)
            {
                output[(done * OutputChannels) + i] = T.CreateTruncating(sum[i]);
            }
        }
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        for (int k = 0; k < _branches.Length; k++)
        {
            _branches[k]?.Reset();
            _gains[k].Finish();
            Array.Clear(_delay[k]);
            _at[k] = 0;
        }
    }
}

/// <summary>Two mono effects on the two channels of a stereo signal.</summary>
internal sealed class StereoPair<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly AudioEffect<T> _left;
    private readonly AudioEffect<T> _right;
    private readonly T[] _l = new T[Chunk];
    private readonly T[] _r = new T[Chunk];

    public StereoPair(AudioEffect<T> left, AudioEffect<T> right)
        : base(left.SampleRate, 2, 2)
    {
        if (left.InputChannels != 1 || left.OutputChannels != 1 || right.InputChannels != 1 || right.OutputChannels != 1
            || left.SampleRate != right.SampleRate || left.Latency != right.Latency || ReferenceEquals(left, right))
        {
            throw new ArgumentException("Two different mono effects with equal sample rate and latency are needed.");
        }

        (_left, _right) = (left, right);
    }

    public override int Latency => _left.Latency;

    public override int Tail => Math.Max(_left.Tail, _right.Tail);

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        for (int done = 0; done < frames; done += Chunk)
        {
            int n = Math.Min(Chunk, frames - done);
            for (int i = 0; i < n; i++)
            {
                (_l[i], _r[i]) = (input[2 * (done + i)], input[(2 * (done + i)) + 1]);
            }

            _left.Process(_l.AsSpan(0, n), _l);
            _right.Process(_r.AsSpan(0, n), _r);
            for (int i = 0; i < n; i++)
            {
                (output[2 * (done + i)], output[(2 * (done + i)) + 1]) = (_l[i], _r[i]);
            }
        }
    }

    public override void Reset()
    {
        _left.Reset();
        _right.Reset();
    }
}

/// <summary>A mono block processor seen as an effect.</summary>
internal sealed class ProcessorEffect<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly IBlockProcessor<T> _processor;
    private readonly int _latency;

    public ProcessorEffect(Rational sampleRate, IBlockProcessor<T> processor)
        : base(sampleRate, 1, 1)
    {
        ArgumentNullException.ThrowIfNull(processor);
        processor.Reset();
        if (processor.OutputCount(1) != 1 || processor.OutputCount(4097) != 4097)
        {
            throw new ArgumentException("Only processors with one output sample per input sample fit into a chain.", nameof(processor));
        }

        (_processor, _latency) = (processor, processor.FlushCount);
    }

    public override int Latency => _latency;

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames) => _processor.Process(input, output);

    public override void Reset() => _processor.Reset();
}

/// <summary>Building effect graphs.</summary>
public static class Effects
{
    /// <summary>The branches on the same input, added.</summary>
    public static EffectParallel<T> Parallel<T>(params ReadOnlySpan<AudioEffect<T>> branches)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        if (branches.IsEmpty)
        {
            throw new ArgumentException("At least one branch is needed.", nameof(branches));
        }

        var gains = new Rational[branches.Length];
        gains.AsSpan().Fill(Rational.One);
        return new([.. branches], gains, branches[0]);
    }

    /// <summary>One mono effect for each channel of a stereo signal.</summary>
    public static AudioEffect<T> Stereo<T>(AudioEffect<T> left, AudioEffect<T> right)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new StereoPair<T>(left, right);
    }

    /// <summary>A mono processor with one output per input (for example <see cref="SignalProcessing.BiquadCascade{T}"/>) as an effect.</summary>
    public static AudioEffect<T> From<T>(Rational sampleRate, IBlockProcessor<T> processor)
        where T : unmanaged, IBinaryFloatingPointIeee754<T> => new ProcessorEffect<T>(sampleRate, processor);

    internal static int Sum0<TItem>(this TItem[] items, Func<TItem, int> value)
    {
        int sum = 0;
        foreach (var item in items)
        {
            sum = checked(sum + value(item));
        }

        return sum;
    }
}
