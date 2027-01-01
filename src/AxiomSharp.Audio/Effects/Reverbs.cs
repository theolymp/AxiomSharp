using System.Runtime.CompilerServices;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Audio;

/// <summary>
/// A feedback delay network (wet signal only; combine with <see cref="AudioEffect{T}.Mix"/>): $N$ delay lines of $d_i$ samples,
/// each with the gain $g_i = 10^{-3 d_i/(f_s T_{60})}$, coupled by the Householder matrix $U = I - \tfrac2N J$; the output is the
/// mean of the lines.
/// </summary>
/// <remarks>
/// A round trip through line $i$ lowers the level by exactly $60\,d_i/(f_s T_{60})$ dB, so every path loses 60 dB in $T_{60}$.
/// $U$ is orthogonal, hence the loop matrix has norm $\max g_i \lt 1$: stable for every $T_{60} \gt 0$. All frequencies decay
/// alike (no damping filters). With its few, long lines the echoes stay sparse for a long time; for listening use
/// <see cref="RoomReverb{T}"/>.
/// </remarks>
public sealed class FdnReverb<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private static readonly int[] Defaults = [1423, 1867, 2131, 2473, 2789, 3181, 3559, 3907];
    private readonly DelayLine[] _lines;
    private readonly int[] _delays;
    private readonly Ramp[] _gains;
    private readonly double[] _v;
    private Rational _t60;

    /// <summary>The same with the times given with their unit, such as <c>250.Milliseconds()</c>.</summary>
    public FdnReverb(SamplingRate sampleRate, DurationValue seconds, ReadOnlySpan<int> delays = default)
        : this(sampleRate.Hertz, seconds.Seconds, delays)
    {
    }

    /// <summary>A reverberator with decay time <paramref name="seconds"/>; default delays are 8 primes scaled to the rate.</summary>
    [OverloadResolutionPriority(1)]   // plain numbers and default mean this one
    public FdnReverb(Rational sampleRate, Rational seconds, ReadOnlySpan<int> delays = default)
        : base(sampleRate, 1, 1)
    {
        _delays = delays.IsEmpty
            ? [.. Defaults.Select(d => Math.Max(1, (int)Rational.Floor(d * sampleRate / 48000).Numerator))]
            : delays.ToArray();
        if (_delays.Length is < 2 or > 64 || _delays.Any(d => d is < 1 or > 1 << 22))
        {
            throw new ArgumentException("2 to 64 delays between 1 and 2^22 samples are needed.", nameof(delays));
        }

        _lines = [.. _delays.Select(d => new DelayLine(d))];
        _gains = new Ramp[_delays.Length];
        _v = new double[_delays.Length];
        _t60 = seconds;
        for (int i = 0; i < _delays.Length; i++)
        {
            _gains[i] = new Ramp(Value(i, seconds));
        }
    }

    /// <summary>The delay lengths in samples.</summary>
    public IReadOnlyList<int> Delays => _delays;

    /// <summary>The time in seconds in which the reverberation falls by 60 dB.</summary>
    public Rational DecayTime
    {
        get => _t60;
        set
        {
            for (int i = 0; i < _delays.Length; i++)
            {
                _gains[i].Set(Value(i, value), RampFrames);
            }

            _t60 = value;
        }
    }

    /// <summary>The exact gain $10^{-3 d_i/(f_s T_{60})}$ of line <paramref name="line"/>.</summary>
    public Expression LineGain(int line) =>
        Expression.Pow(Expression.Constant(new Rational(10)), Expression.Constant(Exponent(line, _t60))).Simplify();

    /// <inheritdoc/>
    public override int Tail => checked((int)Rational.Ceiling(_t60 * SampleRate).Numerator);

    private Rational Exponent(int line, Rational seconds) => -3 * _delays[line] / (SampleRate * seconds);

    private double Value(int line, Rational seconds)
    {
        if (!seconds.IsPositive || seconds > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "The decay time lies between 0 and 1000 s.");
        }

        double g = Math.Pow(10, Exponent(line, seconds).ToDouble());
        return g < 1 - 1e-12 ? g : throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "The loop gain is not below 1 in double.");
    }

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        int lines = _lines.Length;
        for (int n = 0; n < frames; n++)
        {
            double x = double.CreateTruncating(input[n]);
            double outSum = 0, loopSum = 0;
            for (int i = 0; i < lines; i++)
            {
                double v = _lines[i].Read(_delays[i]);
                outSum += v;
                _v[i] = v * _gains[i].Next();
                loopSum += _v[i];
            }

            double shift = 2 * loopSum / lines;
            for (int i = 0; i < lines; i++)
            {
                _lines[i].Write(x + _v[i] - shift);
            }

            output[n] = T.CreateTruncating(outSum / lines);
        }
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        for (int i = 0; i < _lines.Length; i++)
        {
            _lines[i].Clear();
            _gains[i].Finish();
        }
    }
}

/// <summary>
/// Convolution with an impulse response by uniformly partitioned FFT (<see cref="FftConvolver{T}"/>), wet signal only. The
/// latency is one partition; the result equals direct convolution up to rounding.
/// </summary>
public sealed class ConvolutionReverb<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    /// <summary>The longest impulse response.</summary>
    public const int MaxLength = FftConvolver<T>.MaxLength;

    private readonly FftConvolver<T> _convolver;

    /// <summary>Convolution with sampled values.</summary>
    public ConvolutionReverb(Rational sampleRate, ReadOnlySpan<T> impulseResponse, int partition = 256)
        : base(sampleRate, 1, 1) => _convolver = new(impulseResponse, partition);

    /// <summary>Convolution with an exact sequence (rounded to the sample type).</summary>
    public static ConvolutionReverb<T> Of(Rational sampleRate, Sequence impulseResponse, int partition = 256) =>
        new(sampleRate, FftConvolver<T>.Round(impulseResponse), partition);

    /// <inheritdoc/>
    public override int Latency => _convolver.Partition;

    /// <inheritdoc/>
    public override int Tail => _convolver.Length - 1;

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        for (int n = 0; n < frames; n++)
        {
            output[n] = T.CreateTruncating(_convolver.Push(double.CreateTruncating(input[n])));
        }
    }

    /// <inheritdoc/>
    public override void Reset() => _convolver.Reset();
}
