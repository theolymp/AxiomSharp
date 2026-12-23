using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// Chebyshev type I filters (equiripple in the passband, monotonic in the stopband) by the bilinear transform $s = (1 - z^{-1})/(1 + z^{-1})$.
/// </summary>
/// <remarks>
/// The analog prototype has the squared magnitude $1/(1 + \varepsilon^2 T_N^2(\Omega))$ with $\varepsilon = \sqrt{10^{R_p/10} - 1}$ for a passband ripple of $R_p$ dB,
/// where $T_N$ is the Chebyshev polynomial. The prototype poles are $-\sinh\varphi\,\sin\theta_k + j\cosh\varphi\,\cos\theta_k$ with
/// $\varphi = \operatorname{arsinh}(1/\varepsilon)/N$ and $\theta_k = \pi(2k-1)/(2N)$. The digital filter has $N$ zeros at $z = -1$ (low-pass) or $z = 1$ (high-pass).
/// Coefficients are computed in floating point and rounded to rationals, as in <see cref="Butterworth"/>.
/// </remarks>
public static class ChebyshevI
{
    /// <summary>The highest order supported.</summary>
    public const int MaxOrder = Butterworth.MaxOrder;

    /// <summary>The low-pass filter with passband ripple <paramref name="rippleDb"/> (dB) and pre-warped cutoff $t = \tan(\omega_c/2)$.</summary>
    /// <remarks>The gain is $1$ at DC for odd orders and $10^{-R_p/20}$ for even orders; at the cutoff it is exactly $10^{-R_p/20}$.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, ripple outside (0, 10] dB, or $t$ outside $[10^{-6}, 10^{6}]$.</exception>
    public static DigitalFilter LowPass(int order, double rippleDb, Rational t) => Design(order, rippleDb, t, highPass: false);

    /// <summary>The high-pass filter with passband ripple <paramref name="rippleDb"/> (dB) and pre-warped cutoff $t = \tan(\omega_c/2)$.</summary>
    /// <remarks>The gain is $1$ at Nyquist for odd orders and $10^{-R_p/20}$ for even orders; at the cutoff it is exactly $10^{-R_p/20}$.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, ripple outside (0, 10] dB, or $t$ outside $[10^{-6}, 10^{6}]$.</exception>
    public static DigitalFilter HighPass(int order, double rippleDb, Rational t) => Design(order, rippleDb, t, highPass: true);

    /// <summary>The low-pass for a cutoff in cycles per sample ($0 &lt; f_c &lt; 0.5$), pre-warped as $t = \tan(\pi f_c)$.</summary>
    public static DigitalFilter LowPassAt(int order, double rippleDb, double cutoff) => LowPass(order, rippleDb, Chebyshev.PrewarpAt(cutoff));

    /// <summary>The high-pass for a cutoff in cycles per sample ($0 &lt; f_c &lt; 0.5$), pre-warped as $t = \tan(\pi f_c)$.</summary>
    public static DigitalFilter HighPassAt(int order, double rippleDb, double cutoff) => HighPass(order, rippleDb, Chebyshev.PrewarpAt(cutoff));

    /// <summary>
    /// The band-pass of the given order (1 to 8) and passband ripple (dB) between the edges $f_1 &lt; f_2$ (cycles per sample).
    /// The gain at the centre frequency is the prototype's DC value (1 for odd order, $1/\sqrt{1+\varepsilon^2}$ for even order). The result has order $2N$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple or edges are out of range.</exception>
    public static DigitalFilter BandPassAt(int order, double rippleDb, double lower, double upper) => Band(order, rippleDb, lower, upper, stop: false);

    /// <summary>
    /// The band-stop of the given order (1 to 8) and passband ripple (dB) between the edges $f_1 &lt; f_2$ (cycles per sample).
    /// The gain at DC is the prototype's DC value (1 for odd order, $1/\sqrt{1+\varepsilon^2}$ for even order). The result has order $2N$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple or edges are out of range.</exception>
    public static DigitalFilter BandStopAt(int order, double rippleDb, double lower, double upper) => Band(order, rippleDb, lower, upper, stop: true);

    private static DigitalFilter Band(int order, double rippleDb, double lower, double upper, bool stop)
    {
        Chebyshev.Check(order, MaxOrder, Rational.One);
        if (!(rippleDb > 0 && rippleDb <= 10))
        {
            throw new ArgumentOutOfRangeException(nameof(rippleDb), rippleDb, "The passband ripple must be in (0, 10] dB.");
        }

        BandDesign.CheckEdges(lower, upper);
        double eps = Math.Sqrt(Math.Pow(10, rippleDb / 10) - 1);
        double target = order % 2 == 1 ? 1 : 1 / Math.Sqrt(1 + eps * eps);
        return BandDesign.Design(Chebyshev.Type1Poles(order, eps), lower, upper, stop, target);
    }

    private static DigitalFilter Design(int order, double rippleDb, Rational t, bool highPass)
    {
        Chebyshev.Check(order, MaxOrder, t);
        if (!(rippleDb > 0 && rippleDb <= 10))
        {
            throw new ArgumentOutOfRangeException(nameof(rippleDb), rippleDb, "The passband ripple must be in (0, 10] dB.");
        }

        double eps = Math.Sqrt(Math.Pow(10, rippleDb / 10) - 1);
        double target = order % 2 == 1 ? 1 : 1 / Math.Sqrt(1 + eps * eps);
        return Chebyshev.Realize(Chebyshev.Type1Poles(order, eps), [], order, t.ToDouble(), highPass, target);
    }
}

/// <summary>
/// Chebyshev type II filters (monotonic in the passband, equiripple in the stopband) by the bilinear transform $s = (1 - z^{-1})/(1 + z^{-1})$.
/// </summary>
/// <remarks>
/// The analog prototype has the squared magnitude $1/(1 + 1/(\varepsilon^2 T_N^2(\Omega_s/\Omega)))$ for a stopband edge $\Omega_s$ and a stopband gain $\delta = 10^{-A_s/20}$,
/// where $\varepsilon = \delta/\sqrt{1 - \delta^2}$. Its poles are the reciprocals $\Omega_s/\hat s_k$ of the type I poles, and its finite zeros are $j\Omega_s/\cos\theta_k$
/// (the zeros at infinity become $z = -1$ for the low-pass, the zeros at zero become $z = 1$ for the high-pass).
/// </remarks>
public static class ChebyshevII
{
    /// <summary>The highest order supported.</summary>
    public const int MaxOrder = Butterworth.MaxOrder;

    /// <summary>The low-pass filter with minimum stopband attenuation <paramref name="stopbandDb"/> (dB) and pre-warped stopband edge $t = \tan(\omega_s/2)$.</summary>
    /// <remarks>The gain is exactly $1$ at DC; at the stopband edge it is exactly $10^{-A_s/20}$.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, attenuation outside (0, 100] dB, or $t$ outside $[10^{-6}, 10^{6}]$.</exception>
    public static DigitalFilter LowPass(int order, double stopbandDb, Rational t) => Design(order, stopbandDb, t, highPass: false);

    /// <summary>The high-pass filter with minimum stopband attenuation <paramref name="stopbandDb"/> (dB) and pre-warped stopband edge $t = \tan(\omega_s/2)$.</summary>
    /// <remarks>The gain is exactly $1$ at Nyquist; at the stopband edge it is exactly $10^{-A_s/20}$.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, attenuation outside (0, 100] dB, or $t$ outside $[10^{-6}, 10^{6}]$.</exception>
    public static DigitalFilter HighPass(int order, double stopbandDb, Rational t) => Design(order, stopbandDb, t, highPass: true);

    /// <summary>The low-pass for a stopband edge in cycles per sample ($0 &lt; f_s &lt; 0.5$), pre-warped as $t = \tan(\pi f_s)$.</summary>
    public static DigitalFilter LowPassAt(int order, double stopbandDb, double edge) => LowPass(order, stopbandDb, Chebyshev.PrewarpAt(edge));

    /// <summary>
    /// The band-pass of the given order (1 to 8) and minimum stopband attenuation (dB) between the stopband edges $f_1 &lt; f_2$ (cycles per sample).
    /// Inside the band the response decreases monotonically from its centre value $1$ to $10^{-A_s/20}$ at both edges; outside the band it
    /// is equiripple with magnitude at most $10^{-A_s/20}$. The result has order $2N$.
    /// </summary>
    /// <remarks>
    /// The band transform of the low-pass prototype with the stopband edge at $\Omega = 1$: the prototype point $p = \pm 1$ maps to the edges,
    /// $p = 0$ to the centre frequency $\Omega_0 = \sqrt{\Omega_1 \Omega_2}$. The gain is $1$ at the centre frequency.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The order, attenuation or edges are out of range.</exception>
    public static DigitalFilter BandPassAt(int order, double stopbandDb, double lower, double upper) => Band(order, stopbandDb, lower, upper, stop: false);

    /// <summary>
    /// The band-stop of the given order (1 to 8) and minimum stopband attenuation (dB) inside the stop band $f_1 &lt; f_2$ (cycles per sample).
    /// The magnitude is $1$ at DC and at Nyquist, decreases monotonically to $10^{-A_s/20}$ at both edges and is equiripple with magnitude
    /// at most $10^{-A_s/20}$ inside the stop band. The result has order $2N$.
    /// </summary>
    /// <remarks>The prototype point $p = 0$ maps to DC; the gain is $1$ at DC, and the zeros lie at the centre frequency $\Omega_0$.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The order, attenuation or edges are out of range.</exception>
    public static DigitalFilter BandStopAt(int order, double stopbandDb, double lower, double upper) => Band(order, stopbandDb, lower, upper, stop: true);

    private static DigitalFilter Band(int order, double stopbandDb, double lower, double upper, bool stop)
    {
        Chebyshev.Check(order, MaxOrder, Rational.One);
        if (!(stopbandDb > 0 && stopbandDb <= 100))
        {
            throw new ArgumentOutOfRangeException(nameof(stopbandDb), stopbandDb, "The stopband attenuation must be in (0, 100] dB.");
        }
        BandDesign.CheckEdges(lower, upper);
        var (poles, zeros) = Prototype(order, stopbandDb);
        return BandDesign.Design(poles, zeros, lower, upper, stop, 1);
    }

    /// <summary>The high-pass for a stopband edge in cycles per sample ($0 &lt; f_s &lt; 0.5$), pre-warped as $t = \tan(\pi f_s)$.</summary>
    public static DigitalFilter HighPassAt(int order, double stopbandDb, double edge) => HighPass(order, stopbandDb, Chebyshev.PrewarpAt(edge));

    private static DigitalFilter Design(int order, double stopbandDb, Rational t, bool highPass)
    {
        Chebyshev.Check(order, MaxOrder, t);
        if (!(stopbandDb > 0 && stopbandDb <= 100))
        {
            throw new ArgumentOutOfRangeException(nameof(stopbandDb), stopbandDb, "The stopband attenuation must be in (0, 100] dB.");
        }

        var (poles, zeros) = Prototype(order, stopbandDb);
        return Chebyshev.Realize(poles, zeros, order, t.ToDouble(), highPass, 1);
    }

    // poles and finite zeros of the unit-edge low-pass prototype (zeros at infinity are not listed)
    private static (Complex[] Poles, Complex[] Zeros) Prototype(int order, double stopbandDb)
    {
        double delta = Math.Pow(10, -stopbandDb / 20);
        double eps = delta / Math.Sqrt(1 - delta * delta);
        var poles = Chebyshev.Type1Poles(order, eps).Select(s => 1 / s).ToArray();
        var zeros = new List<Complex>();
        for (int k = 1; k <= order; k++)
        {
            double c = Math.Cos(Math.PI * (2 * k - 1) / (2.0 * order));
            if (Math.Abs(c) > 1e-12)
            {
                zeros.Add(new Complex(0, 1 / c));
            }
        }
        return (poles, zeros.ToArray());
    }
}

/// <summary>Shared analog prototype and bilinear realisation of the Chebyshev designs (not public API).</summary>
internal static class Chebyshev
{
    public static void Check(int order, int maxOrder, Rational t)
    {
        if (order < 1 || order > maxOrder)
        {
            throw new ArgumentOutOfRangeException(nameof(order), order, $"The order must be between 1 and {maxOrder}.");
        }

        if (!t.IsPositive || t.ToDouble() is > 1e6 or < 1e-6)
        {
            throw new ArgumentOutOfRangeException(nameof(t), t, "The pre-warped cutoff tan(w/2) must lie in [1e-6, 1e6].");
        }
    }

    public static Rational PrewarpAt(double frequency)
    {
        if (!(frequency > 0 && frequency < 0.5))
        {
            throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "The frequency must be in (0, 0.5) cycles per sample.");
        }

        return Rational.FromDouble(Math.Tan(Math.PI * frequency), 1e-12);
    }

    // poles of the unit-edge type I prototype for the ripple parameter eps
    public static Complex[] Type1Poles(int order, double eps)
    {
        double phi = Math.Asinh(1 / eps) / order;
        var p = new Complex[order];
        for (int k = 1; k <= order; k++)
        {
            double theta = Math.PI * (2 * k - 1) / (2.0 * order);
            p[k - 1] = new Complex(-Math.Sinh(phi) * Math.Sin(theta), Math.Cosh(phi) * Math.Cos(theta));
        }
        return p;
    }

    // Scales the unit-edge prototype to the edge t (low-pass s/t, high-pass t/s), maps s = (1-w)/(1+w) with w = z^-1
    // and sets the gain so that |H| equals target at DC (low-pass, w = 1) or at Nyquist (high-pass, w = -1).
    // The analog zeros missing from the prototype (degree deficit) sit at infinity (low-pass: w = -1) or at zero (high-pass: w = 1).
    public static DigitalFilter Realize(Complex[] poles, Complex[] zeros, int order, double t, bool highPass, double target)
    {
        var p = highPass ? poles.Select(s => t / s).ToArray() : poles.Select(s => s * t).ToArray();
        var z = highPass ? zeros.Select(s => t / s).ToArray() : zeros.Select(s => s * t).ToArray();
        var num = new Complex[] { 1 };
        foreach (var zi in z)
        {
            num = Multiply(num, 1 - zi, -(1 + zi));
        }

        int deficit = order - z.Length;
        for (int i = 0; i < deficit; i++)
        {
            num = highPass ? Multiply(num, 1, -1) : Multiply(num, 1, 1);
        }

        var den = new Complex[] { 1 };
        foreach (var pk in p)
        {
            den = Multiply(den, 1 - pk, -(1 + pk));
        }

        double at = highPass ? -1 : 1;
        double raw = (Evaluate(num, at) / Evaluate(den, at)).Real;
        double gain = target / raw;
        double a0 = den[0].Real;
        var b = num.Select(c => gain * c.Real / a0).ToArray();
        var a = den.Select(c => c.Real / a0).ToArray();
        return DigitalFilter.FromApproximation(b, a);
    }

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

    private static Complex Evaluate(Complex[] poly, double w)
    {
        var acc = Complex.Zero;
        for (int i = poly.Length - 1; i >= 0; i--)
        {
            acc = acc * w + poly[i];
        }

        return acc;
    }
}
