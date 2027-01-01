using System.Runtime.CompilerServices;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Audio;

/// <summary>A ring of past samples read at whole or fractional delays.</summary>
internal sealed class DelayLine(int maxDelay)
{
    private readonly double[] _data = new double[maxDelay + 2];
    private int _next;

    /// <summary>The sample written <paramref name="delay"/> samples before the next write, linearly interpolated; delay at least 1.</summary>
    public double Read(double delay)
    {
        int whole = (int)delay;
        double f = delay - whole;
        int i = _next - whole;
        i += i < 0 ? _data.Length : 0;
        double a = _data[i];
        if (f == 0)
        {
            return a;
        }

        double b = _data[i == 0 ? _data.Length - 1 : i - 1];
        return a + (f * (b - a));
    }

    public void Write(double value)
    {
        // denormals and non-finite values must not stay in a loop
        _data[_next] = Math.Abs(value) is >= 1e-30 and <= double.MaxValue ? value : 0;
        _next = _next + 1 == _data.Length ? 0 : _next + 1;
    }

    public void Clear()
    {
        Array.Clear(_data);
        _next = 0;
    }

    /// <summary>Echo periods until a loop of gain <paramref name="feedback"/> has decayed by 60 dB.</summary>
    public static int Periods(Rational feedback)
    {
        // an estimate of the tail, not an exact result
        double ratio = Math.Abs(feedback.ToDouble());
        return ratio == 0 ? 0 : (int)Math.Ceiling(Math.Log(1e-3) / Math.Log(ratio));
    }
}

/// <summary>
/// An echo with feedback $g$ and wet amount $m$: $w[n] = x[n] + g\,v[n]$, $y[n] = (1-m)x[n] + m\,v[n]$, where $v$ is $w$ delayed by
/// $d = D + f$ samples with linear interpolation, $v = (1-f)\,w[n-D] + f\,w[n-D-1]$. Stable for $|g| \lt 1$ because the
/// interpolator has magnitude at most 1. The tail is the time until the echoes have fallen by 60 dB.
/// </summary>
public sealed class DelayEffect<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly DelayLine _line;
    private readonly Rational _maxSamples;
    private Ramp _delay;
    private Ramp _feedback;
    private Ramp _mix;
    private Rational _samples;
    private Rational _g;
    private Rational _m;

    /// <summary>The same with the times given with their unit, such as <c>250.Milliseconds()</c>.</summary>
    public DelayEffect(SamplingRate sampleRate, DurationValue seconds, Rational feedback = default, Rational? mix = null,
        DurationValue? maxSeconds = null)
        : this(sampleRate.Hertz, seconds.Seconds, feedback, mix, maxSeconds?.Seconds)
    {
    }

    /// <summary>A delay of <paramref name="seconds"/> (at least one sample) that can later grow up to <paramref name="maxSeconds"/>.</summary>
    [OverloadResolutionPriority(1)]   // plain numbers and default mean this one
    public DelayEffect(Rational sampleRate, Rational seconds, Rational feedback = default, Rational? mix = null, Rational? maxSeconds = null)
        : base(sampleRate, 1, 1)
    {
        _samples = seconds * sampleRate;
        _maxSamples = maxSeconds is { } max && max > seconds ? max * sampleRate : _samples;
        Checks.In(_samples, 1, 1 << 26, nameof(seconds));
        Checks.In(_maxSamples, 1, 1 << 26, nameof(maxSeconds));
        _g = Checks.Inside(feedback, nameof(feedback));
        _m = Checks.In(mix ?? new Rational(1, 2), 0, 1, nameof(mix));
        _line = new DelayLine((int)Rational.Ceiling(_maxSamples).Numerator);
        _delay = new Ramp(_samples.ToDouble());
        _feedback = new Ramp(_g.ToDouble());
        _mix = new Ramp(_m.ToDouble());
    }

    /// <summary>The delay in samples; a change glides (with the pitch shift that this causes).</summary>
    public Rational DelaySamples
    {
        get => _samples;
        set
        {
            _delay.Set(Checks.In(value, 1, _maxSamples, nameof(value)).ToDouble(), RampFrames);
            _samples = value;
        }
    }

    /// <summary>The loop gain.</summary>
    public Rational Feedback
    {
        get => _g;
        set
        {
            _feedback.Set(Checks.Inside(value, nameof(value)).ToDouble(), RampFrames);
            _g = value;
        }
    }

    /// <summary>The wet amount.</summary>
    public Rational WetMix
    {
        get => _m;
        set
        {
            _mix.Set(Checks.In(value, 0, 1, nameof(value)).ToDouble(), RampFrames);
            _m = value;
        }
    }

    /// <inheritdoc/>
    public override int Tail => checked((int)Rational.Ceiling(_samples).Numerator * (1 + DelayLine.Periods(_g)));

    /// <summary>
    /// $H(z) = (1-m) + m\,I(z)/(1 - g\,I(z))$ with $I(z) = z^{-D}((1-f) + f z^{-1})$, exact.
    /// </summary>
    /// <exception cref="ArgumentException">The order exceeds <see cref="DigitalFilter.MaxOrder"/>.</exception>
    public DigitalFilter TransferFunction()
    {
        var (whole, f) = Split();
        if (whole + 1 > DigitalFilter.MaxOrder)
        {
            throw new ArgumentException($"The delay is too long for a filter of order at most {DigitalFilter.MaxOrder}; use ImpulseResponse.");
        }

        var i = new Rational[whole + (f.IsZero ? 1 : 2)];
        i[whole] = 1 - f;
        if (!f.IsZero)
        {
            i[whole + 1] = f;
        }

        var den = i.Select((c, k) => (k == 0 ? 1 : 0) - (_g * c)).ToArray();
        var num = i.Select((c, k) => ((1 - _m) * den[k]) + (_m * c)).ToArray();
        return new DigitalFilter(Polynomial.Of(num), Polynomial.Of(den));
    }

    /// <summary>The exact response to a unit impulse for the current settings.</summary>
    public Sequence ImpulseResponse(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 1 << 16);
        var (whole, f) = Split();
        var w = new Rational[count];
        var y = new Rational[count];
        for (int n = 0; n < count; n++)
        {
            var x = n == 0 ? Rational.One : Rational.Zero;
            var v = ((1 - f) * At(n - whole)) + (f * At(n - whole - 1));
            w[n] = x + (_g * v);
            y[n] = ((1 - _m) * x) + (_m * v);
        }

        return Sequence.Of(y);

        Rational At(int k) => k >= 0 ? w[k] : Rational.Zero;
    }

    private (int Whole, Rational Fraction) Split()
    {
        var whole = Rational.Floor(_samples);
        return ((int)whole.Numerator, _samples - whole);
    }

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        for (int n = 0; n < frames; n++)
        {
            double x = double.CreateTruncating(input[n]);
            double v = _line.Read(_delay.Next());
            _line.Write(x + (_feedback.Next() * v));
            double m = _mix.Next();
            output[n] = T.CreateTruncating(((1 - m) * x) + (m * v));
        }
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        _line.Clear();
        _delay.Finish();
        _feedback.Finish();
        _mix.Finish();
    }
}

/// <summary>
/// A stereo echo that changes sides: the mean of the two inputs enters the left delay, its output feeds the right one and back,
/// each step times $g$. A single impulse is heard left after $D$, right after $2D$ with gain $g$, left after $3D$ with $g^2$.
/// </summary>
public sealed class PingPongDelay<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly DelayLine _left;
    private readonly DelayLine _right;
    private readonly double _delay;
    private Ramp _feedback;
    private Ramp _mix;
    private Rational _g;
    private Rational _m;

    /// <summary>The same with the times given with their unit, such as <c>250.Milliseconds()</c>.</summary>
    public PingPongDelay(SamplingRate sampleRate, DurationValue seconds, Rational feedback = default, Rational? mix = null)
        : this(sampleRate.Hertz, seconds.Seconds, feedback, mix)
    {
    }

    /// <summary>A ping-pong echo with the delay <paramref name="seconds"/> per side.</summary>
    [OverloadResolutionPriority(1)]   // plain numbers and default mean this one
    public PingPongDelay(Rational sampleRate, Rational seconds, Rational feedback = default, Rational? mix = null)
        : base(sampleRate, 2, 2)
    {
        DelaySamples = Checks.In(seconds * sampleRate, 1, 1 << 26, nameof(seconds));
        _g = Checks.Inside(feedback, nameof(feedback));
        _m = Checks.In(mix ?? new Rational(1, 2), 0, 1, nameof(mix));
        int max = (int)Rational.Ceiling(DelaySamples).Numerator;
        (_left, _right) = (new DelayLine(max), new DelayLine(max));
        _delay = DelaySamples.ToDouble();
        _feedback = new Ramp(_g.ToDouble());
        _mix = new Ramp(_m.ToDouble());
    }

    /// <summary>The delay per side in samples.</summary>
    public Rational DelaySamples { get; }

    /// <summary>The gain from one echo to the next.</summary>
    public Rational Feedback
    {
        get => _g;
        set
        {
            _feedback.Set(Checks.Inside(value, nameof(value)).ToDouble(), RampFrames);
            _g = value;
        }
    }

    /// <summary>The wet amount.</summary>
    public Rational WetMix
    {
        get => _m;
        set
        {
            _mix.Set(Checks.In(value, 0, 1, nameof(value)).ToDouble(), RampFrames);
            _m = value;
        }
    }

    /// <inheritdoc/>
    public override int Tail => checked((int)Rational.Ceiling(DelaySamples).Numerator * (2 + DelayLine.Periods(_g)));

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        for (int n = 0; n < frames; n++)
        {
            double l = double.CreateTruncating(input[2 * n]);
            double r = double.CreateTruncating(input[(2 * n) + 1]);
            double vl = _left.Read(_delay);
            double vr = _right.Read(_delay);
            double g = _feedback.Next();
            _left.Write(((l + r) / 2) + (g * vr));
            _right.Write(g * vl);
            double m = _mix.Next();
            output[2 * n] = T.CreateTruncating(((1 - m) * l) + (m * vl));
            output[(2 * n) + 1] = T.CreateTruncating(((1 - m) * r) + (m * vr));
        }
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        _left.Clear();
        _right.Clear();
        _feedback.Finish();
        _mix.Finish();
    }
}
