using System.Numerics;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// Band-pass and band-stop IIR designs (floating point, rounded to rationals) from a unit-edge low-pass prototype by the analog
/// frequency transformations followed by the bilinear map. Shared by <see cref="Butterworth"/> and <see cref="ChebyshevI"/> (not public API).
/// </summary>
/// <remarks>
/// With prewarped edges $\Omega_1 = \tan(\pi f_1)$, $\Omega_2 = \tan(\pi f_2)$, $B = \Omega_2 - \Omega_1$ and $\Omega_0^2 = \Omega_1\Omega_2$:
/// the band-pass maps the prototype pole $p$ to the two roots of $s^2 - Bp\,s + \Omega_0^2$, and the band-stop maps it to the roots of
/// $s^2 - (B/p)\,s + \Omega_0^2$ (its zeros are $\pm j\Omega_0$). The digital poles are $(1+s)/(1-s)$. The band-pass has $N$ zeros at
/// $z = 1$ and $N$ at $z = -1$; the band-stop has $N$ zeros at $z = e^{\pm j\omega_0}$, where $\omega_0 = 2\arctan\Omega_0$.
/// The gain is set so that the prototype's DC value carries over: at the centre frequency for the band-pass, at DC for the band-stop.
/// </remarks>
internal static class BandDesign
{
    public static void CheckEdges(double lower, double upper)
    {
        if (!(lower > 0 && lower < upper && upper < 0.5))
        {
            throw new ArgumentOutOfRangeException(nameof(lower), lower, "The edges must satisfy 0 < lower < upper < 0.5 cycles per sample.");
        }
    }

    public static DigitalFilter Design(Complex[] prototype, double lower, double upper, bool stop, double target)
        => Design(prototype, [], lower, upper, stop, target);

    /// <summary>
    /// Band design from a low-pass prototype with poles <paramref name="prototype"/> and finite zeros <paramref name="zeros"/>
    /// (at most as many as poles; the missing zeros are at infinity). The band-pass maps a finite zero $z$ to the roots of
    /// $s^2 - Bz\,s + \Omega_0^2$ and each missing zero to $s = 0$ and to $s = \infty$; the band-stop maps $z$ to the roots of
    /// $s^2 - (B/z)\,s + \Omega_0^2$ and each missing zero to $s = \pm j\Omega_0$.
    /// </summary>
    public static DigitalFilter Design(Complex[] prototype, Complex[] zeros, double lower, double upper, bool stop, double target)
    {
        double w1 = Math.Tan(Math.PI * lower), w2 = Math.Tan(Math.PI * upper);
        double b = w2 - w1, w0Sq = w1 * w2, w0 = Math.Sqrt(w0Sq);
        int n = prototype.Length;
        if (zeros.Length > n)
        {
            throw new ArgumentException("The prototype has more zeros than poles.", nameof(zeros));
        }
        var den = new Complex[] { 1 };
        var num = new Complex[] { 1 };
        foreach (var p in prototype)
        {
            // the two analog poles of each prototype pole
            var (s1, s2) = stop ? Roots(b / p, w0Sq) : Roots(b * p, w0Sq);
            den = Multiply(den, 1, -Digital(s1));
            den = Multiply(den, 1, -Digital(s2));
        }
        foreach (var z in zeros)
        {
            var (s1, s2) = stop ? Roots(b / z, w0Sq) : Roots(b * z, w0Sq);
            num = Multiply(num, 1, -Digital(s1));
            num = Multiply(num, 1, -Digital(s2));
        }
        int missing = n - zeros.Length;
        if (stop)
        {
            var zPlus = Digital(new Complex(0, w0));
            var zMinus = Digital(new Complex(0, -w0));
            for (int i = 0; i < missing; i++)
            {
                num = Multiply(num, 1, -zPlus);
                num = Multiply(num, 1, -zMinus);
            }
        }
        else
        {
            // each missing prototype zero gives one zero at s = 0 (factor 1 - w) and one at infinity (factor 1 + w);
            // with 2m finite band zeros the total numerator degree is 2m + 2(N - m) = 2N, the order of the band-pass
            for (int i = 0; i < missing; i++)
            {
                num = Multiply(num, 1, -1);
                num = Multiply(num, 1, 1);
            }
        }
        var at = stop ? Complex.One : Complex.FromPolarCoordinates(1, -2 * Math.Atan(w0));
        double raw = MagnitudeAt(num, at) / MagnitudeAt(den, at);
        double gain = target / raw;
        var b0 = num.Select(c => gain * c.Real).ToArray();
        var a0 = den.Select(c => c.Real).ToArray();
        return DigitalFilter.FromApproximation(b0, a0);
    }

    // roots of s^2 - q s + w0^2 = 0
    private static (Complex, Complex) Roots(Complex q, double w0Sq)
    {
        var r = Complex.Sqrt(q * q - 4 * w0Sq);
        return ((q + r) / 2, (q - r) / 2);
    }

    // bilinear map of an analog pole or zero: z = (1 + s) / (1 - s)
    private static Complex Digital(Complex s) => (1 + s) / (1 - s);

    private static Complex[] Multiply(Complex[] poly, Complex c0, Complex c1)
    {
        var r = new Complex[poly.Length + 1];
        for (int i = 0; i < poly.Length; i++)
        {
            r[i] += poly[i] * c0;
            r[i + 1] += poly[i] * c1;
        }
        return r;
    }

    private static double MagnitudeAt(Complex[] poly, Complex w)
    {
        var acc = Complex.Zero;
        for (int i = poly.Length - 1; i >= 0; i--)
        {
            acc = acc * w + poly[i];
        }

        return acc.Magnitude;
    }
}
