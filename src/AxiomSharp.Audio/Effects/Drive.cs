using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using AxiomSharp.Streaming;

namespace AxiomSharp.Audio;

/// <summary>The curve of a <see cref="Drive{T}"/>.</summary>
public enum ShaperKind
{
    /// <summary>Clipped at $\pm c$.</summary>
    HardClip,

    /// <summary>$x - x^3/3$ for $|x| \le 1$ and $\pm 2/3$ beyond: the first derivative is continuous.</summary>
    SoftClip,

    /// <summary>A polynomial $\sum c_n x^n$, not clipped.</summary>
    Polynomial,
}

/// <summary>
/// Gain followed by a memoryless shaper, optionally at 2, 4 or 8 times the sample rate against aliasing (two linear-phase low
/// passes of $32k+1$ taps, latency 32 frames; that reduces aliasing, it does not remove it).
/// </summary>
public sealed class Drive<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private const int HalfTaps = 16;
    private readonly Rational[] _coefficients;
    private readonly double[] _c;
    private readonly Rational _level;
    private readonly double _clip;
    private readonly double[] _kernel;
    private readonly double[] _upHistory;
    private readonly double[] _downHistory;
    private Ramp _gain;
    private Rational _drive;
    private int _upAt;
    private int _downAt;

    private Drive(Rational sampleRate, ShaperKind kind, Rational? gain, Rational level, Rational[] coefficients, int oversampling)
        : base(sampleRate, 1, 1)
    {
        if (oversampling is not (1 or 2 or 4 or 8))
        {
            throw new ArgumentOutOfRangeException(nameof(oversampling), oversampling, "The factor is 1, 2, 4 or 8.");
        }

        _drive = Checks.In(gain ?? Rational.One, 0, 1 << 20, nameof(gain));
        (Kind, Oversampling, _level, _coefficients) = (kind, oversampling, level, coefficients);
        _clip = level.ToDouble();
        _c = [.. coefficients.Select(c => c.ToDouble())];
        _gain = new Ramp(_drive.ToDouble());
        _kernel = oversampling == 1 ? [] : LowPass(oversampling);
        _upHistory = new double[oversampling == 1 ? 0 : (2 * HalfTaps) + 1];
        _downHistory = new double[_kernel.Length];
    }

    /// <summary>Clipping at $\pm$<paramref name="level"/> after the gain.</summary>
    public static Drive<T> HardClip(Rational sampleRate, Rational level, Rational? gain = null, int oversampling = 1) =>
        level.IsPositive
            ? new(sampleRate, ShaperKind.HardClip, gain, level, [], oversampling)
            : throw new ArgumentOutOfRangeException(nameof(level), level, "The level must be positive.");

    /// <summary>The cubic soft clipper.</summary>
    public static Drive<T> SoftClip(Rational sampleRate, Rational? gain = null, int oversampling = 1) =>
        new(sampleRate, ShaperKind.SoftClip, gain, Rational.One, [0, 1, 0, new Rational(-1, 3)], oversampling);

    /// <summary>A polynomial shaper, coefficients in ascending powers.</summary>
    public static Drive<T> Polynomial(Rational sampleRate, ReadOnlySpan<Rational> coefficients, Rational? gain = null, int oversampling = 1) =>
        coefficients.Length is > 0 and <= 32
            ? new(sampleRate, ShaperKind.Polynomial, gain, Rational.One, coefficients.ToArray(), oversampling)
            : throw new ArgumentException("Between 1 and 32 coefficients are needed.", nameof(coefficients));

    /// <summary>The curve.</summary>
    public ShaperKind Kind { get; }

    /// <summary>The oversampling factor.</summary>
    public int Oversampling { get; }

    /// <summary>The gain before the shaper.</summary>
    public Rational Gain
    {
        get => _drive;
        set
        {
            _gain.Set(Checks.In(value, 0, 1 << 20, nameof(value)).ToDouble(), RampFrames);
            _drive = value;
        }
    }

    /// <inheritdoc/>
    public override int Latency => Oversampling == 1 ? 0 : 2 * HalfTaps;

    /// <inheritdoc/>
    public override int Tail => Latency;

    /// <summary>The exact value of the shaper (with the gain) at <paramref name="x"/>.</summary>
    public Rational Shape(Rational x)
    {
        var v = _drive * x;
        if (Kind == ShaperKind.HardClip)
        {
            return v > _level ? _level : v < -_level ? -_level : v;
        }

        if (Kind == ShaperKind.SoftClip && Rational.Abs(v) > 1)
        {
            return v.IsNegative ? new Rational(-2, 3) : new Rational(2, 3);
        }

        var y = Rational.Zero;
        for (int k = _coefficients.Length - 1; k >= 0; k--)
        {
            y = (y * v) + _coefficients[k];
        }

        return y;
    }

    /// <summary>
    /// The exact harmonics of a sine of <paramref name="amplitude"/> through the shaper at the current gain, before any
    /// filtering or aliasing (see <see cref="Distortion"/>). For a clipped <see cref="ShaperKind.HardClip"/> the powers are those of a
    /// sine of peak 1 clipped at $c/(gain \cdot amplitude)$: the ratios (THD) apply, the powers scale with the squared peak.
    /// </summary>
    /// <exception cref="ArgumentException">The soft clipper beyond $|x| = 1$ is no polynomial and has no analysis here.</exception>
    public ToneAnalysis Harmonics(Rational amplitude)
    {
        var peak = _drive * amplitude;
        if (!peak.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(amplitude), amplitude, "Amplitude and gain must be positive.");
        }

        if (Kind == ShaperKind.HardClip)
        {
            // the analysis is for a unit sine: scale the result by the peak outside (ratios do not change)
            return Distortion.OfClippedSine(peak <= _level ? Rational.One : _level / peak);
        }

        return Kind == ShaperKind.SoftClip && peak > 1
            ? throw new ArgumentException("Above 1 the soft clipper is not a polynomial.", nameof(amplitude))
            : Distortion.OfPolynomialShaper(_coefficients, peak);
    }

    private double Apply(double v)
    {
        if (Kind == ShaperKind.HardClip)
        {
            return Math.Clamp(v, -_clip, _clip);
        }

        if (Kind == ShaperKind.SoftClip)
        {
            v = Math.Clamp(v, -1, 1);
            return v - (v * v * v / 3);
        }

        double y = 0;
        for (int k = _c.Length - 1; k >= 0; k--)
        {
            y = (y * v) + _c[k];
        }

        return y;
    }

    // windowed sinc (Blackman) with the cutoff 0.45 of the low sample rate, unit gain at 0
    private static double[] LowPass(int factor)
    {
        var h = new double[(2 * HalfTaps * factor) + 1];
        double sum = 0;
        for (int i = 0; i < h.Length; i++)
        {
            double t = i - (HalfTaps * factor);
            double fc = 0.45 / factor;
            double sinc = t == 0 ? 2 * fc : Math.Sin(2 * Math.PI * fc * t) / (Math.PI * t);
            double a = 2 * Math.PI * i / (h.Length - 1);
            h[i] = sinc * (0.42 - (0.5 * Math.Cos(a)) + (0.08 * Math.Cos(2 * a)));
            sum += h[i];
        }

        for (int i = 0; i < h.Length; i++)
        {
            h[i] /= sum;
        }

        return h;
    }

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        for (int n = 0; n < frames; n++)
        {
            double x = _gain.Next() * double.CreateTruncating(input[n]);
            output[n] = T.CreateTruncating(Oversampling == 1 ? Apply(x) : Oversampled(x));
        }
    }

    private double Oversampled(double x)
    {
        int factor = Oversampling;
        _upHistory[_upAt] = x;
        double result = 0;
        for (int phase = 0; phase < factor; phase++)
        {
            double up = 0;
            for (int k = phase, at = _upAt; k < _kernel.Length; k += factor)
            {
                up += _kernel[k] * _upHistory[at];
                at = at == 0 ? _upHistory.Length - 1 : at - 1;
            }

            _downHistory[_downAt] = Apply(factor * up);
            if (phase == 0)
            {
                for (int k = 0, at = _downAt; k < _kernel.Length; k++)
                {
                    result += _kernel[k] * _downHistory[at];
                    at = at == 0 ? _downHistory.Length - 1 : at - 1;
                }
            }

            _downAt = _downAt + 1 == _downHistory.Length ? 0 : _downAt + 1;
        }

        _upAt = _upAt + 1 == _upHistory.Length ? 0 : _upAt + 1;
        return result;
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        Array.Clear(_upHistory);
        Array.Clear(_downHistory);
        _upAt = _downAt = 0;
        _gain.Finish();
    }
}
