using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// Chebyshev type I filters (equiripple in the passband, monotonic in the stopband) by the bilinear transform $s = (1 - z^{-1})/(1 + z^{-1})$.
/// </summary>
/// <remarks>
/// The analog prototype has the squared magnitude $1/(1 + \varepsilon^2 T_N^2(\Omega))$ with $\varepsilon = \sqrt{10^{R_p/10} - 1}$ for a passband ripple of $R_p$ dB,
/// where $T_N$ is the Chebyshev polynomial. The prototype poles are $-\sinh\varphi\,\sin\theta_k + j\cosh\varphi\,\cos\theta_k$ with
/// $\varphi = \operatorname{arsinh}(1/\varepsilon)/N$ and $\theta_k = \pi(2k-1)/(2N)$. The digital filter has $N$ zeros at $z = -1$ (low-pass) or $z = 1$ (high-pass).
/// Coefficients are computed in rational arithmetic, as in <see cref="Butterworth"/>: the overloads taking <see cref="Rational"/> give
/// <c>digits</c> decimals, the ones taking <c>double</c> edges are rounded to <c>double</c> precision at the end.
/// The numerators with known zeros are exact integer multiples of $b_0$: $b_0 (1 + z^{-1})^N$ (low-pass), $b_0 (1 - z^{-1})^N$ (high-pass)
/// and $b_0 (1 - z^{-2})^N$ (band-pass), also with <c>double</c> edges. $b_0$ is exact for odd-order low-pass and
/// high-pass and taken to <c>digits</c> otherwise. The band-stop numerator is $b_0 (1 - 2\cos\omega_0\, z^{-1} + z^{-2})^N$ with the
/// centre frequency $\omega_0$; only $\cos\omega_0$ is rounded, where it is not visibly rational.
/// </remarks>
public static class ChebyshevI
{
    /// <summary>The highest order supported.</summary>
    public const int MaxOrder = Butterworth.MaxOrder;

    /// <summary>The low-pass filter with passband ripple <paramref name="rippleDb"/> (dB) and pre-warped cutoff $t = \tan(\omega_c/2)$.</summary>
    /// <remarks>The gain is $1$ at DC for odd orders and $10^{-R_p/20}$ for even orders; at the cutoff it is $10^{-R_p/20}$ (both to <paramref name="digits"/> decimals).</remarks>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, ripple outside (0, 10] dB, or $t$ outside $[10^{-6}, 10^{6}]$.</exception>
    public static DigitalFilter LowPass(int order, Rational rippleDb, Rational t, int digits = RationalMath.DefaultDigits) =>
        Design(order, rippleDb, t, highPass: false, digits);

    /// <summary>The low-pass with a <c>double</c> ripple, read as its shortest decimal form; coefficients to 30 decimals.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Order, ripple or $t$ out of range.</exception>
    public static DigitalFilter LowPass(int order, double rippleDb, Rational t) =>
        Design(order, Chebyshev.Decibels(rippleDb, 10, nameof(rippleDb)), t, highPass: false, RationalMath.DefaultDigits);

    /// <summary>The high-pass filter with passband ripple <paramref name="rippleDb"/> (dB) and pre-warped cutoff $t = \tan(\omega_c/2)$.</summary>
    /// <remarks>The gain is $1$ at Nyquist for odd orders and $10^{-R_p/20}$ for even orders; at the cutoff it is $10^{-R_p/20}$.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, ripple outside (0, 10] dB, or $t$ outside $[10^{-6}, 10^{6}]$.</exception>
    public static DigitalFilter HighPass(int order, Rational rippleDb, Rational t, int digits = RationalMath.DefaultDigits) =>
        Design(order, rippleDb, t, highPass: true, digits);

    /// <summary>The high-pass with a <c>double</c> ripple, read as its shortest decimal form; coefficients to 30 decimals.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Order, ripple or $t$ out of range.</exception>
    public static DigitalFilter HighPass(int order, double rippleDb, Rational t) =>
        Design(order, Chebyshev.Decibels(rippleDb, 10, nameof(rippleDb)), t, highPass: true, RationalMath.DefaultDigits);

    /// <summary>The low-pass for a cutoff in cycles per sample ($0 &lt; f_c &lt; 0.5$), pre-warped as $t = \tan(\pi f_c)$ to <paramref name="digits"/> decimals.</summary>
    public static DigitalFilter LowPassAt(int order, Rational rippleDb, Rational cutoff, int digits = RationalMath.DefaultDigits) =>
        LowPass(order, rippleDb, Chebyshev.PrewarpAt(cutoff, digits), digits);

    /// <summary>The high-pass for a cutoff in cycles per sample ($0 &lt; f_c &lt; 0.5$), pre-warped as $t = \tan(\pi f_c)$ to <paramref name="digits"/> decimals.</summary>
    public static DigitalFilter HighPassAt(int order, Rational rippleDb, Rational cutoff, int digits = RationalMath.DefaultDigits) =>
        HighPass(order, rippleDb, Chebyshev.PrewarpAt(cutoff, digits), digits);

    /// <summary>Convenience for a <c>double</c> cutoff: $t = \tan(\pi f_c)$ is rounded to a rational near the floating-point value.</summary>
    public static DigitalFilter LowPassAt(int order, double rippleDb, double cutoff) => LowPass(order, rippleDb, Chebyshev.PrewarpAt(cutoff));

    /// <summary>Convenience for a <c>double</c> cutoff: $t = \tan(\pi f_c)$ is rounded to a rational near the floating-point value.</summary>
    public static DigitalFilter HighPassAt(int order, double rippleDb, double cutoff) => HighPass(order, rippleDb, Chebyshev.PrewarpAt(cutoff));

    /// <summary>
    /// The band-pass of the given order (1 to 8) and passband ripple (dB) between the edges $f_1 &lt; f_2$ (cycles per sample), coefficients to
    /// <paramref name="digits"/> decimals. The gain at the centre frequency is the prototype's DC value (1 for odd order,
    /// $1/\sqrt{1+\varepsilon^2}$ for even order). The result has order $2N$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple or edges are out of range.</exception>
    public static DigitalFilter BandPassAt(int order, Rational rippleDb, Rational lower, Rational upper, int digits = RationalMath.DefaultDigits) =>
        Band(order, rippleDb, lower, upper, stop: false, digits).ToFilter();

    /// <summary>
    /// The band-stop of the given order (1 to 8) and passband ripple (dB) between the edges $f_1 &lt; f_2$ (cycles per sample), coefficients to
    /// <paramref name="digits"/> decimals. The gain at DC is the prototype's DC value. The result has order $2N$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple or edges are out of range.</exception>
    public static DigitalFilter BandStopAt(int order, Rational rippleDb, Rational lower, Rational upper, int digits = RationalMath.DefaultDigits) =>
        Band(order, rippleDb, lower, upper, stop: true, digits).ToFilter();

    /// <summary>The band-pass for <c>double</c> arguments, rounded to <c>double</c> precision except for the exact factors of zeros at $z = \pm 1$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple or edges are out of range.</exception>
    public static DigitalFilter BandPassAt(int order, double rippleDb, double lower, double upper)
    {
        BandDesign.CheckEdges(lower, upper);
        return Band(order, Chebyshev.Decibels(rippleDb, 10, nameof(rippleDb)), Rational.FromDouble(lower), Rational.FromDouble(upper),
            stop: false, BandDesign.RoundedDigits).ToRounded();
    }

    /// <summary>The band-stop for <c>double</c> arguments, rounded to <c>double</c> precision; a rational $\cos\omega_0$ keeps the zeros at the centre exact.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple or edges are out of range.</exception>
    public static DigitalFilter BandStopAt(int order, double rippleDb, double lower, double upper)
    {
        BandDesign.CheckEdges(lower, upper);
        return Band(order, Chebyshev.Decibels(rippleDb, 10, nameof(rippleDb)), Rational.FromDouble(lower), Rational.FromDouble(upper),
            stop: true, BandDesign.RoundedDigits).ToRounded();
    }

    private static Transfer Band(int order, Rational rippleDb, Rational lower, Rational upper, bool stop, int digits)
    {
        Chebyshev.Check(order, MaxOrder, Rational.One);
        Chebyshev.CheckDecibels(rippleDb, 10, nameof(rippleDb));
        return BandDesign.Design(w => Chebyshev.Type1Poles(order, Chebyshev.RippleEps(rippleDb, w), w), [], order, lower, upper, stop,
            w => Chebyshev.DcValue(order, rippleDb, w), digits);
    }

    private static DigitalFilter Design(int order, Rational rippleDb, Rational t, bool highPass, int digits)
    {
        Chebyshev.Check(order, MaxOrder, t);
        Chebyshev.CheckDecibels(rippleDb, 10, nameof(rippleDb));
        Precise.CheckDigits(digits);
        int work = digits + 12 + 2 * order * Precise.Magnitude(t);
        var poles = Chebyshev.Type1Poles(order, Chebyshev.RippleEps(rippleDb, work), work);
        return Realization.LowHigh(poles, [], order, t, highPass, Chebyshev.DcValue(order, rippleDb, work), digits, work).ToFilter();
    }
}

/// <summary>
/// Chebyshev type II filters (monotonic in the passband, equiripple in the stopband) by the bilinear transform $s = (1 - z^{-1})/(1 + z^{-1})$.
/// </summary>
/// <remarks>
/// The analog prototype has the squared magnitude $1/(1 + 1/(\varepsilon^2 T_N^2(\Omega_s/\Omega)))$ for a stopband edge $\Omega_s$ and a stopband gain $\delta = 10^{-A_s/20}$,
/// where $\varepsilon = \delta/\sqrt{1 - \delta^2}$. Its poles are the reciprocals $\Omega_s/\hat s_k$ of the type I poles, and its finite zeros are $j\Omega_s/\cos\theta_k$
/// (the zeros at infinity become $z = -1$ for the low-pass, the zeros at zero become $z = 1$ for the high-pass).
/// The zeros lie on the unit circle. The numerator is $b_0$ times the exact product of the factors $1 - 2\cos\omega\, z^{-1} + z^{-2}$ of
/// the zero pairs and $1 \pm z^{-1}$, so it is (anti)palindromic and the zeros at $z = \mp 1$ are exact. $\cos\omega$ is exact for the low-pass and
/// high-pass where $\cos^2\theta_k$ is rational (for example $N = 2, 3$) and otherwise taken to <c>digits</c> digits.
/// </remarks>
public static class ChebyshevII
{
    /// <summary>The highest order supported.</summary>
    public const int MaxOrder = Butterworth.MaxOrder;

    /// <summary>The low-pass filter with minimum stopband attenuation <paramref name="stopbandDb"/> (dB) and pre-warped stopband edge $t = \tan(\omega_s/2)$.</summary>
    /// <remarks>The gain is exactly $1$ at DC; at the stopband edge it is $10^{-A_s/20}$ (to <paramref name="digits"/> decimals).</remarks>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, attenuation outside (0, 100] dB, or $t$ outside $[10^{-6}, 10^{6}]$.</exception>
    public static DigitalFilter LowPass(int order, Rational stopbandDb, Rational t, int digits = RationalMath.DefaultDigits) =>
        Design(order, stopbandDb, t, highPass: false, digits);

    /// <summary>The low-pass with a <c>double</c> attenuation, read as its shortest decimal form; coefficients to 30 decimals.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Order, attenuation or $t$ out of range.</exception>
    public static DigitalFilter LowPass(int order, double stopbandDb, Rational t) =>
        Design(order, Chebyshev.Decibels(stopbandDb, 100, nameof(stopbandDb)), t, highPass: false, RationalMath.DefaultDigits);

    /// <summary>The high-pass filter with minimum stopband attenuation <paramref name="stopbandDb"/> (dB) and pre-warped stopband edge $t = \tan(\omega_s/2)$.</summary>
    /// <remarks>The gain is exactly $1$ at Nyquist; at the stopband edge it is $10^{-A_s/20}$.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, attenuation outside (0, 100] dB, or $t$ outside $[10^{-6}, 10^{6}]$.</exception>
    public static DigitalFilter HighPass(int order, Rational stopbandDb, Rational t, int digits = RationalMath.DefaultDigits) =>
        Design(order, stopbandDb, t, highPass: true, digits);

    /// <summary>The high-pass with a <c>double</c> attenuation, read as its shortest decimal form; coefficients to 30 decimals.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Order, attenuation or $t$ out of range.</exception>
    public static DigitalFilter HighPass(int order, double stopbandDb, Rational t) =>
        Design(order, Chebyshev.Decibels(stopbandDb, 100, nameof(stopbandDb)), t, highPass: true, RationalMath.DefaultDigits);

    /// <summary>The low-pass for a stopband edge in cycles per sample ($0 &lt; f_s &lt; 0.5$), pre-warped as $t = \tan(\pi f_s)$ to <paramref name="digits"/> decimals.</summary>
    public static DigitalFilter LowPassAt(int order, Rational stopbandDb, Rational edge, int digits = RationalMath.DefaultDigits) =>
        LowPass(order, stopbandDb, Chebyshev.PrewarpAt(edge, digits), digits);

    /// <summary>The high-pass for a stopband edge in cycles per sample ($0 &lt; f_s &lt; 0.5$), pre-warped as $t = \tan(\pi f_s)$ to <paramref name="digits"/> decimals.</summary>
    public static DigitalFilter HighPassAt(int order, Rational stopbandDb, Rational edge, int digits = RationalMath.DefaultDigits) =>
        HighPass(order, stopbandDb, Chebyshev.PrewarpAt(edge, digits), digits);

    /// <summary>Convenience for a <c>double</c> stopband edge: $t = \tan(\pi f_s)$ is rounded to a rational near the floating-point value.</summary>
    public static DigitalFilter LowPassAt(int order, double stopbandDb, double edge) => LowPass(order, stopbandDb, Chebyshev.PrewarpAt(edge));

    /// <summary>Convenience for a <c>double</c> stopband edge: $t = \tan(\pi f_s)$ is rounded to a rational near the floating-point value.</summary>
    public static DigitalFilter HighPassAt(int order, double stopbandDb, double edge) => HighPass(order, stopbandDb, Chebyshev.PrewarpAt(edge));

    /// <summary>
    /// The band-pass of the given order (1 to 8) and minimum stopband attenuation (dB) between the stopband edges $f_1 &lt; f_2$ (cycles per sample),
    /// coefficients to <paramref name="digits"/> decimals.
    /// Inside the band the response decreases monotonically from its centre value $1$ to $10^{-A_s/20}$ at both edges; outside the band it
    /// is equiripple with magnitude at most $10^{-A_s/20}$. The result has order $2N$.
    /// </summary>
    /// <remarks>
    /// The band transform of the low-pass prototype with the stopband edge at $\Omega = 1$: the prototype point $p = \pm 1$ maps to the edges,
    /// $p = 0$ to the centre frequency $\Omega_0 = \sqrt{\Omega_1 \Omega_2}$. The gain is $1$ at the centre frequency.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The order, attenuation or edges are out of range.</exception>
    public static DigitalFilter BandPassAt(int order, Rational stopbandDb, Rational lower, Rational upper, int digits = RationalMath.DefaultDigits) =>
        Band(order, stopbandDb, lower, upper, stop: false, digits).ToFilter();

    /// <summary>
    /// The band-stop of the given order (1 to 8) and minimum stopband attenuation (dB) inside the stop band $f_1 &lt; f_2$ (cycles per sample),
    /// coefficients to <paramref name="digits"/> decimals.
    /// The magnitude is $1$ at DC and at Nyquist, decreases monotonically to $10^{-A_s/20}$ at both edges and is equiripple with magnitude
    /// at most $10^{-A_s/20}$ inside the stop band. The result has order $2N$.
    /// </summary>
    /// <remarks>The prototype point $p = 0$ maps to DC; the gain is $1$ at DC, and the zeros lie at the centre frequency $\Omega_0$.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The order, attenuation or edges are out of range.</exception>
    public static DigitalFilter BandStopAt(int order, Rational stopbandDb, Rational lower, Rational upper, int digits = RationalMath.DefaultDigits) =>
        Band(order, stopbandDb, lower, upper, stop: true, digits).ToFilter();

    /// <summary>The band-pass for <c>double</c> arguments, rounded to <c>double</c> precision except for the exact factors of zeros at $z = \pm 1$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, attenuation or edges are out of range.</exception>
    public static DigitalFilter BandPassAt(int order, double stopbandDb, double lower, double upper)
    {
        BandDesign.CheckEdges(lower, upper);
        return Band(order, Chebyshev.Decibels(stopbandDb, 100, nameof(stopbandDb)), Rational.FromDouble(lower), Rational.FromDouble(upper),
            stop: false, BandDesign.RoundedDigits).ToRounded();
    }

    /// <summary>The band-stop for <c>double</c> arguments, rounded to <c>double</c> precision; a rational $\cos\omega_0$ keeps the zeros at the centre exact.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, attenuation or edges are out of range.</exception>
    public static DigitalFilter BandStopAt(int order, double stopbandDb, double lower, double upper)
    {
        BandDesign.CheckEdges(lower, upper);
        return Band(order, Chebyshev.Decibels(stopbandDb, 100, nameof(stopbandDb)), Rational.FromDouble(lower), Rational.FromDouble(upper),
            stop: true, BandDesign.RoundedDigits).ToRounded();
    }

    private static Transfer Band(int order, Rational stopbandDb, Rational lower, Rational upper, bool stop, int digits)
    {
        Chebyshev.Check(order, MaxOrder, Rational.One);
        Chebyshev.CheckDecibels(stopbandDb, 100, nameof(stopbandDb));
        return BandDesign.Design(w => Poles(order, stopbandDb, w), w => Zeros(order, w), order, lower, upper, stop, _ => 1, digits);
    }

    private static DigitalFilter Design(int order, Rational stopbandDb, Rational t, bool highPass, int digits)
    {
        Chebyshev.Check(order, MaxOrder, t);
        Chebyshev.CheckDecibels(stopbandDb, 100, nameof(stopbandDb));
        Precise.CheckDigits(digits);
        int work = digits + 17 + 2 * order * Precise.Magnitude(t);
        return Realization.LowHigh(Poles(order, stopbandDb, work), Zeros(order, work), order, t, highPass, 1, digits, work).ToFilter();
    }

    // poles of the unit-edge low-pass prototype
    private static Cx[] Poles(int order, Rational stopbandDb, int digits)
    {
        var delta = Precise.Exp10(-stopbandDb / 20, digits);
        var eps = RationalMath.Round(delta / RationalMath.Sqrt(1 - delta * delta, digits), digits);
        return Chebyshev.Type1Poles(order, eps, digits).Select(s => (Cx.Of(1) / s).Round(digits)).ToArray();
    }

    // finite zeros +-j / cos(theta_k) of the prototype, one entry per pair (the zero at infinity of an odd order is not listed)
    private static ZeroPair[] Zeros(int order, int digits) =>
        Enumerable.Range(1, order / 2)
            .Select(k =>
            {
                // cos^2(theta) = (1 + cos(2 theta)) / 2, rational exactly where cos(2 theta) is
                var turns = new Rational(2 * k - 1, 2 * order);
                return Precise.TryCosTurn(turns, out var c)
                    ? new ZeroPair(2 / (1 + c), Exact: true)
                    : new ZeroPair(RationalMath.Round(2 / (1 + Precise.CosTurn(turns, digits)), digits), Exact: false);
            })
            .ToArray();
}

/// <summary>Shared analog prototype of the Chebyshev designs (not public API).</summary>
internal static class Chebyshev
{
    public static void Check(int order, int maxOrder, Rational t)
    {
        if (order < 1 || order > maxOrder)
        {
            throw new ArgumentOutOfRangeException(nameof(order), order, $"The order must be between 1 and {maxOrder}.");
        }

        if (t > 1_000_000 || t < new Rational(1, 1_000_000))
        {
            throw new ArgumentOutOfRangeException(nameof(t), t, "The pre-warped cutoff tan(w/2) must lie in [1e-6, 1e6].");
        }
    }

    public static void CheckDecibels(Rational db, int max, string name)
    {
        if (!(db.IsPositive && db <= max))
        {
            throw new ArgumentOutOfRangeException(name, db, $"The value must be in (0, {max}] dB.");
        }
    }

    public static Rational Decibels(double db, int max, string name)
    {
        if (!(db > 0 && db <= max))
        {
            throw new ArgumentOutOfRangeException(name, db, $"The value must be in (0, {max}] dB.");
        }

        return Rational.FromShortestDecimal(db);
    }

    public static Rational PrewarpAt(double frequency)
    {
        if (!(frequency > 0 && frequency < 0.5))
        {
            throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "The frequency must be in (0, 0.5) cycles per sample.");
        }

        return Rational.FromDouble(Math.Tan(Math.PI * frequency), 1e-12);
    }

    public static Rational PrewarpAt(Rational frequency, int digits)
    {
        if (!(frequency.IsPositive && frequency < Precise.Half))
        {
            throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "The frequency must be in (0, 0.5) cycles per sample.");
        }

        Precise.CheckDigits(digits);
        return Precise.Prewarp(frequency, digits + 5);
    }

    // eps = sqrt(10^(Rp/10) - 1)
    public static Rational RippleEps(Rational rippleDb, int digits) =>
        RationalMath.Sqrt(Precise.Exp10(rippleDb / 10, digits + 5) - 1, digits);

    // the DC value of the prototype: 1 for odd orders, 10^(-Rp/20) for even ones
    public static Rational DcValue(int order, Rational rippleDb, int digits) => order % 2 == 1 ? 1 : Precise.Exp10(-rippleDb / 20, digits);

    // poles of the unit-edge type I prototype for the ripple parameter eps: e^phi = (1/eps + sqrt(1/eps^2 + 1))^(1/N)
    public static Cx[] Type1Poles(int order, Rational eps, int digits)
    {
        var inverse = RationalMath.Round(1 / eps, digits + 5);
        var e = RationalMath.Root(inverse + RationalMath.Sqrt(inverse * inverse + 1, digits + 5), order, digits + 5);
        var sinh = (e - 1 / e) * Precise.Half;
        var cosh = (e + 1 / e) * Precise.Half;
        var p = new Cx[order];
        for (int k = 1; k <= order; k++)
        {
            var turns = new Rational(2 * k - 1, 4 * order);
            p[k - 1] = new Cx(-sinh * Precise.SinTurn(turns, digits), cosh * Precise.CosTurn(turns, digits)).Round(digits);
        }

        return p;
    }
}
