using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>The dither added before rounding.</summary>
public enum DitherKind
{
    /// <summary>No dither.</summary>
    None,

    /// <summary>Uniform on $[-q/2, q/2]$.</summary>
    Rectangular,

    /// <summary>Triangular on $[-q, q]$, the sum of two independent rectangular dithers.</summary>
    Triangular,
}

/// <summary>
/// A uniform quantiser with step $q$ on exact samples. Ties are rounded upwards.
/// </summary>
/// <example><code>Quantizer.OfBits(16).Quantize(new Rational(1, 3))   // 10923/32768</code></example>
public sealed class Quantizer
{
    /// <summary>The largest word length of <see cref="OfBits"/> and <see cref="SineSnr(int)"/>.</summary>
    public const int MaxBits = 64;

    private readonly Rational? _low;
    private readonly Rational? _high;

    private Quantizer(Rational step, bool midRise, Rational? low = null, Rational? high = null)
    {
        Step = step;
        IsMidRise = midRise;
        (_low, _high) = (low, high);
    }

    /// <summary>The step $q$.</summary>
    public Rational Step { get; }

    /// <summary>Whether the levels are $(k+\tfrac12)q$ instead of $kq$.</summary>
    public bool IsMidRise { get; }

    /// <summary>The noise power $q^2/12$ of an error that is uniformly distributed over one step.</summary>
    public Rational NoisePower => Step * Step / 12;

    /// <summary>Levels $kq$ (zero is a level), without clipping.</summary>
    public static Quantizer MidTread(Rational step) => new(CheckStep(step), false);

    /// <summary>Levels $(k+\tfrac12)q$ (zero is a decision threshold), without clipping.</summary>
    public static Quantizer MidRise(Rational step) => new(CheckStep(step), true);

    /// <summary>
    /// Two's complement with <paramref name="bits"/> bits for the full scale $[-1, 1)$: step $2^{1-n}$, levels from $-1$ to $1-q$,
    /// samples outside are clipped.
    /// </summary>
    public static Quantizer OfBits(int bits)
    {
        CheckBits(bits);
        var step = 2 / Rational.Pow(2, bits);
        return new Quantizer(step, false, -1, 1 - step);
    }

    /// <summary>The level nearest to <paramref name="x"/>.</summary>
    public Rational Quantize(Rational x)
    {
        var y = IsMidRise
            ? (Rational.Floor(x / Step) + Precise.Half) * Step
            : Rational.Floor(x / Step + Precise.Half) * Step;
        return _low is { } low && y < low ? low : _high is { } high && y > high ? high : y;
    }

    /// <summary>The quantised samples.</summary>
    public Sequence Quantize(Sequence x)
    {
        ArgumentNullException.ThrowIfNull(x);
        var y = new Rational[x.Length];
        for (int i = 0; i < y.Length; i++)
        {
            y[i] = Quantize(x[i]);
        }

        return Sequence.Of(y);
    }

    /// <summary>
    /// The signal-to-noise ratio of a full-scale sine with <paramref name="bits"/> bits, $\tfrac32\,4^n$, as an exact level
    /// ($\approx 6.02n + 1.76$ dB).
    /// It is exact for the model of an error uniform on a step without clipping; a real quantiser differs, clearly so for few bits.
    /// </summary>
    public static Level SineSnr(int bits)
    {
        CheckBits(bits);
        return Levels.Power(new Rational(3, 2) * Rational.Pow(4, bits));
    }

    /// <summary>The variance of the dither: $0$, $q^2/12$ or $q^2/6$.</summary>
    public Rational DitherVariance(DitherKind dither) => Step * Step * Twelfths(dither) / 12;

    /// <summary>The probability density of the dither at <paramref name="value"/>.</summary>
    /// <exception cref="ArgumentException">No dither has no density.</exception>
    public Rational DitherDensity(DitherKind dither, Rational value)
    {
        var u = Rational.Abs(value) / Step;
        return dither switch
        {
            DitherKind.Rectangular => u <= Precise.Half ? 1 / Step : 0,
            DitherKind.Triangular => u < 1 ? (1 - u) / Step : 0,
            _ => throw new ArgumentException("Without dither there is no density.", nameof(dither)),
        };
    }

    /// <summary>
    /// The mean square of output minus input when the position of the input within a step is uniformly distributed:
    /// $q^2/12$, $q^2/6$, $q^2/4$ (no clipping).
    /// </summary>
    public Rational TotalErrorPower(DitherKind dither) => Step * Step * (Twelfths(dither) + 1) / 12;

    /// <summary>
    /// The mean square of output minus input for the constant input <paramref name="input"/> (no clipping), with $f$ the
    /// fraction of a step above the lower level: without dither $q^2\min(f,1-f)^2$, rectangular $q^2 f(1-f)$ (it depends on the
    /// input: noise modulation), triangular $q^2/4$ (it does not).
    /// </summary>
    public Rational ErrorPower(DitherKind dither, Rational input)
    {
        var position = input / Step - (IsMidRise ? Precise.Half : Rational.Zero);
        var f = position - Rational.Floor(position);
        var near = f < Precise.Half ? f : 1 - f;
        return Step * Step * dither switch
        {
            DitherKind.None => near * near,
            DitherKind.Rectangular => f * (1 - f),
            DitherKind.Triangular => new Rational(1, 4),
            _ => throw new ArgumentOutOfRangeException(nameof(dither)),
        };
    }

    private static int Twelfths(DitherKind dither) => dither switch
    {
        DitherKind.None => 0,
        DitherKind.Rectangular => 1,
        DitherKind.Triangular => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(dither)),
    };

    private static Rational CheckStep(Rational step) => step.IsPositive
        ? step
        : throw new ArgumentOutOfRangeException(nameof(step), step, "The step must be positive.");

    private static void CheckBits(int bits)
    {
        if (bits is < 1 or > MaxBits)
        {
            throw new ArgumentOutOfRangeException(nameof(bits), bits, $"The word length must be between 1 and {MaxBits}.");
        }
    }
}

/// <summary>
/// Error-feedback noise shaping: $v[n] = x[n] - \sum_{k \ge 1} h_k e[n-k]$, $y[n] = Q(v[n])$, $e[n] = y[n] - v[n]$. Then
/// $y - x = (1 - \sum_k h_k z^{-k})\,e$, so the error reaches the output through the noise transfer function.
/// </summary>
public sealed class NoiseShaper
{
    /// <summary>The longest feedback filter.</summary>
    public const int MaxOrder = DigitalFilter.MaxOrder;

    private readonly Rational[] _feedback;

    /// <param name="feedback">The coefficients $h_1, h_2, \dots$; <c>new NoiseShaper(1)</c> gives first-order shaping $1 - z^{-1}$.</param>
    public NoiseShaper(params ReadOnlySpan<Rational> feedback)
    {
        if (feedback.Length is < 1 or > MaxOrder)
        {
            throw new ArgumentException($"Between 1 and {MaxOrder} coefficients are needed.", nameof(feedback));
        }

        _feedback = feedback.ToArray();
    }

    /// <summary>The noise transfer function $1 - \sum_k h_k z^{-k}$.</summary>
    public DigitalFilter NoiseTransfer => DigitalFilter.Fir([Rational.One, .. _feedback.Select(h => -h)]);

    /// <summary>
    /// The factor $1 + \sum_k h_k^2$ by which the total noise power grows when $e$ is white (uncorrelated from sample to sample).
    /// </summary>
    public Rational NoisePowerGain => _feedback.Aggregate(Rational.One, (s, h) => s + h * h);

    /// <summary>
    /// Quantises the samples, returning the output and the error $e$. <paramref name="dither"/> holds the values added before
    /// rounding (from a source of the caller's choice); they are then part of $e$. A clipping quantiser can make the loop diverge.
    /// </summary>
    /// <exception cref="ArgumentException">The dither does not have the length of the signal.</exception>
    public (Sequence Output, Sequence Error) Apply(Sequence x, Quantizer quantizer, Sequence? dither = null)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(quantizer);
        if (dither is not null && dither.Length != x.Length)
        {
            throw new ArgumentException("One dither value per sample is needed.", nameof(dither));
        }

        var y = new Rational[x.Length];
        var e = new Rational[x.Length];
        for (int n = 0; n < x.Length; n++)
        {
            var v = x[n];
            for (int k = 0; k < _feedback.Length && k < n; k++)
            {
                v -= _feedback[k] * e[n - 1 - k];
            }

            y[n] = quantizer.Quantize(dither is null ? v : v + dither[n]);
            e[n] = y[n] - v;
        }

        return (Sequence.Of(y), Sequence.Of(e));
    }
}
