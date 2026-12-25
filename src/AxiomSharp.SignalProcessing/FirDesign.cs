using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// FIR filter design by the window method: the ideal impulse response $2 f_c\,\mathrm{sinc}(2 f_c (n - M/2))$
/// of a low-pass with cutoff $f_c$ (cycles per sample, $0 &lt; f_c &lt; 0.5$) is multiplied by a window; $M = $ taps $- 1$.
/// The coefficients are symmetric (linear phase). With <see cref="Rational"/> cutoffs the taps are a <see cref="Sequence"/> accurate to the
/// requested digits (pass <c>h.Values</c> to <see cref="DigitalFilter.Fir"/>); with <c>double</c> cutoffs they are computed in floating point
/// (use <see cref="DigitalFilter.FromApproximation"/> for analysis).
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

    /// <summary>The largest number of taps of the high-precision designs.</summary>
    public const int MaxExactTaps = 4096;

    /// <summary>
    /// The low-pass with coefficients to <paramref name="digits"/> decimals; the DC gain $\sum h[n]$ is exactly 1.
    /// <c>LowPass(5, new Rational(1, 4), WindowType.Rectangular)</c> uses the ideal taps $\sin(\pi x/2)/(\pi x)$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Taps outside 1 to 4096, cutoff outside (0, 0.5), or digits out of range.</exception>
    /// <exception cref="ArgumentException">The window removes every tap (Hann or Bartlett with two taps).</exception>
    public static Sequence LowPass(int taps, Rational cutoff, WindowType window = WindowType.Hamming, int digits = RationalMath.DefaultDigits)
    {
        CheckExact(taps, cutoff, digits);
        var h = Ideal(taps, cutoff, window, digits + 10);
        var sum = Sum(h);
        if (!sum.IsZero && Precise.Magnitude(sum) > 3 && Rational.Abs(sum) < 1)
        {
            // the normalisation amplifies the error by 1 / sum
            h = Ideal(taps, cutoff, window, digits + 10 + Precise.Magnitude(sum));
            sum = Sum(h);
        }

        if (sum.IsZero)
        {
            throw new ArgumentException("The window removes every tap; use more taps.", nameof(taps));
        }

        for (int n = 0; n < h.Length; n++)
        {
            h[n] /= sum;
        }

        return Sequence.Of(h);
    }

    /// <summary>The high-pass by spectral inversion (odd number of taps); the DC gain is exactly 0.</summary>
    public static Sequence HighPass(int taps, Rational cutoff, WindowType window = WindowType.Hamming, int digits = RationalMath.DefaultDigits)
    {
        if (taps % 2 == 0)
        {
            throw new ArgumentException("A high-pass FIR needs an odd number of taps.", nameof(taps));
        }

        var h = LowPass(taps, cutoff, window, digits).ToArray();
        for (int n = 0; n < h.Length; n++)
        {
            h[n] = -h[n];
        }

        h[(taps - 1) / 2] += 1;
        return Sequence.Of(h);
    }

    /// <summary>A band-pass between two cutoffs with gain 1 at the centre frequency $(f_1 + f_2)/2$, to <paramref name="digits"/> decimals.</summary>
    public static Sequence BandPass(int taps, Rational lower, Rational upper, WindowType window = WindowType.Hamming, int digits = RationalMath.DefaultDigits)
    {
        if (lower >= upper)
        {
            throw new ArgumentException("The lower cutoff must be below the upper one.", nameof(lower));
        }

        CheckExact(taps, lower, digits);
        CheckExact(taps, upper, digits);
        var h = (LowPass(taps, upper, window, digits + 5) - LowPass(taps, lower, window, digits + 5)).ToArray();
        // symmetric taps: |H| is the absolute value of the real amplitude sum h[n] cos(2 pi f (n - M/2))
        var centre = (lower + upper) * Precise.Half;
        var amplitude = Rational.Zero;
        for (int n = 0; n < taps; n++)
        {
            amplitude += h[n] * Precise.CosTurn(centre * new Rational(2 * n - (taps - 1), 2), digits + 10);
        }

        var gain = RationalMath.Round(Rational.Abs(amplitude), digits + 10);
        if (gain.IsZero)
        {
            throw new ArgumentException("The band-pass has no gain at its centre; use more taps.", nameof(taps));
        }

        for (int n = 0; n < taps; n++)
        {
            h[n] /= gain;
        }

        return Sequence.Of(h);
    }

    /// <summary>The magnitude $|H(e^{j 2\pi f})|$ of exact taps at a rational frequency, to <paramref name="digits"/> decimals.</summary>
    public static Rational Gain(Sequence h, Rational frequency, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(h);
        var bound = Rational.One;
        foreach (var v in h.Values)
        {
            bound += Rational.Abs(v);
        }

        int work = digits + 5 + Precise.Magnitude(bound);
        Rational re = 0, im = 0;
        for (int n = 0; n < h.Length; n++)
        {
            re += h[n] * Precise.CosTurn(frequency * n, work);
            im += h[n] * Precise.SinTurn(frequency * n, work);
        }

        return RationalMath.Sqrt(re * re + im * im, digits);
    }

    private static void CheckExact(int taps, Rational cutoff, int digits)
    {
        if (taps < 1 || taps > MaxExactTaps)
        {
            throw new ArgumentOutOfRangeException(nameof(taps), taps, $"The number of taps must be between 1 and {MaxExactTaps}.");
        }

        if (!(cutoff.IsPositive && cutoff < Precise.Half))
        {
            throw new ArgumentOutOfRangeException(nameof(cutoff), cutoff, "The cutoff must be in (0, 0.5) cycles per sample.");
        }

        Precise.CheckDigits(digits);
    }

    private static Rational[] Ideal(int taps, Rational fc, WindowType window, int digits)
    {
        var w = WindowFunctions.Exact(window, taps, digits);
        var pi = RationalMath.Pi(digits + 5);
        var h = new Rational[taps];
        for (int n = 0; n < (taps + 1) / 2; n++)
        {
            var x = new Rational(2 * n - (taps - 1), 2);
            var ideal = x.IsZero ? 2 * fc : RationalMath.Round(Precise.SinTurn(fc * x, digits) / (pi * x), digits);
            h[n] = h[taps - 1 - n] = RationalMath.Round(ideal * w[n], digits);
        }

        return h;
    }

    private static Rational Sum(Rational[] h)
    {
        var sum = Rational.Zero;
        foreach (var v in h)
        {
            sum += v;
        }

        return sum;
    }
}
