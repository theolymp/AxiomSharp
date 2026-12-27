#nullable enable

using System.Numerics;
using ComplexNumber = System.Numerics.Complex;
using PC = AxiomSharp.AdvancedFunctions.PreciseComplex;
using PM = AxiomSharp.AdvancedFunctions.PreciseComplexMath;

namespace AxiomSharp.AdvancedFunctions;

public static partial class SpecialFunctions
{
    #region Bessel functions of complex order and argument

    /// <summary>Significant digits of the internal computation of the complex Bessel functions (rounded to double at the end).</summary>
    private const int ComplexBesselDigits = 18;

    /// <summary>
    /// Bessel function of the first kind $J_\nu(z)$ for complex order $\nu$ and complex argument $z$ (principal branch,
    /// cut along the negative real axis for non-integer $\nu$):
    /// $J_\nu(z) = \left(\frac{z}{2}\right)^{\nu}\sum_{k\ge 0}\frac{(-z^{2}/4)^{k}}{k!\,\Gamma(\nu+k+1)}$.
    /// </summary>
    /// <remarks>
    /// The power series is summed in exact rational complex arithmetic with guard digits against cancellation, the factor
    /// $(z/2)^\nu/\Gamma(\nu+1)$ with an arbitrary-precision complex gamma function; for large $|z|$ Hankel's expansion is used,
    /// and for $\operatorname{Re} z \lt 0$ the reflection $J_\nu(z) = e^{\pm i\pi\nu}J_\nu(-z)$ ($+$ for $\operatorname{Im} z \ge 0$).
    /// The result is accurate to about double precision relative to the size of the terms (near a zero: absolute).
    /// Example: $J_{1/2}(z) = \sqrt{2/(\pi z)}\,\sin z$.
    /// </remarks>
    public static ComplexNumber BesselJ(ComplexNumber nu, ComplexNumber z) =>
        ComplexBessel.J(PC.FromComplex(nu), PC.FromComplex(z), ComplexBesselDigits).ToComplex();

    /// <summary>
    /// Bessel function of the second kind $Y_\nu(z) = \dfrac{J_\nu(z)\cos\nu\pi - J_{-\nu}(z)}{\sin\nu\pi}$ for complex $\nu$, $z \ne 0$
    /// (integer $\nu$: the limit, summed as the logarithmic series). Example: $Y_{1/2}(z) = -\sqrt{2/(\pi z)}\,\cos z$.
    /// </summary>
    /// <remarks>Near integer orders the quotient cancels; the digits lost are recovered by recomputing with more guard digits.
    /// For $\operatorname{Re} z \lt 0$: $Y_\nu(z e^{\pm i\pi}) = e^{\mp i\nu\pi}Y_\nu(z) \pm 2i\cos(\nu\pi)\,J_\nu(z)$.</remarks>
    public static ComplexNumber BesselY(ComplexNumber nu, ComplexNumber z) =>
        ComplexBessel.Y(PC.FromComplex(nu), PC.FromComplex(z), ComplexBesselDigits).ToComplex();

    /// <summary>
    /// Modified Bessel function of the first kind $I_\nu(z) = \left(\frac{z}{2}\right)^{\nu}\sum_{k\ge 0}\frac{(z^{2}/4)^{k}}{k!\,\Gamma(\nu+k+1)}$
    /// for complex $\nu$ and $z$; $I_\nu(z) = e^{-i\nu\pi/2}J_\nu(iz)$ for $-\pi \lt \arg z \le \pi/2$.
    /// Example: $I_{1/2}(z) = \sqrt{2/(\pi z)}\,\sinh z$.
    /// </summary>
    public static ComplexNumber BesselI(ComplexNumber nu, ComplexNumber z) =>
        ComplexBessel.I(PC.FromComplex(nu), PC.FromComplex(z), ComplexBesselDigits).ToComplex();

    /// <summary>
    /// Modified Bessel function of the second kind $K_\nu(z) = \dfrac{\pi}{2}\,\dfrac{I_{-\nu}(z) - I_\nu(z)}{\sin\nu\pi}$ for complex $\nu$,
    /// $z \ne 0$ (integer $\nu$: the logarithmic series). Example: $K_{1/2}(z) = \sqrt{\pi/(2z)}\,e^{-z}$.
    /// </summary>
    /// <remarks>For $\operatorname{Re} z \lt 0$: $K_\nu(z e^{\pm i\pi}) = e^{\mp i\nu\pi}K_\nu(z) \mp i\pi I_\nu(z)$.</remarks>
    public static ComplexNumber BesselK(ComplexNumber nu, ComplexNumber z) =>
        ComplexBessel.K(PC.FromComplex(nu), PC.FromComplex(z), ComplexBesselDigits).ToComplex();

    /// <summary>
    /// Hankel function (Bessel function of the third kind) $H^{(1)}_\nu(z) = J_\nu(z) + iY_\nu(z)$ for complex $\nu$, $z \ne 0$;
    /// exponentially small for $\operatorname{Im} z \to +\infty$, where it is computed without the cancellation of $J + iY$.
    /// Example: $H^{(1)}_{1/2}(z) = -i\sqrt{2/(\pi z)}\,e^{iz}$.
    /// </summary>
    public static ComplexNumber HankelH1(ComplexNumber nu, ComplexNumber z) =>
        ComplexBessel.H(PC.FromComplex(nu), PC.FromComplex(z), ComplexBesselDigits, first: true).ToComplex();

    /// <summary>Hankel function $H^{(2)}_\nu(z) = J_\nu(z) - iY_\nu(z)$ for complex $\nu$, $z \ne 0$.
    /// Example: $H^{(2)}_{1/2}(z) = i\sqrt{2/(\pi z)}\,e^{-iz}$.</summary>
    public static ComplexNumber HankelH2(ComplexNumber nu, ComplexNumber z) =>
        ComplexBessel.H(PC.FromComplex(nu), PC.FromComplex(z), ComplexBesselDigits, first: false).ToComplex();

    #endregion
}

/// <summary>
/// The complex Bessel functions with a requested number of significant digits. All functions reduce to
/// $\operatorname{Re} z \ge 0$ by the reflection formulas; there either the power series (moderate $|z|$) or Hankel's expansion
/// (large $|z|$) is used.
/// </summary>
internal static class ComplexBessel
{
    private const double Log10E = 0.43429448190325182;

    // ---- dispatch with reflection (z = z' e^{iπs}, s = +1 for Im z >= 0, -1 otherwise, Re z' > 0) ----

    public static PC J(PC nu, PC z, int d)
    {
        if (z.IsZero)
        {
            return AtZero(nu, "J");
        }

        if (!z.Re.IsNegative)
        {
            return JRight(nu, z, d);
        }

        int s = z.Im.IsNegative ? -1 : 1;
        Report("Reflection", s > 0 ? @"J_\nu(-z) = e^{i\pi\nu}J_\nu(z)" : @"J_\nu(-z) = e^{-i\pi\nu}J_\nu(z)");
        return (PM.ExpIPi(s * nu, d + 3) * JRight(nu, -z, d + 2)).RoundRelative(d + 2);
    }

    public static PC I(PC nu, PC z, int d)
    {
        if (z.IsZero)
        {
            return AtZero(nu, "I");
        }

        if (!z.Re.IsNegative)
        {
            return IRight(nu, z, d);
        }

        int s = z.Im.IsNegative ? -1 : 1;
        return (PM.ExpIPi(s * nu, d + 3) * IRight(nu, -z, d + 2)).RoundRelative(d + 2);
    }

    public static PC Y(PC nu, PC z, int d)
    {
        if (z.IsZero)
        {
            throw new ArgumentException("Y_nu has a singularity at z = 0.");
        }

        if (!z.Re.IsNegative)
        {
            return YRight(nu, z, d);
        }

        int s = z.Im.IsNegative ? -1 : 1;
        var zr = -z;
        int w = d + 4;
        var (_, cos) = PM.SinCosPi(nu, w);
        var y = PM.ExpIPi(-s * nu, w) * YRight(nu, zr, w) + s * 2 * PC.ImaginaryOne * cos * JRight(nu, zr, w);
        return y.RoundRelative(d + 2);
    }

    public static PC K(PC nu, PC z, int d)
    {
        if (z.IsZero)
        {
            throw new ArgumentException("K_nu has a singularity at z = 0.");
        }

        if (!z.Re.IsNegative)
        {
            return KRight(nu, z, d);
        }

        int s = z.Im.IsNegative ? -1 : 1;
        var zr = -z;
        int w = d + 4;
        var pi = RationalMath.Pi(w + 3);
        var k = PM.ExpIPi(-s * nu, w) * KRight(nu, zr, w) - s * pi * PC.ImaginaryOne * IRight(nu, zr, w);
        return k.RoundRelative(d + 2);
    }

    public static PC H(PC nu, PC z, int d, bool first)
    {
        if (z.IsZero)
        {
            throw new ArgumentException("The Hankel functions have a singularity at z = 0.");
        }

        if (!z.Re.IsNegative)
        {
            return HRight(nu, z, d, first);
        }

        int s = z.Im.IsNegative ? -1 : 1;
        var zr = -z;
        int w = d + 4;
        // H1(z' e^{iπ}) = -e^{-iνπ} H2(z'),  H1(z' e^{-iπ}) = 2cos(νπ) H1(z') + e^{-iνπ} H2(z')
        // H2(z' e^{-iπ}) = -e^{iνπ} H1(z'),  H2(z' e^{iπ}) = 2cos(νπ) H2(z') + e^{iνπ} H1(z')
        if (first && s > 0)
        {
            return (-PM.ExpIPi(-nu, w) * HRight(nu, zr, w, first: false)).RoundRelative(d + 2);
        }

        if (!first && s < 0)
        {
            return (-PM.ExpIPi(nu, w) * HRight(nu, zr, w, first: true)).RoundRelative(d + 2);
        }

        var (_, cos) = PM.SinCosPi(nu, w);
        var same = HRight(nu, zr, w, first);
        var other = HRight(nu, zr, w, !first);
        var phase = PM.ExpIPi(first ? -nu : nu, w);
        return (2 * cos * same + phase * other).RoundRelative(d + 2);
    }

    private static PC AtZero(PC nu, string name)
    {
        if (nu.IsZero)
        {
            return PC.One;
        }

        if (nu.Re.IsPositive || (nu.IsInteger))
        {
            return PC.Zero;     // J_{-n}(0) = (-1)^n J_n(0) = 0
        }

        throw new ArgumentException($"{name}_nu(0) is not finite for Re nu <= 0, nu not an integer.");
    }

    // ---- Re z >= 0 ----

    private static PC JRight(PC nu, PC z, int d)
    {
        if (Asymptotic(nu, z, d) is { } a)
        {
            return ((a.H1 + a.H2) / 2).RoundRelative(d + 2);
        }

        return Series(nu, z, d, modified: false);
    }

    private static PC IRight(PC nu, PC z, int d)
    {
        // large |z|: I_ν(z) = e^{-iνπ/2} J_ν(iz) for -π < arg z <= π/2 (J then uses Hankel's expansion)
        if (z.Magnitude >= Threshold(nu, d) && Asymptotic(nu, PC.ImaginaryOne * z, d) is not null ||
            z.Magnitude >= Threshold(nu, d) && Asymptotic(nu, -(PC.ImaginaryOne * z), d) is not null)
        {
            return (PM.ExpIPi(-nu / 2, d + 3) * J(nu, PC.ImaginaryOne * z, d + 2)).RoundRelative(d + 2);
        }

        return Series(nu, z, d, modified: true);
    }

    private static PC YRight(PC nu, PC z, int d)
    {
        if (Asymptotic(nu, z, d) is { } a)
        {
            return ((a.H1 - a.H2) / (2 * PC.ImaginaryOne)).RoundRelative(d + 2);
        }

        if (nu.IsInteger)
        {
            return Adaptive(d, w => IntegerSecondKind(nu, z, w, modified: false));
        }

        Report("Second kind from the first kind", @"Y_\nu = \frac{J_\nu\cos\nu\pi - J_{-\nu}}{\sin\nu\pi}");
        return Adaptive(d, w =>
        {
            var (sin, cos) = PM.SinCosPi(nu, w);
            var a1 = Series(nu, z, w, modified: false) * cos;
            var a2 = Series(-nu, z, w, modified: false);
            return ((a1 - a2) / sin, Math.Max(a1.Log10Magnitude, a2.Log10Magnitude) - sin.Log10Magnitude);
        });
    }

    private static PC KRight(PC nu, PC z, int d)
    {
        if (AsymptoticTerms(nu, z, d) is { } t)
        {
            // K_ν(z) = √(π/(2z)) e^{-z} Σ t_k, |arg z| < 3π/2
            int w = d + 5;
            var pi = RationalMath.Pi(w + 3);
            var sum = PC.Zero;
            foreach (var term in t)
            {
                sum += term;
            }

            var amp = PM.Pow(pi / (2 * z), new Rational(1, 2), w);
            Report("Asymptotic expansion for large |z|", $@"K_\nu(z) = \sqrt{{\frac{{\pi}}{{2z}}}}\,e^{{-z}}\sum_k t_k\ \text{{with {t.Count} terms}}");
            return (amp * PM.Exp(-z, w) * sum).RoundRelative(d + 2);
        }
        if (nu.IsInteger)
        {
            return Adaptive(d, w => IntegerSecondKind(nu, z, w, modified: true));
        }

        Report("Second kind from the first kind", @"K_\nu = \frac{\pi}{2}\,\frac{I_{-\nu} - I_\nu}{\sin\nu\pi}");
        return Adaptive(d, w =>
        {
            var (sin, _) = PM.SinCosPi(nu, w);
            var a1 = Series(-nu, z, w, modified: true);
            var a2 = Series(nu, z, w, modified: true);
            var pi = RationalMath.Pi(w + 3);
            return (pi / 2 * (a1 - a2) / sin, Math.Max(a1.Log10Magnitude, a2.Log10Magnitude) - sin.Log10Magnitude);
        });
    }

    private static PC HRight(PC nu, PC z, int d, bool first)
    {
        if (Asymptotic(nu, z, d) is { } a)
        {
            return (first ? a.H1 : a.H2).RoundRelative(d + 2);
        }

        var sign = first ? 1 : -1;
        return Adaptive(d, w =>
        {
            var j = JRight(nu, z, w);
            var y = YRight(nu, z, w);
            return (j + sign * PC.ImaginaryOne * y, Math.Max(j.Log10Magnitude, y.Log10Magnitude));
        });
    }

    // ---- power series ----

    /// <summary>
    /// $J_\nu(z)$ or $I_\nu(z)$ (<paramref name="modified"/>) from $\frac{(z/2)^\nu}{\Gamma(\nu+1)}\sum_k \frac{(\pm z^2/4)^k}{k!\,(\nu+1)_k}$,
    /// $J_{-n} = (-1)^n J_n$, $I_{-n} = I_n$ for integers.
    /// </summary>
    private static PC Series(PC nu, PC z, int d, bool modified)
    {
        if (nu.IsInteger && nu.Re.IsNegative)
        {
            var r = Series(-nu, z, d, modified);
            return modified || nu.Re.Numerator.IsEven ? r : -r;
        }
        var half = z / 2;
        var q = half * half;
        if (!modified)
        {
            q = -q;
        }

        var sum = BesselSum(nu, q, d, weight: null);
        var prefactor = PM.Pow(half, nu, d + 5) * PM.ReciprocalGamma(nu + 1, d + 5);
        return (prefactor * sum).RoundRelative(d + 2);
    }

    /// <summary>
    /// $\sum_k w_k \frac{q^k}{k!\,(\nu+1)_k}$ with relative rounding of the terms; the working precision adds the size of the
    /// largest term (estimated in double) to the requested digits, so the result is accurate to $10^{-d}$ absolutely
    /// (the sum starts with $1$).
    /// </summary>
    private static PC BesselSum(PC nu, PC q, int d, Func<int, Rational>? weight)
    {
        double lq = q.Log10Magnitude;
        // log10 |k + nu| from the exact value: next to a negative integer order it may be far below the range of a double
        double Factor(int k) => new PC(k + nu.Re, nu.Im).Log10Magnitude;
        // the terms only decrease for good once k is past -Re nu
        double past = Math.Max(0, -nu.Re.ToDouble()) + 1;
        double logT = 0, maxLog = 0;
        int terms = 0;
        for (int k = 1; k < 1_000_000; k++)
        {
            double ratio = lq - Math.Log10(k) - Factor(k);
            logT += ratio;
            if (logT > maxLog)
            {
                maxLog = logT;
            }

            terms = k;
            if (k > past && ratio < -0.3 && logT < maxLog - (d + 10))
            {
                break;
            }
        }
        int work = d + 8 + (int)Math.Ceiling(maxLog + 2 * Math.Log10(terms + 1)) + (weight is null ? 0 : 2);
        var term = PC.One;
        var sum = weight is null ? PC.One : PC.One * weight(0);
        double stop = -(d + 6);
        for (int k = 1; k < 1_000_000; k++)
        {
            var den = new PC(k * (k + nu.Re), k * nu.Im);
            term = (term * q / den).RoundRelative(work);
            var t = weight is null ? term : term * weight(k);
            sum += t;
            double ratio = lq - Math.Log10(k) - Factor(k);
            if (k > past && ratio < -0.3 && t.Log10Magnitude < stop)
            {
                break;
            }
        }
        return sum.Round(work);
    }

    /// <summary>
    /// $Y_n$ or $K_n$ (<paramref name="modified"/>) of integer order by the logarithmic series, with $h = z/2$, $L = \operatorname{Ln} h + \gamma$:
    /// $Y_n = \frac{1}{\pi}\bigl[2L\,J_n - h^{-n}\sum_{k\lt n}\frac{(n-k-1)!}{k!}h^{2k} - h^{n}\sum_k (-1)^k\frac{H_k + H_{n+k}}{k!\,(n+k)!}h^{2k}\bigr]$,
    /// $K_n = (-1)^{n+1}L\,I_n + \frac12 h^{-n}\sum_{k\lt n}(-1)^k\frac{(n-k-1)!}{k!}h^{2k} + \frac{(-1)^n}{2}h^{n}\sum_k\frac{H_k + H_{n+k}}{k!\,(n+k)!}h^{2k}$.
    /// Returns the value and $\log_{10}$ of the largest part (for the cancellation check).
    /// </summary>
    private static (PC Value, double Scale) IntegerSecondKind(PC nu, PC z, int w, bool modified)
    {
        int n = (int)BigInteger.Abs(nu.Re.Numerator);
        int parity = n % 2 == 0 ? 1 : -1;
        var half = z / 2;
        var h2 = half * half;
        var gamma = RationalSpecialFunctions.EulerGamma(w + 5);
        var log = PM.Ln(half, w + 5) + gamma;
        var first = Series(n, z, w + 3, modified);
        var finite = PC.Zero;
        var power = PC.One;
        for (int k = 0; k < n; k++)
        {
            var c = new Rational(RationalSpecialFunctions.Factorial(n - k - 1), RationalSpecialFunctions.Factorial(k));
            finite += (modified && k % 2 == 1 ? -c : c) * power;
            power = (power * h2).RoundRelative(w + 10);
        }
        if (n > 0)
        {
            finite = (finite * PM.Pow(half, -n, w + 5)).RoundRelative(w + 5);
        }

        var q = modified ? h2 : -h2;
        var harmonic = BesselSum(n, q, w + 3, k => RationalSpecialFunctions.Harmonic(k) + RationalSpecialFunctions.Harmonic(n + k));
        var tail = (PM.Pow(half, n, w + 5) / new Rational(RationalSpecialFunctions.Factorial(n)) * harmonic).RoundRelative(w + 5);
        PC a, b, c2, value;
        if (!modified)
        {
            var pi = RationalMath.Pi(w + 5);
            a = 2 * log * first;
            b = finite;
            c2 = tail;
            value = (a - b - c2) / pi;
            if (Steps.IsRecording)
            {
                Report("Logarithmic series of integer order", $@"Y_{{{n}}}(z)");
            }

            if (parity < 0 && nu.Re.IsNegative)
            {
                value = -value;               // Y_{-n} = (-1)^n Y_n
            }
        }
        else
        {
            a = -parity * log * first;
            b = finite / 2;
            c2 = parity * tail / 2;
            value = a + b + c2;
            if (Steps.IsRecording)
            {
                Report("Logarithmic series of integer order", $@"K_{{{n}}}(z)");
            }
        }
        double scale = Math.Max(a.Log10Magnitude, Math.Max(b.Log10Magnitude, c2.Log10Magnitude));
        return (value, scale);
    }

    // ---- Hankel's expansion ----

    private static double Threshold(PC nu, int d) => 1.2 * (d + 10) + nu.Magnitude;

    /// <summary>
    /// The terms $t_k = \frac{(\mu - 1^2)(\mu - 3^2)\cdots(\mu - (2k-1)^2)}{k!\,(8z)^k}$, $\mu = 4\nu^2$, until one is below
    /// $10^{-(d+8)}$, or <c>null</c> if $|z|$ is too small or the terms start to grow first.
    /// </summary>
    private static List<PC>? AsymptoticTerms(PC nu, PC z, int d)
    {
        if (z.Re.IsNegative || z.Magnitude < Threshold(nu, d))
        {
            return null;
        }

        double nuAbs = nu.Magnitude;
        var mu = 4 * nu * nu;
        var inv = (PC.One / (8 * z)).RoundRelative(d + 15);
        var terms = new List<PC> { PC.One };
        var term = PC.One;
        double previous = 0;
        for (int k = 1; k < 10_000; k++)
        {
            var next = (term * (mu - (2 * k - 1) * (2 * k - 1)) * inv / k).RoundRelative(d + 12);
            if (next.IsZero)
            {
                return terms;                      // half-integer order: the expansion terminates
            }

            double l = next.Log10Magnitude;
            if (k > nuAbs && l > previous)
            {
                return null;
            }

            terms.Add(next);
            term = next;
            previous = l;
            if (k > nuAbs && l < -(d + 8))
            {
                return terms;
            }
        }
        return null;
    }

    /// <summary>
    /// Hankel's expansion for $\operatorname{Re} z \ge 0$: with $\chi = z - (\frac{\nu}{2} + \frac14)\pi$,
    /// $P = t_0 - t_2 + \dots$, $Q = t_1 - t_3 + \dots$: $H^{(1,2)}_\nu(z) = \sqrt{\frac{2}{\pi z}}\,(P \pm iQ)\,e^{\pm i\chi}$.
    /// </summary>
    private static (PC H1, PC H2)? Asymptotic(PC nu, PC z, int d)
    {
        if (AsymptoticTerms(nu, z, d) is not { } t)
        {
            return null;
        }

        int w = d + 5;
        PC p = PC.Zero, q = PC.Zero;
        for (int k = 0; k < t.Count; k++)
        {
            var term = (k / 2) % 2 == 0 ? t[k] : -t[k];
            if (k % 2 == 0)
            {
                p += term;
            }
            else
            {
                q += term;
            }
        }
        int scale = (int)Math.Ceiling(Math.Log10(nu.Magnitude + z.Magnitude + 1));
        var pi = RationalMath.Pi(w + scale + 3);
        var chi = z - (nu / 2 + new Rational(1, 4)) * pi;
        var amp = PM.Pow(2 / (pi * z), new Rational(1, 2), w);
        var i = PC.ImaginaryOne;
        var h1 = amp * (p + i * q) * PM.Exp(i * chi, w);
        var h2 = amp * (p - i * q) * PM.Exp(-(i * chi), w);
        Report("Hankel's asymptotic expansion", $@"H^{{(1,2)}}_\nu(z) = \sqrt{{\tfrac{{2}}{{\pi z}}}}\,(P \pm iQ)\,e^{{\pm i\chi}}\ \text{{with {t.Count} terms}}");
        return (h1.RoundRelative(d + 3), h2.RoundRelative(d + 3));
    }

    // ---- helpers ----

    /// <summary>Most digits that cancellation may cost before a combination is given up.</summary>
    private const int MaxLostDigits = 800;

    /// <summary>
    /// Evaluates a combination with working precision $w$ and, if the result is much smaller than its largest part
    /// (cancellation), recomputes it with the lost digits added. After two attempts the precision at least doubles, since a
    /// result that is still only rounding noise says little about the number of digits lost.
    /// </summary>
    /// <exception cref="NotSupportedException">More than <see cref="MaxLostDigits"/> digits cancel.</exception>
    private static PC Adaptive(int d, Func<int, (PC Value, double Scale)> f)
    {
        int w = d + 5, limit = d + MaxLostDigits;
        for (int attempt = 0; ; attempt++)
        {
            var (value, scale) = f(w);
            double loss = value.IsZero ? w : scale - value.Log10Magnitude;
            if (loss <= w - d - 3)
            {
                return value.RoundRelative(d + 2);
            }

            if (w >= limit)
            {
                throw new NotSupportedException($"More than {MaxLostDigits} digits cancel in this Bessel function; the value cannot be computed accurately.");
            }

            int next = Math.Max(w + 10, d + 8 + (int)Math.Ceiling(loss));
            w = Math.Min(limit, attempt < 2 ? next : Math.Max(next, 2 * w));
        }
    }

    private static void Report(string description, string latex)
    {
        if (Steps.IsRecording)
        {
            Steps.AddFormula(description, latex, approximate: true);
        }
    }
}
