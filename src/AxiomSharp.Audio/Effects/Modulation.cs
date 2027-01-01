using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Audio;

/// <summary>The waveform of a low-frequency oscillator; both start at 0 and rise.</summary>
public enum LfoShape
{
    /// <summary>$\sin 2\pi p$.</summary>
    Sine,

    /// <summary>The triangle $4p$, $2-4p$, $4p-4$ on the quarters of a period: rational at rational phases.</summary>
    Triangle,
}

/// <summary>A phase of 64 bits fixed point: no drift from block sizes, and a rate change keeps the phase.</summary>
internal struct Oscillator
{
    private ulong _phase;
    private ulong _step;

    /// <summary>The same with the frequencies given with their unit, such as <c>5.Hertz()</c>.</summary>
    public void SetRate(HertzValue rate, SamplingRate sampleRate) => SetRate(rate.Hertz, sampleRate.Hertz);

    public void SetRate(Rational rate, Rational sampleRate)
    {
        var cycles = rate / sampleRate;
        Checks.In(cycles, 0, new Rational(1, 2), nameof(rate));
        _step = (ulong)Rational.Floor((cycles * Rational.Pow(2, 64)) + new Rational(1, 2)).Numerator;
    }

    public double Next(LfoShape shape, double offset = 0)
    {
        double p = (_phase * (1.0 / 18446744073709551616.0)) + offset;
        _phase = unchecked(_phase + _step);
        return At(shape, p - Math.Floor(p));
    }

    /// <summary>The value at the current phase plus <paramref name="offset"/>, without advancing.</summary>
    public readonly double Peek(LfoShape shape, double offset)
    {
        double p = (_phase * (1.0 / 18446744073709551616.0)) + offset;
        return At(shape, p - Math.Floor(p));
    }

    public void Advance() => _phase = unchecked(_phase + _step);

    public void Reset() => _phase = 0;

    private static double At(LfoShape shape, double p) => shape == LfoShape.Sine ? Math.Sin(2 * Math.PI * p)
        : p < 0.25 ? 4 * p : p < 0.75 ? 2 - (4 * p) : (4 * p) - 4;

    /// <summary>The same with the frequencies given with their unit, such as <c>5.Hertz()</c>.</summary>
    public static Rational Triangle(long n, HertzValue rate, SamplingRate sampleRate) => Triangle(n, rate.Hertz, sampleRate.Hertz);

    /// <summary>The exact phase $n f / f_s$ modulo 1 and the exact triangle there.</summary>
    public static Rational Triangle(long n, Rational rate, Rational sampleRate)
    {
        var p = n * rate / sampleRate;
        p -= Rational.Floor(p);
        return p < new Rational(1, 4) ? 4 * p : p < new Rational(3, 4) ? 2 - (4 * p) : (4 * p) - 4;
    }
}

/// <summary>
/// The base of effects driven by one oscillator: <see cref="Rate"/> in Hz up to half the sample rate, <see cref="Depth"/>
/// from 0 to 1. A new rate keeps the phase, a new depth is ramped.
/// </summary>
public abstract class ModulationEffect<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private protected Oscillator Lfo;
    private protected Ramp DepthRamp;
    private Rational _rate;
    private Rational _depth;

    private protected ModulationEffect(Rational sampleRate, int inputs, int outputs, Rational rate, Rational depth, LfoShape shape)
        : base(sampleRate, inputs, outputs)
    {
        Shape = shape;
        Lfo.SetRate(rate, sampleRate);
        _rate = rate;
        _depth = Checks.In(depth, 0, 1, nameof(depth));
        DepthRamp = new Ramp(depth.ToDouble());
    }

    /// <summary>The waveform.</summary>
    public LfoShape Shape { get; }

    /// <summary>The oscillator frequency in Hz.</summary>
    public Rational Rate
    {
        get => _rate;
        set
        {
            Lfo.SetRate(value, SampleRate);
            _rate = value;
        }
    }

    /// <summary>How far the oscillator moves the parameter.</summary>
    public Rational Depth
    {
        get => _depth;
        set
        {
            DepthRamp.Set(Checks.In(value, 0, 1, nameof(value)).ToDouble(), RampFrames);
            _depth = value;
        }
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        Lfo.Reset();
        DepthRamp.Finish();
    }
}

/// <summary>Amplitude modulation $y = x\,(1 - d\,(1 - s)/2)$ with the oscillator $s$: the gain moves between $1-d$ and 1.</summary>
public sealed class Tremolo<T> : ModulationEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    /// <summary>The same with the frequencies given with their unit, such as <c>5.Hertz()</c>.</summary>
    public Tremolo(SamplingRate sampleRate, HertzValue rate, Rational depth, LfoShape shape = LfoShape.Sine)
        : this(sampleRate.Hertz, rate.Hertz, depth, shape)
    {
    }

    /// <summary>A tremolo.</summary>
    public Tremolo(Rational sampleRate, Rational rate, Rational depth, LfoShape shape = LfoShape.Sine)
        : base(sampleRate, 1, 1, rate, depth, shape)
    {
    }

    /// <summary>The exact gain of sample <paramref name="n"/> after a reset (at the current settings): rational for a triangle.</summary>
    public Expression Gain(long n)
    {
        var s = Shape == LfoShape.Triangle
            ? Expression.Constant(Oscillator.Triangle(n, Rate, SampleRate))
            : Expression.Sin(Expression.Constant(2 * n * Rate / SampleRate) * Expression.Pi);
        return (Expression.Constant(Rational.One) - (Expression.Constant(Depth / 2) * (Expression.Constant(Rational.One) - s))).Simplify();
    }

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        for (int n = 0; n < frames; n++)
        {
            double gain = 1 - (DepthRamp.Next() * (1 - Lfo.Next(Shape)) / 2);
            output[n] = T.CreateTruncating(gain * double.CreateTruncating(input[n]));
        }
    }
}

/// <summary>
/// $y = x\,((1-d) + d\,s)$ with a carrier $s$: at full depth the sum and difference frequencies of signal and carrier remain.
/// </summary>
public sealed class RingModulator<T> : ModulationEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    /// <summary>The same with the frequencies given with their unit, such as <c>5.Hertz()</c>.</summary>
    public RingModulator(SamplingRate sampleRate, HertzValue rate, Rational? depth = null, LfoShape shape = LfoShape.Sine)
        : this(sampleRate.Hertz, rate.Hertz, depth, shape)
    {
    }

    /// <summary>A ring modulator with the carrier frequency <paramref name="rate"/>.</summary>
    public RingModulator(Rational sampleRate, Rational rate, Rational? depth = null, LfoShape shape = LfoShape.Sine)
        : base(sampleRate, 1, 1, rate, depth ?? Rational.One, shape)
    {
    }

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        for (int n = 0; n < frames; n++)
        {
            double d = DepthRamp.Next();
            double gain = 1 - d + (d * Lfo.Next(Shape));
            output[n] = T.CreateTruncating(gain * double.CreateTruncating(input[n]));
        }
    }
}

/// <summary>A mono input moved between left and right with constant power: the position is $d\,s$.</summary>
public sealed class AutoPan<T> : ModulationEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    /// <summary>The same with the frequencies given with their unit, such as <c>5.Hertz()</c>.</summary>
    public AutoPan(SamplingRate sampleRate, HertzValue rate, Rational? depth = null, LfoShape shape = LfoShape.Sine)
        : this(sampleRate.Hertz, rate.Hertz, depth, shape)
    {
    }

    /// <summary>An automatic panner.</summary>
    public AutoPan(Rational sampleRate, Rational rate, Rational? depth = null, LfoShape shape = LfoShape.Sine)
        : base(sampleRate, 1, 2, rate, depth ?? Rational.One, shape)
    {
    }

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        for (int n = 0; n < frames; n++)
        {
            double angle = ((DepthRamp.Next() * Lfo.Next(Shape)) + 1) * (Math.PI / 4);
            double x = double.CreateTruncating(input[n]);
            output[2 * n] = T.CreateTruncating(Math.Cos(angle) * x);
            output[(2 * n) + 1] = T.CreateTruncating(Math.Sin(angle) * x);
        }
    }
}

/// <summary>
/// Delays moved by an oscillator, $d_k = d_0 + D\,a\,s(p + k/K)$ samples for voice $k$ of $K$, read with linear interpolation:
/// vibrato (wet only), chorus (dry plus detuned voices) and flanger (very short delay with feedback).
/// $y = (1-m)x + \tfrac mK\sum_k v_k$, the line holds $x + g\,\tfrac1K\sum_k v_k$. The tail is the longest delay times the
/// echo periods of 60 dB.
/// </summary>
public sealed class ModulatedDelay<T> : ModulationEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly DelayLine _line;
    private readonly double _base;
    private readonly double _sweep;
    private readonly Rational _baseSamples;
    private readonly Rational _sweepSamples;
    private Ramp _feedback;
    private Ramp _mix;
    private Rational _g;
    private Rational _m;

    /// <summary>The same with the times and the rate given with their units.</summary>
    public ModulatedDelay(SamplingRate sampleRate, DurationValue delay, DurationValue sweep, HertzValue rate, Rational? mix = null,
        Rational feedback = default, int voices = 1, LfoShape shape = LfoShape.Sine)
        : this(sampleRate.Hertz, delay.Seconds, sweep.Seconds, rate.Hertz, mix, feedback, voices, shape)
    {
    }

    /// <summary>Times in seconds; the delay <c>delay - sweep</c> must still be at least one sample.</summary>
    public ModulatedDelay(Rational sampleRate, Rational delay, Rational sweep, Rational rate, Rational? mix = null,
        Rational feedback = default, int voices = 1, LfoShape shape = LfoShape.Sine)
        : base(sampleRate, 1, 1, rate, Rational.One, shape)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(voices, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(voices, 16);
        _baseSamples = Checks.In(delay * sampleRate, 1, 1 << 24, nameof(delay));
        _sweepSamples = Checks.In(sweep * sampleRate, 0, _baseSamples - 1, nameof(sweep));
        _g = Checks.Inside(feedback, nameof(feedback));
        _m = Checks.In(mix ?? new Rational(1, 2), 0, 1, nameof(mix));
        Voices = voices;
        (_base, _sweep) = (_baseSamples.ToDouble(), _sweepSamples.ToDouble());
        _line = new DelayLine((int)Rational.Ceiling(_baseSamples + _sweepSamples).Numerator);
        _feedback = new Ramp(_g.ToDouble());
        _mix = new Ramp(_m.ToDouble());
    }

    /// <summary>The number of voices.</summary>
    public int Voices { get; }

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
    public override int Tail => checked((int)Rational.Ceiling(_baseSamples + _sweepSamples).Numerator * (1 + DelayLine.Periods(_g)));

    /// <summary>The exact delay in samples of voice 0 at sample <paramref name="n"/> after a reset (triangle only).</summary>
    public Rational DelayAt(long n) => Shape == LfoShape.Triangle
        ? _baseSamples + (_sweepSamples * Depth * Oscillator.Triangle(n, Rate, SampleRate))
        : throw new InvalidOperationException("A sine delay is not rational; use the triangle.");

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        for (int n = 0; n < frames; n++)
        {
            double x = double.CreateTruncating(input[n]);
            double sweep = _sweep * DepthRamp.Next();
            double sum = 0;
            for (int k = 0; k < Voices; k++)
            {
                sum += _line.Read(_base + (sweep * Lfo.Peek(Shape, (double)k / Voices)));
            }

            Lfo.Advance();
            double v = sum / Voices;
            _line.Write(x + (_feedback.Next() * v));
            double m = _mix.Next();
            output[n] = T.CreateTruncating(((1 - m) * x) + (m * v));
        }
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        base.Reset();
        _line.Clear();
        _feedback.Finish();
        _mix.Finish();
    }
}

/// <summary>The usual settings of <see cref="ModulatedDelay{T}"/>.</summary>
public static class ModulatedDelays
{
    /// <summary>The same with the frequencies given with their unit, such as <c>5.Hertz()</c>.</summary>
    public static ModulatedDelay<T> Vibrato<T>(SamplingRate sampleRate, HertzValue rate, DurationValue? sweep = null)
        where T : unmanaged, IBinaryFloatingPointIeee754<T> =>
        Vibrato<T>(sampleRate.Hertz, rate.Hertz, sweep?.Seconds);

    /// <summary>Pitch wobble: only the moving delay (5 ms, swept by <paramref name="sweep"/>).</summary>
    public static ModulatedDelay<T> Vibrato<T>(Rational sampleRate, Rational rate, Rational? sweep = null)
        where T : unmanaged, IBinaryFloatingPointIeee754<T> =>
        new(sampleRate, new Rational(1, 200), sweep ?? new Rational(1, 500), rate, Rational.One);

    /// <summary>The same with the frequencies given with their unit, such as <c>5.Hertz()</c>.</summary>
    public static ModulatedDelay<T> Chorus<T>(SamplingRate sampleRate, HertzValue rate, DurationValue? sweep = null)
        where T : unmanaged, IBinaryFloatingPointIeee754<T> =>
        Chorus<T>(sampleRate.Hertz, rate.Hertz, sweep?.Seconds);

    /// <summary>Three voices around 20 ms, mixed half with the input.</summary>
    public static ModulatedDelay<T> Chorus<T>(Rational sampleRate, Rational rate, Rational? sweep = null)
        where T : unmanaged, IBinaryFloatingPointIeee754<T> =>
        new(sampleRate, new Rational(1, 50), sweep ?? new Rational(3, 1000), rate, voices: 3);

    /// <summary>The same with the frequencies given with their unit, such as <c>5.Hertz()</c>.</summary>
    public static ModulatedDelay<T> Flanger<T>(SamplingRate sampleRate, HertzValue rate, Rational? feedback = null)
        where T : unmanaged, IBinaryFloatingPointIeee754<T> =>
        Flanger<T>(sampleRate.Hertz, rate.Hertz, feedback);

    /// <summary>A delay around 3 ms with feedback: a comb whose notches sweep.</summary>
    public static ModulatedDelay<T> Flanger<T>(Rational sampleRate, Rational rate, Rational? feedback = null)
        where T : unmanaged, IBinaryFloatingPointIeee754<T> =>
        new(sampleRate, new Rational(3, 1000), new Rational(1, 500), rate, null, feedback ?? new Rational(1, 2), shape: LfoShape.Triangle);
}

/// <summary>
/// A chain of first-order all-pass filters $(a + z^{-1})/(1 + a z^{-1})$ whose break frequency sweeps on a logarithmic scale
/// between <c>low</c> and <c>high</c>, mixed with the input: $y = (1-m)x + m\,A(x + g\,A_{prev})$. With $m = 1/2$ and no feedback
/// each pair of stages gives one notch. The tail is taken as 50 ms.
/// </summary>
public sealed class Phaser<T> : ModulationEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly double[] _x1;
    private readonly double[] _y1;
    private readonly double _logLow;
    private readonly double _logHigh;
    private readonly double _g;
    private readonly double _m;
    private double _last;

    /// <summary>The same with the frequencies given with their unit, such as <c>5.Hertz()</c>.</summary>
    public Phaser(SamplingRate sampleRate, HertzValue rate, HertzValue low, HertzValue high, int stages = 4, Rational feedback = default,
        Rational? mix = null, LfoShape shape = LfoShape.Sine)
        : this(sampleRate.Hertz, rate.Hertz, low.Hertz, high.Hertz, stages, feedback, mix, shape)
    {
    }

    /// <summary>A phaser; frequencies in Hz below half the sample rate.</summary>
    public Phaser(Rational sampleRate, Rational rate, Rational low, Rational high, int stages = 4, Rational feedback = default,
        Rational? mix = null, LfoShape shape = LfoShape.Sine)
        : base(sampleRate, 1, 1, rate, Rational.One, shape)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stages, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(stages, 24);
        CheckFrequency(low, sampleRate);
        CheckFrequency(high, sampleRate);
        Checks.In(high, low, sampleRate, nameof(high));
        _g = Checks.Inside(feedback, nameof(feedback)).ToDouble();
        _m = Checks.In(mix ?? new Rational(1, 2), 0, 1, nameof(mix)).ToDouble();
        (_logLow, _logHigh) = (Math.Log(low.ToDouble()), Math.Log(high.ToDouble()));
        (_x1, _y1) = (new double[stages], new double[stages]);
    }

    /// <inheritdoc/>
    public override int Tail => Frames(new Rational(1, 20));

    /// <summary>The same with the frequencies given with their unit, such as <c>5.Hertz()</c>.</summary>
    public static Expression AllPassCoefficient(HertzValue frequency, SamplingRate sampleRate) =>
        AllPassCoefficient(frequency.Hertz, sampleRate.Hertz);

    /// <summary>The exact coefficient $a = (t-1)/(t+1)$, $t = \tan(\pi f/f_s)$: the all-pass turns the phase by 90° at $f$.</summary>
    public static Expression AllPassCoefficient(Rational frequency, Rational sampleRate)
    {
        CheckFrequency(frequency, sampleRate);
        var t = Expression.Tan(Expression.Constant(frequency / sampleRate) * Expression.Pi);
        var one = Expression.Constant(Rational.One);
        return ((t - one) / (t + one)).Simplify();
    }

    private static void CheckFrequency(Rational frequency, Rational sampleRate)
    {
        if (!frequency.IsPositive || !(2 * frequency < sampleRate))
        {
            throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "The frequency must lie between 0 and half the sample rate.");
        }
    }

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        double fs = SampleRate.ToDouble();
        for (int n = 0; n < frames; n++)
        {
            double s = (Lfo.Next(Shape) * DepthRamp.Next()) + 1;
            double t = Math.Tan(Math.PI * Math.Exp(_logLow + ((_logHigh - _logLow) * s / 2)) / fs);
            double a = (t - 1) / (t + 1);
            double x = double.CreateTruncating(input[n]);
            double v = x + (_g * _last);
            for (int k = 0; k < _x1.Length; k++)
            {
                double y = (a * v) + _x1[k] - (a * _y1[k]);
                _x1[k] = v;
                _y1[k] = Math.Abs(y) is >= 1e-30 and <= double.MaxValue ? y : 0;
                v = y;
            }

            _last = Math.Abs(v) is >= 1e-30 and <= double.MaxValue ? v : 0;
            output[n] = T.CreateTruncating(((1 - _m) * x) + (_m * v));
        }
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        base.Reset();
        Array.Clear(_x1);
        Array.Clear(_y1);
        _last = 0;
    }
}
