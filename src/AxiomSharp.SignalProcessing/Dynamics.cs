using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.SignalProcessing;

/// <summary>The kind of a static dynamics curve.</summary>
public enum DynamicsKind
{
    /// <summary>Above the threshold the output rises by $1/R$ dB per dB.</summary>
    Compressor,

    /// <summary>Above the threshold the output stays at the threshold ($R = \infty$).</summary>
    Limiter,

    /// <summary>Downward expansion: below the threshold the output falls by $R$ dB per dB.</summary>
    Expander,

    /// <summary>Below the threshold the level is lowered by a fixed range.</summary>
    Gate,
}

/// <summary>One piece of a static curve: the output in dB for the input levels in the half-open interval $[$<paramref name="From"/>, <paramref name="To"/>$)$.</summary>
/// <param name="From">The lower end of the input level in dB, <c>null</c> for $-\infty$.</param>
/// <param name="To">The upper end, <c>null</c> for $+\infty$.</param>
/// <param name="Output">The output level in dB.</param>
public sealed record DynamicsSegment(Rational? From, Rational? To, Expression Output);

/// <summary>
/// A static dynamics curve in decibels: output level as a function of the input level, exact over $\mathbb{Q}$.
/// </summary>
/// <remarks>
/// With threshold $T$, ratio $R \ge 1$, knee width $W \ge 0$ and $x$ the input level in dB, a compressor gives $x$ for
/// $x \le T - W/2$, $T + (x - T)/R$ for $x \ge T + W/2$ and $x + (1/R - 1)(x - T + W/2)^2/(2W)$ in between; an expander gives
/// $T + R\,(x - T)$ below the knee, $x$ above it and $x - (R - 1)(x - T - W/2)^2/(2W)$ in between. The make-up gain is added to all of it.
/// </remarks>
public sealed class DynamicsCurve
{
    private DynamicsCurve(DynamicsKind kind, Rational threshold, Rational? ratio, Rational knee, Rational makeup, Rational? range)
    {
        if (ratio is { } r && r < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(ratio), r, "The ratio must be at least 1.");
        }

        if (knee.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(knee), knee, "The knee width must not be negative.");
        }

        if (range is { } limit)
        {
            if (limit.IsNegative)
            {
                throw new ArgumentOutOfRangeException(nameof(range), limit, "The range must not be negative.");
            }

            if (kind == DynamicsKind.Expander && limit < (ratio!.Value - 1) * knee / 2)
            {
                throw new ArgumentOutOfRangeException(nameof(range), limit, "The range must not end inside the knee: at least (R - 1) W / 2.");
            }
        }

        Kind = kind;
        Threshold = threshold;
        Ratio = ratio;
        Knee = knee;
        MakeupGain = makeup;
        Range = range;
    }

    /// <summary>The kind of the curve.</summary>
    public DynamicsKind Kind { get; }

    /// <summary>The threshold $T$ in dB.</summary>
    public Rational Threshold { get; }

    /// <summary>The ratio $R$; <c>null</c> (infinite) for the limiter and the gate.</summary>
    public Rational? Ratio { get; }

    /// <summary>The knee width $W$ in dB (0: hard knee).</summary>
    public Rational Knee { get; }

    /// <summary>The make-up gain in dB.</summary>
    public Rational MakeupGain { get; }

    /// <summary>The largest attenuation in dB of an expander or gate, <c>null</c> without a limit.</summary>
    public Rational? Range { get; }

    /// <summary>A compressor.</summary>
    /// <example><code>DynamicsCurve.Compressor(-20, 4, knee: 6).Output(-8)   // -17</code></example>
    public static DynamicsCurve Compressor(Rational threshold, Rational ratio, Rational knee = default, Rational makeupGain = default) =>
        new(DynamicsKind.Compressor, threshold, ratio, knee, makeupGain, null);

    /// <summary>A limiter (a compressor with $R = \infty$).</summary>
    public static DynamicsCurve Limiter(Rational threshold, Rational knee = default, Rational makeupGain = default) =>
        new(DynamicsKind.Limiter, threshold, null, knee, makeupGain, null);

    /// <summary>A downward expander; a soft-knee gate is an expander with a large ratio and <see cref="WithRange"/>.</summary>
    public static DynamicsCurve Expander(Rational threshold, Rational ratio, Rational knee = default, Rational makeupGain = default) =>
        new(DynamicsKind.Expander, threshold, ratio, knee, makeupGain, null);

    /// <summary>A gate with a hard knee: levels below the threshold are lowered by <paramref name="range"/> dB.</summary>
    public static DynamicsCurve Gate(Rational threshold, Rational range) =>
        new(DynamicsKind.Gate, threshold, null, 0, 0, range);

    /// <summary>The expander with the attenuation limited to <paramref name="range"/> dB (at least $(R-1)W/2$).</summary>
    /// <exception cref="InvalidOperationException">Not an expander.</exception>
    public DynamicsCurve WithRange(Rational range) => Kind == DynamicsKind.Expander
        ? new DynamicsCurve(Kind, Threshold, Ratio, Knee, MakeupGain, range)
        : throw new InvalidOperationException("Only an expander has a range to set.");

    /// <summary>The output level in dB for an input level in dB (exact).</summary>
    public Rational Output(Rational level) => level + Gain(level);

    /// <summary>The gain in dB, output minus input, including the make-up gain.</summary>
    public Rational Gain(Rational level)
    {
        var over = level - Threshold;
        return MakeupGain + Kind switch
        {
            DynamicsKind.Compressor or DynamicsKind.Limiter => Compression(over),
            DynamicsKind.Expander => Limited(Expansion(over)),
            _ => over.IsNegative ? -Range!.Value : Rational.Zero,
        };
    }

    private Rational Slope => Ratio is { } r ? 1 / r : Rational.Zero;

    private Rational Compression(Rational over)
    {
        if (2 * over <= -Knee)
        {
            return 0;
        }

        if (2 * over >= Knee)
        {
            return (Slope - 1) * over;
        }

        var t = over + Knee / 2;
        return (Slope - 1) * t * t / (2 * Knee);
    }

    private Rational Expansion(Rational over)
    {
        var r = Ratio!.Value;
        if (2 * over >= Knee)
        {
            return 0;
        }

        if (2 * over <= -Knee)
        {
            return (r - 1) * over;
        }

        var t = over - Knee / 2;
        return (1 - r) * t * t / (2 * Knee);
    }

    private Rational Limited(Rational gain) => Range is { } limit && gain < -limit ? -limit : gain;

    /// <summary>The curve as pieces with exact output expressions in the input level <paramref name="level"/> (dB), from low to high; each holds on $[\text{From}, \text{To})$, empty ones are omitted.</summary>
    public IReadOnlyList<DynamicsSegment> Segments(VariableExpression level)
    {
        ArgumentNullException.ThrowIfNull(level);
        static Expression C(Rational r) => Expression.Constant(r);
        Expression Plus(Expression e, Rational offset) => offset.IsZero ? e : e + C(offset);
        var unchanged = Plus(level, MakeupGain);
        var (low, high) = (Threshold - Knee / 2, Threshold + Knee / 2);
        Expression Line(Rational slope) => Plus(C(slope) * level, Threshold * (1 - slope) + MakeupGain);
        Expression Bend(Rational factor, Rational zero) =>
            unchanged + C(factor / (2 * Knee)) * Expression.Pow(Plus(level, -zero), C(2));
        var segments = new List<DynamicsSegment>();
        switch (Kind)
        {
            case DynamicsKind.Gate:
                segments.Add(new(null, Threshold, Plus(level, -Range!.Value)));
                segments.Add(new(Threshold, null, level));
                break;
            case DynamicsKind.Expander:
                var r = Ratio!.Value;
                Rational? floor = null;
                if (Range is { } limit && r > 1)
                {
                    floor = Threshold - limit / (r - 1);
                    segments.Add(new(null, floor, Plus(level, MakeupGain - limit)));
                }

                segments.Add(new(floor, low, Line(r)));
                if (!Knee.IsZero)
                {
                    segments.Add(new(low, high, Bend(1 - r, high)));
                }

                segments.Add(new(high, null, unchanged));
                break;
            default:
                segments.Add(new(null, low, unchanged));
                if (!Knee.IsZero)
                {
                    segments.Add(new(low, high, Bend(Slope - 1, low)));
                }

                segments.Add(new(high, null, Line(Slope)));
                break;
        }

        return [.. segments.Where(s => s.From is null || s.To is null || s.From < s.To)];
    }

    /// <summary>
    /// The same processing of rational samples: envelope, level and gain to <paramref name="digits"/> decimals (1 to 500).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The sample rate or a time is out of range, or digits are outside 1 to 500.</exception>
    public Sequence Apply(Sequence x, Rational sampleRate, Rational attack, Rational release, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(x);
        Precise.CheckDigits(digits);
        int work = digits + 2 * Precise.Magnitude(Precise.Peak(x)) + 15;
        Rational Alpha(Rational seconds) => RationalMath.Round(
            seconds.IsZero ? 0 : RationalMath.Exp(-1 / (seconds * sampleRate), work + 5), work);

        if (!sampleRate.IsPositive || attack.IsNegative || release.IsNegative)
        {
            throw new ArgumentOutOfRangeException(!sampleRate.IsPositive ? nameof(sampleRate) : attack.IsNegative ? nameof(attack) : nameof(release),
                "The sample rate must be positive and the times not negative.");
        }

        var (up, down) = (Alpha(attack), Alpha(release));
        var ln10 = RationalMath.Ln(10, work);
        var y = new Rational[x.Length];
        var envelope = Rational.Zero;
        for (int i = 0; i < x.Length; i++)
        {
            var a = Rational.Abs(x[i]);
            var alpha = a > envelope ? up : down;
            envelope = RationalMath.Round(alpha * envelope + (1 - alpha) * a, work);
            if (envelope.IsZero)
            {
                y[i] = 0;
                continue;
            }

            var level = RationalMath.Round(20 * RationalMath.Ln(envelope, work) / ln10, work);
            y[i] = RationalMath.Round(x[i] * RationalMath.Exp(RationalMath.Round(Gain(level) * ln10 / 20, work), work), digits);
        }

        return Sequence.Of(y);
    }

    /// <summary>
    /// <see cref="Apply(Sequence, Rational, Rational, Rational, int)"/> with a sample rate and times that carry units
    /// (<c>curve.Apply(x, 48.Kilohertz(), 5.Milliseconds(), 100.Milliseconds())</c>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The sample rate or a time is out of range, or digits are outside 1 to 500.</exception>
    /// <exception cref="InvalidOperationException">A value is not given (<c>default</c>).</exception>
    public Sequence Apply(Sequence x, SamplingRate sampleRate, DurationValue attack, DurationValue release, int digits = RationalMath.DefaultDigits) =>
        Apply(x, sampleRate.Hertz, attack.Seconds, release.Seconds, digits);

    /// <summary>
    /// Processes measured samples (full scale 1) in floating point: a peak envelope with the given attack and release times in
    /// seconds, its level in dB (re full scale), and the gain of this curve applied to each sample.
    /// </summary>
    /// <remarks>
    /// The envelope is $e \leftarrow \alpha e + (1-\alpha)|x|$ with $\alpha$ of the attack time while $|x| &gt; e$ and of the release
    /// time otherwise (see <see cref="Dynamics.SmoothingCoefficient(Rational, Rational)"/>). Attack is therefore the reaction to a rising level.
    /// </remarks>
    public double[] Apply(ReadOnlySpan<double> x, double sampleRate, double attack, double release)
    {
        if (!(sampleRate > 0 && double.IsFinite(sampleRate)))
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate must be positive.");
        }

        double Alpha(double seconds, string name) => seconds >= 0 && double.IsFinite(seconds)
            ? (seconds == 0 ? 0 : Math.Exp(-1 / (seconds * sampleRate)))
            : throw new ArgumentOutOfRangeException(name, seconds, "Times must be finite and not negative.");

        var (up, down) = (Alpha(attack, nameof(attack)), Alpha(release, nameof(release)));
        var gainOf = GainFunction();
        var y = new double[x.Length];
        double envelope = 0;
        for (int i = 0; i < x.Length; i++)
        {
            var a = Math.Abs(x[i]);
            if (!double.IsFinite(a))
            {
                throw new ArgumentException("The samples must be finite.", nameof(x));
            }

            var alpha = a > envelope ? up : down;
            envelope = alpha * envelope + (1 - alpha) * a;
            y[i] = x[i] * Math.Pow(10, gainOf(20 * Math.Log10(envelope)) / 20);
        }

        return y;
    }

    /// <summary>
    /// <see cref="Apply(ReadOnlySpan{double}, double, double, double)"/> for measured samples with a sample rate and times that carry units.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The sample rate or a time is out of range.</exception>
    /// <exception cref="InvalidOperationException">A value is not given (<c>default</c>).</exception>
    public double[] Apply(ReadOnlySpan<double> x, SamplingRate sampleRate, DurationValue attack, DurationValue release) =>
        Apply(x, sampleRate.Hertz.ToDouble(), attack.Seconds.ToDouble(), release.Seconds.ToDouble());

    /// <summary>Gain plus makeup gain in dB for a level in dB, in floating point, for sample processing.</summary>
    internal Func<double, double> GainFunction()
    {
        var threshold = Threshold.ToDouble();
        var knee = Knee.ToDouble();
        var range = Range?.ToDouble() ?? double.PositiveInfinity;
        var makeup = MakeupGain.ToDouble();
        var slope = Slope.ToDouble();
        var ratio = Ratio?.ToDouble() ?? 1;
        var kind = Kind;
        return level =>
        {
            var over = level - threshold;
            return makeup + kind switch
            {
                DynamicsKind.Compressor or DynamicsKind.Limiter => 2 * over <= -knee ? 0
                    : 2 * over >= knee ? (slope - 1) * over
                    : (slope - 1) * (over + knee / 2) * (over + knee / 2) / (2 * knee),
                DynamicsKind.Expander => Math.Max(-range, ratio == 1 || 2 * over >= knee ? 0
                    : 2 * over <= -knee ? (ratio - 1) * over
                    : (1 - ratio) * (over - knee / 2) * (over - knee / 2) / (2 * knee)),
                _ => over < 0 ? -range : 0,
            };
        };
    }
}

/// <summary>The time constants of dynamics processors.</summary>
public static class Dynamics
{
    /// <summary>
    /// The coefficient $\alpha = e^{-1/(\tau f_s)}$ of the smoother $y[n] = \alpha\,y[n-1] + (1-\alpha)\,x[n]$ with the time constant
    /// $\tau$ (attack or release): after $\tau$ seconds its step response reaches $1 - 1/e$. For $\tau = 0$ it is 0.
    /// </summary>
    public static Expression SmoothingCoefficient(Rational seconds, Rational sampleRate)
    {
        var samples = Samples(seconds, sampleRate);
        return samples.IsZero
            ? Expression.Constant(Rational.Zero)
            : Expression.Exp(Expression.Constant(-1 / samples));
    }

    /// <summary>The coefficient to <paramref name="digits"/> decimals.</summary>
    public static Rational SmoothingCoefficient(Rational seconds, Rational sampleRate, int digits)
    {
        Precise.CheckDigits(digits);
        var samples = Samples(seconds, sampleRate);
        return samples.IsZero ? 0 : RationalMath.Round(RationalMath.Exp(-1 / samples, digits + 5), digits);
    }

    private static Rational Samples(Rational seconds, Rational sampleRate)
    {
        if (seconds.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "A time constant must not be negative.");
        }

        return sampleRate.IsPositive ? seconds * sampleRate
            : throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate must be positive.");
    }
}
