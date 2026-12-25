using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// Sampling-rate changes on exact sequences: downsampling, upsampling, decimation, interpolation and rational resampling
/// by $L/M$ (polyphase, without computing the zero-stuffed sequence).
/// </summary>
/// <remarks>
/// Downsampling by $M$ keeps $x[Mk]$; upsampling by $L$ inserts $L - 1$ zeros between samples. Decimation and interpolation
/// filter with an anti-alias or anti-image filter (default: the moving average of the factor, unit DC gain; a windowed sinc above 65). Causal filters
/// introduce a delay; <c>compensateDelay</c> removes it for symmetric FIR taps of odd length. The resampler computes $y[m] = L \sum_j h[j]\,x_{up}[Mm - j]$ with $x_{up}$ the zero-stuffed input,
/// in polyphase form: each output visits only the taps that meet
/// an input sample, so the cost is about $N T / M$ products, not the output length times $T$.
/// </remarks>
public static class Multirate
{
    /// <summary>The largest factor accepted for the rate changes.</summary>
    public const int MaxFactor = 1024;

    /// <summary>The largest number of taps accepted for the resampler.</summary>
    public const int MaxTaps = 4096;

    // bound on the products of taps and nonzero samples for the resampler (exact arithmetic)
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
    /// The windowed-sinc low-pass taps for a rate change by <paramref name="factor"/> (cutoff $1/(2M)$ cycles per sample, Hamming window,
    /// $T = \min(8M+1, 4095)$ taps), to about <paramref name="digits"/> decimals. The DC gain is exactly 1, and each of the $M$ polyphase
    /// branches (the taps $h[r], h[r+M], \dots$) sums to exactly $1/M$, so an interpolator holds a constant input exactly. The branch of the
    /// centre tap has that tap only: interpolation by $M$ reproduces the input samples. For $M = 1$ the result is the single tap 1.
    /// </summary>
    /// <remarks>
    /// The transition band is about $3.3/T$ cycles per sample wide, for $T = 8M+1$ from $0.3/M$ to $0.7/M$. Above $M = 511$ the tap limit
    /// shortens the filter and widens the band. Use the taps with <see cref="Resample"/>; they are the default of <see cref="Decimate"/> and
    /// <see cref="Interpolate"/> for factors above 65.
    /// </remarks>
    /// <example><code>Multirate.Resample(x, 1, 100, Multirate.AntiAliasFilter(100), compensateDelay: true)</code></example>
    /// <exception cref="ArgumentOutOfRangeException">The factor is outside 1 to 1024, or the digits are outside 1 to 500.</exception>
    public static Sequence AntiAliasFilter(int factor, int digits = RationalMath.DefaultDigits)
    {
        CheckFactor(factor, nameof(factor));
        Precise.CheckDigits(digits);
        if (factor == 1)
        {
            return Sequence.Of(1);
        }

        int length = Math.Min(8 * factor + 1, MaxTaps - 1);
        var h = FirDesign.LowPass(length, new Rational(1, 2 * factor), WindowType.Hamming, digits).ToArray();
        var share = new Rational(1, factor);
        int centre = length / 2;
        for (int r = 0; r < factor; r++)
        {
            int count = (length - 1 - r) / factor + 1;
            if (r == centre % factor)
            {
                // the sinc vanishes at the other multiples of M from the centre
                for (int j = r; j < length; j += factor)
                {
                    h[j] = j == centre ? share : Rational.Zero;
                }

                continue;
            }

            var sum = Rational.Zero;
            for (int j = r; j < length; j += factor)
            {
                sum += h[j];
            }

            var scale = share / sum;
            var rounded = Rational.Zero;
            for (int j = r; j < length; j += factor)
            {
                h[j] = RationalMath.Round(h[j] * scale, digits + 5);
                rounded += h[j];
            }

            // the rounding residue, spread evenly; mirrored branches have the same residue, so the symmetry stays
            var residue = (share - rounded) / count;
            for (int j = r; j < length; j += factor)
            {
                h[j] += residue;
            }
        }

        return Sequence.Of(h);
    }

    /// <summary>
    /// Decimation by $M$: the anti-alias filter (default: the moving average of length $M$, a windowed sinc for $M > 65$) followed by downsampling.
    /// </summary>
    /// <remarks>
    /// With <paramref name="compensateDelay"/> the output $y[k]$ is centred at the input time $kM$. The filter must then be an FIR
    /// filter with symmetric taps of odd length. The default is the centred moving average of length $M$ for odd $M$; for even $M$
    /// it has $M + 1$ taps $1/M$ whose two end taps are halved. Samples outside the input count as zero.
    /// Without compensation the default for $M \le 65$ is the causal moving average of length $M$; above 65, where a digital filter cannot
    /// have that length, it is the causal <see cref="AntiAliasFilter"/>, which delays the signal by half its length (about $4M$ input samples).
    /// </remarks>
    /// <example><code>Multirate.Decimate(Sequence.Of(1, 2, 3, 4, 5, 6), 3, compensateDelay: true)  // (1, 4)</code></example>
    /// <exception cref="ArgumentOutOfRangeException">The factor is outside 1 to 1024.</exception>
    /// <exception cref="ArgumentException">
    /// The delay is to be compensated and the filter is not a symmetric FIR filter of odd length, or the resampler needs more than $2^{20}$ products.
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

        if (antiAlias is null && factor > DigitalFilter.MaxOrder + 1)
        {
            return x.Length == 0 ? x : Convolve(x, 1, factor, AntiAliasFilter(factor), 0, (x.Length - 1) / factor + 1);
        }

        var filter = antiAlias ?? DigitalFilter.MovingAverage(factor);
        return Downsample(filter.Apply(x), factor);
    }

    /// <summary>
    /// Interpolation by $L$: zero insertion, the anti-image filter (default: the moving average of length $L$, which holds each value; a windowed sinc for $L > 65$) and the gain $L$
    /// that compensates the zeros. With the default filter, $(1, 2)$ becomes $(1, 1, 2, 2)$.
    /// </summary>
    /// <remarks>
    /// With <paramref name="compensateDelay"/> the output $y[m]$ belongs to the input time $m/L$ and has the same length $LN$. The
    /// filter must then be an FIR filter with symmetric taps of odd length. The default is the triangle $(L - |k|)/L^2$,
    /// $|k| \lt L$, which interpolates linearly; past the last sample the input counts as zero.
    /// Without compensation the default for $L \le 65$ is the moving average of length $L$; above 65 it is the causal
    /// <see cref="AntiAliasFilter"/>, which reproduces the input samples $4L$ outputs later (at most 2047) and holds constants exactly.
    /// </remarks>
    /// <example><code>Multirate.Interpolate(Sequence.Of(2, 4), 2, compensateDelay: true)  // (2, 3, 4, 2)</code></example>
    /// <exception cref="ArgumentOutOfRangeException">The factor is outside 1 to 1024.</exception>
    /// <exception cref="ArgumentException">
    /// The delay is to be compensated and the filter is not a symmetric FIR filter of odd length, or the resampler needs more than $2^{20}$ products.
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

        if (antiImage is null && factor > DigitalFilter.MaxOrder + 1)
        {
            return x.Length == 0 ? x : Convolve(x, factor, 1, AntiAliasFilter(factor), 0, (long)x.Length * factor);
        }

        var filter = antiImage ?? DigitalFilter.MovingAverage(factor);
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
    /// The taps are empty or longer than 4096, the output is longer than $2^{20}$, it needs more than $2^{20}$ products of taps and nonzero samples, or the delay is to be compensated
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

    // y[m] = up * sum_j taps[j] x_up[m * down + delay - j], in polyphase form: x_up is nonzero only at the positions i * up,
    // so the sum runs over the input samples i and takes the tap j = m * down + delay - i * up of each.
    private static Sequence Convolve(Sequence x, int up, int down, Sequence taps, int delay, long outLength)
    {
        if (outLength > Sequence.MaxLength)
        {
            throw new ArgumentException($"The output length is limited to {Sequence.MaxLength} values.", nameof(x));
        }

        // nonzero[i] = number of nonzero samples before index i, to count the products before computing them
        var nonzero = new int[x.Length + 1];
        for (int i = 0; i < x.Length; i++)
        {
            nonzero[i + 1] = nonzero[i] + (x[i].IsZero ? 0 : 1);
        }

        long work = 0;
        for (int m = 0; m < outLength; m++)
        {
            var (first, last) = Window((long)m * down + delay);
            if (first <= last)
            {
                work += nonzero[last + 1] - nonzero[first];
            }

            if (work > MaxWork)
            {
                throw new ArgumentException($"The number of products of taps and nonzero samples is limited to {MaxWork}.", nameof(x));
            }
        }

        var y = new Rational[outLength];
        var factor = new Rational(up);
        for (int m = 0; m < y.Length; m++)
        {
            long t = (long)m * down + delay;
            var (first, last) = Window(t);
            var sum = Rational.Zero;
            for (int i = first; i <= last; i++)
            {
                if (!x[i].IsZero)
                {
                    sum += taps[(int)(t - (long)i * up)] * x[i];
                }
            }

            y[m] = factor * sum;
        }

        return Sequence.From(y);

        // the input indices i with 0 <= t - i * up < taps.Length (empty if first > last); t >= 0
        (int First, int Last) Window(long t)
        {
            long first = t < taps.Length ? 0 : (t - taps.Length) / up + 1;
            long last = Math.Min(t / up, x.Length - 1);
            return first > last ? (0, -1) : ((int)first, (int)last);
        }
    }

    private static void CheckFactor(int factor, string name)
    {
        if (factor < 1 || factor > MaxFactor)
        {
            throw new ArgumentOutOfRangeException(name, factor, $"The factor must be between 1 and {MaxFactor}.");
        }
    }
}
