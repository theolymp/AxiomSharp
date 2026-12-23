using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// Sampling-rate changes on exact sequences: downsampling, upsampling, decimation, interpolation and rational resampling
/// by $L/M$ (polyphase, without computing the zero-stuffed sequence).
/// </summary>
/// <remarks>
/// Downsampling by $M$ keeps $x[Mk]$; upsampling by $L$ inserts $L - 1$ zeros between samples. Decimation and interpolation
/// filter with an anti-alias or anti-image filter (default: the moving average of the factor, unit DC gain). Causal filters
/// introduce a delay; <c>compensateDelay</c> removes it for symmetric FIR taps of odd length. The resampler computes $y[m] = L \sum_j h[j]\,x_{up}[Mm - j]$ with $x_{up}$ the zero-stuffed input,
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
        if (x.Length == 0)
        {
            return x;
        }

        var values = new List<Rational>((x.Length - 1) / factor + 1);
        for (int i = 0; i < x.Length; i += factor)
        {
            values.Add(x[i]);
        }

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
        if ((long)x.Length * factor > Sequence.MaxLength)
        {
            throw new ArgumentException($"The upsampled length is limited to {Sequence.MaxLength} values.", nameof(x));
        }

        var values = new Rational[x.Length * factor];
        for (int i = 0; i < x.Length; i++)
        {
            values[i * factor] = x[i];
        }

        return Sequence.From(values);
    }

    /// <summary>
    /// Decimation by $M$: the anti-alias filter (default: the moving average of length $M$) followed by downsampling.
    /// </summary>
    /// <remarks>
    /// With <paramref name="compensateDelay"/> the output $y[k]$ is centred at the input time $kM$. The filter must then be an FIR
    /// filter with symmetric taps of odd length. The default is the centred moving average of length $M$ for odd $M$; for even $M$
    /// it has $M + 1$ taps $1/M$ whose two end taps are halved. Samples outside the input count as zero.
    /// </remarks>
    /// <example><code>Multirate.Decimate(Sequence.Of(1, 2, 3, 4, 5, 6), 3, compensateDelay: true)  // (1, 4)</code></example>
    /// <exception cref="ArgumentOutOfRangeException">The factor is outside 1 to 1024.</exception>
    /// <exception cref="ArgumentException">
    /// The delay is to be compensated and the filter is not a symmetric FIR filter of odd length, or the work exceeds $2^{20}$.
    /// </exception>
    public static Sequence Decimate(Sequence x, int factor, DigitalFilter? antiAlias = null, bool compensateDelay = false)
    {
        ArgumentNullException.ThrowIfNull(x);
        CheckFactor(factor, nameof(factor));
        if (compensateDelay)
        {
            Sequence taps;
            if (antiAlias is null)
            {
                var values = Enumerable.Repeat(new Rational(1, factor), factor + 1 - factor % 2).ToArray();
                if (factor % 2 == 0)
                {
                    values[0] = values[^1] = new Rational(1, 2 * factor);
                }

                taps = Sequence.From(values);
            }
            else
            {
                taps = FirTaps(antiAlias, nameof(antiAlias));
            }

            return Resample(x, 1, factor, taps, compensateDelay: true);
        }

        var filter = antiAlias ?? DigitalFilter.MovingAverage(Math.Min(factor, DigitalFilter.MaxOrder + 1));
        return Downsample(filter.Apply(x), factor);
    }

    /// <summary>
    /// Interpolation by $L$: zero insertion, the anti-image filter (default: the moving average of length $L$, which holds each value) and the gain $L$
    /// that compensates the zeros. With the default filter, $(1, 2)$ becomes $(1, 1, 2, 2)$.
    /// </summary>
    /// <remarks>
    /// With <paramref name="compensateDelay"/> the output $y[m]$ belongs to the input time $m/L$ and has the same length $LN$. The
    /// filter must then be an FIR filter with symmetric taps of odd length. The default is the triangle $(L - |k|)/L^2$,
    /// $|k| \lt L$, which interpolates linearly; past the last sample the input counts as zero.
    /// </remarks>
    /// <example><code>Multirate.Interpolate(Sequence.Of(2, 4), 2, compensateDelay: true)  // (2, 3, 4, 2)</code></example>
    /// <exception cref="ArgumentOutOfRangeException">The factor is outside 1 to 1024.</exception>
    /// <exception cref="ArgumentException">
    /// The delay is to be compensated and the filter is not a symmetric FIR filter of odd length, or the work exceeds $2^{20}$.
    /// </exception>
    public static Sequence Interpolate(Sequence x, int factor, DigitalFilter? antiImage = null, bool compensateDelay = false)
    {
        ArgumentNullException.ThrowIfNull(x);
        CheckFactor(factor, nameof(factor));
        if (compensateDelay)
        {
            var taps = antiImage is null
                ? Sequence.From(Enumerable.Range(1 - factor, 2 * factor - 1)
                    .Select(k => new Rational(factor - Math.Abs(k), (long)factor * factor)).ToArray())
                : FirTaps(antiImage, nameof(antiImage));
            int delay = SymmetricDelay(taps, nameof(antiImage));
            return x.Length == 0 ? x : Convolve(x, factor, 1, taps, delay, (long)x.Length * factor);
        }

        var filter = antiImage ?? DigitalFilter.MovingAverage(Math.Min(factor, DigitalFilter.MaxOrder + 1));
        return new Rational(factor) * filter.Apply(Upsample(x, factor));
    }

    private static Sequence FirTaps(DigitalFilter filter, string name)
    {
        if (filter.Denominator.Degree != 0 || filter.Numerator.IsZero)
        {
            throw new ArgumentException("Delay compensation needs a nonzero FIR filter.", name);
        }

        // The polynomial drops trailing zero taps; symmetric taps have as many of them as leading zeros.
        var coefficients = filter.Numerator.Coefficients.ToArray();
        int leadingZeros = 0;
        while (coefficients[leadingZeros].IsZero)
        {
            leadingZeros++;
        }

        return Sequence.From([.. coefficients, .. Enumerable.Repeat(Rational.Zero, leadingZeros)]);
    }

    private static int SymmetricDelay(Sequence taps, string name)
    {
        bool symmetric = taps.Length % 2 == 1;
        for (int j = 0; symmetric && j < taps.Length / 2; j++)
        {
            symmetric = taps[j] == taps[taps.Length - 1 - j];
        }

        if (!symmetric)
        {
            throw new ArgumentException("Delay compensation needs symmetric taps of odd length.", name);
        }

        return taps.Length / 2;
    }

    /// <summary>
    /// Rational rate change by $L/M$ with the FIR filter <paramref name="taps"/> (unit DC gain expected; the output is multiplied by $L$).
    /// The output has length $\lfloor (N-1)L/M \rfloor + 1$.
    /// </summary>
    /// <remarks>
    /// With <paramref name="compensateDelay"/> the delay $D = (T-1)/2$ of $T$ symmetric taps (at the upsampled rate) is removed:
    /// $y[m] = L \sum_j h[j]\,x_{up}[Mm + D - j]$, so that $y[m]$ belongs to the input time $mM/L$.
    /// </remarks>
    /// <example><code>Multirate.Resample(Sequence.Of(1, 2, 3, 4), 2, 1, Sequence.Of(0.5, 0.5))  // (1, 1, 2, 2, 3, 3, 4)</code></example>
    /// <exception cref="ArgumentOutOfRangeException">The factors are outside 1 to 1024.</exception>
    /// <exception cref="ArgumentException">
    /// The taps are empty or longer than 4096, the work $(\text{output} \times \text{taps})$ exceeds $2^{20}$, or the delay is to be compensated
    /// and the taps are not symmetric with odd length.
    /// </exception>
    public static Sequence Resample(Sequence x, int up, int down, Sequence taps, bool compensateDelay = false)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(taps);
        CheckFactor(up, nameof(up));
        CheckFactor(down, nameof(down));
        if (taps.Length == 0 || taps.Length > MaxTaps)
        {
            throw new ArgumentException($"The number of taps must be between 1 and {MaxTaps}.", nameof(taps));
        }

        int delay = compensateDelay ? SymmetricDelay(taps, nameof(taps)) : 0;
        return x.Length == 0 ? x : Convolve(x, up, down, taps, delay, (long)(x.Length - 1) * up / down + 1);
    }

    // y[m] = up * sum_j taps[j] x_up[m * down + delay - j]
    private static Sequence Convolve(Sequence x, int up, int down, Sequence taps, int delay, long outLength)
    {
        if (outLength > Sequence.MaxLength || outLength * taps.Length > MaxWork)
        {
            throw new ArgumentException($"The output length times the number of taps is limited to {MaxWork}.", nameof(x));
        }

        var y = new Rational[outLength];
        var factor = new Rational(up);
        for (int m = 0; m < y.Length; m++)
        {
            var sum = Rational.Zero;
            for (int j = 0; j < taps.Length; j++)
            {
                long i = (long)m * down + delay - j;
                if (i < 0 || i % up != 0 || i / up >= x.Length)
                {
                    continue;
                }

                sum += taps[j] * x[(int)(i / up)];
            }
            y[m] = factor * sum;
        }
        return Sequence.From(y);
    }

    private static void CheckFactor(int factor, string name)
    {
        if (factor < 1 || factor > MaxFactor)
        {
            throw new ArgumentOutOfRangeException(name, factor, $"The factor must be between 1 and {MaxFactor}.");
        }
    }
}
