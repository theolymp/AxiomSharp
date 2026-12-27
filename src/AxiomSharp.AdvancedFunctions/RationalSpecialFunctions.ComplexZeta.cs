#nullable enable

using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;
using PC = AxiomSharp.AdvancedFunctions.PreciseComplex;
using PM = AxiomSharp.AdvancedFunctions.PreciseComplexMath;

namespace AxiomSharp.AdvancedFunctions;

public static partial class RationalSpecialFunctions
{
    #region Riemann zeta, beta and imaginary error function of complex arguments

    /// <summary>
    /// Riemann zeta function $\zeta(s)$ for complex (rational) $s \ne 1$, $|s| \le 1000$: for $\operatorname{Re} s \ge \tfrac12$ by
    /// Euler-Maclaurin summation, otherwise by the functional equation
    /// $\zeta(s) = 2^{s}\pi^{s-1}\sin\frac{\pi s}{2}\,\Gamma(1-s)\,\zeta(1-s)$. Exact for $s = 0, -1, -2, \dots$. Real and
    /// imaginary part have an absolute error below $10^{-d}$, $d$ = <paramref name="digits"/> $\le 1000$.
    /// Example: <c>Zeta(new Rational(1, 2) + 14 * ComplexOf&lt;Rational&gt;.I, 40)</c>.
    /// </summary>
    /// <exception cref="ArgumentException">$s = 1$ (pole).</exception>
    /// <exception cref="NotSupportedException">A limit is exceeded, or the accuracy cannot be reached.</exception>
    public static CQ Zeta(CQ s, int digits = RationalMath.DefaultDigits)
    {
        var p = Parts(s);
        CheckSize(p, 1000, "s");
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxComplexDigits);
        if (p == PC.One)
        {
            throw new ArgumentException("The zeta function has a pole at s = 1.", nameof(s));
        }

        if (p.IsInteger && !p.Re.IsPositive)
        {
            return Zeta(p.Re, digits);
        }

        if (p.Re >= new Rational(1, 2))
        {
            return Certify(digits, w => ZetaRight(p, w));
        }

        var one = PC.One - p;
        return Certify(digits, w =>
        {
            var (sin, _) = PM.SinCosPi(p / 2, w + 10);
            var factor = PM.Pow(2, p, w + 10) * PM.Pow(PM.Pi(w + 15), p - PC.One, w + 10);
            var gamma = PC.One / PM.ReciprocalGamma(one, w + 10);
            return ((factor * sin).RoundRelative(w + 10) * gamma.RoundRelative(w + 10) * ZetaRight(one, w + 5)).RoundRelative(w + 5);
        });
    }

    // Re s >= 1/2, s != 1: Euler-Maclaurin for the Hurwitz zeta function at a = 1
    private static PC ZetaRight(PC s, int w)
    {
        int n = w / 2 + (int)Math.Ceiling(s.Magnitude) + 8;
        for (int attempt = 0; attempt < 5; attempt++, n *= 2)
        {
            if (EulerMaclaurin(s, PC.One, n, w) is { } value)
            {
                return value;
            }
        }

        throw new NotSupportedException("The zeta function cannot be computed for this argument.");
    }

    /// <summary>
    /// Beta function $B(a,b) = \dfrac{\Gamma(a)\,\Gamma(b)}{\Gamma(a+b)}$ for complex $a$, $b$ with $|a|, |b| \le 1000$; it is $0$
    /// if $a+b$ is a pole of $\Gamma$ and $a$, $b$ are not. Real and imaginary part have an absolute error below $10^{-d}$,
    /// $d$ = <paramref name="digits"/> $\le 1000$. Example: <c>Beta(ComplexOf&lt;Rational&gt;.I, 1 - ComplexOf&lt;Rational&gt;.I, 40)</c>
    /// is $\pi/\sin(\pi i)$.
    /// </summary>
    /// <exception cref="ArgumentException">$a$ or $b$ is $0, -1, -2, \dots$</exception>
    /// <exception cref="NotSupportedException">A limit is exceeded, or the accuracy cannot be reached.</exception>
    public static CQ Beta(CQ a, CQ b, int digits = RationalMath.DefaultDigits)
    {
        PC pa = GammaArgument(a), pb = GammaArgument(b);
        var sum = pa + pb;
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        if (IsNonPositiveInteger(sum))
        {
            return CQ.Zero;
        }

        return Certify(digits, w =>
        {
            var top = PM.ReciprocalGamma(sum, w + 5);
            var bottom = PM.ReciprocalGamma(pa, w + 5) * PM.ReciprocalGamma(pb, w + 5);
            return (top / bottom.RoundRelative(w + 5)).RoundRelative(w + 5);
        });
    }

    /// <summary>
    /// The imaginary error function $\operatorname{erfi} z = -i\operatorname{erf}(iz)$ for complex $z$, $|z| \le 50$, with an
    /// absolute error below $10^{-d}$, $d$ = <paramref name="digits"/> $\le 1000$.
    /// </summary>
    /// <exception cref="NotSupportedException">A limit is exceeded, or the accuracy cannot be reached.</exception>
    public static CQ Erfi(CQ z, int digits = RationalMath.DefaultDigits)
    {
        var p = Parts(z);
        CheckSize(p, 50, "z");
        return Certify(digits, w => -PC.ImaginaryOne * ErfKernel(PC.ImaginaryOne * p, w));
    }

    #endregion
}
