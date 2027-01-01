using System.Runtime.InteropServices;
using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>A one-sided power spectral density: <c>Power[k]</c> at <c>Frequency[k]</c>, $k = 0, \dots, N/2$.</summary>
public sealed partial record PowerSpectrum(ImmutableArray<double> Frequency, ImmutableArray<double> Power)
{
    /// <summary>
    /// The mean square of the signal within the band, $\sum_{f_{lo}\le f_k\le f_{hi}} P_k\,\Delta f$; over all frequencies it is the
    /// mean square of the signal (weighted with $w_n^2$ for a window). The spectrum needs at least two bins.
    /// </summary>
    public double BandMeanSquare(double low = 0, double high = double.PositiveInfinity)
    {
        if (!(low <= high))
        {
            throw new ArgumentException("The band limits must be ordered.", nameof(low));
        }

        double step = Step();
        double sum = 0;
        for (int k = 0; k < Power.Length; k++)
        {
            if (Frequency[k] >= low && Frequency[k] <= high)
            {
                sum += Power[k];
            }
        }

        return sum * step;
    }

    /// <summary>The RMS within the band, the square root of <see cref="BandMeanSquare"/>.</summary>
    public double BandRms(double low = 0, double high = double.PositiveInfinity) => Math.Sqrt(BandMeanSquare(low, high));

    internal double Step() => Frequency.Length >= 2 && Frequency.Length == Power.Length
        ? Frequency[1] - Frequency[0]
        : throw new InvalidOperationException("The spectrum needs at least two bins.");
}

/// <summary>A one-sided power spectral density of a rational signal: <c>Power[k]</c> at <c>Frequency[k]</c>, $k = 0, \dots, \lfloor N/2 \rfloor$.</summary>
public sealed record ExactPowerSpectrum(Sequence Frequency, Sequence Power)
{
    /// <summary>
    /// The mean square of the signal within the band, $\sum_{f_{lo}\le f_k\le f_{hi}} P_k\,\Delta f$ (all frequencies by default).
    /// It is as accurate as the values of the spectrum (exact where they are). The spectrum needs at least two bins.
    /// </summary>
    public Rational BandMeanSquare(Rational? low = null, Rational? high = null)
    {
        if (low is { } a && high is { } b && a > b)
        {
            throw new ArgumentException("The band limits must be ordered.", nameof(low));
        }

        var step = Step();
        var sum = Rational.Zero;
        for (int k = 0; k < Power.Length; k++)
        {
            if ((low is null || Frequency[k] >= low) && (high is null || Frequency[k] <= high))
            {
                sum += Power[k];
            }
        }

        return sum * step;
    }

    /// <summary>The RMS within the band to <paramref name="digits"/> decimals.</summary>
    public Rational BandRms(int digits, Rational? low = null, Rational? high = null)
    {
        Precise.CheckDigits(digits);
        return RationalMath.Sqrt(BandMeanSquare(low, high), digits);
    }

    internal Rational Step() => Frequency.Length >= 2 && Frequency.Length == Power.Length
        ? Frequency[1] - Frequency[0]
        : throw new InvalidOperationException("The spectrum needs at least two bins.");
}

/// <summary>
/// Power spectral density estimates (rational, or floating point with the FFT) with the FFT and the windows of <see cref="WindowFunctions"/>.
/// </summary>
/// <remarks>
/// With window $w$ and $U = \sum_n w_n^2$, the periodogram of a segment of length $N$ is $P_k = \frac{2}{f_s U}\lvert\sum_n w_n x_n e^{-2\pi j kn/N}\rvert^2$
/// for $0 &lt; k &lt; N/2$ (the factor 2 folds the negative frequencies; $P_0$ and $P_{N/2}$ are not doubled). Then
/// $\sum_k P_k\,\Delta f = \sum_n w_n^2 x_n^2 / U$, which is the mean square of $x$ for a rectangular window.
/// Welch's method averages the periodograms of segments of length $L$ taken every $L - \lfloor \text{overlap}\,L \rfloor$ samples.
/// </remarks>
public static class SpectralEstimation
{
    /// <summary>The largest segment or signal length accepted (the FFT limit).</summary>
    public const int MaxLength = 1 << 20;

    /// <summary>
    /// The periodogram of a real signal of length $N$ (any length up to $2^{18}$, or a power of two up to $2^{20}$).
    /// </summary>
    /// <param name="x">The samples.</param>
    /// <param name="sampleRate">The sampling frequency $f_s$; frequencies are $k f_s / N$.</param>
    /// <param name="window">The data window (rectangular by default, for which the periodogram of $\cos(2\pi k_0 n/N)$ at $k_0 = 1$, $N = 8$ is $P_1 = 4$ at $f_s = 1$).</param>
    /// <exception cref="ArgumentException">The length is not a power of two or exceeds $2^{20}$.</exception>
    public static PowerSpectrum Periodogram(ReadOnlySpan<double> x, double sampleRate = 1, WindowType window = WindowType.Rectangular)
    {
        CheckRate(sampleRate);
        var w = WindowFunctions.Create(window, x.Length);
        return Estimate(x, w, sampleRate);
    }

    /// <summary>
    /// Welch's averaged periodogram with segments of length <paramref name="segmentLength"/> and the given overlap fraction in [0, 1).
    /// </summary>
    /// <remarks>The default Hann window and 50 % overlap are the usual choice. A signal shorter than one segment is rejected.</remarks>
    /// <exception cref="ArgumentException">The segment length is not a power of two, exceeds the signal, or the signal exceeds $2^{20}$.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The overlap is outside [0, 1) or the sample rate is not positive.</exception>
    public static PowerSpectrum Welch(ReadOnlySpan<double> x, int segmentLength, double overlap = 0.5, double sampleRate = 1, WindowType window = WindowType.Hann)
    {
        CheckRate(sampleRate);
        if (!(overlap >= 0 && overlap < 1))
        {
            throw new ArgumentOutOfRangeException(nameof(overlap), overlap, "The overlap must be in [0, 1).");
        }

        if (segmentLength < 1 || segmentLength > MaxLength)
        {
            throw new ArgumentException("The segment length must be between 1 and 2^20.", nameof(segmentLength));
        }

        if (x.Length > MaxLength)
        {
            throw new ArgumentException("The signal length is limited to 2^20.", nameof(x));
        }

        if (x.Length < segmentLength)
        {
            throw new ArgumentException("The signal must contain at least one segment.", nameof(x));
        }

        int hop = Math.Max(1, segmentLength - (int)(overlap * segmentLength));
        var w = WindowFunctions.Create(window, segmentLength);
        var sum = new double[segmentLength / 2 + 1];
        int count = 0;
        for (int start = 0; start + segmentLength <= x.Length; start += hop, count++)
        {
            var p = Estimate(x.Slice(start, segmentLength), w, sampleRate).Power;
            for (int k = 0; k < sum.Length; k++)
            {
                sum[k] += p[k];
            }
        }
        for (int k = 0; k < sum.Length; k++)
        {
            sum[k] /= count;
        }

        return new PowerSpectrum(ImmutableCollectionsMarshal.AsImmutableArray(Frequencies(segmentLength, sampleRate)), ImmutableCollectionsMarshal.AsImmutableArray(sum));
    }

    /// <summary>
    /// The periodogram of a function sampled at $t = $ <paramref name="from"/> $ + n / f_s$ for $t \lt $ <paramref name="to"/>.
    /// The sample rate $f_s$ is the number of samples per unit of $t$ (second, day, metre), frequencies are cycles per that unit.
    /// The number of samples must be a power of two, as for measured samples.
    /// </summary>
    /// <remarks>The function is evaluated in <see cref="double"/>; the sample times are computed exactly and then rounded.</remarks>
    /// <exception cref="ArgumentException">The number of samples is not allowed or a value is not finite.</exception>
    public static PowerSpectrum Periodogram(Func<double, double> f, Rational from, Rational to, Rational sampleRate, WindowType window = WindowType.Rectangular) =>
        Periodogram(Sampling.Sample(f, from, to, sampleRate), sampleRate.ToDouble(), window);

    /// <summary>The periodogram of an expression in <paramref name="t"/> (see the overload for a function).</summary>
    public static PowerSpectrum Periodogram(Expression f, VariableExpression t, Rational from, Rational to, Rational sampleRate,
        WindowType window = WindowType.Rectangular) => Periodogram(Sampling.Function(f, t), from, to, sampleRate, window);

    /// <summary>Welch's estimate of a function sampled as in <see cref="Periodogram(Func{double, double}, Rational, Rational, Rational, WindowType)"/>.</summary>
    public static PowerSpectrum Welch(Func<double, double> f, Rational from, Rational to, Rational sampleRate, int segmentLength, double overlap = 0.5,
        WindowType window = WindowType.Hann) => Welch(Sampling.Sample(f, from, to, sampleRate), segmentLength, overlap, sampleRate.ToDouble(), window);

    /// <summary>Welch's estimate of an expression in <paramref name="t"/>.</summary>
    public static PowerSpectrum Welch(Expression f, VariableExpression t, Rational from, Rational to, Rational sampleRate, int segmentLength,
        double overlap = 0.5, WindowType window = WindowType.Hann) => Welch(Sampling.Function(f, t), from, to, sampleRate, segmentLength, overlap, window);

    /// <summary>The largest segment length of the rational estimates ($O(N^2)$ rational operations).</summary>
    public const int MaxExactLength = Dft.MaxPreciseLength;

    /// <summary>
    /// The periodogram of a rational signal of length 1 to 2048 from the autocorrelation $r$ of the windowed samples,
    /// $\lvert Y_k\rvert^2 = r_0 + 2\sum_{l \ge 1} r_l \cos(2\pi kl/N)$, without complex arithmetic. The values are exact where the window
    /// and the cosines are rational (rectangular or Bartlett window with $N \in \{1, 2, 3, 4, 6\}$), otherwise accurate to
    /// <paramref name="digits"/> decimals. The frequencies $k f_s/N$ are exact.
    /// </summary>
    /// <exception cref="ArgumentException">The length is out of range or the window has zero energy.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The sample rate is not positive, or digits are outside 1 to 500.</exception>
    public static ExactPowerSpectrum Periodogram(Sequence x, Rational? sampleRate = null, WindowType window = WindowType.Rectangular,
        int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(x);
        var rate = CheckExact(x.Length, sampleRate, digits);
        return new ExactPowerSpectrum(Frequencies(x.Length, rate), Sequence.Of(Estimate(x, rate, window, digits)));
    }

    /// <summary>
    /// Welch's averaged periodogram of a rational signal with segments of length 1 to 2048 and an overlap fraction in [0, 1)
    /// (one half by default), accurate to <paramref name="digits"/> decimals.
    /// </summary>
    /// <exception cref="ArgumentException">The segment length is out of range or exceeds the signal.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The overlap or sample rate is out of range, or digits are outside 1 to 500.</exception>
    public static ExactPowerSpectrum Welch(Sequence x, int segmentLength, Rational? overlap = null, Rational? sampleRate = null,
        WindowType window = WindowType.Hann, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(x);
        var rate = CheckExact(segmentLength, sampleRate, digits);
        var fraction = overlap ?? Precise.Half;
        if (fraction.IsNegative || fraction >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(overlap), fraction, "The overlap must be in [0, 1).");
        }

        if (x.Length < segmentLength)
        {
            throw new ArgumentException("The signal must contain at least one segment.", nameof(x));
        }

        int hop = Math.Max(1, segmentLength - (int)Rational.Floor(fraction * segmentLength).Numerator);
        var sum = new Rational[segmentLength / 2 + 1];
        Array.Fill(sum, Rational.Zero);
        int count = 0;
        for (int start = 0; start + segmentLength <= x.Length; start += hop, count++)
        {
            var p = Estimate(Sequence.Of(x.Values.Slice(start, segmentLength)), rate, window, digits + 2);
            for (int k = 0; k < sum.Length; k++)
            {
                sum[k] += p[k];
            }
        }

        bool exact = IsExact(segmentLength, window);
        return new ExactPowerSpectrum(Frequencies(segmentLength, rate),
            Sequence.Of([.. sum.Select(s => exact ? s / count : RationalMath.Round(s / count, digits))]));
    }

    private static bool IsExact(int n, WindowType window) =>
        n is 1 or 2 or 3 or 4 or 6 && window is WindowType.Rectangular or WindowType.Bartlett;

    private static Rational CheckExact(int length, Rational? sampleRate, int digits)
    {
        Precise.CheckDigits(digits);
        if (length < 1 || length > MaxExactLength)
        {
            throw new ArgumentException($"The segment length must be between 1 and {MaxExactLength}.", nameof(length));
        }

        var rate = sampleRate ?? Rational.One;
        return rate.IsPositive ? rate : throw new ArgumentOutOfRangeException(nameof(sampleRate), rate, "The sample rate must be positive.");
    }

    private static Sequence Frequencies(int n, Rational sampleRate) =>
        Sequence.Of([.. Enumerable.Range(0, n / 2 + 1).Select(k => sampleRate * new Rational(k, n))]);

    private static Rational[] Estimate(Sequence x, Rational sampleRate, WindowType window, int digits)
    {
        int n = x.Length;
        int work = digits + 2 * Precise.Magnitude(n * Precise.Peak(x)) + Precise.Magnitude(sampleRate) + 8;
        var w = WindowFunctions.Exact(window, n, work);
        var u = w.Energy;
        if (u.IsZero)
        {
            throw new ArgumentException("The window must have a nonzero energy.", nameof(window));
        }

        var y = new Rational[n];
        for (int i = 0; i < n; i++)
        {
            y[i] = x[i] * w[i];
        }

        var r = new Rational[n];
        for (int l = 0; l < n; l++)
        {
            var sum = Rational.Zero;
            for (int i = 0; i + l < n; i++)
            {
                sum += y[i] * y[i + l];
            }

            r[l] = sum;
        }

        var cos = Precise.CosTable(n, work);
        bool exact = IsExact(n, window);
        var power = new Rational[n / 2 + 1];
        for (int k = 0; k < power.Length; k++)
        {
            var sum = r[0];
            for (int l = 1; l < n; l++)
            {
                sum += 2 * r[l] * cos[(int)((long)k * l % n)];
            }

            var p = Precise.Positive(sum) / (sampleRate * u);
            if (k > 0 && 2 * k < n)
            {
                p *= 2;
            }

            power[k] = exact ? p : RationalMath.Round(p, digits);
        }

        return power;
    }

    private static PowerSpectrum Estimate(ReadOnlySpan<double> x, double[] w, double sampleRate)
    {
        int n = x.Length;
        var windowed = new double[n];
        double u = 0;
        for (int i = 0; i < n; i++)
        {
            windowed[i] = x[i] * w[i];
            u += w[i] * w[i];
        }
        if (u == 0)
        {
            throw new ArgumentException("The window must have a nonzero energy.");
        }

        var spectrum = Fft.Transform(windowed);
        var power = new double[n / 2 + 1];
        for (int k = 0; k < power.Length; k++)
        {
            double p = spectrum[k].Real * spectrum[k].Real + spectrum[k].Imaginary * spectrum[k].Imaginary;
            power[k] = p / (sampleRate * u);
            if (k > 0 && 2 * k < n)
            {
                power[k] *= 2;
            }
        }
        return new PowerSpectrum(ImmutableCollectionsMarshal.AsImmutableArray(Frequencies(n, sampleRate)), ImmutableCollectionsMarshal.AsImmutableArray(power));
    }

    private static double[] Frequencies(int n, double sampleRate) => [.. Enumerable.Range(0, n / 2 + 1).Select(k => k * sampleRate / n)];

    private static void CheckRate(double sampleRate)
    {
        if (!(sampleRate > 0 && double.IsFinite(sampleRate)))
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "The sample rate must be positive and finite.");
        }
    }
}
