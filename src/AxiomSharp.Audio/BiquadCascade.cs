using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Audio;

/// <summary>
/// The coefficients of a second-order section
/// $H(z) = (b_0 + b_1 z^{-1} + b_2 z^{-2}) / (1 + a_1 z^{-1} + a_2 z^{-2})$.
/// </summary>
public readonly record struct BiquadCoefficients(double B0, double B1, double B2, double A1, double A2)
{
    /// <summary>The section that leaves a signal unchanged.</summary>
    public static BiquadCoefficients Identity { get; } = new(1, 0, 0, 0, 0);

    /// <summary>
    /// True if the coefficients are finite and both poles lie inside the unit circle, $|a_2| \lt 1$ and $|a_1| \lt 1 + a_2$,
    /// decided exactly.
    /// </summary>
    public bool IsStable
    {
        get
        {
            if (!double.IsFinite(B0) || !double.IsFinite(B1) || !double.IsFinite(B2) || !double.IsFinite(A1) || !(Math.Abs(A2) < 1))
            {
                return false;
            }

            // 1 + a2 = sum + error exactly; no allocation, because coefficients change while audio runs
            double sum = 1 + A2;
            double error = A2 - (sum - 1);
            double a1 = Math.Abs(A1);
            return a1 < sum || (a1 == sum && error > 0);
        }
    }

    /// <summary>The nearest double coefficients of a digital filter of order at most 2.</summary>
    public static BiquadCoefficients From(DigitalFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        if (filter.Order > 2)
        {
            throw new ArgumentException("A second-order section has order at most 2.", nameof(filter));
        }

        var a0 = filter.Denominator.Coefficients[0];
        return new(At(filter.Numerator, 0), At(filter.Numerator, 1), At(filter.Numerator, 2), At(filter.Denominator, 1), At(filter.Denominator, 2));

        double At(Core.Algebra.Polynomial<Rational> p, int k) =>
            !p.IsZero && k <= p.Degree ? (p.Coefficients[k] / a0).ToDouble() : 0;
    }
}

/// <summary>
/// A chain of second-order sections with state, for real-time use on one channel: transposed direct form II in double
/// precision, no allocation while processing, states below $10^{-30}$ set to zero (so that no denormal numbers arise after the
/// signal stops), recovery after an input that is not finite, and new coefficients reached by linear interpolation over a number of samples.
/// </summary>
/// <remarks>
/// The stability region of $(a_1, a_2)$ is a triangle, hence convex: every intermediate coefficient set of a transition between
/// stable sections is stable. That is a statement about each set, not a proof for the time-varying filter.
/// </remarks>
/// <example><code>
/// var cascade = new BiquadCascade&lt;float&gt;(BiquadCoefficients.From(Butterworth.LowPassAt(2, new Rational(1, 10))));
/// cascade.Process(block);
/// cascade.SetCoefficients([newSection], rampSamples: 480);
/// </code></example>
public sealed class BiquadCascade<T> : IBlockProcessor<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private const double Tiny = 1e-30;

    private readonly BiquadCoefficients[] _current;
    private readonly BiquadCoefficients[] _target;
    private readonly BiquadCoefficients[] _increment;
    private readonly double[] _s1;
    private readonly double[] _s2;
    private int _ramp;

    /// <summary>A cascade of the given sections, all stable.</summary>
    public BiquadCascade(params ReadOnlySpan<BiquadCoefficients> sections)
    {
        if (sections.IsEmpty)
        {
            throw new ArgumentException("At least one section is needed.", nameof(sections));
        }

        Check(sections);
        _current = sections.ToArray();
        _target = sections.ToArray();
        _increment = new BiquadCoefficients[sections.Length];
        _s1 = new double[sections.Length];
        _s2 = new double[sections.Length];
    }

    /// <summary>The number of sections.</summary>
    public int Count => _current.Length;

    /// <summary>The coefficients in use (between old and new ones during a transition).</summary>
    public ReadOnlySpan<BiquadCoefficients> Sections => _current;

    /// <summary>
    /// New coefficients for the same number of sections, reached after <paramref name="rampSamples"/> samples (0: at once). The
    /// state is kept.
    /// </summary>
    public void SetCoefficients(ReadOnlySpan<BiquadCoefficients> sections, int rampSamples = 0)
    {
        if (sections.Length != Count)
        {
            throw new ArgumentException("The number of sections cannot change.", nameof(sections));
        }

        Check(sections);
        ArgumentOutOfRangeException.ThrowIfNegative(rampSamples);
        sections.CopyTo(_target);
        _ramp = rampSamples;
        for (int k = 0; k < Count; k++)
        {
            if (rampSamples == 0)
            {
                _current[k] = _target[k];
                continue;
            }

            var (a, b) = (_current[k], _target[k]);
            _increment[k] = new((b.B0 - a.B0) / rampSamples, (b.B1 - a.B1) / rampSamples, (b.B2 - a.B2) / rampSamples,
                (b.A1 - a.A1) / rampSamples, (b.A2 - a.A2) / rampSamples);
        }
    }

    /// <summary>Filters a block in place.</summary>
    public void Process(Span<T> samples) => Process(samples, samples);

    /// <inheritdoc/>
    public int OutputCount(int inputSamples) => inputSamples;

    /// <summary>Always 0: the filter holds no samples back.</summary>
    public int FlushCount => 0;

    /// <summary>Resets the cascade and returns 0.</summary>
    public int Flush(Span<T> output)
    {
        Reset();
        return 0;
    }

    /// <summary>Filters <paramref name="input"/> into <paramref name="output"/> (which may be the same memory).</summary>
    public int Process(ReadOnlySpan<T> input, Span<T> output)
    {
        if (output.Length < input.Length)
        {
            throw new ArgumentException("The output is shorter than the input.", nameof(output));
        }

        for (int n = 0; n < input.Length; n++)
        {
            if (_ramp > 0)
            {
                Step();
            }

            double x = double.CreateTruncating(input[n]);
            for (int k = 0; k < _current.Length; k++)
            {
                ref readonly var c = ref _current[k];
                double y = c.B0 * x + _s1[k];
                double s1 = c.B1 * x - c.A1 * y + _s2[k];
                double s2 = c.B2 * x - c.A2 * y;
                _s1[k] = Keep(s1);
                _s2[k] = Keep(s2);
                x = y;
            }

            output[n] = T.CreateTruncating(x);
        }

        return input.Length;
    }

    // also drops NaN and infinity: one bad input sample must not silence the filter for good
    private static double Keep(double state) => Math.Abs(state) is >= Tiny and <= double.MaxValue ? state : 0;

    private void Step()
    {
        _ramp--;
        for (int k = 0; k < _current.Length; k++)
        {
            var (c, d) = (_current[k], _increment[k]);
            _current[k] = _ramp == 0 ? _target[k] : new(c.B0 + d.B0, c.B1 + d.B1, c.B2 + d.B2, c.A1 + d.A1, c.A2 + d.A2);
        }
    }

    /// <summary>Clears the state and finishes a transition.</summary>
    public void Reset()
    {
        Array.Clear(_s1);
        Array.Clear(_s2);
        _target.CopyTo(_current, 0);
        _ramp = 0;
    }

    private static void Check(ReadOnlySpan<BiquadCoefficients> sections)
    {
        foreach (var section in sections)
        {
            if (!section.IsStable)
            {
                throw new ArgumentException($"The section {section} is not stable.", nameof(sections));
            }
        }
    }
}

public sealed partial class AudioBuffer<T>
{
    /// <summary>Every channel through a fresh cascade of the given sections.</summary>
    public AudioBuffer<T> Filter(params ReadOnlySpan<BiquadCoefficients> sections)
    {
        var data = CopyData();
        foreach (var channel in data)
        {
            new BiquadCascade<T>(sections).Process(channel);
        }

        return With(data, Layout);
    }
}
