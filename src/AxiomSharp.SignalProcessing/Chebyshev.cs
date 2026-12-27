using AxiomSharp.Core.Expressions;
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

    /// <summary>
    /// The low-pass of <see cref="LowPass(int, Rational, Rational, int)"/>, or with <paramref name="highPass"/> the high-pass, with exact
    /// coefficients: real sections of first and second order whose coefficients are expressions in radicals and cosines of rational
    /// multiples of $\pi$. With $\varepsilon = \sqrt{10^{R_p/10} - 1}$, $e = (1/\varepsilon + \sqrt{1/\varepsilon^2 + 1})^{1/N}$,
    /// $h = (e - 1/e)/2$ and $\theta_k = \pi(2k-1)/(2N)$, a conjugate pair of prototype poles is the factor $s^2 + 2\sigma s + m$ with
    /// $\sigma = h\sin\theta_k$ and $m = h^2 + \cos^2\theta_k$; an odd order has the factor $s + h$ too. The bilinear map with $s/t$
    /// (low-pass) or $t/s$ (high-pass) gives the sections. Every section has gain 1 at DC (low-pass) or at Nyquist (high-pass), and the
    /// overall gain is 1 for odd and $10^{-R_p/20}$ for even orders.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, ripple outside (0, 10] dB, or $t$ outside $[10^{-6}, 10^{6}]$.</exception>
    /// <example><code>ChebyshevI.Sections(2, 3, 1).ToFilter(20)</code></example>
    public static FilterSections Sections(int order, Rational rippleDb, Rational t, bool highPass = false)
    {
        Chebyshev.Check(order, MaxOrder, t);
        Chebyshev.CheckDecibels(rippleDb, 10, nameof(rippleDb));
        using var section = Steps.Section("Chebyshev I exact sections");
        var h = Chebyshev.Sinh(order, rippleDb);
        Expression edge = t;
        Expression two = 2;
        var sections = new List<FilterSection>();
        foreach (var (sine, cosine) in Chebyshev.Angles(order))
        {
            var sigma = h * sine;
            var m = h * h + cosine * cosine;
            // the prototype factor s^2 + 2 sigma s + m at s = (1 - w)/(t (1 + w)), or s = t (1 + w)/(1 - w)
            var square = highPass ? m : edge * edge * m;
            var constant = highPass ? edge * edge : 1;
            var linear = two * sigma * edge;
            var scale = highPass ? m : edge * edge * m;
            var sum = constant + square;
            var middle = two * (highPass ? edge * edge - m : edge * edge * m - 1);
            sections.Add(new FilterSection(
                [scale, highPass ? -(two * scale) : two * scale, scale],
                [sum + linear, middle, sum - linear]));
        }

        if (order % 2 == 1)
        {
            var scale = highPass ? h : edge * h;
            sections.Add(highPass
                ? new FilterSection([scale, -scale], [edge + h, edge - h])
                : new FilterSection([scale, scale], [1 + edge * h, edge * h - 1]));
        }

        return new FilterSections(Chebyshev.DcGain(order, rippleDb), sections);
    }

    /// <summary>
    /// The band-pass, or with <paramref name="stop"/> the band-stop, of <see cref="BandPassAt(int, Rational, Rational, Rational, int)"/> and
    /// <see cref="BandStopAt(int, Rational, Rational, Rational, int)"/> with exact coefficients, for the pre-warped edges
    /// $t_1 = \tan(\omega_1/2) &lt; t_2 = \tan(\omega_2/2)$. With $w = z^{-1}$, $B = t_2 - t_1$, $q = (1-w)^2 + t_1 t_2 (1+w)^2$ and
    /// $r = 1 - w^2$, each pair $s^2 + 2\sigma s + m$ of <see cref="Sections"/> is a section of order four with the denominator
    /// $q^2 + 2\sigma B q r + m B^2 r^2$ (band-pass) or $m q^2 + 2\sigma B q r + B^2 r^2$ (band-stop) and the numerator $m B^2 r^2$ or $m q^2$;
    /// an odd order has a section of order two, $(q + hBr)$ under $hBr$ or $(Br + hq)$ under $hq$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, ripple outside (0, 10] dB, or not $10^{-6} \le t_1 &lt; t_2 \le 10^6$.</exception>
    public static FilterSections BandSections(int order, Rational rippleDb, Rational lower, Rational upper, bool stop = false)
    {
        Chebyshev.Check(order, MaxOrder, lower);
        Chebyshev.Check(order, MaxOrder, upper);
        Chebyshev.CheckDecibels(rippleDb, 10, nameof(rippleDb));
        if (!(lower < upper))
        {
            throw new ArgumentOutOfRangeException(nameof(lower), lower, "The edges must satisfy t1 < t2.");
        }

        using var section = Steps.Section("Chebyshev I exact band sections");
        var h = Chebyshev.Sinh(order, rippleDb);
        var width = upper - lower;
        var square = lower * upper;
        Rational[] q = [1 + square, 2 * square - 2, 1 + square];
        Rational[] r = [1, 0, -1];
        // q^2, q r and r^2
        var qq = Chebyshev.Product(q, q);
        var qr = Chebyshev.Product(q, r);
        var rr = Chebyshev.Product(r, r);
        var sections = new List<FilterSection>();
        foreach (var (sine, cosine) in Chebyshev.Angles(order))
        {
            var sigma = h * sine;
            var m = h * h + cosine * cosine;
            var cross = 2 * sigma * width;
            Expression[] numerator = [.. (stop ? qq : rr).Select(c => m * (stop ? c : c * width * width))];
            Expression[] denominator = [.. Enumerable.Range(0, 5).Select(i => stop
                ? m * qq[i] + cross * qr[i] + (Expression)(width * width * rr[i])
                : qq[i] + cross * qr[i] + m * (width * width * rr[i]))];
            sections.Add(new FilterSection(numerator, denominator));
        }

        if (order % 2 == 1)
        {
            var scale = h * (Expression)(stop ? 1 : width);
            sections.Add(new FilterSection(
                [.. (stop ? q : r).Select(c => scale * c)],
                [.. Enumerable.Range(0, 3).Select(i => stop ? h * q[i] + (Expression)(width * r[i]) : (Expression)q[i] + h * (width * r[i]))]));
        }

        return new FilterSections(Chebyshev.DcGain(order, rippleDb), sections);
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

    /// <summary>
    /// The low-pass of <see cref="LowPass(int, Rational, Rational, int)"/>, or with <paramref name="highPass"/> the high-pass, with exact
    /// coefficients: real sections of first and second order whose coefficients are expressions in radicals and cosines of rational
    /// multiples of $\pi$. With $e = (10^{A_s/20} + \sqrt{10^{A_s/10} - 1})^{1/N}$, $h = (e - 1/e)/2$, $\theta_k = \pi(2k-1)/(2N)$,
    /// $\sigma = h\sin\theta_k$, $c = \cos\theta_k$ and $m = h^2 + c^2$, a pair of the unit-edge prototype is
    /// $(c^2 s^2 + 1)/(m s^2 + 2\sigma s + 1)$, and an odd order has $1/(h s + 1)$ too. The bilinear map with $s/t$ (low-pass) or
    /// $t/s$ (high-pass) gives the sections. Every section and the whole filter have gain 1 at DC (low-pass) or at Nyquist (high-pass).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, attenuation outside (0, 100] dB, or $t$ outside $[10^{-6}, 10^{6}]$.</exception>
    /// <example><code>ChebyshevII.Sections(2, 20, 1).ToFilter(20)</code></example>
    public static FilterSections Sections(int order, Rational stopbandDb, Rational t, bool highPass = false)
    {
        Chebyshev.Check(order, MaxOrder, t);
        Chebyshev.CheckDecibels(stopbandDb, 100, nameof(stopbandDb));
        using var section = Steps.Section("Chebyshev II exact sections");
        return SectionTransform.LowHigh(1, Prototype(order, stopbandDb), order, t, highPass);
    }

    /// <summary>
    /// The band-pass, or with <paramref name="stop"/> the band-stop, of <see cref="BandPassAt(int, Rational, Rational, Rational, int)"/> and
    /// <see cref="BandStopAt(int, Rational, Rational, Rational, int)"/> with exact coefficients, for the pre-warped stopband edges
    /// $t_1 = \tan(\omega_1/2) &lt; t_2 = \tan(\omega_2/2)$. The sections of <see cref="Sections"/> are taken at
    /// $s = q/(Br)$ (band-pass) or $s = Br/q$ (band-stop) with $q = (1-w)^2 + t_1 t_2 (1+w)^2$, $r = 1 - w^2$, $B = t_2 - t_1$ and $w = z^{-1}$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, attenuation outside (0, 100] dB, or not $10^{-6} \le t_1 &lt; t_2 \le 10^6$.</exception>
    public static FilterSections BandSections(int order, Rational stopbandDb, Rational lower, Rational upper, bool stop = false)
    {
        Chebyshev.Check(order, MaxOrder, lower);
        Chebyshev.CheckDecibels(stopbandDb, 100, nameof(stopbandDb));
        using var section = Steps.Section("Chebyshev II exact band sections");
        return SectionTransform.Band(1, Prototype(order, stopbandDb), order, lower, upper, stop);
    }

    // the unit-edge prototype in radicals: 1/eps = sqrt(10^(As/10) - 1) and sqrt(1/eps^2 + 1) = 10^(As/20)
    private static List<SectionTransform.Analog> Prototype(int order, Rational stopbandDb)
    {
        var e = Expression.Pow(
            Expression.Pow(10, stopbandDb / 20) + Expression.Sqrt(Expression.Pow(10, stopbandDb / 10) - 1), new Rational(1, order));
        var h = (e - 1 / e) / 2;
        Steps.AddFormula("Attenuation", $@"h = \sinh\frac{{\operatorname{{arsinh}}(1/\varepsilon)}}{{{order}}} = {h.ToLatex()}");
        Expression two = 2;
        var sections = new List<SectionTransform.Analog>();
        foreach (var (sine, cosine) in Chebyshev.Angles(order))
        {
            sections.Add(new SectionTransform.Analog([1, 0, cosine * cosine], [1, two * h * sine, h * h + cosine * cosine]));
        }

        if (order % 2 == 1)
        {
            sections.Add(new SectionTransform.Analog([1], [1, h]));
        }

        return sections;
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

    // sinh(arsinh(1/eps)/N) in radicals
    public static Expression Sinh(int order, Rational rippleDb)
    {
        var eps = Expression.Sqrt(Expression.Pow(10, rippleDb / 10) - 1);
        var e = Expression.Pow(1 / eps + Expression.Sqrt(1 / (eps * eps) + 1), new Rational(1, order));
        var h = (e - 1 / e) / 2;
        Steps.AddFormula("Ripple", $@"h = \sinh\frac{{\operatorname{{arsinh}}(1/\varepsilon)}}{{{order}}} = {h.ToLatex()}");
        return h;
    }

    // sin and cos of theta_k = pi (2k-1)/(2N) for the pairs of poles
    public static IEnumerable<(Expression Sine, Expression Cosine)> Angles(int order) =>
        Enumerable.Range(1, order / 2).Select(k =>
        {
            Expression angle = Expression.Pi * new Rational(2 * k - 1, 2 * order);
            return (Expression.Sin(angle), Expression.Cos(angle));
        });

    public static Expression DcGain(int order, Rational rippleDb) => order % 2 == 1 ? 1 : Expression.Pow(10, -rippleDb / 20);

    public static Rational[] Product(Rational[] x, Rational[] y)
    {
        var product = new Rational[x.Length + y.Length - 1];
        Array.Fill(product, Rational.Zero);
        for (int i = 0; i < x.Length; i++)
        {
            for (int j = 0; j < y.Length; j++)
            {
                product[i + j] += x[i] * y[j];
            }
        }

        return product;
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
