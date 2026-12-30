using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using AxiomSharp.Streaming;

namespace AxiomSharp.Audio;

/// <summary>
/// Sample-and-hold at a reduced rate followed by a mid-tread quantiser of step $q = 2^{1-b}$ on $[-1, 1)$, with optional
/// dither and error feedback (<see cref="NoiseShaper"/>, running at the reduced rate).
/// </summary>
/// <remarks>
/// With reduction $r$ a new sample is taken at the frames where $\lfloor n/r \rfloor$ changes. Without
/// <c>antiAlias</c> this folds everything above $f_s/(2r)$ back, on purpose; with it two second-order Butterworth low passes at
/// $0.45 f_s/r$ come first (they attenuate, not remove). The word length $b$ may be fractional: $q$ is then irrational, the
/// levels are the multiples $kq$ with $-\lfloor 2^{b-1}\rfloor \le k \lt \lfloor 2^{b-1}\rfloor$. In a shaping loop the stored
/// error is limited to $\pm 4q$, which only matters when the input is clipped.
/// </remarks>
public sealed class Bitcrusher<T> : AudioEffect<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly Dither? _dither;
    private readonly double[] _feedback;
    private readonly double[] _errors;
    private readonly BiquadCascade<double>? _filter;
    private readonly long _period;
    private readonly long _advance;
    private readonly double[] _one = new double[1];
    private double _q;
    private double _levels;
    private double _held;
    private long _phase;
    private Rational _bits;

    /// <summary>A crusher with <paramref name="bits"/> bits (1 to 32) and the rate divided by <paramref name="reduction"/>.</summary>
    public Bitcrusher(Rational sampleRate, Rational bits, Rational? reduction = null, DitherKind dither = DitherKind.None,
        ulong seed = 1, ReadOnlySpan<Rational> shaping = default, bool antiAlias = false)
        : base(sampleRate, 1, 1)
    {
        Reduction = Checks.In(reduction ?? Rational.One, 1, 1024, nameof(reduction));
        if (Reduction.Denominator > 1 << 20)
        {
            throw new ArgumentOutOfRangeException(nameof(reduction), reduction, "The denominator is limited to 2^20.");
        }

        (_period, _advance) = ((long)Reduction.Numerator, (long)Reduction.Denominator);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(shaping.Length, NoiseShaper.MaxOrder);
        Bits = bits;
        DitherKind = dither;
        _dither = dither == DitherKind.None ? null : new Dither(dither, seed);
        _feedback = new double[shaping.Length];
        for (int k = 0; k < shaping.Length; k++)
        {
            _feedback[k] = shaping[k].ToDouble();
        }

        _errors = new double[shaping.Length];
        if (antiAlias && Reduction > 1)
        {
            var section = BiquadCoefficients.From(Butterworth.LowPassAt(2, new Rational(9, 20) / Reduction));
            _filter = new BiquadCascade<double>(section, section);
        }
    }

    /// <summary>The word length; may be changed while running (effective from the next held sample).</summary>
    public Rational Bits
    {
        get => _bits;
        set
        {
            _bits = Checks.In(value, 1, 32, nameof(value));
            double half = Math.Pow(2, value.ToDouble() - 1);
            (_q, _levels) = (1 / half, Math.Floor(half));
        }
    }

    /// <summary>The factor by which the sample rate is reduced.</summary>
    public Rational Reduction { get; }

    /// <summary>The dither.</summary>
    public DitherKind DitherKind { get; }

    /// <summary>The exact step $2^{1-b}$.</summary>
    public Expression Step => Expression.Pow(Expression.Constant(new Rational(2)), Expression.Constant(1 - _bits)).Simplify();

    /// <summary>The exact quantiser for a whole number of bits, null else.</summary>
    public Quantizer? Quantizer => _bits.Denominator == 1 ? SignalProcessing.Quantizer.OfBits((int)_bits.Numerator) : null;

    /// <summary>
    /// The model of the total error power, $q^2/12$, $q^2/6$ or $q^2/4$ without, with rectangular and triangular dither
    /// (error uniform, no clipping; shaping multiplies it by <see cref="NoiseShaper.NoisePowerGain"/> if the error is white).
    /// </summary>
    public Expression ErrorPower =>
        (Step * Step * Expression.Constant(new Rational(1 + (int)DitherKind, 12))).Simplify();

    private protected override void Core(ReadOnlySpan<T> input, Span<T> output, int frames)
    {
        for (int n = 0; n < frames; n++)
        {
            // a non-finite sample must not stay in the filter
            double x = double.CreateTruncating(input[n]);
            _one[0] = double.IsFinite(x) ? x : 0;
            _filter?.Process(_one);
            if (_phase < _advance)
            {
                _held = Crush(_one[0]);
            }

            _phase = (_phase + _advance) % _period;
            output[n] = T.CreateTruncating(_held);
        }
    }

    private double Crush(double x)
    {
        double v = x;
        for (int k = 0; k < _feedback.Length; k++)
        {
            v -= _feedback[k] * _errors[k];
        }

        double d = _dither is null ? 0 : _dither.Next() * _q;
        double level = Math.Clamp(Math.Floor(((v + d) / _q) + 0.5), -_levels, _levels - 1);
        double y = level * _q;
        if (_errors.Length > 0)
        {
            for (int k = _errors.Length - 1; k > 0; k--)
            {
                _errors[k] = _errors[k - 1];
            }

            double e = y - v;
            _errors[0] = double.IsFinite(e) ? Math.Clamp(e, -4 * _q, 4 * _q) : 0;
        }

        return double.IsFinite(y) ? y : 0;
    }

    /// <inheritdoc/>
    public override void Reset()
    {
        _dither?.Reset();
        _filter?.Reset();
        Array.Clear(_errors);
        (_held, _phase) = (0, 0);
    }
}
