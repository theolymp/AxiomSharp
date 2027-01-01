using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Audio;

/// <summary>
/// The gain reduction of a running processor in dB, 0 or positive, without the make-up gain. The values are published once per
/// processed block and can be read from another thread than the one that processes.
/// </summary>
public interface IGainReduction
{
    /// <summary>The reduction applied to the last frame of the last block.</summary>
    double GainReduction { get; }

    /// <summary>The largest reduction since the last call of this method (or since a reset); the call starts a new interval.</summary>
    double ReadMaxGainReduction();
}

internal struct GainReductionValues
{
    private double _current;
    private double _max;

    public double Current => Volatile.Read(ref _current);

    public void Publish(double current, double largest)
    {
        Volatile.Write(ref _current, current);
        for (double seen = Volatile.Read(ref _max); largest > seen;)
        {
            double found = Interlocked.CompareExchange(ref _max, largest, seen);
            if (found == seen)
            {
                break;
            }

            seen = found;
        }
    }

    public double TakeMax() => Interlocked.Exchange(ref _max, 0);

    public void Clear()
    {
        Volatile.Write(ref _current, 0);
        Interlocked.Exchange(ref _max, 0);
    }
}

/// <summary>
/// A <see cref="DynamicsCurve"/> (compressor, limiter, expander, gate) applied while running, mono or stereo. Envelope and gain
/// are those of <see cref="DynamicsCurve.Apply(ReadOnlySpan{double}, double, double, double)"/>; linked stereo uses the larger
/// magnitude of both channels, so the image does not move.
/// </summary>
public sealed class DynamicsProcessor<T> : AudioEffect<T>, IGainReduction
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly Func<double, double> _gain;
    private readonly double _up;
    private readonly double _down;
    private readonly bool _linked;
    private readonly double[] _envelope = new double[2];
    private readonly double _makeup;
    private double _current;
    private double _reduction;

    /// <summary>The same with the times given with their unit, such as <c>250.Milliseconds()</c>.</summary>
    public DynamicsProcessor(SamplingRate sampleRate, DynamicsCurve curve, DurationValue attack, DurationValue release, int channels = 1,
        bool linked = true)
        : this(sampleRate.Hertz, curve, attack.Seconds, release.Seconds, channels, linked)
    {
    }

    /// <summary>A processor with attack and release times in seconds.</summary>
    public DynamicsProcessor(Rational sampleRate, DynamicsCurve curve, Rational attack, Rational release, int channels = 1, bool linked = true)
        : base(sampleRate, CheckChannels(channels), channels)
    {
        ArgumentNullException.ThrowIfNull(curve);
        _gain = curve.GainFunction();
        _up = Alpha(attack, sampleRate);
        _down = Alpha(release, sampleRate);
        _linked = linked;
        _makeup = curve.MakeupGain.ToDouble();
        Curve = curve;
    }

    /// <summary>The static curve.</summary>
    public DynamicsCurve Curve { get; }

    /// <inheritdoc/>
    public double GainReduction => _meter.Current;

    /// <inheritdoc/>
    public double ReadMaxGainReduction() => _meter.TakeMax();

    private GainReductionValues _meter;

    internal static double Alpha(Rational seconds, Rational sampleRate) => seconds.IsNegative
        ? throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "A time must not be negative.")
        : seconds.IsZero ? 0 : Math.Exp(-1 / (seconds.ToDouble() * sampleRate.ToDouble()));

    internal static int CheckChannels(int channels) => channels is 1 or 2
        ? channels
        : throw new ArgumentOutOfRangeException(nameof(channels), channels, "1 or 2 channels.");

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        int channels = InputChannels;
        double largest = 0;
        for (int n = 0; n < frames; n++)
        {
            double x0 = Finite(input[n * channels]);
            double x1 = channels == 2 ? Finite(input[(n * 2) + 1]) : 0;
            if (channels == 2 && _linked)
            {
                double g = Step(0, Math.Max(Math.Abs(x0), Math.Abs(x1)));
                _current = _reduction;
                largest = Math.Max(largest, _current);
                output[2 * n] = T.CreateTruncating(g * x0);
                output[(2 * n) + 1] = T.CreateTruncating(g * x1);
                continue;
            }

            output[n * channels] = T.CreateTruncating(Step(0, Math.Abs(x0)) * x0);
            _current = _reduction;
            if (channels == 2)
            {
                output[(2 * n) + 1] = T.CreateTruncating(Step(1, Math.Abs(x1)) * x1);
                _current = Math.Max(_current, _reduction);
            }

            largest = Math.Max(largest, _current);
        }

        if (frames > 0)
        {
            _meter.Publish(_current, largest);
        }
    }

    private static double Finite(T value)
    {
        double x = double.CreateTruncating(value);
        return double.IsFinite(x) ? x : 0;
    }

    private double Step(int channel, double magnitude)
    {
        double alpha = magnitude > _envelope[channel] ? _up : _down;
        double e = (alpha * _envelope[channel]) + ((1 - alpha) * magnitude);
        _envelope[channel] = e >= 1e-30 ? e : 0;
        if (e < 1e-30)
        {
            _reduction = 0;
            return 0;
        }

        double decibels = _gain(20 * Math.Log10(e));
        _reduction = Math.Max(0, _makeup - decibels);
        return Math.Pow(10, decibels / 20);
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        Array.Clear(_envelope);
        _meter.Clear();
    }
}

/// <summary>
/// A limiter that reads ahead: no output sample exceeds the ceiling $c = 10^{dB/20}$ (up to rounding). The needed gain
/// $\min(1, c/|x|)$ is held as the minimum over $L+1$ frames, released with a time constant and averaged over $L$ frames; every
/// one of the averaged values includes the sample that leaves, delayed by $L$ (the latency). Stereo is linked.
/// </summary>
public sealed class LookAheadLimiter<T> : AudioEffect<T>, IGainReduction
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly int _ahead;
    private readonly double _ceiling;
    private readonly double _release;
    private readonly double[] _delay;
    private readonly double[] _average;
    private readonly double[] _queue;
    private readonly long[] _queueAt;
    private int _first;
    private int _count;
    private int _at;
    private int _averageAt;
    private long _time;
    private double _held = 1;
    private double _sum;

    /// <summary>The same with the times given with their unit, such as <c>250.Milliseconds()</c>.</summary>
    public LookAheadLimiter(SamplingRate sampleRate, Rational ceilingDb, DurationValue lookAhead, DurationValue release, int channels = 1)
        : this(sampleRate.Hertz, ceilingDb, lookAhead.Seconds, release.Seconds, channels)
    {
    }

    /// <summary>A limiter with the ceiling in dB relative to full scale and times in seconds.</summary>
    public LookAheadLimiter(Rational sampleRate, Rational ceilingDb, Rational lookAhead, Rational release, int channels = 1)
        : base(sampleRate, DynamicsProcessor<T>.CheckChannels(channels), channels)
    {
        _ahead = Math.Max(1, Frames(lookAhead));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(_ahead, 1 << 20, nameof(lookAhead));
        CeilingDb = Checks.In(ceilingDb, -200, 60, nameof(ceilingDb));
        _ceiling = Math.Pow(10, ceilingDb.ToDouble() / 20);
        _release = DynamicsProcessor<T>.Alpha(release, sampleRate);
        _delay = new double[_ahead * channels];
        _average = new double[_ahead];
        _queue = new double[_ahead + 1];
        _queueAt = new long[_ahead + 1];
        Reset();
    }

    /// <summary>The ceiling in dB.</summary>
    public Rational CeilingDb { get; }

    /// <inheritdoc/>
    public double GainReduction => _meter.Current;

    /// <inheritdoc/>
    public double ReadMaxGainReduction() => _meter.TakeMax();

    private GainReductionValues _meter;

    /// <inheritdoc/>
    public override int Latency => _ahead;

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        int channels = InputChannels;
        double current = 1, smallest = 1;
        for (int n = 0; n < frames; n++)
        {
            double peak = 0;
            for (int c = 0; c < channels; c++)
            {
                double x = double.CreateTruncating(input[(n * channels) + c]);
                peak = Math.Max(peak, double.IsFinite(x) ? Math.Abs(x) : 0);
            }

            double gain = Gain(peak > _ceiling ? _ceiling / peak : 1);
            current = Math.Min(gain, 1);
            smallest = Math.Min(smallest, current);
            for (int c = 0; c < channels; c++)
            {
                double x = double.CreateTruncating(input[(n * channels) + c]);
                int slot = (_at * channels) + c;
                double old = _delay[slot];
                _delay[slot] = double.IsFinite(x) ? x : 0;
                output[(n * channels) + c] = T.CreateTruncating(Math.Clamp(gain * old, -_ceiling, _ceiling));
            }

            _at = _at + 1 == _ahead ? 0 : _at + 1;
        }

        if (frames > 0)
        {
            _meter.Publish(Math.Max(0, -20 * Math.Log10(current)), Math.Max(0, -20 * Math.Log10(smallest)));
        }
    }

    private double Gain(double needed)
    {
        // sliding minimum over the last _ahead + 1 values: increasing values in a ring
        int size = _queue.Length;
        if (_count > 0 && _queueAt[_first] <= _time - size)
        {
            _first = (_first + 1) % size;
            _count--;
        }

        while (_count > 0 && _queue[(_first + _count - 1) % size] >= needed)
        {
            _count--;
        }

        _queue[(_first + _count) % size] = needed;
        _queueAt[(_first + _count) % size] = _time++;
        _count++;
        double low = _queue[_first];
        _held = low < _held ? low : (_release * _held) + ((1 - _release) * low);

        _sum += _held - _average[_averageAt];
        _average[_averageAt] = _held;
        if (++_averageAt == _ahead)
        {
            // summed afresh once per round against drift
            _averageAt = 0;
            _sum = 0;
            foreach (var v in _average)
            {
                _sum += v;
            }
        }

        return _sum / _ahead;
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        Array.Clear(_delay);
        _average.AsSpan().Fill(1);
        _sum = _ahead;
        (_first, _count, _at, _averageAt, _time, _held) = (0, 0, 0, 0, 0, 1);
        _meter.Clear();
    }
}
