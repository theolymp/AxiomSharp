namespace AxiomSharp.SignalProcessing;

/// <summary>A one-sided power spectral density: <c>Power[k]</c> at <c>Frequency[k]</c>, $k = 0, \dots, N/2$.</summary>
public sealed record PowerSpectrum(double[] Frequency, double[] Power);

/// <summary>
/// Power spectral density estimates (floating point) with the FFT and the windows of <see cref="WindowFunctions"/>.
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

        return new PowerSpectrum(Frequencies(segmentLength, sampleRate), sum);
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
            if (k > 0 && k < n / 2)
            {
                power[k] *= 2;
            }
        }
        return new PowerSpectrum(Frequencies(n, sampleRate), power);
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
