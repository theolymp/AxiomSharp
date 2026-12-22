using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// The discrete Fourier transform $X[k] = \sum_{n=0}^{N-1} x[n]\,e^{-2\pi j kn/N}$: exact for short sequences
/// (roots of unity as cyclotomic numbers) and in floating point for any length.
/// </summary>
public static class Dft
{
    /// <summary>The longest sequence of the exact transform.</summary>
    public const int MaxExactLength = 8;

    /// <summary>The longest sequence of the direct $O(N^2)$ floating-point transform (use <see cref="Fft"/> beyond).</summary>
    public const int MaxDirectLength = 1 << 13;

    /// <summary>
    /// The exact DFT of a rational sequence of length 1 to 8: <c>Dft.Exact([1, 2, 3, 4])</c> is $[10, -2+2j, -2, -2-2j]$.
    /// </summary>
    /// <exception cref="ArgumentException">Length outside 1 to 8.</exception>
    public static CyclotomicNumber[] Exact(ReadOnlySpan<Rational> x)
    {
        CheckExact(x.Length);
        int n = x.Length;
        Steps.AddFormula("Exact DFT", $@"X[k] = \sum_{{m=0}}^{{{n - 1}}} x[m]\,\zeta^{{-km}},\quad \zeta = e^{{2\pi j/{n}}}");
        var result = new CyclotomicNumber[n];
        for (int k = 0; k < n; k++)
        {
            var sum = CyclotomicNumber.Zero;
            for (int m = 0; m < n; m++)
                sum += x[m] * CyclotomicNumber.RootOfUnity(((-k * m) % n + n) % n, n);
            result[k] = sum;
        }
        return result;
    }

    /// <summary>The exact inverse DFT $x[n] = \frac{1}{N}\sum_k X[k]\,e^{2\pi j kn/N}$ (length 1 to 8).</summary>
    public static CyclotomicNumber[] InverseExact(ReadOnlySpan<CyclotomicNumber> spectrum)
    {
        CheckExact(spectrum.Length);
        int n = spectrum.Length;
        var result = new CyclotomicNumber[n];
        for (int m = 0; m < n; m++)
        {
            var sum = CyclotomicNumber.Zero;
            for (int k = 0; k < n; k++) sum += spectrum[k] * CyclotomicNumber.RootOfUnity((k * m) % n, n);
            result[m] = new Rational(1, n) * sum;
        }
        return result;
    }

    private static void CheckExact(int length)
    {
        if (length < 1 || length > MaxExactLength) throw new ArgumentException($"The exact DFT is limited to lengths 1 to {MaxExactLength}; use Transform for longer sequences.");
    }

    /// <summary>The floating-point DFT by the direct sum ($O(N^2)$, length up to 8192).</summary>
    public static Complex[] Transform(ReadOnlySpan<Complex> x) => Direct(x, -1);

    /// <summary>The floating-point DFT of a real sequence.</summary>
    public static Complex[] Transform(ReadOnlySpan<double> x)
    {
        var c = new Complex[x.Length];
        for (int i = 0; i < c.Length; i++) c[i] = x[i];
        return Direct(c, -1);
    }

    /// <summary>The inverse floating-point DFT (direct sum).</summary>
    public static Complex[] Inverse(ReadOnlySpan<Complex> spectrum)
    {
        var r = Direct(spectrum, 1);
        for (int i = 0; i < r.Length; i++) r[i] /= r.Length;
        return r;
    }

    private static Complex[] Direct(ReadOnlySpan<Complex> x, int sign)
    {
        if (x.Length > MaxDirectLength) throw new ArgumentException($"The direct DFT is limited to {MaxDirectLength} samples; use Fft.");
        int n = x.Length;
        var r = new Complex[n];
        if (n == 0) return r;
        // one trig evaluation per distinct root of unity; the angle expression is unchanged, so the values are bit-identical
        var w = new Complex[n];
        for (int i = 0; i < n; i++) w[i] = Complex.FromPolarCoordinates(1, sign * 2 * Math.PI * i / n);
        for (int k = 0; k < n; k++)
        {
            Complex sum = Complex.Zero;
            long idx = 0;
            for (int m = 0; m < n; m++)
            {
                sum += x[m] * w[idx];
                idx += k;
                if (idx >= n) idx %= n;
            }
            r[k] = sum;
        }
        return r;
    }
}

/// <summary>The fast Fourier transform (iterative radix-2 decimation in time, floating point) for lengths that are powers of two.</summary>
public static class Fft
{
    /// <summary>Whether <paramref name="n"/> is a power of two (1, 2, 4, ...).</summary>
    public static bool IsPowerOfTwo(int n) => n > 0 && (n & (n - 1)) == 0;

    /// <summary>The transform $X[k] = \sum_n x[n] e^{-2\pi j kn/N}$; $N$ a power of two up to $2^{20}$.</summary>
    /// <exception cref="ArgumentException">$N$ is not a power of two or exceeds $2^{20}$.</exception>
    public static Complex[] Transform(ReadOnlySpan<Complex> x) => Run(x, -1, false);

    /// <summary>The transform of a real sequence.</summary>
    public static Complex[] Transform(ReadOnlySpan<double> x)
    {
        var c = new Complex[x.Length];
        for (int i = 0; i < c.Length; i++) c[i] = x[i];
        return Run(c, -1, false);
    }

    /// <summary>The inverse transform $x[n] = \frac{1}{N}\sum_k X[k] e^{2\pi j kn/N}$.</summary>
    public static Complex[] Inverse(ReadOnlySpan<Complex> spectrum) => Run(spectrum, 1, true);

    private static Complex[] Run(ReadOnlySpan<Complex> x, int sign, bool scale)
    {
        int n = x.Length;
        if (!IsPowerOfTwo(n) || n > Sequence.MaxLength) throw new ArgumentException("The FFT length must be a power of two between 1 and 2^20.");
        var a = x.ToArray();
        // twiddle table w[t] = e^{sign*2*pi*j*t/n}; stage len uses t = k*(n/len): the same angle bit for bit (power-of-two scaling is exact)
        var w = new Complex[n / 2 + 1];
        for (int t = 0; t < w.Length; t++) w[t] = Complex.FromPolarCoordinates(1, sign * 2 * Math.PI * t / n);
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (a[i], a[j]) = (a[j], a[i]);
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            int half = len / 2, step = n / len;
            for (int start = 0; start < n; start += len)
            {
                for (int k = 0; k < half; k++)
                {
                    // the twiddle factor comes from the angle directly: no error accumulation by repeated multiplication
                    var u = a[start + k];
                    var v = a[start + k + half] * w[k * step];
                    a[start + k] = u + v;
                    a[start + k + half] = u - v;
                }
            }
        }
        if (scale) for (int i = 0; i < n; i++) a[i] /= n;
        return a;
    }
}

/// <summary>The analytic signal and the Hilbert transform by the FFT (floating point).</summary>
public static class Hilbert
{
    /// <summary>
    /// The analytic signal $x + j\,\mathcal{H}\{x\}$: the spectrum is doubled at positive frequencies, kept at 0 and $N/2$ and zeroed at negative ones.
    /// The length must be a power of two, at least 2.
    /// </summary>
    /// <exception cref="ArgumentException">Length not a power of two, below 2 or above $2^{20}$.</exception>
    public static Complex[] AnalyticSignal(ReadOnlySpan<double> x)
    {
        int n = x.Length;
        if (n < 2 || !Fft.IsPowerOfTwo(n)) throw new ArgumentException("The length must be a power of two, at least 2.");
        var spectrum = Fft.Transform(x);
        for (int k = 1; k < n / 2; k++) spectrum[k] *= 2;
        for (int k = n / 2 + 1; k < n; k++) spectrum[k] = Complex.Zero;
        return Fft.Inverse(spectrum);
    }

    /// <summary>The Hilbert transform $\mathcal{H}\{x\}$, the imaginary part of the analytic signal ($\cos \to \sin$).</summary>
    public static double[] Transform(ReadOnlySpan<double> x) => [.. AnalyticSignal(x).Select(c => c.Imaginary)];

    /// <summary>The envelope $|x + j\,\mathcal{H}\{x\}|$.</summary>
    public static double[] Envelope(ReadOnlySpan<double> x) => [.. AnalyticSignal(x).Select(c => c.Magnitude)];
}
