using System.Runtime.CompilerServices;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.SignalProcessing;

/// <summary>A loudspeaker after <see cref="SpeakerAlignment.Align"/>.</summary>
/// <param name="Distance">The distance to the listening position in m.</param>
/// <param name="Delay">The delay in s to add, $(d_{\max} - d)/c$.</param>
/// <param name="Samples">The delay in samples, exactly.</param>
/// <param name="WholeSamples">The nearest whole number of samples (halves upwards).</param>
/// <param name="Residual">The error of the whole number of samples in s (positive: too late).</param>
public sealed record SpeakerDelay(Rational Distance, Rational Delay, Rational Samples, Rational WholeSamples, Rational Residual);

/// <summary>Delays that let the sound of loudspeakers at different distances arrive together.</summary>
public static class SpeakerAlignment
{
    /// <summary>Delays every speaker to the farthest one. SI units; <paramref name="speedOfSound"/> in m/s.</summary>
    public static IReadOnlyList<SpeakerDelay> Align(ReadOnlySpan<Rational> distances, Rational speedOfSound, Rational sampleRate)
    {
        if (distances.IsEmpty)
        {
            throw new ArgumentException("At least one distance is needed.", nameof(distances));
        }

        var c = RoomAcoustics.Positive(speedOfSound, nameof(speedOfSound));
        var fs = RoomAcoustics.Positive(sampleRate, nameof(sampleRate));
        var farthest = Rational.Zero;
        foreach (var d in distances)
        {
            if (d.IsNegative)
            {
                throw new ArgumentOutOfRangeException(nameof(distances), d, "A distance must not be negative.");
            }

            farthest = d > farthest ? d : farthest;
        }

        var result = new SpeakerDelay[distances.Length];
        for (int i = 0; i < result.Length; i++)
        {
            var delay = (farthest - distances[i]) / c;
            var samples = delay * fs;
            var whole = Rational.Floor(samples + Precise.Half);
            result[i] = new SpeakerDelay(distances[i], delay, samples, whole, (whole - samples) / fs);
        }

        return result;
    }
}

/// <summary>
/// A signal plus its delayed copy, $y(t) = x(t) + g\,x(t-\tau)$, with $\lvert H(f)\rvert^2 = 1 + g^2 + 2g\cos 2\pi f\tau$.
/// </summary>
/// <example><code>new CombFilter(new Rational(1, 1000)).NotchFrequencies(2000)   // 500, 1500</code></example>
public sealed class CombFilter
{
    /// <summary>The largest number of frequencies listed.</summary>
    public const int MaxFrequencies = 100_000;

    /// <param name="delaySeconds">The delay $\tau &gt; 0$ in s.</param>
    /// <param name="gain">The gain $g$ of the copy, not zero; negative inverts it. 1 if omitted.</param>
    public CombFilter(Rational delaySeconds, Rational? gain = null)
    {
        Delay = RoomAcoustics.Positive(delaySeconds, nameof(delaySeconds));
        Gain = gain ?? Rational.One;
        if (Gain.IsZero)
        {
            throw new ArgumentOutOfRangeException(nameof(gain), "A copy with gain 0 gives no comb.");
        }
    }

    /// <summary>The delay $\tau$ in s.</summary>
    public Rational Delay { get; }

    /// <summary>The gain $g$ of the delayed copy.</summary>
    public Rational Gain { get; }

    /// <summary>$\lvert H(f)\rvert$ at the frequency <paramref name="frequency"/> in Hz.</summary>
    public Expression Magnitude(Rational frequency)
    {
        // (1 - |g|)^2 + 4|g| cos^2 (sin^2 for g < 0) of pi f tau: a sum of squares, nothing cancels at the notches
        var angle = Expression.Constant(frequency * Delay) * Expression.Pi;
        var wave = Gain.IsNegative ? Expression.Sin(angle) : Expression.Cos(angle);
        var size = Rational.Abs(Gain);
        return size.IsOne
            ? Expression.Constant(new Rational(2)) * Expression.Abs(wave)
            : Expression.Sqrt(Expression.Constant((1 - size) * (1 - size))
                + Expression.Constant(4 * size) * Expression.Pow(wave, Expression.Constant(new Rational(2))));
    }

    /// <summary>The largest magnitude $1 + \lvert g\rvert$.</summary>
    public Rational PeakMagnitude => 1 + Rational.Abs(Gain);

    /// <summary>The smallest magnitude $\lvert 1 - \lvert g\rvert\rvert$; 0 for $\lvert g\rvert = 1$.</summary>
    public Rational NotchMagnitude => Rational.Abs(1 - Rational.Abs(Gain));

    /// <summary>The frequencies of the maxima from 0 to <paramref name="maxFrequency"/>: $k/\tau$, or $(2k+1)/(2\tau)$ for $g &lt; 0$.</summary>
    public IReadOnlyList<Rational> PeakFrequencies(Rational maxFrequency) => Frequencies(Gain.IsNegative, maxFrequency);

    /// <summary>The frequencies of the minima up to <paramref name="maxFrequency"/>: $(2k+1)/(2\tau)$, or $k/\tau$ for $g &lt; 0$.</summary>
    public IReadOnlyList<Rational> NotchFrequencies(Rational maxFrequency) => Frequencies(!Gain.IsNegative, maxFrequency);

    /// <summary>The FIR filter $1 + g z^{-n}$ at the sample rate $f_s$ with $n = \tau f_s$.</summary>
    /// <exception cref="ArgumentException">$\tau f_s$ is not a whole number or exceeds <see cref="DigitalFilter.MaxOrder"/>.</exception>
    public DigitalFilter Digital(Rational sampleRate)
    {
        var samples = Delay * RoomAcoustics.Positive(sampleRate, nameof(sampleRate));
        if (!samples.Denominator.IsOne || samples > DigitalFilter.MaxOrder)
        {
            throw new ArgumentException(
                $"The delay is {samples} samples; a filter needs a whole number up to {DigitalFilter.MaxOrder}.", nameof(sampleRate));
        }

        var b = new Rational[(int)samples.Numerator + 1];
        Array.Fill(b, Rational.Zero);
        b[0] = 1;
        b[^1] = Gain;
        return DigitalFilter.Fir(b);
    }

    /// <summary>A comb from a delay quantity: <c>new CombFilter(1.Milliseconds())</c>. A plain number is in s.</summary>
    [OverloadResolutionPriority(-1)]
    public CombFilter(Si<Duration> delaySeconds, Rational? gain = null)
        : this(RoomAcoustics.Number(delaySeconds, nameof(delaySeconds)), gain)
    {
    }

    /// <summary>$\lvert H(f)\rvert$ at a frequency quantity; a plain number is in Hz.</summary>
    [OverloadResolutionPriority(-1)]
    public Expression Magnitude(Si<Frequency> frequency) => Magnitude(RoomAcoustics.Number(frequency, nameof(frequency)));

    /// <summary>The maxima up to a frequency quantity (a plain number: Hz), in Hz.</summary>
    [OverloadResolutionPriority(-1)]
    public IReadOnlyList<Rational> PeakFrequencies(Si<Frequency> maxFrequency) =>
        PeakFrequencies(RoomAcoustics.Number(maxFrequency, nameof(maxFrequency)));

    /// <summary>The notches up to a frequency quantity (a plain number: Hz), in Hz.</summary>
    [OverloadResolutionPriority(-1)]
    public IReadOnlyList<Rational> NotchFrequencies(Si<Frequency> maxFrequency) =>
        NotchFrequencies(RoomAcoustics.Number(maxFrequency, nameof(maxFrequency)));

    /// <summary>The digital filter at a sample rate quantity (a plain number: Hz): <c>comb.Digital(48.Kilohertz())</c>.</summary>
    [OverloadResolutionPriority(-1)]
    public DigitalFilter Digital(Si<Frequency> sampleRate) => Digital(RoomAcoustics.Number(sampleRate, nameof(sampleRate)));

    private Rational[] Frequencies(bool odd, Rational maxFrequency)
    {
        if (maxFrequency.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(maxFrequency), maxFrequency, "The frequency must not be negative.");
        }

        var first = odd ? Precise.Half / Delay : Rational.Zero;
        if (first > maxFrequency)
        {
            return [];
        }

        var count = Rational.Floor((maxFrequency - first) * Delay) + 1;
        if (count > MaxFrequencies)
        {
            throw new ArgumentOutOfRangeException(nameof(maxFrequency), maxFrequency, "Too many frequencies; lower the bound.");
        }

        var result = new Rational[(int)count.Numerator];
        for (int k = 0; k < result.Length; k++)
        {
            result[k] = first + k / Delay;
        }

        return result;
    }
}
