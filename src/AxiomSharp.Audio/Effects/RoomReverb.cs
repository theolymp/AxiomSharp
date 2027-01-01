using System.Runtime.CompilerServices;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Audio;

/// <summary>
/// A room reverberator for listening: one input channel, two output channels, wet signal only (combine with
/// <see cref="AudioEffect{T}.Mix"/>, which adds the dry signal to both sides). The input passes a pre-delay and four Schroeder
/// all-pass filters in series, then feeds eight delay lines coupled by the Householder matrix $U = I - \tfrac2N J$, each with a
/// one-pole low-pass in the loop.
/// </summary>
/// <remarks>
/// <para>
/// All-pass $k$ is $(-c + z^{-a_k})/(1 - c z^{-a_k})$ with $c = 3/5$: magnitude 1 at every frequency (the energy of its impulse
/// response is 1), but the echoes are multiplied. The lines get the input with the signs $++++----$; the left output is the sum
/// of the lines with the signs $+-+-+-+-$, the right one with $++--++--$. The two sign patterns are orthogonal, so the channels
/// are nearly uncorrelated and their mean does not cancel.
/// </para>
/// <para>
/// <b>Damping.</b> Line $i$ of $d_i$ samples has the filter $H_i(z) = g_i (1-p_i)/(1 - p_i z^{-1})$. Its gain is $g_i$ at 0 Hz
/// ($z = 1$) and $g_i (1-p_i)/(1+p_i)$ at $f_s/2$ ($z = -1$). A signal passes the line $f_s/d_i$ times a second, so it falls by
/// 60 dB in $T$ seconds if the gain per pass is $10^{-3 d_i/(f_s T)}$. With the decay time $T$ at 0 Hz and $T_h$ at $f_s/2$
/// this asks for $g_i = 10^{-3 d_i/(f_s T)}$ and $g_{h,i} = 10^{-3 d_i/(f_s T_h)}$, hence
/// $(1-p_i)/(1+p_i) = g_{h,i}/g_i$, that is $p_i = (1 - g_{h,i}/g_i)/(1 + g_{h,i}/g_i)$. $T_h = T$ gives $p_i = 0$. The decay
/// time is exactly $T$ at 0 Hz and $T_h$ at $f_s/2$; in between it falls with the frequency. Nothing is claimed for $T_h$ at any
/// lower frequency, and for short $T$ the fall starts at low frequencies.
/// </para>
/// <para>
/// <b>Stability.</b> $|H_i| \le g_i \lt 1$ and $U$ is orthogonal. While parameters ramp, $g_i(1-p_i)$ and $p_i$ move linearly,
/// so the gain at 0 Hz stays a weighted mean of the two end values, and the gain at $f_s/2$ is not larger.
/// </para>
/// <para>
/// <b>Level.</b> Rule: each output is the signed sum of the lines times $s = 5/36$, chosen so that each channel's impulse
/// response has the energy of that of <see cref="FdnReverb{T}"/> with the same decay time (for $T_h = T$; damping lowers it).
/// The factor is calibrated at $T = 1.6$ s and 48 kHz, not derived: a model with evenly spread energy does not hold for
/// <see cref="FdnReverb{T}"/>, whose input and output vectors are parallel. The energies agree within 1 dB for $T$ from 1 to
/// 10 s at 44.1, 48 and 96 kHz; for short times this one is quieter (about 1.1 dB at 0.5 s, 12 dB at 0.1 s).
/// </para>
/// </remarks>
public sealed class RoomReverb<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private const int Count = 8;
    private const int MaxRate = 1 << 22;
    private static readonly int[] AllPassDefaults = [229, 173, 613, 449];
    private static readonly int[] LineDefaults = [601, 811, 1009, 1201, 1409, 1613, 1811, 1999];
    private const double OutputGain = 5.0 / 36;

    private readonly int[] _delays;
    private readonly int[] _allPassDelays;
    private readonly DelayLine[] _lines;
    private readonly SchroederAllPass[] _allPasses;
    private readonly DelayLine _pre;
    private readonly Ramp[] _b = new Ramp[Count];
    private readonly Ramp[] _p = new Ramp[Count];
    private readonly double[] _state = new double[Count];
    private readonly double[] _v = new double[Count];
    private Ramp _preFrames;
    private Rational _t;
    private Rational _th;
    private Rational _preDelay;

    /// <summary>The same with the times given with their unit, such as <c>250.Milliseconds()</c>.</summary>
    public RoomReverb(SamplingRate sampleRate, DurationValue seconds, DurationValue? highSeconds = null, DurationValue? preDelay = null)
        : this(sampleRate.Hertz, seconds.Seconds, highSeconds?.Seconds, preDelay?.Seconds)
    {
    }

    /// <summary>
    /// A reverberator with decay time <paramref name="seconds"/> at 0 Hz and <paramref name="highSeconds"/> at half the sample
    /// rate.
    /// </summary>
    /// <param name="sampleRate">Frames per second, at most $2^{22}$; the delays are those of 48 kHz scaled to it.</param>
    /// <param name="seconds">The decay time $T$ (60 dB) at 0 Hz, above 0 and at most 1000 s.</param>
    /// <param name="highSeconds">The decay time $T_h$ at $f_s/2$, above 0 and at most <paramref name="seconds"/>; default $T/3$.</param>
    /// <param name="preDelay">The time before the reverberation starts, 0 to 1 s, rounded to whole frames; default 0.01 s.</param>
    [OverloadResolutionPriority(1)]   // plain numbers and default mean this one
    public RoomReverb(Rational sampleRate, Rational seconds, Rational? highSeconds = null, Rational? preDelay = null)
        : base(sampleRate, 1, 2)
    {
        if (sampleRate > MaxRate)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate is at most 2^22.");
        }

        _delays = Scale(LineDefaults, sampleRate);
        _allPassDelays = Scale(AllPassDefaults, sampleRate);
        _lines = [.. _delays.Select(d => new DelayLine(d))];
        _allPasses = [.. _allPassDelays.Select(d => new SchroederAllPass(d, 0.6))];
        _pre = new DelayLine(Frames(1) + 1);
        var th = highSeconds ?? (seconds / 3);
        var (b, p) = Coefficients(seconds, th);
        for (int i = 0; i < Count; i++)
        {
            (_b[i], _p[i]) = (new Ramp(b[i]), new Ramp(p[i]));
        }

        (_t, _th) = (seconds, th);
        _preDelay = preDelay ?? new Rational(1, 100);
        _preFrames = new Ramp(PreFrames(_preDelay));
    }

    /// <summary>The lengths of the eight delay lines in samples.</summary>
    public IReadOnlyList<int> Delays => _delays;

    /// <summary>The lengths of the four all-pass filters in samples.</summary>
    public IReadOnlyList<int> AllPassDelays => _allPassDelays;

    /// <summary>
    /// The time in seconds in which the reverberation at 0 Hz falls by 60 dB. A change keeps the ratio
    /// <see cref="HighDecayTime"/> / <see cref="DecayTime"/>.
    /// </summary>
    public Rational DecayTime
    {
        get => _t;
        set => Apply(value, _th * value / _t);
    }

    /// <summary>The decay time in seconds at half the sample rate, at most <see cref="DecayTime"/>.</summary>
    public Rational HighDecayTime
    {
        get => _th;
        set => Apply(_t, value);
    }

    /// <summary>The time before the reverberation starts, 0 to 1 s, rounded to whole frames.</summary>
    public Rational PreDelay
    {
        get => _preDelay;
        set
        {
            _preFrames.Set(PreFrames(value), RampFrames);
            _preDelay = value;
        }
    }

    /// <summary>
    /// An estimate: pre-delay, decay time and the time in which the longest all-pass has fallen by 60 dB.
    /// </summary>
    public override int Tail => checked(
        PreFrames(_preDelay) + (int)Rational.Ceiling(_t * SampleRate).Numerator
        + (DelayLine.Periods(new Rational(3, 5)) * _allPassDelays.Max()));

    /// <summary>The exact gain $10^{-3 d_i/(f_s T)}$ of line <paramref name="line"/> at 0 Hz.</summary>
    public Expression LineGain(int line) => Gain(line, _t);

    /// <summary>The exact gain $10^{-3 d_i/(f_s T_h)}$ of line <paramref name="line"/> at half the sample rate.</summary>
    public Expression HighLineGain(int line) => Gain(line, _th);

    /// <summary>The exact pole $p_i = (g_i - g_{h,i})/(g_i + g_{h,i})$ of the low-pass of line <paramref name="line"/>.</summary>
    public Expression LinePole(int line)
    {
        var (low, high) = (LineGain(line), HighLineGain(line));
        return ((low - high) / (low + high)).Simplify();
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        for (int i = 0; i < Count; i++)
        {
            _lines[i].Clear();
            _state[i] = 0;
            _b[i].Finish();
            _p[i].Finish();
        }

        foreach (var allPass in _allPasses)
        {
            allPass.Clear();
        }

        _pre.Clear();
        _preFrames.Finish();
    }

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        for (int n = 0; n < frames; n++)
        {
            _pre.Write(double.CreateTruncating(input[n]));
            double x = _pre.Read(_preFrames.Next() + 1);
            foreach (var allPass in _allPasses)
            {
                x = allPass.Next(x);
            }

            double left = 0, right = 0, sum = 0;
            for (int i = 0; i < Count; i++)
            {
                double y = (_b[i].Next() * _lines[i].Read(_delays[i])) + (_p[i].Next() * _state[i]);

                // the filter state must not decay into denormals
                _state[i] = Math.Abs(y) >= 1e-30 ? y : 0;
                _v[i] = _state[i];
                sum += _v[i];
                left += (i & 1) == 0 ? _v[i] : -_v[i];
                right += (i & 2) == 0 ? _v[i] : -_v[i];
            }

            double shift = 2 * sum / Count;
            for (int i = 0; i < Count; i++)
            {
                _lines[i].Write((i < 4 ? x : -x) + _v[i] - shift);
            }

            output[2 * n] = T.CreateTruncating(OutputGain * left);
            output[(2 * n) + 1] = T.CreateTruncating(OutputGain * right);
        }
    }

    private static int[] Scale(int[] at48000, Rational sampleRate) =>
        [.. at48000.Select(d => Math.Max(1, (int)Rational.Floor(d * sampleRate / 48000).Numerator))];

    private int PreFrames(Rational seconds) => Frames(Checks.In(seconds, 0, 1, nameof(PreDelay)));

    private Expression Gain(int line, Rational seconds) =>
        Expression.Pow(Expression.Constant(new Rational(10)), Expression.Constant(Exponent(line, seconds))).Simplify();

    private Rational Exponent(int line, Rational seconds) => -3 * _delays[line] / (SampleRate * seconds);

    // the loop filter of each line in double: b = g (1 - p) and p; throws before anything changes
    private (double[] B, double[] P) Coefficients(Rational seconds, Rational high)
    {
        if (!seconds.IsPositive || seconds > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "The decay time lies between 0 and 1000 s.");
        }

        if (!high.IsPositive || high > seconds)
        {
            throw new ArgumentOutOfRangeException(nameof(high), high, "The high decay time lies above 0 and at most at the decay time.");
        }

        var (b, p) = (new double[Count], new double[Count]);
        for (int i = 0; i < Count; i++)
        {
            double g = Math.Pow(10, Exponent(i, seconds).ToDouble());
            double ratio = Math.Pow(10, (Exponent(i, high) - Exponent(i, seconds)).ToDouble());
            p[i] = (1 - ratio) / (1 + ratio);
            b[i] = g * (1 - p[i]);
            if (!(g < 1 - 1e-12))
            {
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "The loop gain is not below 1 in double.");
            }

            if (!(p[i] < 1 - 1e-9))
            {
                throw new ArgumentOutOfRangeException(nameof(high), high, "The high decay time is too short for double.");
            }
        }

        return (b, p);
    }

    private void Apply(Rational seconds, Rational high)
    {
        var (b, p) = Coefficients(seconds, high);
        for (int i = 0; i < Count; i++)
        {
            _b[i].Set(b[i], RampFrames);
            _p[i].Set(p[i], RampFrames);
        }

        (_t, _th) = (seconds, high);
    }
}

/// <summary>The all-pass $(-c + z^{-a})/(1 - c z^{-a})$: $w = x + c d$, $y = d - c w$ with $d = w[n-a]$.</summary>
internal sealed class SchroederAllPass(int delay, double gain)
{
    private readonly DelayLine _line = new(delay);

    public double Next(double x)
    {
        double d = _line.Read(delay);
        double w = x + (gain * d);
        _line.Write(w);
        return d - (gain * w);
    }

    public void Clear() => _line.Clear();
}
