using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// Sampling-rate changes on exact sequences: downsampling, upsampling, decimation, interpolation and rational resampling
/// by $L/M$ (polyphase, without computing the zero-stuffed sequence).
/// </summary>
/// <remarks>
/// Downsampling by $M$ keeps $x[Mk]$; upsampling by $L$ inserts $L - 1$ zeros between samples. Decimation and interpolation
/// filter with an anti-alias or anti-image filter (default: the moving average of the factor, unit DC gain). Causal filters
/// introduce a delay, which is not compensated. The resampler computes $y[m] = L \sum_j h[j]\,x_{up}[Mm - j]$ with $x_{up}$ the zero-stuffed input,
/// so only the nonzero products are summed.
/// </remarks>
public static class Multirate
{
    /// <summary>The largest factor accepted for the rate changes.</summary>
    public const int MaxFactor = 1024;

    /// <summary>The largest number of taps accepted for the resampler.</summary>
    public const int MaxTaps = 4096;

    // bound on output length times taps for the resampler (exact arithmetic)
    private const long MaxWork = 1L << 20;

    /// <summary>Keeps every <paramref name="factor"/>-th sample: $y[k] = x[Mk]$; the length is $\lfloor (N-1)/M \rfloor + 1$.</summary>
    /// <example><code>Multirate.Downsample(Sequence.Of(1, 2, 3, 4, 5), 2)  // (1, 3, 5)</code></example>
    /// <exception cref="ArgumentOutOfRangeException">The factor is outside 1 to 1024.</exception>
    public static Sequence Downsample(Sequence x, int factor)
    {
        ArgumentNullException.ThrowIfNull(x);
        CheckFactor(factor, nameof(factor));
        if (x.Length == 0) return x;
        var values = new List<Rational>((x.Length - 1) / factor + 1);
        for (int i = 0; i < x.Length; i += factor) values.Add(x[i]);
        return Sequence.From(values);
    }

    /// <summary>Inserts $L - 1$ zeros after every sample: $y[Lk] = x[k]$, other values zero; the length is $L N$.</summary>
    /// <example><code>Multirate.Upsample(Sequence.Of(1, 2), 2)  // (1, 0, 2, 0)</code></example>
    /// <exception cref="ArgumentOutOfRangeException">The factor is outside 1 to 1024.</exception>
    /// <exception cref="ArgumentException">The result would be longer than the sequence limit.</exception>
    public static Sequence Upsample(Sequence x, int factor)
    {
        ArgumentNullException.ThrowIfNull(x);
        CheckFactor(factor, nameof(factor));
        if ((long)x.Length * factor > Sequence.MaxLength) throw new ArgumentException($"The upsampled length is limited to {Sequence.MaxLength} values.", nameof(x));
        var values = new Rational[x.Length * factor];
        for (int i = 0; i < x.Length; i++) values[i * factor] = x[i];
        return Sequence.From(values);
    }

    /// <summary>
    /// Decimation by $M$: the anti-alias filter (default: the moving average of length $M$) followed by downsampling.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The factor is outside 1 to 1024.</exception>
    public static Sequence Decimate(Sequence x, int factor, DigitalFilter? antiAlias = null)
    {
        ArgumentNullException.ThrowIfNull(x);
        CheckFactor(factor, nameof(factor));
        var filter = antiAlias ?? DigitalFilter.MovingAverage(Math.Min(factor, DigitalFilter.MaxOrder + 1));
        return Downsample(filter.Apply(x), factor);
    }

    /// <summary>
    /// Interpolation by $L$: zero insertion, the anti-image filter (default: the moving average of length $L$, which holds each value) and the gain $L$
    /// that compensates the zeros. With the default filter, $(1, 2)$ becomes $(1, 1, 2, 2)$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The factor is outside 1 to 1024.</exception>
    public static Sequence Interpolate(Sequence x, int factor, DigitalFilter? antiImage = null)
    {
        ArgumentNullException.ThrowIfNull(x);
        CheckFactor(factor, nameof(factor));
        var filter = antiImage ?? DigitalFilter.MovingAverage(Math.Min(factor, DigitalFilter.MaxOrder + 1));
        return new Rational(factor) * filter.Apply(Upsample(x, factor));
    }

    /// <summary>
    /// Rational rate change by $L/M$ with the FIR filter <paramref name="taps"/> (unit DC gain expected; the output is multiplied by $L$).
    /// The output has length $\lfloor (N-1)L/M \rfloor + 1$ and is not delay compensated.
    /// </summary>
    /// <example><code>Multirate.Resample(Sequence.Of(1, 2, 3, 4), 2, 1, Sequence.Of(0.5, 0.5))  // (1, 1, 2, 2, 3, 3, 4)</code></example>
    /// <exception cref="ArgumentOutOfRangeException">The factors are outside 1 to 1024.</exception>
    /// <exception cref="ArgumentException">The taps are empty or longer than 4096, or the work $(\text{output} \times \text{taps})$ exceeds $2^{20}$.</exception>
    public static Sequence Resample(Sequence x, int up, int down, Sequence taps)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(taps);
        CheckFactor(up, nameof(up));
        CheckFactor(down, nameof(down));
        if (taps.Length == 0 || taps.Length > MaxTaps) throw new ArgumentException($"The number of taps must be between 1 and {MaxTaps}.", nameof(taps));
        if (x.Length == 0) return x;
        long outLength = (long)(x.Length - 1) * up / down + 1;
        if (outLength * taps.Length > MaxWork) throw new ArgumentException($"The output length times the number of taps is limited to {MaxWork}.", nameof(x));
        var y = new Rational[outLength];
        var factor = new Rational(up);
        for (int m = 0; m < y.Length; m++)
        {
            var sum = Rational.Zero;
            for (int j = 0; j < taps.Length; j++)
            {
                long i = (long)m * down - j;
                if (i < 0 || i % up != 0) continue;
                sum += taps[j] * x[(int)(i / up)];
            }
            y[m] = factor * sum;
        }
        return Sequence.From(y);
    }

    private static void CheckFactor(int factor, string name)
    {
        if (factor < 1 || factor > MaxFactor) throw new ArgumentOutOfRangeException(name, factor, $"The factor must be between 1 and {MaxFactor}.");
    }
}
