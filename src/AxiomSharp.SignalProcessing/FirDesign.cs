using System.Numerics;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// FIR filter design by the window method (floating point): the ideal impulse response $2 f_c\,\mathrm{sinc}(2 f_c (n - M/2))$
/// of a low-pass with cutoff $f_c$ (cycles per sample, $0 &lt; f_c &lt; 0.5$) is multiplied by a window; $M = $ taps $- 1$.
/// The coefficients are symmetric (linear phase). Use <see cref="DigitalFilter.FromApproximation"/> for exact analysis of the result.
/// </summary>
public static class FirDesign
{
    private const int MaxTaps = 1 << 16;

    private static void Check(int taps, string name)
    {
        if (taps < 1 || taps > MaxTaps)
        {
            throw new ArgumentOutOfRangeException(name, taps, $"The number of taps must be between 1 and {MaxTaps}.");
        }
    }

    private static void CheckCutoff(double f, string name)
    {
        if (!(f > 0 && f < 0.5))
        {
            throw new ArgumentOutOfRangeException(name, f, "The cutoff must be in (0, 0.5) cycles per sample.");
        }
    }

    private static double[] Ideal(int taps, double fc, WindowType window)
    {
        var w = WindowFunctions.Create(window, taps);
        var h = new double[taps];
        double mid = (taps - 1) / 2.0;
        for (int n = 0; n < taps; n++)
        {
            double x = n - mid;
            h[n] = (x == 0 ? 2 * fc : Math.Sin(2 * Math.PI * fc * x) / (Math.PI * x)) * w[n];
        }
        return h;
    }

    /// <summary>A low-pass filter with unit DC gain ($\sum h[n] = 1$).</summary>
    public static double[] LowPass(int taps, double cutoff, WindowType window = WindowType.Hamming)
    {
        Check(taps, nameof(taps));
        CheckCutoff(cutoff, nameof(cutoff));
        var h = Ideal(taps, cutoff, window);
        double sum = h.Sum();
        for (int n = 0; n < h.Length; n++)
        {
            h[n] /= sum;
        }

        return h;
    }

    /// <summary>A high-pass filter by spectral inversion of the low-pass (zero DC gain); the number of taps must be odd.</summary>
    public static double[] HighPass(int taps, double cutoff, WindowType window = WindowType.Hamming)
    {
        if (taps % 2 == 0)
        {
            throw new ArgumentException("A high-pass FIR needs an odd number of taps.", nameof(taps));
        }

        var h = LowPass(taps, cutoff, window);
        for (int n = 0; n < h.Length; n++)
        {
            h[n] = -h[n];
        }

        h[(taps - 1) / 2] += 1;
        return h;
    }

    /// <summary>A band-pass filter between two cutoffs with unit gain at the centre frequency $(f_1 + f_2)/2$.</summary>
    public static double[] BandPass(int taps, double lower, double upper, WindowType window = WindowType.Hamming)
    {
        Check(taps, nameof(taps));
        CheckCutoff(lower, nameof(lower));
        CheckCutoff(upper, nameof(upper));
        if (lower >= upper)
        {
            throw new ArgumentException("The lower cutoff must be below the upper one.", nameof(lower));
        }

        var a = LowPass(taps, upper, window);
        var b = LowPass(taps, lower, window);
        var h = new double[taps];
        for (int n = 0; n < taps; n++)
        {
            h[n] = a[n] - b[n];
        }

        double gain = Gain(h, (lower + upper) / 2);
        for (int n = 0; n < taps; n++)
        {
            h[n] /= gain;
        }

        return h;
    }

    /// <summary>The magnitude $|H(e^{j 2\pi f})|$ of an FIR filter at a frequency $f$ in cycles per sample.</summary>
    public static double Gain(ReadOnlySpan<double> h, double frequency)
    {
        if (!double.IsFinite(frequency))
        {
            throw new ArgumentOutOfRangeException(nameof(frequency));
        }

        Complex sum = Complex.Zero;
        for (int n = 0; n < h.Length; n++)
        {
            sum += h[n] * Complex.FromPolarCoordinates(1, -2 * Math.PI * frequency * n);
        }

        return sum.Magnitude;
    }
}
