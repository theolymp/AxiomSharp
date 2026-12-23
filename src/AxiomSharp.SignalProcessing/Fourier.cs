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
    public const int MaxExactLength = 24;

    /// <summary>The longest sequence of the direct $O(N^2)$ floating-point transform (use <see cref="Fft"/> beyond).</summary>
    public const int MaxDirectLength = 1 << 13;

    /// <summary>
    /// The exact DFT of a rational sequence of length 1 to 24: <c>Dft.Exact([1, 2, 3, 4])</c> is $[10, -2+2j, -2, -2-2j]$.
    /// Roots of unity of any order are cyclotomic numbers, so the sum is exact for every length in this range.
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
            {
                sum += x[m] * CyclotomicNumber.RootOfUnity(((-k * m) % n + n) % n, n);
            }

            result[k] = sum;
        }
        return result;
    }

    /// <summary>The exact inverse DFT $x[n] = \frac{1}{N}\sum_k X[k]\,e^{2\pi j kn/N}$ (length 1 to 24).</summary>
    public static CyclotomicNumber[] InverseExact(ReadOnlySpan<CyclotomicNumber> spectrum)
    {
        CheckExact(spectrum.Length);
        int n = spectrum.Length;
        var result = new CyclotomicNumber[n];
        for (int m = 0; m < n; m++)
        {
            var sum = CyclotomicNumber.Zero;
            for (int k = 0; k < n; k++)
            {
                sum += spectrum[k] * CyclotomicNumber.RootOfUnity((k * m) % n, n);
            }

            result[m] = new Rational(1, n) * sum;
        }
        return result;
    }

    private static void CheckExact(int length)
    {
        if (length < 1 || length > MaxExactLength)
        {
            throw new ArgumentException($"The exact DFT is limited to lengths 1 to {MaxExactLength}; use Transform for longer sequences.");
        }
    }

    /// <summary>The floating-point DFT by the direct sum ($O(N^2)$, length up to 8192).</summary>
    public static Complex[] Transform(ReadOnlySpan<Complex> x) => Direct(x, -1);

    /// <summary>The floating-point DFT of a real sequence.</summary>
    public static Complex[] Transform(ReadOnlySpan<double> x)
    {
        var c = new Complex[x.Length];
        for (int i = 0; i < c.Length; i++)
        {
            c[i] = x[i];
        }

        return Direct(c, -1);
    }

    /// <summary>The inverse floating-point DFT (direct sum).</summary>
    public static Complex[] Inverse(ReadOnlySpan<Complex> spectrum)
    {
        var r = Direct(spectrum, 1);
        for (int i = 0; i < r.Length; i++)
        {
            r[i] /= r.Length;
        }

        return r;
    }

    private static Complex[] Direct(ReadOnlySpan<Complex> x, int sign)
    {
        if (x.Length > MaxDirectLength)
        {
            throw new ArgumentException($"The direct DFT is limited to {MaxDirectLength} samples; use Fft.");
        }

        int n = x.Length;
        var r = new Complex[n];
        if (n == 0)
        {
            return r;
        }
        // one trig evaluation per distinct root of unity; the angle expression is unchanged, so the values are bit-identical
        var w = new Complex[n];
        for (int i = 0; i < n; i++)
        {
            w[i] = Complex.FromPolarCoordinates(1, sign * 2 * Math.PI * i / n);
        }

        for (int k = 0; k < n; k++)
        {
            Complex sum = Complex.Zero;
            long idx = 0;
            for (int m = 0; m < n; m++)
            {
                sum += x[m] * w[idx];
                idx += k;
                if (idx >= n)
                {
                    idx %= n;
                }
            }
            r[k] = sum;
        }
        return r;
    }
}

/// <summary>The fast Fourier transform (iterative radix-2 decimation in time, floating point); other lengths use Bluestein's method.</summary>
public static class Fft
{
    /// <summary>Whether <paramref name="n"/> is a power of two (1, 2, 4, ...).</summary>
    public static bool IsPowerOfTwo(int n) => n > 0 && (n & (n - 1)) == 0;

    /// <summary>The transform $X[k] = \sum_n x[n] e^{-2\pi j kn/N}$; a power of two up to $2^{20}$, or any other length up to $2^{18}$ (Bluestein).</summary>
    /// <exception cref="ArgumentException">$N$ is zero, exceeds the limit of its kind, or is not a power of two above $2^{18}$.</exception>
    public static Complex[] Transform(ReadOnlySpan<Complex> x) => Run(x, -1, false);

    /// <summary>The transform of a real sequence.</summary>
    public static Complex[] Transform(ReadOnlySpan<double> x)
    {
        var c = new Complex[x.Length];
        for (int i = 0; i < c.Length; i++)
        {
            c[i] = x[i];
        }

        return Run(c, -1, false);
    }

    /// <summary>The inverse transform $x[n] = \frac{1}{N}\sum_k X[k] e^{2\pi j kn/N}$.</summary>
    public static Complex[] Inverse(ReadOnlySpan<Complex> spectrum) => Run(spectrum, 1, true);

    /// <summary>The longest length of a non-power-of-two transform (Bluestein's method pads to a power of two of at least $2N - 1$).</summary>
    public const int MaxArbitraryLength = 1 << 18;

    private static Complex[] Run(ReadOnlySpan<Complex> x, int sign, bool scale)
    {
        int n = x.Length;
        if (n < 1 || n > Sequence.MaxLength || (!IsPowerOfTwo(n) && n > MaxArbitraryLength))
        {
            throw new ArgumentException("The FFT length must be between 1 and 2^20 (a power of two) or between 1 and 2^18 (any other length).");
        }

        if (!IsPowerOfTwo(n))
        {
            return Bluestein(x, sign, scale);
        }

        var a = x.ToArray();
        // twiddle table w[t] = e^{sign*2*pi*j*t/n}; stage len uses t = k*(n/len): the same angle bit for bit (power-of-two scaling is exact)
        var w = new Complex[n / 2 + 1];
        for (int t = 0; t < w.Length; t++)
        {
            w[t] = Complex.FromPolarCoordinates(1, sign * 2 * Math.PI * t / n);
        }

        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1)
            {
                j ^= bit;
            }

            j ^= bit;
            if (i < j)
            {
                (a[i], a[j]) = (a[j], a[i]);
            }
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
        if (scale)
        {
            for (int i = 0; i < n; i++)
            {
                a[i] /= n;
            }
        }

        return a;
    }

    // Bluestein's chirp z-transform: with k n = (k^2 + n^2 - (k - n)^2) / 2 the transform is a convolution of
    // x_n c_n with the chirp conj(c_t), c_t = e^{sign pi j t^2 / N}, computed by power-of-two FFTs of length M >= 2N - 1.
    private static Complex[] Bluestein(ReadOnlySpan<Complex> x, int sign, bool scale)
    {
        int n = x.Length, m = 1;
        while (m < 2 * n - 1)
        {
            m <<= 1;
        }

        var chirp = new Complex[n];
        for (int t = 0; t < n; t++)
        {
            // t^2 mod 2N: the chirp is periodic in t^2 with period 2N, so the angle stays in [0, 2 pi) and is accurate
            long q = (long)t * t % (2L * n);
            chirp[t] = Complex.FromPolarCoordinates(1, sign * Math.PI * q / n);
        }
        var a = new Complex[m];
        for (int t = 0; t < n; t++)
        {
            a[t] = x[t] * chirp[t];
        }

        var b = new Complex[m];
        b[0] = Complex.Conjugate(chirp[0]);
        for (int t = 1; t < n; t++)
        {
            b[t] = b[m - t] = Complex.Conjugate(chirp[t]);
        }

        var fa = Run(a, -1, false);
        var fb = Run(b, -1, false);
        for (int i = 0; i < m; i++)
        {
            fa[i] *= fb[i];
        }

        var conv = Run(fa, 1, true);
        var result = new Complex[n];
        for (int k = 0; k < n; k++)
        {
            result[k] = conv[k] * chirp[k];
            if (scale)
            {
                result[k] /= n;
            }
        }
        return result;
    }
}

/// <summary>The analytic signal and the Hilbert transform by the FFT (floating point).</summary>
public static class Hilbert
{
    /// <summary>
    /// The analytic signal $x + j\,\mathcal{H}\{x\}$: the spectrum is doubled at positive frequencies, kept at 0 and $N/2$ and zeroed at negative ones.
    /// The length may be any number from 2 up to $2^{18}$ (see <see cref="Fft"/>).
    /// </summary>
    /// <exception cref="ArgumentException">Length below 2 or above the FFT limit.</exception>
    public static Complex[] AnalyticSignal(ReadOnlySpan<double> x)
    {
        int n = x.Length;
        if (n < 2)
        {
            throw new ArgumentException("The length must be at least 2.");
        }

        var spectrum = Fft.Transform(x);
        for (int k = 1; k < n / 2; k++)
        {
            spectrum[k] *= 2;
        }

        for (int k = n / 2 + 1; k < n; k++)
        {
            spectrum[k] = Complex.Zero;
        }

        return Fft.Inverse(spectrum);
    }

    /// <summary>The Hilbert transform $\mathcal{H}\{x\}$, the imaginary part of the analytic signal ($\cos \to \sin$).</summary>
    public static double[] Transform(ReadOnlySpan<double> x) => [.. AnalyticSignal(x).Select(c => c.Imaginary)];

    /// <summary>The envelope $|x + j\,\mathcal{H}\{x\}|$.</summary>
    public static double[] Envelope(ReadOnlySpan<double> x) => [.. AnalyticSignal(x).Select(c => c.Magnitude)];
}
