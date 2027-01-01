using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// A Butterworth low-pass or high-pass in exact form, $H(z) = K (1 \pm z^{-1})^N / A(z^{-1})$ with $A(w) = \prod_k (1 - p_k w)$.
/// The numerator is $K(1 + z^{-1})^N$ (all zeros at $z = -1$) for a low-pass and $K(1 - z^{-1})^N$ (all zeros at $z = 1$) for a
/// high-pass, see <see cref="IsHighPass"/> and <see cref="Numerator"/>.
/// </summary>
/// <param name="Gain">The real factor $K$.</param>
/// <param name="Poles">The $N$ poles $p_k$.</param>
/// <param name="Denominator">The real coefficients of $A(w)$ in ascending powers of $w = z^{-1}$, starting with 1.</param>
public sealed partial record ButterworthFactorization(CyclotomicNumber Gain, IReadOnlyList<CyclotomicNumber> Poles, IReadOnlyList<CyclotomicNumber> Denominator)
{
    /// <summary>Whether this is a high-pass: the zeros are at $z = 1$ instead of $z = -1$.</summary>
    public bool IsHighPass { get; init; }

    /// <summary>The coefficients of $K(1 \pm w)^N$ in ascending powers of $w = z^{-1}$ (minus for a high-pass).</summary>
    public IReadOnlyList<CyclotomicNumber> Numerator
    {
        get
        {
            var b = new CyclotomicNumber[Poles.Count + 1];
            var binomial = Rational.One;
            for (int i = 0; i < b.Length; i++)
            {
                b[i] = (IsHighPass && i % 2 != 0 ? -binomial : binomial) * Gain;
                binomial = binomial * (Poles.Count - i) / (i + 1);
            }

            return b;
        }
    }
}

/// <summary>
/// A Butterworth band-pass or band-stop in exact form, $H(z) = B(z^{-1})/A(z^{-1})$ with real coefficients in a cyclotomic field.
/// </summary>
/// <param name="Numerator">The coefficients of $B(w)$ in ascending powers of $w = z^{-1}$.</param>
/// <param name="Denominator">The coefficients of $A(w)$ in ascending powers of $w = z^{-1}$, starting with 1.</param>
public sealed partial record ButterworthBandFactorization(IReadOnlyList<CyclotomicNumber> Numerator, IReadOnlyList<CyclotomicNumber> Denominator);

/// <summary>
/// Butterworth low-pass, high-pass, band-pass and band-stop filters by the bilinear transform $s = (1 - z^{-1})/(1 + z^{-1})$.
/// </summary>
/// <remarks>
/// The cutoff is given as the pre-warped analog cutoff $t = \tan(\omega_c/2)$, a rational number (for $t = 1$: $\omega_c = \pi/2$).
/// The squared magnitude is then an exact rational function of $c = \cos\omega$,
/// $$|H|^2 = \frac{t^{2N}(1 + c)^N}{t^{2N}(1 + c)^N + (1 - c)^N},$$
/// because $\tan^2(\omega/2) = (1-c)/(1+c)$; it is exactly $1/2$ at $c = (1 - t^2)/(1 + t^2)$. The coefficients of the filter itself are algebraic numbers
/// (the analog poles are $t\,e^{j\pi(2k+N-1)/(2N)}$, roots of unity scaled by $t$): <see cref="Factorization"/> gives them exactly, and
/// <see cref="LowPass"/> and <see cref="HighPass"/> compute the filter in rational arithmetic to the requested number of digits.
/// </remarks>
public static class Butterworth
{
    /// <summary>The highest order supported.</summary>
    public const int MaxOrder = 8;

    private static void Check(int order)
    {
        if (order < 1 || order > MaxOrder)
        {
            throw new ArgumentOutOfRangeException(nameof(order), order, $"The order must be between 1 and {MaxOrder}.");
        }
    }

    private static void CheckCutoff(Rational t)
    {
        if (t > 1_000_000 || t < new Rational(1, 1_000_000))
        {
            throw new ArgumentOutOfRangeException(nameof(t), t, "The pre-warped cutoff tan(wc/2) must lie in [1e-6, 1e6].");
        }
    }

    /// <summary>The exact squared magnitude as a rational function of $c = \cos\omega$.</summary>
    public static CosineRational MagnitudeSquared(int order, Rational t)
    {
        Check(order);
        CheckCutoff(t);
        var tn = Rational.Pow(t * t, order);
        var up = Polynomial.Of(1, 1).Pow(order).Scale(tn);
        var down = Polynomial.Of(1, -1).Pow(order);
        Steps.AddFormula("Squared magnitude", $@"|H|^2 = \frac{{t^{{2N}}(1+c)^N}}{{t^{{2N}}(1+c)^N + (1-c)^N}},\ N = {order},\ t = {LatexFormatter.Format(t)}");
        return CosineRational.Reduced(up, up + down);
    }

    /// <summary>
    /// The low-pass of <see cref="LowPass"/>, or with <paramref name="highPass"/> the high-pass (the analog prototype under $s \mapsto t/s$),
    /// in exact algebraic form: $H(z) = K(1 \pm z^{-1})^N / \prod_k (1 - p_k z^{-1})$ with the poles
    /// $$p_k = \frac{1 - t^2 + 2jt\sin\theta_k}{1 - 2t\cos\theta_k + t^2},\quad \theta_k = \pi\,\frac{2k+N-1}{2N},\quad k = 1..N,$$
    /// in a cyclotomic field. The poles of both types are the same, because $t/s_k$ runs through the conjugates of $s_k$. The low-pass has
    /// the gain $K = \prod_k (1 - p_k)/2^N$ (unit gain at DC), the high-pass $K = \prod_k (1 + p_k)/2^N$ (unit gain at Nyquist); its squared
    /// magnitude is one minus <see cref="MagnitudeSquared"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, or $t$ outside $[10^{-6}, 10^6]$.</exception>
    /// <example><code>Butterworth.Factorization(2, 1).Poles   // +- j (sqrt2 - 1)</code></example>
    public static ButterworthFactorization Factorization(int order, Rational t, bool highPass = false)
    {
        Check(order);
        CheckCutoff(t);
        using var section = Steps.Section("Butterworth poles");
        Steps.Add($"Poles p_k = (1+s_k)/(1-s_k), s_k = t e^(j pi (2k+N-1)/(2N)), k = 1..N, N = {order}");
        var poles = new CyclotomicNumber[order];
        var denominator = new CyclotomicNumber[order + 1];
        denominator[0] = CyclotomicNumber.One;
        for (int k = 1; k <= order; k++)
        {
            var angle = new Rational(2 * k + order - 1, 2 * order);   // theta_k / pi
            var bottom = CyclotomicNumber.Of(1 + t * t) - 2 * t * CyclotomicNumber.CosPi(angle);
            var top = CyclotomicNumber.Of(1 - t * t) + CyclotomicNumber.I * (2 * t * CyclotomicNumber.SinPi(angle));
            var pole = top / bottom;
            poles[k - 1] = pole;
            denominator[k] = CyclotomicNumber.Zero;
            for (int i = k; i > 0; i--)
            {
                denominator[i] -= pole * denominator[i - 1];
            }

            Steps.AddFormula($"Pole {k}", $"p_{k} = {pole.ToLatex()}");
        }

        // A(1) for the low-pass, A(-1) for the high-pass: the value of the denominator where the gain is 1
        var atPassBand = CyclotomicNumber.Zero;
        for (int i = 0; i <= order; i++)
        {
            atPassBand = highPass && i % 2 != 0 ? atPassBand - denominator[i] : atPassBand + denominator[i];
        }

        return new ButterworthFactorization(new Rational(1, 1 << order) * atPassBand, poles, denominator) { IsHighPass = highPass };
    }

    /// <summary>
    /// The band-pass, or with <paramref name="stop"/> the band-stop, of <see cref="BandPassAt(int, Rational, Rational, int)"/> and
    /// <see cref="BandStopAt(int, Rational, Rational, int)"/> with exact coefficients, for the pre-warped edges
    /// $t_1 = \tan(\omega_1/2) &lt; t_2 = \tan(\omega_2/2)$. With $w = z^{-1}$, $B = t_2 - t_1$, $\Omega_0^2 = t_1 t_2$ and the prototype poles
    /// $p_k = e^{j\pi(2k+N-1)/(2N)}$ both filters have the denominator
    /// $$\prod_{k=1}^{N}\big((1 - w)^2 - B p_k (1 - w^2) + \Omega_0^2 (1 + w)^2\big),$$
    /// divided by its constant term $D_0$. The numerator is $B^N (1 - w^2)^N / D_0$ (band-pass) or
    /// $((1-w)^2 + \Omega_0^2 (1+w)^2)^N / D_0$ (band-stop). The gain is exactly 1 at the centre frequency of the band-pass and at
    /// DC and Nyquist of the band-stop, and $|H|^2 = \tfrac12$ exactly at both edges.
    /// </summary>
    /// <param name="order">The order $N$ of the prototype; the filter has order $2N$.</param>
    /// <param name="lower">The pre-warped lower edge $t_1$.</param>
    /// <param name="upper">The pre-warped upper edge $t_2$.</param>
    /// <param name="stop">Whether to build the band-stop.</param>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, or not $10^{-6} \le t_1 &lt; t_2 \le 10^6$.</exception>
    /// <example><code>Butterworth.BandFactorization(1, new(1, 2), 2).Denominator   // 1, 0, 1/7</code></example>
    public static ButterworthBandFactorization BandFactorization(int order, Rational lower, Rational upper, bool stop = false)
    {
        Check(order);
        CheckCutoff(lower);
        CheckCutoff(upper);
        if (!(lower < upper))
        {
            throw new ArgumentOutOfRangeException(nameof(lower), lower, "The edges must satisfy t1 < t2.");
        }

        using var section = Steps.Section(stop ? "Butterworth band-stop" : "Butterworth band-pass");
        var width = upper - lower;
        var square = lower * upper;
        Steps.AddFormula("Band transform", $@"B = {LatexFormatter.Format(width)},\ \Omega_0^2 = {LatexFormatter.Format(square)}");
        CyclotomicNumber[] denominator = [CyclotomicNumber.One];
        CyclotomicNumber[] numerator = [CyclotomicNumber.One];
        for (int k = 1; k <= order; k++)
        {
            var scaled = width * CyclotomicNumber.ExpIPi(new Rational(2 * k + order - 1, 2 * order));
            var fixedPart = CyclotomicNumber.Of(1 + square);
            denominator = Product(denominator, [fixedPart - scaled, CyclotomicNumber.Of(2 * square - 2), fixedPart + scaled]);
            numerator = Product(numerator, stop
                ? [fixedPart, CyclotomicNumber.Of(2 * square - 2), fixedPart]
                : [CyclotomicNumber.Of(width), CyclotomicNumber.Zero, CyclotomicNumber.Of(-width)]);
        }

        var leading = denominator[0];
        return new ButterworthBandFactorization([.. numerator.Select(c => c / leading)], [.. denominator.Select(c => c / leading)]);
    }

    private static CyclotomicNumber[] Product(CyclotomicNumber[] x, CyclotomicNumber[] y)
    {
        var product = new CyclotomicNumber[x.Length + y.Length - 1];
        Array.Fill(product, CyclotomicNumber.Zero);
        for (int i = 0; i < x.Length; i++)
        {
            for (int j = 0; j < y.Length; j++)
            {
                product[i + j] += x[i] * y[j];
            }
        }

        return product;
    }

    /// <summary>
    /// The digital low-pass of the given order (1 to 8) with pre-warped cutoff $t = \tan(\omega_c/2)$: all zeros at $z = -1$, unit DC gain,
    /// poles from the bilinear map of the analog prototype poles. The denominator is computed in rational arithmetic to
    /// <paramref name="digits"/> decimals; the numerator is exactly $b_0 (1 + z^{-1})^N$ with $b_0 = A(1)/2^N$, so the DC gain is exactly 1.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, $t$ outside $[10^{-6}, 10^6]$, or digits outside 1 to 500.</exception>
    public static DigitalFilter LowPass(int order, Rational t, int digits = RationalMath.DefaultDigits)
    {
        Check(order);
        CheckCutoff(t);
        Precise.CheckDigits(digits);
        using var section = Steps.Section("Butterworth low-pass");
        Steps.Add($"Analog prototype poles s_k = t e^(j pi (2k+N-1)/(2N)), k = 1..N, N = {order}; map p = (1+s)/(1-s)");
        int work = digits + 10 + 2 * order * Precise.Magnitude(t);
        return Realization.LowHigh(Prototype(order, work), [], order, t, highPass: false, 1, digits, work).ToFilter();
    }

    /// <summary>
    /// The low-pass for a cutoff in cycles per sample ($0 &lt; f_c &lt; 0.5$), pre-warped as $t = \tan(\pi f_c)$ to <paramref name="digits"/> decimals.
    /// </summary>
    public static DigitalFilter LowPassAt(int order, Rational cutoff, int digits = RationalMath.DefaultDigits) =>
        LowPass(order, Prewarp(cutoff, digits), digits);

    /// <summary>Convenience for a <c>double</c> cutoff: $t = \tan(\pi f_c)$ is rounded to a rational near the floating-point value.</summary>
    public static DigitalFilter LowPassAt(int order, double cutoff) => LowPass(order, Prewarp(cutoff));

    /// <summary>
    /// The digital high-pass of the given order (1 to 8) with pre-warped cutoff $t = \tan(\omega_c/2)$ (the analog prototype under
    /// $s \mapsto t/s$): all zeros at $z = 1$, unit gain at Nyquist, $|H|^2 = \tfrac12$ at the cutoff. The denominator is computed in
    /// rational arithmetic to <paramref name="digits"/> decimals; the numerator is exactly $b_0 (1 - z^{-1})^N$ with
    /// $b_0 = |A(-1)|/2^N$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Order outside 1 to 8, $t$ outside $[10^{-6}, 10^6]$, or digits outside 1 to 500.</exception>
    /// <example><code>Butterworth.HighPass(2, 1).Numerator   // (1 - sqrt2/2) (1 - w)^2 to 30 decimals</code></example>
    public static DigitalFilter HighPass(int order, Rational t, int digits = RationalMath.DefaultDigits)
    {
        Check(order);
        CheckCutoff(t);
        Precise.CheckDigits(digits);
        using var section = Steps.Section("Butterworth high-pass");
        Steps.Add($"Analog prototype poles s_k = e^(j pi (2k+N-1)/(2N)), k = 1..N, N = {order}; s -> t/s, map p = (1+s)/(1-s)");
        int work = digits + 10 + 2 * order * Precise.Magnitude(t);
        return Realization.LowHigh(Prototype(order, work), [], order, t, highPass: true, 1, digits, work).ToFilter();
    }

    /// <summary>
    /// The high-pass for a cutoff in cycles per sample ($0 &lt; f_c &lt; 0.5$), pre-warped as $t = \tan(\pi f_c)$ to <paramref name="digits"/> decimals.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, cutoff or digits are out of range.</exception>
    public static DigitalFilter HighPassAt(int order, Rational cutoff, int digits = RationalMath.DefaultDigits) =>
        HighPass(order, Prewarp(cutoff, digits), digits);

    /// <summary>Convenience for a <c>double</c> cutoff: $t = \tan(\pi f_c)$ is rounded to a rational near the floating-point value.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The order or cutoff is out of range.</exception>
    public static DigitalFilter HighPassAt(int order, double cutoff) => HighPass(order, Prewarp(cutoff));

    /// <summary>
    /// The band-pass of the given order (1 to 8) between the -3 dB edges $f_1 &lt; f_2$ (cycles per sample, $0 &lt; f_1 &lt; f_2 &lt; 0.5$),
    /// with unit gain at the centre frequency, coefficients to <paramref name="digits"/> decimals. The result has order $2N$, and the
    /// numerator is exactly $b_0 (1 - z^{-2})^N$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order is outside 1 to 8, or the edges are not $0 &lt; f_1 &lt; f_2 &lt; 0.5$.</exception>
    public static DigitalFilter BandPassAt(int order, Rational lower, Rational upper, int digits = RationalMath.DefaultDigits) =>
        Band(order, lower, upper, stop: false, digits).ToFilter();

    /// <summary>
    /// The band-stop of the given order (1 to 8) between the -3 dB edges $f_1 &lt; f_2$ (cycles per sample), with unit gain at DC and at Nyquist,
    /// coefficients to <paramref name="digits"/> decimals. The result has order $2N$. The numerator is exactly
    /// $b_0 (1 - 2\cos\omega_0\, z^{-1} + z^{-2})^N$: the $N$-fold zeros $e^{\pm j\omega_0}$ lie on the unit circle. $\cos\omega_0$ is exact where
    /// $\cos \pi(f_1+f_2)$ and $\cos \pi(f_2-f_1)$ are rational (or the first is $0$), otherwise taken to <paramref name="digits"/> digits.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order is outside 1 to 8, or the edges are not $0 &lt; f_1 &lt; f_2 &lt; 0.5$.</exception>
    public static DigitalFilter BandStopAt(int order, Rational lower, Rational upper, int digits = RationalMath.DefaultDigits) =>
        Band(order, lower, upper, stop: true, digits).ToFilter();

    /// <summary>The band-pass for <c>double</c> edges, rounded to <c>double</c> precision except for the exact factor $(1 - z^{-2})^N$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The order or the edges are out of range.</exception>
    public static DigitalFilter BandPassAt(int order, double lower, double upper)
    {
        BandDesign.CheckEdges(lower, upper);
        return Band(order, Rational.FromDouble(lower), Rational.FromDouble(upper), stop: false, BandDesign.RoundedDigits).ToRounded();
    }

    /// <summary>The band-stop for <c>double</c> edges, rounded to <c>double</c> precision; a rational $\cos\omega_0$ (edges with $f_1+f_2 = \tfrac12$) keeps the zeros exact.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The order or the edges are out of range.</exception>
    public static DigitalFilter BandStopAt(int order, double lower, double upper)
    {
        BandDesign.CheckEdges(lower, upper);
        return Band(order, Rational.FromDouble(lower), Rational.FromDouble(upper), stop: true, BandDesign.RoundedDigits).ToRounded();
    }

    private static Transfer Band(int order, Rational lower, Rational upper, bool stop, int digits)
    {
        Check(order);
        return BandDesign.Design(w => Prototype(order, w), [], order, lower, upper, stop, _ => 1, digits);
    }

    private static Rational Prewarp(Rational cutoff, int digits)
    {
        if (!(cutoff.IsPositive && cutoff < Precise.Half))
        {
            throw new ArgumentOutOfRangeException(nameof(cutoff), cutoff, "The cutoff must be in (0, 0.5) cycles per sample.");
        }

        Precise.CheckDigits(digits);
        return Precise.Prewarp(cutoff, digits + 5);
    }

    private static Rational Prewarp(double cutoff)
    {
        if (!(cutoff > 0 && cutoff < 0.5))
        {
            throw new ArgumentOutOfRangeException(nameof(cutoff), cutoff, "The cutoff must be in (0, 0.5) cycles per sample.");
        }

        return Rational.FromDouble(Math.Tan(Math.PI * cutoff), 1e-12);
    }

    // unit-cutoff analog Butterworth poles
    private static Cx[] Prototype(int order, int digits) =>
        Enumerable.Range(1, order).Select(k =>
        {
            var turns = new Rational(2 * k + order - 1, 4 * order);
            return new Cx(Precise.CosTurn(turns, digits), Precise.SinTurn(turns, digits));
        }).ToArray();
}
