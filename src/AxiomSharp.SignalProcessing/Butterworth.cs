using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// Butterworth low-pass filters by the bilinear transform $s = (1 - z^{-1})/(1 + z^{-1})$.
/// </summary>
/// <remarks>
/// The cutoff is given as the pre-warped analog cutoff $t = \tan(\omega_c/2)$, a rational number (for $t = 1$: $\omega_c = \pi/2$).
/// The squared magnitude is then an exact rational function of $c = \cos\omega$,
/// $$|H|^2 = \frac{t^{2N}(1 + c)^N}{t^{2N}(1 + c)^N + (1 - c)^N},$$
/// because $\tan^2(\omega/2) = (1-c)/(1+c)$; it is exactly $1/2$ at $c = (1 - t^2)/(1 + t^2)$. The coefficients of the filter itself are algebraic numbers
/// (the analog poles are $t\,e^{j\pi(2k+N-1)/(2N)}$, roots of unity scaled by $t$); they are computed in rational arithmetic to the requested
/// number of digits.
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
    /// The digital low-pass of the given order (1 to 8) with pre-warped cutoff $t = \tan(\omega_c/2)$: all zeros at $z = -1$, unit DC gain,
    /// poles from the bilinear map of the analog prototype poles. The coefficients are computed in rational arithmetic to
    /// <paramref name="digits"/> decimals; the DC gain is exactly 1.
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
    public static DigitalFilter LowPassAt(int order, Rational cutoff, int digits = RationalMath.DefaultDigits)
    {
        if (!(cutoff.IsPositive && cutoff < Precise.Half))
        {
            throw new ArgumentOutOfRangeException(nameof(cutoff), cutoff, "The cutoff must be in (0, 0.5) cycles per sample.");
        }

        Precise.CheckDigits(digits);
        return LowPass(order, Precise.Prewarp(cutoff, digits + 5), digits);
    }

    /// <summary>Convenience for a <c>double</c> cutoff: $t = \tan(\pi f_c)$ is rounded to a rational near the floating-point value.</summary>
    public static DigitalFilter LowPassAt(int order, double cutoff)
    {
        if (!(cutoff > 0 && cutoff < 0.5))
        {
            throw new ArgumentOutOfRangeException(nameof(cutoff), cutoff, "The cutoff must be in (0, 0.5) cycles per sample.");
        }

        return LowPass(order, Rational.FromDouble(Math.Tan(Math.PI * cutoff), 1e-12));
    }


    /// <summary>
    /// The band-pass of the given order (1 to 8) between the -3 dB edges $f_1 &lt; f_2$ (cycles per sample, $0 &lt; f_1 &lt; f_2 &lt; 0.5$),
    /// with unit gain at the centre frequency, coefficients to <paramref name="digits"/> decimals. The result has order $2N$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order is outside 1 to 8, or the edges are not $0 &lt; f_1 &lt; f_2 &lt; 0.5$.</exception>
    public static DigitalFilter BandPassAt(int order, Rational lower, Rational upper, int digits = RationalMath.DefaultDigits) =>
        Band(order, lower, upper, stop: false, digits).ToFilter();

    /// <summary>
    /// The band-stop of the given order (1 to 8) between the -3 dB edges $f_1 &lt; f_2$ (cycles per sample), with unit gain at DC and at Nyquist,
    /// coefficients to <paramref name="digits"/> decimals. The result has order $2N$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order is outside 1 to 8, or the edges are not $0 &lt; f_1 &lt; f_2 &lt; 0.5$.</exception>
    public static DigitalFilter BandStopAt(int order, Rational lower, Rational upper, int digits = RationalMath.DefaultDigits) =>
        Band(order, lower, upper, stop: true, digits).ToFilter();

    /// <summary>The band-pass for <c>double</c> edges: the coefficients are rounded to <c>double</c> precision.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The order or the edges are out of range.</exception>
    public static DigitalFilter BandPassAt(int order, double lower, double upper)
    {
        BandDesign.CheckEdges(lower, upper);
        return Band(order, Rational.FromDouble(lower), Rational.FromDouble(upper), stop: false, BandDesign.RoundedDigits).ToRounded();
    }

    /// <summary>The band-stop for <c>double</c> edges: the coefficients are rounded to <c>double</c> precision.</summary>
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

    // unit-cutoff analog Butterworth poles
    private static Cx[] Prototype(int order, int digits) =>
        Enumerable.Range(1, order).Select(k =>
        {
            var turns = new Rational(2 * k + order - 1, 4 * order);
            return new Cx(Precise.CosTurn(turns, digits), Precise.SinTurn(turns, digits));
        }).ToArray();
}
