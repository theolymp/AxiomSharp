using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// Band-pass and band-stop IIR designs from a unit-edge low-pass prototype by the analog frequency transformations followed by
/// the bilinear map, in rational arithmetic. Shared by the Butterworth, Chebyshev and elliptic designs (not public API).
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
    // the accuracy used when the result is rounded to double anyway
    public const int RoundedDigits = 20;

    public static void CheckEdges(double lower, double upper)
    {
        if (!(lower > 0 && lower < upper && upper < 0.5))
        {
            throw new ArgumentOutOfRangeException(nameof(lower), lower, "The edges must satisfy 0 < lower < upper < 0.5 cycles per sample.");
        }
    }

    public static void CheckEdges(Rational lower, Rational upper)
    {
        if (!(lower.IsPositive && lower < upper && upper < Precise.Half))
        {
            throw new ArgumentOutOfRangeException(nameof(lower), lower, "The edges must satisfy 0 < lower < upper < 0.5 cycles per sample.");
        }
    }

    public static Transfer Design(Func<int, Cx[]> poles, ZeroPair[] zeros, int order, Rational lower, Rational upper, bool stop,
        Func<int, Rational> target, int digits) => Design(poles, _ => zeros, order, lower, upper, stop, target, digits);

    // the prototype is a function of the working precision, which grows with the narrowness of the band
    public static Transfer Design(Func<int, Cx[]> poles, Func<int, ZeroPair[]> zeros, int order, Rational lower, Rational upper, bool stop,
        Func<int, Rational> target, int digits)
    {
        CheckEdges(lower, upper);
        Precise.CheckDigits(digits);
        int guard = 2 * order * (Precise.Magnitude(lower) + Precise.Magnitude(upper - lower) + Precise.Magnitude(Precise.Half - upper));
        int work = digits + 12 + guard;
        var w1 = Precise.Prewarp(lower, work);
        var w2 = Precise.Prewarp(upper, work);
        return Realization.Band(poles(work), zeros(work), w1, w2, Centre(lower, upper), stop, target(work), digits, work);
    }

    // cos(omega0) = (1 - w1 w2) / (1 + w1 w2) = cos(pi (f1 + f2)) / cos(pi (f2 - f1)), where that is visibly rational
    private static Rational? Centre(Rational lower, Rational upper)
    {
        if (!Precise.TryCosTurn((lower + upper) * Precise.Half, out var sum))
        {
            return null;
        }

        if (sum.IsZero)
        {
            return Rational.Zero;
        }

        return Precise.TryCosTurn((upper - lower) * Precise.Half, out var difference) ? sum / difference : null;
    }
}
