#nullable enable

using System.Numerics;
using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;
using PC = AxiomSharp.AdvancedFunctions.PreciseComplex;
using PM = AxiomSharp.AdvancedFunctions.PreciseComplexMath;

namespace AxiomSharp.AdvancedFunctions;

public static partial class RationalSpecialFunctions
{
    #region Gamma, error function, exponential integrals and incomplete gamma of complex arguments

    /// <summary>
    /// $\Gamma(z)$ for complex (rational) $z$; real and imaginary part have an absolute error below $10^{-d}$,
    /// $d$ = <paramref name="digits"/> $\le 1000$, $|z| \le 1000$. Example: <c>Gamma(ComplexOf&lt;Rational&gt;.I, 50)</c>.
    /// </summary>
    /// <exception cref="ArgumentException">$z = 0, -1, -2, \dots$</exception>
    /// <exception cref="NotSupportedException">A limit is exceeded, or the accuracy cannot be reached.</exception>
    public static CQ Gamma(CQ z, int digits = RationalMath.DefaultDigits)
    {
        var p = GammaArgument(z);
        return Certify(digits, w => (PC.One / PM.ReciprocalGamma(p, w)).RoundRelative(w));
    }

    /// <summary>
    /// The logarithm of the gamma function, analytic in the plane cut along the negative real axis and real for positive $z$
    /// (in general not the principal logarithm of $\Gamma(z)$); on the cut the limit from $\operatorname{Im} z \gt 0$.
    /// Accuracy and limits as for <see cref="Gamma(CQ, int)"/>.
    /// </summary>
    public static CQ LnGamma(CQ z, int digits = RationalMath.DefaultDigits)
    {
        var p = GammaArgument(z);
        return Certify(digits, w =>
        {
            int shift = Shift(p, w);
            var result = PM.LnGammaStirling(p + shift, w);
            for (int k = 0; k < shift; k++)
            {
                result -= PM.Ln(p + k, w + 5);
            }

            return result;
        });
    }

    /// <summary>The same as <see cref="LnGamma(CQ, int)"/>.</summary>
    public static CQ LogGamma(CQ z, int digits = RationalMath.DefaultDigits) => LnGamma(z, digits);

    /// <summary>The digamma function $\psi(z) = \Gamma'(z)/\Gamma(z)$; accuracy and limits as for <see cref="Gamma(CQ, int)"/>.</summary>
    public static CQ Digamma(CQ z, int digits = RationalMath.DefaultDigits)
    {
        var p = GammaArgument(z);
        return Certify(digits, w => PsiDerivative(0, p, w));
    }

    /// <summary>The polygamma function $\psi^{(m)}(z)$, $1 \le m \le 100$; accuracy and limits as for
    /// <see cref="Gamma(CQ, int)"/>.</summary>
    public static CQ Polygamma(int m, CQ z, int digits = RationalMath.DefaultDigits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(m, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(m, 100);
        var p = GammaArgument(z);
        return Certify(digits, w => PsiDerivative(m, p, w));
    }

    /// <summary>
    /// The error function $\operatorname{erf} z$ for complex $z$, $|z| \le 50$, with an absolute error below $10^{-d}$,
    /// $d$ = <paramref name="digits"/> $\le 1000$. Example: <c>Erf(1 + ComplexOf&lt;Rational&gt;.I, 40)</c>.
    /// </summary>
    /// <exception cref="NotSupportedException">A limit is exceeded, or the accuracy cannot be reached.</exception>
    public static CQ Erf(CQ z, int digits = RationalMath.DefaultDigits)
    {
        var p = Parts(z);
        CheckSize(p, 50, "z");
        return Certify(digits, w => ErfKernel(p, w));
    }

    /// <summary>The complementary error function $1 - \operatorname{erf} z$; accuracy and limits as for
    /// <see cref="Erf(CQ, int)"/>.</summary>
    public static CQ Erfc(CQ z, int digits = RationalMath.DefaultDigits)
    {
        var p = Parts(z);
        CheckSize(p, 50, "z");
        return Certify(digits, w => PC.One - ErfKernel(p, w));
    }

    /// <summary>
    /// The exponential integral $\operatorname{Ei}(z) = \gamma + \operatorname{Ln} z + \sum_{k \ge 1} z^k/(k \cdot k!)$,
    /// principal logarithm: cut along the negative real axis, on the cut the limit from $\operatorname{Im} z \gt 0$ (so
    /// $\operatorname{Ei}(x) + i\pi$ for $x \lt 0$, where <c>Ei(Rational)</c> gives the real value). Absolute error below
    /// $10^{-d}$, $d$ = <paramref name="digits"/> $\le 1000$, $|z| \le 1000$.
    /// </summary>
    /// <exception cref="ArgumentException">$z = 0$.</exception>
    public static CQ Ei(CQ z, int digits = RationalMath.DefaultDigits)
    {
        var p = LogarithmicArgument(z);
        return Certify(digits, w => (PC)EulerGamma(w + 5) + PM.Ln(p, w + 5) + IntegralSeries(p, w));
    }

    /// <summary>
    /// The exponential integral $E_1(z) = \int_z^\infty e^{-t}/t\,dt$, cut along the negative real axis (on the cut the limit
    /// from $\operatorname{Im} z \gt 0$); accuracy and limits as for <see cref="Ei(CQ, int)"/>.
    /// </summary>
    /// <exception cref="ArgumentException">$z = 0$.</exception>
    public static CQ E1(CQ z, int digits = RationalMath.DefaultDigits)
    {
        var p = LogarithmicArgument(z);
        return Certify(digits, w => -((PC)EulerGamma(w + 5) + PM.Ln(p, w + 5) + IntegralSeries(-p, w)));
    }

    /// <summary>
    /// The upper incomplete gamma function $\Gamma(s, z) = \int_z^\infty t^{s-1} e^{-t}\,dt$, cut along the negative real axis
    /// (on the cut the limit from $\operatorname{Im} z \gt 0$). Absolute error below $10^{-d}$,
    /// $d$ = <paramref name="digits"/> $\le 1000$; $|s|, |z| \le 1000$.
    /// </summary>
    /// <exception cref="ArgumentException">$z = 0$ and $\operatorname{Re} s \le 0$.</exception>
    public static CQ UpperIncompleteGamma(CQ s, CQ z, int digits = RationalMath.DefaultDigits)
    {
        PC ps = Parts(s), pz = Parts(z);
        CheckSize(ps, 999, "s");
        CheckSize(pz, 1000, "z");
        if (pz.IsZero)
        {
            return ps.Re.IsPositive ? Gamma(s, digits) : throw new ArgumentException("Gamma(s, 0) needs Re s > 0.", nameof(z));
        }

        var a = PC.One - ps;
        return Certify(digits, w => (PM.Exp(-pz, w + 5) * Tricomi(a, a, pz, w)).RoundRelative(w + 5));
    }

    /// <summary>
    /// The lower incomplete gamma function $\gamma(s, z) = \Gamma(s) - \Gamma(s, z)$, principal value of $z^s$; accuracy and
    /// limits as for <see cref="UpperIncompleteGamma(CQ, CQ, int)"/>.
    /// </summary>
    /// <exception cref="ArgumentException">$s = 0, -1, -2, \dots$, or $z = 0$ and $\operatorname{Re} s \le 0$.</exception>
    public static CQ LowerIncompleteGamma(CQ s, CQ z, int digits = RationalMath.DefaultDigits)
    {
        PC ps = Parts(s), pz = Parts(z);
        CheckSize(ps, 999, "s");
        CheckSize(pz, 1000, "z");
        if (IsNonPositiveInteger(ps))
        {
            throw new ArgumentException("gamma(s, z) has a pole at s = 0, -1, -2, ...", nameof(s));
        }

        if (pz.IsZero)
        {
            return ps.Re.IsPositive ? CQ.Zero : throw new ArgumentException("gamma(s, 0) needs Re s > 0.", nameof(z));
        }

        return Certify(digits, w =>
            (PM.Pow(pz, ps, w + 5) * PM.Exp(-pz, w + 5) / ps * Kummer(PC.One, ps + 1, pz, w)).RoundRelative(w + 5));
    }

    private static PC GammaArgument(CQ z)
    {
        var p = Parts(z);
        CheckSize(p, 1000, "z");
        return IsNonPositiveInteger(p)
            ? throw new ArgumentException("Pole of the gamma function at z = 0, -1, -2, ...", nameof(z))
            : p;
    }

    private static PC LogarithmicArgument(CQ z)
    {
        var p = Parts(z);
        CheckSize(p, 1000, "z");
        return p.IsZero ? throw new ArgumentException("The exponential integral is not finite at z = 0.", nameof(z)) : p;
    }

    // smallest shift that moves z into the range of the asymptotic expansions
    private static int Shift(PC z, int w) =>
        (int)BigInteger.Max(0, Rational.Ceiling((3 * w / 5) + 10 - z.Re).Numerator);

    // psi^(m)(z) = psi^(m)(z + n) - sum_{k < n} (-1)^m m!/(z + k)^(m+1), with the asymptotic series at z + n
    private static PC PsiDerivative(int m, PC z, int w)
    {
        int shift = Shift(z, w) + m;
        var x = z + shift;
        var inverse = (PC.One / x).RoundRelative(w + 10);
        var square = (inverse * inverse).RoundRelative(w + 10);
        var factorial = new Rational(Factorial(m), BigInteger.One);
        PC result;
        PC power = PC.One; // x^-m
        for (int k = 0; k < m; k++)
        {
            power = (power * inverse).RoundRelative(w + 10);
        }

        if (m == 0)
        {
            result = PM.Ln(x, w + 5) - inverse * new Rational(1, 2);
        }
        else
        {
            result = power * (factorial / m) + power * inverse * (factorial / 2);
        }

        // coefficient (2k + m - 1)!/(2k)!, starting with k = 1
        var coefficient = factorial * (m + 1) / 2;
        for (int k = 1; ; k++)
        {
            power = (power * square).RoundRelative(w + 10);
            var term = power * (Bernoulli(2 * k) * coefficient);
            if (m == 0)
            {
                result -= term;
            }
            else
            {
                result += term;
            }

            if (term.IsZero || term.Log10Magnitude < -(w + 3))
            {
                break;
            }

            if (k > 4 * w + 20)
            {
                throw new NotSupportedException("The asymptotic series does not reach the accuracy.");
            }

            coefficient = coefficient * (2 * k + m) * (2 * k + m + 1) / ((2 * k + 1) * (2 * k + 2));
        }

        if (m > 0 && m % 2 == 0)
        {
            result = -result;
        }

        for (int k = 0; k < shift; k++)
        {
            var base1 = (PC.One / (z + k)).RoundRelative(w + 10);
            var p = base1;
            for (int j = 0; j < m; j++)
            {
                p = (p * base1).RoundRelative(w + 10);
            }

            result -= p * (m % 2 == 0 ? factorial : -factorial);
            result = result.Round(Math.Max(1, w + 10 - (int)Math.Max(0, result.Log10Magnitude)));
        }

        return result;
    }

    private static PC ErfKernel(PC z, int w)
    {
        if (z.IsZero)
        {
            return PC.Zero;
        }

        var square = z * z;
        BigInteger bound = Bound(square);
        var sum = SumSeries(w, k => -square * (2 * k + 1) / ((k + 1) * (2 * k + 3)), k => k >= 2 * bound);
        return (sum * z * (2 / RationalMath.Sqrt(PM.Pi(w + 10), w + 5))).RoundRelative(w + 5);
    }

    // sum_{k >= 1} x^k/(k k!)
    private static PC IntegralSeries(PC x, int w)
    {
        BigInteger bound = Bound(x);
        var sum = SumSeries(w, j => x * (j + 1) / (Rational)((j + 2L) * (j + 2L)), j => j >= 2 * bound);
        return (sum * x).RoundRelative(w + 5);
    }

    #endregion
}
