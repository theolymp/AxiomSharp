using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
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
    public const int MaxExactLength = 128;

    /// <summary>The longest sequence of the direct $O(N^2)$ floating-point transform (use <see cref="Fft"/> beyond).</summary>
    public const int MaxDirectLength = 1 << 13;

    /// <summary>
    /// The exact DFT of a rational sequence of length 1 to 128: <c>Dft.Exact([1, 2, 3, 4])</c> is $[10, -2+2j, -2, -2-2j]$.
    /// Roots of unity of any order are cyclotomic numbers, so the sum is exact for every length in this range.
    /// </summary>
    /// <exception cref="ArgumentException">Length outside 1 to 128.</exception>
    public static CyclotomicNumber[] Exact(ReadOnlySpan<Rational> x)
    {
        CheckExact(x.Length);
        int n = x.Length;
        Steps.AddFormula("Exact DFT", $@"X[k] = \sum_{{m=0}}^{{{n - 1}}} x[m]\,\zeta^{{-km}},\quad \zeta = e^{{2\pi j/{n}}}");
        var result = new CyclotomicNumber[n];
        var weights = new Rational[n];      // the weight of each root of unity in X[k], one buffer for all k
        for (int k = 0; k < n; k++)
        {
            Array.Fill(weights, Rational.Zero);
            for (int m = 0; m < n; m++)
            {
                weights[((-k * m) % n + n) % n] += x[m];
            }

            result[k] = CyclotomicNumber.SumOfRootsOfUnity(weights);
        }
        return result;
    }

    /// <summary>The exact inverse DFT $x[n] = \frac{1}{N}\sum_k X[k]\,e^{2\pi j kn/N}$ (length 1 to 128).</summary>
    /// <remarks>A collection expression of integers such as <c>Dft.Inverse([4, 0, 0, 0])</c> selects the floating-point overload.</remarks>
    [OverloadResolutionPriority(-1)]
    public static CyclotomicNumber[] Inverse(ReadOnlySpan<CyclotomicNumber> spectrum)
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

    /// <summary>The longest sequence of the direct transforms with a requested accuracy ($O(N^2)$ rational operations).</summary>
    public const int MaxPreciseLength = 1 << 11;

    /// <summary>
    /// The DFT of a rational sequence with real and imaginary parts to <paramref name="digits"/> decimals, for lengths up to 2048.
    /// Lengths 1, 2 and 4 are exact; <see cref="Exact"/> gives cyclotomic numbers up to length 128.
    /// </summary>
    /// <exception cref="ArgumentException">The sequence is empty or longer than 2048.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Digits outside 1 to 500.</exception>
    public static ComplexOf<Rational>[] Transform(Sequence x, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(x);
        Precise.CheckDigits(digits);
        int n = x.Length;
        if (n < 1 || n > MaxPreciseLength)
        {
            throw new ArgumentException($"The length must be between 1 and {MaxPreciseLength}.", nameof(x));
        }

        int work = digits + Precise.Magnitude(n * Precise.Peak(x)) + 4;
        var cos = Precise.CosTable(n, work);
        // sin(2 pi m / n) = cos(2 pi (m / n - 1/4))
        var sin = new Rational[n];
        for (int m = 0; m < n; m++)
        {
            sin[m] = n % 4 == 0 ? cos[(m + 3 * (n / 4)) % n] : Precise.SinTurn(new Rational(m, n), work);
        }

        var result = new ComplexOf<Rational>[n];
        for (int k = 0; k < n; k++)
        {
            Rational re = 0, im = 0;
            for (int m = 0; m < n; m++)
            {
                int t = (int)((long)k * m % n);
                re += x[m] * cos[t];
                im -= x[m] * sin[t];
            }

            result[k] = new ComplexOf<Rational>(RationalMath.Round(re, digits), RationalMath.Round(im, digits));
        }

        return result;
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

    /// <summary>
    /// The transform of a real sequence. An even length costs one complex transform of half the length: with
    /// $z[m] = x[2m] + j\,x[2m+1]$ the transforms $E$ and $O$ of the even and the odd samples are
    /// $E[k] = (Z[k] + \overline{Z[M-k]})/2$ and $O[k] = (Z[k] - \overline{Z[M-k]})/(2j)$ with $M = N/2$, and
    /// $X[k] = E[k] + e^{-2\pi j k/N}\,O[k]$.
    /// </summary>
    /// <exception cref="ArgumentException">$N$ is zero or exceeds the limit of its kind.</exception>
    public static Complex[] Transform(ReadOnlySpan<double> x)
    {
        int n = x.Length, half = n / 2;
        CheckLength(n);
        if (n < 4 || (n & 1) != 0)
        {
            var c = new Complex[n];
            for (int i = 0; i < c.Length; i++)
            {
                c[i] = x[i];
            }

            Apply(c, -1, false);
            return c;
        }

        var result = new Complex[n];
        var rented = ArrayPool<Complex>.Shared.Rent(half);
        var z = rented.AsSpan(0, half);
        for (int m = 0; m < half; m++)
        {
            z[m] = new Complex(x[2 * m], x[2 * m + 1]);
        }

        Apply(z, -1, false);
        result[0] = z[0].Real + z[0].Imaginary;
        result[half] = z[0].Real - z[0].Imaginary;
        for (int k = 1; k < half; k++)
        {
            Complex p = z[k], q = z[half - k];
            double evenRe = (p.Real + q.Real) / 2, evenIm = (p.Imaginary - q.Imaginary) / 2;
            double oddRe = (p.Imaginary + q.Imaginary) / 2, oddIm = (q.Real - p.Real) / 2;
            var (sin, cos) = Math.SinCos(-2 * Math.PI * k / n);
            double re = evenRe + (oddRe * cos - oddIm * sin), im = evenIm + (oddRe * sin + oddIm * cos);
            result[k] = new Complex(re, im);
            result[n - k] = new Complex(re, -im);
        }

        ArrayPool<Complex>.Shared.Return(rented);
        return result;
    }

    /// <summary>The inverse transform $x[n] = \frac{1}{N}\sum_k X[k] e^{2\pi j kn/N}$.</summary>
    public static Complex[] Inverse(ReadOnlySpan<Complex> spectrum) => Run(spectrum, 1, true);

    /// <summary>The longest length of a non-power-of-two transform (Bluestein's method pads to a power of two of at least $2N - 1$).</summary>
    public const int MaxArbitraryLength = 1 << 18;

    private static Complex[] Run(ReadOnlySpan<Complex> x, int sign, bool scale)
    {
        int n = x.Length;
        CheckLength(n);
        var a = x.ToArray();
        Apply(a, sign, scale);
        return a;
    }

    // the transforms on a buffer the caller owns: same values as Transform and Inverse, without the copy
    internal static void TransformInPlace(Span<Complex> a)
    {
        CheckLength(a.Length);
        Apply(a, -1, false);
    }

    internal static void InverseInPlace(Span<Complex> a)
    {
        CheckLength(a.Length);
        Apply(a, 1, true);
    }

    private static void Apply(Span<Complex> a, int sign, bool scale)
    {
        int n = a.Length;
        if (!IsPowerOfTwo(n))
        {
            Bluestein(a, sign, scale);
            return;
        }

        var twiddles = ArrayPool<Complex>.Shared.Rent(n / 2 + 1);
        var w = twiddles.AsSpan(0, n / 2 + 1);
        Twiddles(w, n, sign);
        InPlace(a, w);
        ArrayPool<Complex>.Shared.Return(twiddles);
        if (scale)
        {
            for (int i = 0; i < n; i++)
            {
                a[i] /= n;
            }
        }
    }

    private static void CheckLength(int n)
    {
        if (n < 1 || n > Sequence.MaxLength || (!IsPowerOfTwo(n) && n > MaxArbitraryLength))
        {
            throw new ArgumentException("The FFT length must be between 1 and 2^20 (a power of two) or between 1 and 2^18 (any other length).");
        }
    }

    // w[t] = e^{sign 2 pi j t/n}; the stage of length len uses t = k (n/len): the same angle bit for bit (power-of-two scaling is exact)
    private static void Twiddles(Span<Complex> w, int n, int sign)
    {
        for (int t = 0; t < w.Length; t++)
        {
            var (sin, cos) = Math.SinCos(sign * 2 * Math.PI * t / n);
            w[t] = new Complex(cos, sin);
        }
    }

    // The power-of-two transform. Every twiddle factor comes from its angle directly, so no error builds up by repeated
    // multiplication. Two stages run in one pass over the data; the arithmetic is that of single stages, written with plain
    // numbers because calls on Complex are expensive where code is interpreted (browser).
    private static void InPlace(Span<Complex> a, ReadOnlySpan<Complex> w)
    {
        int n = a.Length;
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

        int len = 2;
        if ((BitOperations.Log2((uint)n) & 1) != 0)
        {
            for (int i = 0; i < n; i += 2)
            {
                Complex u = a[i], v = a[i + 1];
                a[i] = new Complex(u.Real + v.Real, u.Imaginary + v.Imaginary);
                a[i + 1] = new Complex(u.Real - v.Real, u.Imaginary - v.Imaginary);
            }

            len = 4;
        }

        // the stages of length len and 2 len together
        for (; len < n; len <<= 2)
        {
            int half = len / 2, step = n / len, fine = step / 2;
            for (int start = 0; start < n; start += 2 * len)
            {
                var a0 = a.Slice(start, half);
                var a1 = a.Slice(start + half, half);
                var a2 = a.Slice(start + len, half);
                var a3 = a.Slice(start + len + half, half);
                for (int k = 0; k < half; k++)
                {
                    Complex w1 = w[k * step], w2 = w[k * fine], w3 = w[(k + half) * fine];
                    double wr = w1.Real, wi = w1.Imaginary;
                    Complex p = a0[k], q = a1[k], r = a2[k], s = a3[k];
                    double qr = q.Real * wr - q.Imaginary * wi, qi = q.Imaginary * wr + q.Real * wi;
                    double sr = s.Real * wr - s.Imaginary * wi, si = s.Imaginary * wr + s.Real * wi;
                    double b0r = p.Real + qr, b0i = p.Imaginary + qi, b1r = p.Real - qr, b1i = p.Imaginary - qi;
                    double b2r = r.Real + sr, b2i = r.Imaginary + si, b3r = r.Real - sr, b3i = r.Imaginary - si;
                    double c2r = b2r * w2.Real - b2i * w2.Imaginary, c2i = b2i * w2.Real + b2r * w2.Imaginary;
                    double c3r = b3r * w3.Real - b3i * w3.Imaginary, c3i = b3i * w3.Real + b3r * w3.Imaginary;
                    a0[k] = new Complex(b0r + c2r, b0i + c2i);
                    a1[k] = new Complex(b1r + c3r, b1i + c3i);
                    a2[k] = new Complex(b0r - c2r, b0i - c2i);
                    a3[k] = new Complex(b1r - c3r, b1i - c3i);
                }
            }
        }
    }

    // Bluestein's chirp z-transform: with k n = (k^2 + n^2 - (k - n)^2) / 2 the transform is a convolution of
    // x_n c_n with the chirp conj(c_t), c_t = e^{sign pi j t^2 / N}, computed by power-of-two FFTs of length M >= 2N - 1.
    private static void Bluestein(Span<Complex> x, int sign, bool scale)
    {
        int n = x.Length, m = 1;
        while (m < 2 * n - 1)
        {
            m <<= 1;
        }

        // all temporaries from the pool; a and b are padded with zeros, so they are cleared
        var pool = ArrayPool<Complex>.Shared;
        Complex[] rentedChirp = pool.Rent(n), rentedA = pool.Rent(m), rentedB = pool.Rent(m), rentedW = pool.Rent(m / 2 + 1);
        var chirp = rentedChirp.AsSpan(0, n);
        var a = rentedA.AsSpan(0, m);
        var b = rentedB.AsSpan(0, m);
        var w = rentedW.AsSpan(0, m / 2 + 1);
        a.Clear();
        b.Clear();
        for (int t = 0; t < n; t++)
        {
            // t^2 mod 2N: the chirp is periodic in t^2 with period 2N, so the angle stays in [0, 2 pi) and is accurate
            long q = (long)t * t % (2L * n);
            chirp[t] = Complex.FromPolarCoordinates(1, sign * Math.PI * q / n);
        }
        for (int t = 0; t < n; t++)
        {
            a[t] = x[t] * chirp[t];
        }

        b[0] = Complex.Conjugate(chirp[0]);
        for (int t = 1; t < n; t++)
        {
            b[t] = b[m - t] = Complex.Conjugate(chirp[t]);
        }

        // one table for all three transforms; the inverse one is conj(FFT(conj(X)))/M
        Twiddles(w, m, -1);
        InPlace(a, w);
        InPlace(b, w);
        for (int i = 0; i < m; i++)
        {
            Complex p = a[i], q = b[i];
            a[i] = new Complex(p.Real * q.Real - p.Imaginary * q.Imaginary, -(p.Imaginary * q.Real + p.Real * q.Imaginary));
        }

        InPlace(a, w);
        for (int k = 0; k < n; k++)
        {
            x[k] = new Complex(a[k].Real / m, -a[k].Imaginary / m) * chirp[k];
            if (scale)
            {
                x[k] /= n;
            }
        }
        pool.Return(rentedChirp);
        pool.Return(rentedA);
        pool.Return(rentedB);
        pool.Return(rentedW);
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
        for (int k = 1; k < (n + 1) / 2; k++)
        {
            spectrum[k] *= 2;
        }

        for (int k = n / 2 + 1; k < n; k++)
        {
            spectrum[k] = Complex.Zero;
        }

        Fft.InverseInPlace(spectrum);
        return spectrum;
    }

    /// <summary>
    /// The Hilbert transform of a rational sequence (length 2 to 2048) to <paramref name="digits"/> decimals, as the circular convolution
    /// with $h[d] = \frac{2}{N}\sum_{0 &lt; k &lt; N/2} \sin(2\pi kd/N)$.
    /// </summary>
    /// <exception cref="ArgumentException">Length below 2 or above 2048.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Digits outside 1 to 500.</exception>
    public static Sequence Transform(Sequence x, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(x);
        Precise.CheckDigits(digits);
        int n = x.Length;
        if (n < 2 || n > Dft.MaxPreciseLength)
        {
            throw new ArgumentException($"The length must be between 2 and {Dft.MaxPreciseLength}.", nameof(x));
        }

        int work = digits + Precise.Magnitude(n * Precise.Peak(x)) + 6;
        var sin = new Rational[n];
        for (int m = 0; m < n; m++)
        {
            sin[m] = Precise.SinTurn(new Rational(m, n), work);
        }

        var h = new Rational[n];
        for (int d = 0; d < n; d++)
        {
            var sum = Rational.Zero;
            for (int k = 1; 2 * k < n; k++)
            {
                sum += sin[(int)((long)k * d % n)];
            }

            h[d] = RationalMath.Round(sum * new Rational(2, n), work);
        }

        var result = new Rational[n];
        for (int m = 0; m < n; m++)
        {
            var sum = Rational.Zero;
            for (int i = 0; i < n; i++)
            {
                sum += x[i] * h[(m - i + n) % n];
            }

            result[m] = RationalMath.Round(sum, digits);
        }

        return Sequence.Of(result);
    }

    /// <summary>The analytic signal $x + j\,\mathcal{H}\{x\}$ of a rational sequence, the imaginary part to <paramref name="digits"/> decimals.</summary>
    /// <exception cref="ArgumentException">Length below 2 or above 2048.</exception>
    public static ComplexOf<Rational>[] AnalyticSignal(Sequence x, int digits = RationalMath.DefaultDigits)
    {
        var h = Transform(x, digits);
        return [.. Enumerable.Range(0, h.Length).Select(n => new ComplexOf<Rational>(x[n], h[n]))];
    }

    /// <summary>The envelope $|x + j\,\mathcal{H}\{x\}|$ of a rational sequence to <paramref name="digits"/> decimals.</summary>
    /// <exception cref="ArgumentException">Length below 2 or above 2048.</exception>
    public static Sequence Envelope(Sequence x, int digits = RationalMath.DefaultDigits)
    {
        var h = Transform(x, digits + 3);
        return Sequence.Of([.. Enumerable.Range(0, h.Length).Select(n => RationalMath.Sqrt(x[n] * x[n] + h[n] * h[n], digits))]);
    }

    /// <summary>The Hilbert transform $\mathcal{H}\{x\}$, the imaginary part of the analytic signal ($\cos \to \sin$).</summary>
    public static double[] Transform(ReadOnlySpan<double> x) => [.. AnalyticSignal(x).Select(c => c.Imaginary)];

    /// <summary>The envelope $|x + j\,\mathcal{H}\{x\}|$.</summary>
    public static double[] Envelope(ReadOnlySpan<double> x) => [.. AnalyticSignal(x).Select(c => c.Magnitude)];
}
