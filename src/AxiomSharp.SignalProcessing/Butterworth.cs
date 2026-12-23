using System.Numerics;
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
/// (the analog poles are $t\,e^{j\pi(2k+N-1)/(2N)}$, roots of unity scaled by $t$); they are computed in floating point and rounded to rationals.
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
        if (!t.IsPositive || t.ToDouble() is > 1e6 or < 1e-6)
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
    /// poles from the bilinear map of the analog prototype poles. The coefficients are rounded to rationals (accuracy about $10^{-15}$).
    /// </summary>
    public static DigitalFilter LowPass(int order, Rational t)
    {
        Check(order);
        CheckCutoff(t);
        double tt = t.ToDouble();
        using var section = Steps.Section("Butterworth low-pass");
        Steps.Add($"Analog prototype poles s_k = t e^(j pi (2k+N-1)/(2N)), k = 1..N, N = {order}; map p = (1+s)/(1-s)");
        var poles = new Complex[order];
        for (int k = 1; k <= order; k++)
        {
            var s = tt * Complex.FromPolarCoordinates(1, Math.PI * (2 * k + order - 1) / (2.0 * order));
            poles[k - 1] = (1 + s) / (1 - s);
        }
        // A(w) = prod (1 - p_k w), B(w) = G (1 + w)^N with H(1) = 1
        var a = new Complex[order + 1];
        a[0] = 1;
        for (int k = 0; k < order; k++)
        {
            for (int i = k + 1; i >= 1; i--)
            {
                a[i] -= poles[k] * a[i - 1];
            }
        }

        Complex aOne = a.Aggregate(Complex.Zero, (x, c) => x + c);
        double gain = aOne.Real / Math.Pow(2, order);
        var b = new double[order + 1];
        var binom = 1.0;
        for (int i = 0; i <= order; i++)
        {
            b[i] = gain * binom;
            binom = binom * (order - i) / (i + 1);
        }
        return DigitalFilter.FromApproximation(b, a.Select(c => c.Real).ToArray());
    }

    /// <summary>The low-pass for a cutoff in cycles per sample ($0 &lt; f_c &lt; 0.5$), pre-warped as $t = \tan(\pi f_c)$ and rounded to a rational.</summary>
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
    /// with unit gain at the centre frequency. The result has order $2N$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order is outside 1 to 8, or the edges are not $0 &lt; f_1 &lt; f_2 &lt; 0.5$.</exception>
    public static DigitalFilter BandPassAt(int order, double lower, double upper)
    {
        Check(order);
        BandDesign.CheckEdges(lower, upper);
        return BandDesign.Design(Prototype(order), lower, upper, stop: false, target: 1);
    }

    /// <summary>
    /// The band-stop of the given order (1 to 8) between the -3 dB edges $f_1 &lt; f_2$ (cycles per sample), with unit gain at DC and at Nyquist.
    /// The result has order $2N$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order is outside 1 to 8, or the edges are not $0 &lt; f_1 &lt; f_2 &lt; 0.5$.</exception>
    public static DigitalFilter BandStopAt(int order, double lower, double upper)
    {
        Check(order);
        BandDesign.CheckEdges(lower, upper);
        return BandDesign.Design(Prototype(order), lower, upper, stop: true, target: 1);
    }

    // unit-cutoff analog Butterworth poles
    private static Complex[] Prototype(int order) =>
        Enumerable.Range(1, order).Select(k => Complex.FromPolarCoordinates(1, Math.PI * (2 * k + order - 1) / (2.0 * order))).ToArray();
}
