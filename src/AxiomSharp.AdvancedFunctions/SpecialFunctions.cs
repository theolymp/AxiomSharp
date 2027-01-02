#nullable enable

using System.Numerics;
using ComplexNumber = System.Numerics.Complex;

namespace AxiomSharp.AdvancedFunctions;

/// <summary>
/// Implementation of advanced special mathematical functions including 
/// gamma functions, Bessel functions, hypergeometric functions, and elliptic functions.
/// Floating-point (<c>double</c> / <see cref="ComplexNumber"/>) versions; arbitrary-precision versions with
/// <see cref="Rational"/> arguments are in <see cref="RationalSpecialFunctions"/>.
/// </summary>
public static partial class SpecialFunctions
{
    #region Gamma Functions and Related

    /// <summary>Gamma function $\Gamma(z) = \int_0^{\infty} t^{z-1}e^{-t}\,dt$ for complex $z$, evaluated with the Lanczos approximation ($g = 7$, 9 coefficients, relative accuracy about $10^{-15}$).</summary>
    /// <remarks>For $\operatorname{Re} z \lt \tfrac12$ the reflection formula $\Gamma(z)\Gamma(1-z) = \pi/\sin(\pi z)$ is used. At the poles $z = 0, -1, -2, \dots$ the result is not finite.</remarks>
    public static ComplexNumber Gamma(ComplexNumber z)
    {
        // Coefficients of the approximation of C. Lanczos (1964) for g = 7 and n = 9, as computed by P. Godfrey (2001)
        var g = 7;
        var coefficients = new double[]
        {
            0.99999999999980993,
            676.5203681218851,
            -1259.1392167224028,
            771.32342877765313,
            -176.61502916214059,
            12.507343278686905,
            -0.13857109526572012,
            9.9843695780195716e-6,
            1.5056327351493116e-7
        };

        if (z.Real < 0.5)
        {
            // Use reflection formula: Γ(z)Γ(1-z) = π/sin(πz)
            var pi = new ComplexNumber(Math.PI, 0);
            var sinPiZ = ComplexNumber.Sin(pi * z);
            return pi / (sinPiZ * Gamma(ComplexNumber.One - z));
        }

        z -= ComplexNumber.One;
        var x = new ComplexNumber(coefficients[0], 0);

        for (int i = 1; i < coefficients.Length; i++)
        {
            x += new ComplexNumber(coefficients[i], 0) / (z + new ComplexNumber(i, 0));
        }

        var t = z + new ComplexNumber(g + 0.5, 0);
        var sqrt2Pi = new ComplexNumber(Math.Sqrt(2 * Math.PI), 0);

        return sqrt2Pi * ComplexNumber.Pow(t, z + new ComplexNumber(0.5, 0)) * ComplexNumber.Exp(-t) * x;
    }

    /// <summary>Real gamma function $\Gamma(x)$; negative non-integers through the reflection formula
    /// ($\Gamma(-\tfrac12) = -2\sqrt\pi$). Throws <see cref="ArgumentException"/> at the poles $x = 0, -1, -2, \dots$.</summary>
    public static double Gamma(double x)
    {
        if (double.IsNaN(x))
        {
            throw new ArgumentException("Gamma of NaN", nameof(x));
        }

        if (x <= 0 && x == Math.Floor(x))
        {
            throw new ArgumentException("Gamma has poles at 0, -1, -2, ...", nameof(x));
        }

        return Gamma(new ComplexNumber(x, 0)).Real;
    }

    /// <summary>Logarithm of the gamma function $\ln\Gamma(z)$: for $\operatorname{Re} z \ge 10$ Stirling's series
    /// $\ln\Gamma(z) = (z-\tfrac12)\ln z - z + \tfrac12\ln 2\pi + \sum_{k} \frac{B_{2k}}{2k(2k-1)z^{2k-1}}$ (no overflow),
    /// otherwise the principal logarithm of <see cref="Gamma(ComplexNumber)"/>.</summary>
    public static ComplexNumber LogGamma(ComplexNumber z)
    {
        if (z.Real < 10)
        {
            return ComplexNumber.Log(Gamma(z));
        }

        var inv = ComplexNumber.One / z;
        var inv2 = inv * inv;
        // B2/(2·1), B4/(4·3), ... = 1/12, -1/360, 1/1260, -1/1680, 1/1188
        var series = inv * (1.0 / 12 + inv2 * (-1.0 / 360 + inv2 * (1.0 / 1260 + inv2 * (-1.0 / 1680 + inv2 * (1.0 / 1188)))));
        return (z - 0.5) * ComplexNumber.Log(z) - z + 0.5 * Math.Log(2 * Math.PI) + series;
    }

    /// <summary>Digamma function $\psi(z) = \Gamma'(z)/\Gamma(z)$: the recurrence $\psi(z) = \psi(z+1) - 1/z$ shifts to
    /// $\operatorname{Re} z \ge 20$, where the asymptotic series
    /// $\psi(z) \sim \ln z - \frac{1}{2z} - \frac{1}{12z^{2}} + \frac{1}{120z^{4}} - \frac{1}{252z^{6}} + \frac{1}{240z^{8}} - \frac{1}{132z^{10}}$
    /// is accurate to about $10^{-15}$; for $\operatorname{Re} z \lt \tfrac12$ the reflection formula
    /// $\psi(1-z) - \psi(z) = \pi\cot\pi z$ is used. $\psi(1) = -\gamma$.</summary>
    public static ComplexNumber Digamma(ComplexNumber z)
    {
        if (z.Real < 0.5)
        {
            return Digamma(ComplexNumber.One - z) - Math.PI / ComplexNumber.Tan(Math.PI * z);
        }

        var shift = ComplexNumber.Zero;
        while (z.Real < 20)
        {
            shift += ComplexNumber.One / z;
            z += ComplexNumber.One;
        }
        var inv2 = ComplexNumber.One / (z * z);
        var series = inv2 * (1.0 / 12 - inv2 * (1.0 / 120 - inv2 * (1.0 / 252 - inv2 * (1.0 / 240 - inv2 * (1.0 / 132)))));
        return ComplexNumber.Log(z) - 0.5 / z - series - shift;
    }

    /// <summary>Beta function $B(a,b) = \dfrac{\Gamma(a)\Gamma(b)}{\Gamma(a+b)}$.</summary>
    public static ComplexNumber Beta(ComplexNumber a, ComplexNumber b)
    {
        return Gamma(a) * Gamma(b) / Gamma(a + b);
    }

    /// <summary>
    /// <b>Regularised</b> incomplete beta function $I_x(a,b) = \dfrac{B(x;a,b)}{B(a,b)}$ with
    /// $B(x;a,b) = \int_0^x t^{a-1}(1-t)^{b-1}\,dt$, for $0 \le x \le 1$ and $a, b \gt 0$
    /// (for example $I_{1/2}(2,3) = 11/16$). Evaluated with a continued fraction; for
    /// $x \gt (a+1)/(a+b+2)$ the symmetry $I_x(a,b) = 1 - I_{1-x}(b,a)$ keeps it convergent.
    /// Multiply by <see cref="Beta"/> for the unregularised $B(x;a,b)$.
    /// </summary>
    public static double IncompleteBeta(double x, double a, double b)
    {
        if (x < 0 || x > 1)
        {
            throw new ArgumentException("x must be between 0 and 1");
        }

        if (x == 0)
        {
            return 0;
        }

        if (x == 1)
        {
            return 1;
        }

        if (x > (a + 1) / (a + b + 2))
        {
            return 1 - IncompleteBeta(1 - x, b, a);
        }

        var lnFront = a * Math.Log(x) + b * Math.Log(1 - x)
                      - (LogGamma(a).Real + LogGamma(b).Real - LogGamma(a + b).Real);
        return Math.Exp(lnFront) * BetaContinuedFraction(x, a, b) / a;
    }

    private static double BetaContinuedFraction(double x, double a, double b)
    {
        const int maxIterations = 100;
        const double tolerance = 1e-15;

        var qab = a + b;
        var qap = a + 1;
        var qam = a - 1;
        var c = 1.0;
        var d = 1 - qab * x / qap;

        if (Math.Abs(d) < tolerance)
        {
            d = tolerance;
        }

        d = 1 / d;
        var h = d;

        for (int m = 1; m <= maxIterations; m++)
        {
            var m2 = 2 * m;
            var aa = m * (b - m) * x / ((qam + m2) * (a + m2));

            d = 1 + aa * d;
            if (Math.Abs(d) < tolerance)
            {
                d = tolerance;
            }

            c = 1 + aa / c;
            if (Math.Abs(c) < tolerance)
            {
                c = tolerance;
            }

            d = 1 / d;
            h *= d * c;

            aa = -(a + m) * (qab + m) * x / ((a + m2) * (qap + m2));
            d = 1 + aa * d;
            if (Math.Abs(d) < tolerance)
            {
                d = tolerance;
            }

            c = 1 + aa / c;
            if (Math.Abs(c) < tolerance)
            {
                c = tolerance;
            }

            d = 1 / d;
            var del = d * c;
            h *= del;

            if (Math.Abs(del - 1) < tolerance)
            {
                break;
            }
        }

        return h;
    }

    #endregion

    #region Bessel Functions

    /// <summary>Bessel function of the first kind $J_n(x)$ of integer order, a solution of
    /// $x^{2}y'' + xy' + (x^{2} - n^{2})y = 0$, with the series
    /// $J_n(x) = \sum_{k\ge 0} \dfrac{(-1)^{k}}{k!\,(n+k)!}\left(\dfrac{x}{2}\right)^{2k+n}$.</summary>
    /// <remarks>Computed in <see cref="double"/> by the series, Miller's backward recurrence and for large $x$ the Hankel
    /// expansion; the absolute error is below $10^{-14}$ for $|x| \le 1000$ (measured against
    /// <see cref="RationalSpecialFunctions.BesselJ(int, Rational, int)"/>, which gives any number of digits);
    /// $J_{-n} = (-1)^{n}J_n$.</remarks>
    public static double BesselJ(int n, double x)
    {
        RequireFinite(x);
        return DoubleSpecialFunctions.BesselJ(n, x);
    }

    /// <summary>Neumann function (Bessel function of the second kind) $Y_n(x)$ of integer order for $x \gt 0$,
    /// $Y_0(1) = 0.0882569642\ldots$.</summary>
    /// <remarks>Computed in <see cref="double"/>; the error is below $10^{-13}$ (relative where $|Y_n| \gt 1$), measured
    /// against <see cref="RationalSpecialFunctions.BesselY(int, Rational, int)"/>.</remarks>
    public static double BesselY(int n, double x)
    {
        RequireFinite(x);
        if (x <= 0)
        {
            throw new ArgumentException("BesselY undefined for non-positive arguments");
        }

        return DoubleSpecialFunctions.BesselY(n, x);
    }

    /// <summary>Modified Bessel function $I_n(x) = \sum_{k\ge 0} \dfrac{1}{k!\,(n+k)!}\left(\dfrac{x}{2}\right)^{2k+n}$ of integer order.</summary>
    /// <remarks>Computed in <see cref="double"/> with a relative error below $10^{-13}$.</remarks>
    public static double BesselI(int n, double x)
    {
        RequireFinite(x);
        return DoubleSpecialFunctions.BesselI(n, x);
    }

    /// <summary>Modified Bessel function of the second kind $K_n(x)$ of integer order for $x \gt 0$, from its logarithmic
    /// series (the limit $\nu \to n$ of $\frac{\pi}{2}\frac{I_{-\nu} - I_\nu}{\sin\nu\pi}$, see
    /// <see cref="RationalSpecialFunctions.BesselK(int, Rational, int)"/>); $K_0(1) = 0.4210244382\ldots$.</summary>
    /// <remarks>Computed in <see cref="double"/> with a relative error below $10^{-13}$.</remarks>
    public static double BesselK(int n, double x)
    {
        RequireFinite(x);
        if (x <= 0)
        {
            throw new ArgumentException("BesselK undefined for non-positive arguments");
        }

        return DoubleSpecialFunctions.BesselK(n, x);
    }

    /// <summary>Bessel function $J_\nu(x)$ of real order $\nu$ ($x \gt 0$ unless $\nu$ is an integer), see
    /// <see cref="RationalSpecialFunctions.BesselJ(Rational, Rational, int)"/>; $J_{1/2}(x) = \sqrt{2/(\pi x)}\sin x$.</summary>
    public static double BesselJ(double nu, double x) =>
        Precise(x, r => RationalSpecialFunctions.BesselJ(Rational.FromDouble(nu), r, 18));

    /// <summary>Bessel function $Y_\nu(x)$ of real order for $x \gt 0$, see <see cref="RationalSpecialFunctions.BesselY(Rational, Rational, int)"/>.</summary>
    public static double BesselY(double nu, double x)
    {
        if (x <= 0)
        {
            throw new ArgumentException("BesselY undefined for non-positive arguments");
        }

        return Precise(x, r => RationalSpecialFunctions.BesselY(Rational.FromDouble(nu), r, 18));
    }

    /// <summary>Modified Bessel function $I_\nu(x)$ of real order, see <see cref="RationalSpecialFunctions.BesselI(Rational, Rational, int)"/>.</summary>
    public static double BesselI(double nu, double x) =>
        Precise(x, r => RationalSpecialFunctions.BesselI(Rational.FromDouble(nu), r, 18));

    /// <summary>Modified Bessel function $K_\nu(x)$ of real order for $x \gt 0$, see <see cref="RationalSpecialFunctions.BesselK(Rational, Rational, int)"/>.</summary>
    public static double BesselK(double nu, double x)
    {
        if (x <= 0)
        {
            throw new ArgumentException("BesselK undefined for non-positive arguments");
        }

        return Precise(x, r => RationalSpecialFunctions.BesselK(Rational.FromDouble(nu), r, 18 + (int)(x * 0.4343)));
    }

    private static void RequireFinite(double x)
    {
        if (!double.IsFinite(x))
        {
            throw new ArgumentException("Argument must be finite.", nameof(x));
        }
    }

    private static double Precise(double x, Func<Rational, Rational> f)
    {
        RequireFinite(x);

        return f(Rational.FromDouble(x, 0)).ToDouble();
    }

    #endregion

    #region Hypergeometric Functions

    private const int MaxSeriesTerms = 2_000_000;

    /// <summary>Kummer function ${}_1F_1(a;b;z) = \sum_{n\ge 0} \dfrac{(a)_n}{(b)_n}\dfrac{z^{n}}{n!}$ (entire in $z$).</summary>
    /// <remarks>
    /// The series is summed until the terms decrease and fall below $10^{-17}$ of the partial sum (the terms grow while
    /// $\lvert (a+n) z\rvert \gt \lvert (b+n)(n+1)\rvert$, so large $\lvert z\rvert$ needs about $\lvert z\rvert$ terms more). For
    /// $\operatorname{Re} z \lt 0$ Kummer's transformation ${}_1F_1(a;b;z) = e^{z}\,{}_1F_1(b-a;b;-z)$ replaces the alternating
    /// series by one with positive real part of the argument, which avoids cancellation. A non-positive integer $a$ gives
    /// a polynomial; $b = 0, -1, -2, \dots$ is a pole unless the polynomial ends first (<see cref="ArgumentException"/>).
    /// </remarks>
    public static ComplexNumber ConfluentHypergeometric1F1(ComplexNumber a, ComplexNumber b, ComplexNumber z)
    {
        CheckFinite(a, b, z);
        bool polynomial = IsNonPositiveInteger(a);
        if (IsNonPositiveInteger(b) && !(polynomial && -a.Real < -b.Real))
        {
            throw new ArgumentException("b must not be a non-positive integer");
        }

        if (z == ComplexNumber.Zero)
        {
            return ComplexNumber.One;
        }

        if (z.Real < 0 && !polynomial)
        {
            return ComplexNumber.Exp(z) * Series1F1(b - a, b, -z);
        }

        return Series1F1(a, b, z);
    }

    private static ComplexNumber Series1F1(ComplexNumber a, ComplexNumber b, ComplexNumber z)
    {
        var sum = ComplexNumber.One;
        var term = ComplexNumber.One;
        for (int n = 0; n < MaxSeriesTerms; n++)
        {
            var factor = (a + n) * z / ((b + n) * (n + 1));
            term *= factor;
            sum += term;
            if (term == ComplexNumber.Zero)
            {
                return sum;
            }

            if (factor.Magnitude < 1 && term.Magnitude <= 1e-17 * sum.Magnitude)
            {
                return sum;
            }
        }
        throw new ArgumentException("The 1F1 series did not converge.");
    }

    /// <summary>
    /// Gauss hypergeometric function ${}_2F_1(a,b;c;z) = \sum_{n\ge 0} \dfrac{(a)_n (b)_n}{(c)_n}\dfrac{z^{n}}{n!}$ for every
    /// complex $z$, by analytic continuation of the series.
    /// </summary>
    /// <remarks>
    /// <para>The series converges for $\lvert z\rvert \lt 1$. Elsewhere one of the linear transformations maps $z$ into the disc
    /// (with $\Gamma$-factor connection coefficients):
    /// $w = z/(z-1)$ (Pfaff: ${}_2F_1 = (1-z)^{-a}\,{}_2F_1(a, c-b; c; w)$), and $w = 1-z$, $1/z$, $1/(1-z)$, $1 - 1/z$, each giving a
    /// sum of two series. A non-degenerate transformation (see below) with $\lvert w\rvert \le 0.9$ is used directly.</para>
    /// <para>The transformations in $1-z$ and $1-1/z$ need $c-a-b \notin \mathbb{Z}$, those in $1/z$ and $1/(1-z)$ need
    /// $a-b \notin \mathbb{Z}$; otherwise their $\Gamma$-factors have poles that cancel in the limit (logarithmic cases). When no
    /// non-degenerate transformation has $\lvert w\rvert \le 0.9$ (logarithmic cases, and near $e^{\pm i\pi/3}$, where every
    /// $\lvert w\rvert$ is close to $1$), the function is continued analytically: the differential equation
    /// $z(1-z)F'' + [c-(a+b+1)z]F' - abF = 0$ is solved by power series along a path from $z_0 = \tfrac12$ (where the series
    /// gives $F$ and $F' = \tfrac{ab}{c}\,{}_2F_1(a+1, b+1; c+1; z_0)$) to $z$, each step at most half the distance to the singular
    /// points $0$ and $1$ (see <c>ContinueAlongPath</c>); this keeps full double accuracy. Only if the path needs more than 5000
    /// steps is the limit taken numerically: $c$ (respectively $b$) is shifted by $\pm h$ and $\pm 2h$, $h = 5 \cdot 10^{-4}$, and
    /// the symmetric means are combined by Richardson extrapolation, $F \approx \tfrac13\bigl(4\,\bar F(h) - \bar F(2h)\bigr)$.</para>
    /// <para>Special cases: a non-positive integer $a$ or $b$ gives a polynomial (summed directly for every $z$); at $z = 1$ Gauss's
    /// theorem ${}_2F_1(a,b;c;1) = \frac{\Gamma(c)\Gamma(c-a-b)}{\Gamma(c-a)\Gamma(c-b)}$ for $\operatorname{Re}(c-a-b) \gt 0$
    /// (otherwise <see cref="ArgumentException"/>); $c = 0, -1, -2, \dots$ throws unless a polynomial ends first. For real
    /// $z \gt 1$ (the branch cut) the value is the limit from $\operatorname{Im} z \lt 0$, the one given by the principal branch
    /// of $(1-z)^{s}$; for example ${}_2F_1(1,1;2;2) = -\ln(-1)/2 = -i\pi/2$.</para>
    /// </remarks>
    public static ComplexNumber GaussHypergeometric2F1(ComplexNumber a, ComplexNumber b, ComplexNumber c, ComplexNumber z)
    {
        CheckFinite(a, b, c, z);
        bool polyA = IsNonPositiveInteger(a), polyB = IsNonPositiveInteger(b);
        double degree = Math.Min(polyA ? -a.Real : double.PositiveInfinity, polyB ? -b.Real : double.PositiveInfinity);
        if (IsNonPositiveInteger(c) && !(degree < -c.Real))
        {
            throw new ArgumentException("c must not be a non-positive integer");
        }

        if (polyA || polyB)
        {
            return Series2F1(a, b, c, z, terminating: true);
        }

        if (z == ComplexNumber.Zero)
        {
            return ComplexNumber.One;
        }

        if (z == ComplexNumber.One)
        {
            var s = c - a - b;
            if (s.Real <= 0)
            {
                throw new ArgumentException("2F1(a,b;c;1) diverges unless Re(c - a - b) > 0");
            }

            return Gamma(c) * Gamma(s) * ReciprocalGamma(c - a) * ReciprocalGamma(c - b);
        }

        bool degenerateCab = NearInteger(c - a - b), degenerateAb = NearInteger(a - b);
        // candidate maps: 0 z, 1 z/(z-1), 2 1-z, 3 1/z, 4 1/(1-z), 5 1-1/z
        var w = new[] { z, z / (z - 1), 1 - z, 1 / z, 1 / (1 - z), 1 - 1 / z };
        var degenerate = new[] { false, false, degenerateCab, degenerateAb, degenerateAb, degenerateCab };
        // Prefer the exact formulas: a non-degenerate map with |w| <= 0.95 (the series then needs at most about 800 terms);
        // otherwise the map with the smallest |w|.
        int best = -1;
        double bestScore = double.PositiveInfinity;
        for (int t = 0; t < w.Length; t++)
        {
            double m = w[t].Magnitude;
            double score = !degenerate[t] && m <= 0.95 ? m - 1 : m;
            if (m < 1 && score < bestScore)
            {
                (best, bestScore) = (t, score);
            }
        }
        if (best >= 0 && !degenerate[best] && w[best].Magnitude <= 0.9)
        {
            return Transform(best, a, b, c, z);
        }

        if (ContinueAlongPath(a, b, c, z) is { } continued)
        {
            return continued;
        }

        if (best < 0)
        {
            throw new ArgumentException("No convergent transformation for this z.");
        }

        if (!degenerate[best])
        {
            return Transform(best, a, b, c, z);
        }

        const double h = 5e-4;
        Func<double, ComplexNumber> shifted = best is 2 or 5
            ? e => Transform(best, a, b, c + e, z)
            : e => Transform(best, a, b + e, c, z);
        var f1 = (shifted(h) + shifted(-h)) / 2;
        var f2 = (shifted(2 * h) + shifted(-2 * h)) / 2;
        return (4 * f1 - f2) / 3;
    }

    /// <summary>
    /// Analytic continuation of ${}_2F_1$ by solving the hypergeometric differential equation
    /// $z(1-z)F'' + [c - (a+b+1)z]F' - abF = 0$ with power series along a path from $z_0 = \tfrac12$ to $z$, or <c>null</c> if the
    /// path needs too many steps. Each step expands $F(\zeta + t) = \sum_k c_k t^k$ around the current point $\zeta$; with
    /// $z(1-z) = p_0 + p_1 t - t^2$ and $c - (a+b+1)z = q_0 + q_1 t$ the coefficients satisfy
    /// $c_{k+2} = -\dfrac{[p_1 k(k+1) + q_0(k+1)]c_{k+1} + [-k(k-1) + q_1 k - ab]c_k}{p_0 (k+1)(k+2)}$, and the step length is at most
    /// half the distance $\min(|\zeta|, |1-\zeta|)$ to the singular points $0$ and $1$. The path avoids the cut $[1, \infty)$ (for real
    /// $z \gt 1$ it ends from below, matching the convention of the transformations).
    /// </summary>
    private static ComplexNumber? ContinueAlongPath(ComplexNumber a, ComplexNumber b, ComplexNumber c, ComplexNumber z)
    {
        var zeta = new ComplexNumber(0.5, 0);
        var f = Series2F1(a, b, c, zeta);
        var df = a * b / c * Series2F1(a + 1, b + 1, c + 1, zeta);
        var waypoints = new List<ComplexNumber>();
        // for Re z > 1 pass the singular point 1 at a distance: below for Im z <= 0 (real z > 1 from below), above otherwise
        if (z.Real > 1)
        {
            waypoints.Add(new ComplexNumber((1 + z.Real) / 2, (z.Imaginary > 0 ? 1 : -1) * (z.Real - 1) / 2));
        }

        waypoints.Add(z);
        int steps = 0;
        foreach (var target in waypoints)
        {
            while (zeta != target)
            {
                if (++steps > 5000)
                {
                    return null;
                }

                double radius = Math.Min(zeta.Magnitude, (1 - zeta).Magnitude);
                var delta = target - zeta;
                bool last = delta.Magnitude <= 0.5 * radius;
                if (!last)
                {
                    delta = delta / delta.Magnitude * (0.5 * radius);
                }

                (f, df) = TaylorStep(a, b, c, zeta, f, df, delta);
                zeta = last ? target : zeta + delta;
            }
        }
        return double.IsFinite(f.Real) && double.IsFinite(f.Imaginary) ? f : null;
    }

    private static (ComplexNumber F, ComplexNumber DF) TaylorStep(ComplexNumber a, ComplexNumber b, ComplexNumber c,
        ComplexNumber zeta, ComplexNumber f, ComplexNumber df, ComplexNumber delta)
    {
        var p0 = zeta * (1 - zeta);
        var p1 = 1 - 2 * zeta;
        var q0 = c - (a + b + 1) * zeta;
        var q1 = -(a + b + 1);
        var ab = a * b;
        ComplexNumber ck = f, ck1 = df;                     // c_k, c_{k+1}
        ComplexNumber value = f + df * delta, derivative = df;
        ComplexNumber power = delta;                        // delta^(k+1)
        int small = 0;
        for (int k = 0; k < 4000; k++)
        {
            var ck2 = -((p1 * (k * (k + 1.0)) + q0 * (k + 1.0)) * ck1 + (-(k * (k - 1.0)) + q1 * k - ab) * ck) / (p0 * ((k + 1.0) * (k + 2.0)));
            var derivativeTerm = ck2 * (k + 2.0) * power;   // (k+2) c_{k+2} delta^(k+1)
            power *= delta;
            var term = ck2 * power;                         // c_{k+2} delta^(k+2)
            value += term;
            derivative += derivativeTerm;
            small = term.Magnitude <= 1e-17 * value.Magnitude && derivativeTerm.Magnitude <= 1e-17 * derivative.Magnitude ? small + 1 : 0;
            if (small >= 3)
            {
                break;
            }

            (ck, ck1) = (ck1, ck2);
        }
        return (value, derivative);
    }

    private static ComplexNumber Transform(int t, ComplexNumber a, ComplexNumber b, ComplexNumber c, ComplexNumber z)
    {
        // On the cut (real z > 1) both 1 - z and -z get the imaginary part +0, i.e. the argument +π of the limit
        // Im z -> 0- (the mixed operator double - Complex would produce -0 and the other side of the cut).
        bool real = z.Imaginary == 0;
        var oneMinusZ = real ? new ComplexNumber(1 - z.Real, 0) : 1 - z;
        var minusZ = real ? new ComplexNumber(-z.Real, 0) : -z;
        switch (t)
        {
            case 0:
                return Series2F1(a, b, c, z);
            case 1:
                return ComplexNumber.Pow(oneMinusZ, -a) * Series2F1(a, c - b, c, z / (z - 1));
            case 2:
                {
                    var w = oneMinusZ;
                    var first = Gamma(c) * Gamma(c - a - b) * ReciprocalGamma(c - a) * ReciprocalGamma(c - b) * Series2F1(a, b, a + b - c + 1, w);
                    var second = ComplexNumber.Pow(oneMinusZ, c - a - b) * Gamma(c) * Gamma(a + b - c) * ReciprocalGamma(a) * ReciprocalGamma(b)
                                 * Series2F1(c - a, c - b, c - a - b + 1, w);
                    return first + second;
                }
            case 3:
                {
                    var w = 1 / z;
                    var first = Gamma(c) * Gamma(b - a) * ReciprocalGamma(b) * ReciprocalGamma(c - a) * ComplexNumber.Pow(minusZ, -a)
                                * Series2F1(a, a - c + 1, a - b + 1, w);
                    var second = Gamma(c) * Gamma(a - b) * ReciprocalGamma(a) * ReciprocalGamma(c - b) * ComplexNumber.Pow(minusZ, -b)
                                 * Series2F1(b, b - c + 1, b - a + 1, w);
                    return first + second;
                }
            case 4:
                {
                    var w = 1 / oneMinusZ;
                    var first = Gamma(c) * Gamma(b - a) * ReciprocalGamma(b) * ReciprocalGamma(c - a) * ComplexNumber.Pow(oneMinusZ, -a)
                                * Series2F1(a, c - b, a - b + 1, w);
                    var second = Gamma(c) * Gamma(a - b) * ReciprocalGamma(a) * ReciprocalGamma(c - b) * ComplexNumber.Pow(oneMinusZ, -b)
                                 * Series2F1(b, c - a, b - a + 1, w);
                    return first + second;
                }
            default:
                {
                    var w = 1 - 1 / z;
                    var first = Gamma(c) * Gamma(c - a - b) * ReciprocalGamma(c - a) * ReciprocalGamma(c - b) * ComplexNumber.Pow(z, -a)
                                * Series2F1(a, a - c + 1, a + b - c + 1, w);
                    var second = Gamma(c) * Gamma(a + b - c) * ReciprocalGamma(a) * ReciprocalGamma(b)
                                 * ComplexNumber.Pow(oneMinusZ, c - a - b) * ComplexNumber.Pow(z, a - c)
                                 * Series2F1(c - a, 1 - a, c - a - b + 1, w);
                    return first + second;
                }
        }
    }

    /// <summary>The hypergeometric series itself; stops when the terms decrease and fall below $10^{-17}$ of the sum.</summary>
    private static ComplexNumber Series2F1(ComplexNumber a, ComplexNumber b, ComplexNumber c, ComplexNumber z, bool terminating = false)
    {
        var sum = ComplexNumber.One;
        var term = ComplexNumber.One;
        for (int n = 0; n < MaxSeriesTerms; n++)
        {
            var an = a + n;
            var bn = b + n;
            if (an == ComplexNumber.Zero || bn == ComplexNumber.Zero)
            {
                return sum;   // polynomial: (a)_{n+1} = 0
            }

            var factor = an * bn * z / ((c + n) * (n + 1));
            term *= factor;
            sum += term;
            if (!terminating && factor.Magnitude < 1 && term.Magnitude <= 1e-17 * sum.Magnitude)
            {
                return sum;
            }
        }
        throw new ArgumentException("The 2F1 series did not converge.");
    }

    /// <summary>$1/\Gamma(x)$, which is $0$ at the poles $x = 0, -1, -2, \dots$ of $\Gamma$.</summary>
    private static ComplexNumber ReciprocalGamma(ComplexNumber x) =>
        IsNonPositiveInteger(x) ? ComplexNumber.Zero : 1 / Gamma(x);

    private static bool IsNonPositiveInteger(ComplexNumber x) =>
        x.Imaginary == 0 && x.Real <= 0 && x.Real == Math.Floor(x.Real);

    private static bool NearInteger(ComplexNumber x) =>
        Math.Abs(x.Imaginary) < 1e-5 && Math.Abs(x.Real - Math.Round(x.Real)) < 1e-5;

    private static void CheckFinite(params ReadOnlySpan<ComplexNumber> values)
    {
        foreach (var v in values)
        {
            if (!double.IsFinite(v.Real) || !double.IsFinite(v.Imaginary))
            {
                throw new ArgumentException("Parameters and argument must be finite.");
            }
        }
    }

    #endregion

    #region Error Functions

    /// <summary>Error function $\operatorname{erf}(x) = \dfrac{2}{\sqrt{\pi}}\int_0^x e^{-t^{2}}\,dt$.</summary>
    /// <remarks>For $|x| \lt 3$ the series without cancellation
    /// $\operatorname{erf}(x) = \frac{2}{\sqrt\pi}e^{-x^{2}}\sum_{n\ge 0}\frac{2^{n}x^{2n+1}}{1\cdot 3\cdots(2n+1)}$ is summed;
    /// beyond, $\operatorname{erf}(x) = 1 - \operatorname{erfc}(x)$ with the continued fraction of <see cref="ComplementaryErrorFunction"/>.
    /// Accurate to about $10^{-15}$; $\operatorname{erf}(1) = 0.8427007929\ldots$.</remarks>
    public static double ErrorFunction(double x)
    {
        if (x < 0)
        {
            return -ErrorFunction(-x);
        }

        if (x >= 3)
        {
            return 1 - ComplementaryErrorFunction(x);
        }

        double term = x, sum = x, twoX2 = 2 * x * x;
        for (int n = 1; n < 200; n++)
        {
            term *= twoX2 / (2 * n + 1);
            sum += term;
            if (term < 1e-17 * sum)
            {
                break;
            }
        }
        return 2 / Math.Sqrt(Math.PI) * Math.Exp(-x * x) * sum;
    }

    /// <summary>Complementary error function $\operatorname{erfc}(x) = 1 - \operatorname{erf}(x)$; for $x \ge 3$ the continued fraction
    /// $\operatorname{erfc}(x) = \dfrac{e^{-x^{2}}}{\sqrt\pi}\cfrac{1}{x + \cfrac{1/2}{x + \cfrac{1}{x + \cfrac{3/2}{x + \dots}}}}$
    /// keeps the relative accuracy.</summary>
    public static double ComplementaryErrorFunction(double x)
    {
        if (x < 3)
        {
            return 1.0 - ErrorFunction(x);
        }

        double f = x;
        for (int k = 60; k >= 1; k--)
        {
            f = x + k / 2.0 / f;
        }

        return Math.Exp(-x * x) / Math.Sqrt(Math.PI) / f;
    }

    /// <summary>Inverse error function $\operatorname{erf}^{-1}(x)$ for $|x| \lt 1$ by Newton's iteration on <see cref="ErrorFunction(double)"/>.</summary>
    public static double InverseErrorFunction(double x)
    {
        if (Math.Abs(x) >= 1)
        {
            throw new ArgumentException("Inverse error function undefined for |x| >= 1");
        }

        if (x == 0)
        {
            return 0;
        }

        // initial guess from the approximation erf(y) ≈ sign(y) √(1 - exp(-y² (4/π + a y²)/(1 + a y²)))
        const double a = 0.147;
        var ln = Math.Log(1 - x * x);
        var t = 2 / (Math.PI * a) + ln / 2;
        var guess = Math.Sign(x) * Math.Sqrt(Math.Sqrt(t * t - ln / a) - t);

        for (int i = 0; i < 50; i++)
        {
            var f = ErrorFunction(guess) - x;
            var fprime = 2 / Math.Sqrt(Math.PI) * Math.Exp(-guess * guess);
            var newGuess = guess - f / fprime;
            if (Math.Abs(newGuess - guess) < 1e-15 * Math.Max(1, Math.Abs(guess))) { guess = newGuess; break; }
            guess = newGuess;
        }

        return guess;
    }

    #endregion

    #region Elliptic Functions

    /// <summary>Complete elliptic integral of the first kind $K(k) = \int_0^{\pi/2} \dfrac{d\theta}{\sqrt{1 - k^{2}\sin^{2}\theta}} = \dfrac{\pi}{2\,\mathrm{AGM}(1, \sqrt{1-k^{2}})}$ with modulus $k$ ($|k| \lt 1$), by the arithmetic-geometric mean.</summary>
    public static double EllipticK(double k)
    {
        if (Math.Abs(k) >= 1)
        {
            throw new ArgumentException("Parameter k must satisfy |k| < 1");
        }

        // Use arithmetic-geometric mean
        var a = 1.0;
        var b = Math.Sqrt(1 - k * k);

        while (Math.Abs(a - b) > 1e-15)
        {
            var newA = (a + b) / 2;
            var newB = Math.Sqrt(a * b);
            a = newA;
            b = newB;
        }

        return Math.PI / (2 * a);
    }

    /// <summary>Complete elliptic integral of the second kind $E(k) = \int_0^{\pi/2} \sqrt{1 - k^{2}\sin^{2}\theta}\,d\theta$ with modulus $k$
    /// ($|k| \le 1$), by the arithmetic-geometric mean: $E(k) = K(k)\bigl(1 - \sum_{n\ge 0}2^{n-1}c_n^{2}\bigr)$ with $c_0 = k$,
    /// $c_{n+1} = (a_n - b_n)/2$. $E(0) = \pi/2$, $E(1) = 1$.</summary>
    public static double EllipticE(double k)
    {
        if (Math.Abs(k) > 1)
        {
            throw new ArgumentException("Parameter k must satisfy |k| <= 1");
        }

        if (Math.Abs(k) == 1)
        {
            return 1.0;
        }

        double a = 1.0, b = Math.Sqrt(1 - k * k), c = k;
        double sum = c * c / 2, pow = 1;
        for (int i = 0; i < 60 && Math.Abs(a - b) > 1e-16 * a; i++)
        {
            var an = (a + b) / 2;
            var bn = Math.Sqrt(a * b);
            c = (a - b) / 2;
            sum += pow * c * c;
            pow *= 2;
            a = an;
            b = bn;
        }
        return Math.PI / (2 * a) * (1 - sum);
    }

    /// <summary>Jacobi elliptic function $\operatorname{sn}(u,k) = \sin\varphi$, where $\varphi$ is the amplitude,
    /// $u = \int_0^{\varphi} d\theta/\sqrt{1-k^{2}\sin^{2}\theta}$, with modulus $0 \le |k| \le 1$.</summary>
    /// <remarks>Computed with the descending Landen (AGM) transformation. Special cases: $\operatorname{sn}(u,0) = \sin u$,
    /// $\operatorname{sn}(u,1) = \tanh u$, and $\operatorname{sn}(K(k),k) = 1$.</remarks>
    public static double JacobiSN(double u, double k) => Jacobi(u, k).Sn;

    /// <summary>Jacobi elliptic function $\operatorname{cn}(u,k) = \cos\varphi$ ($\operatorname{cn}(u,0) = \cos u$,
    /// $\operatorname{cn}(u,1) = \operatorname{sech} u$); $\operatorname{sn}^{2} + \operatorname{cn}^{2} = 1$.</summary>
    public static double JacobiCN(double u, double k) => Jacobi(u, k).Cn;

    /// <summary>Jacobi elliptic function $\operatorname{dn}(u,k) = \sqrt{1 - k^{2}\operatorname{sn}^{2}(u,k)}$
    /// ($\operatorname{dn}(u,0) = 1$, $\operatorname{dn}(u,1) = \operatorname{sech} u$).</summary>
    public static double JacobiDN(double u, double k) => Jacobi(u, k).Dn;

    /// <summary>All three Jacobi elliptic functions $(\operatorname{sn}, \operatorname{cn}, \operatorname{dn})(u, k)$ at once.</summary>
    public static (double Sn, double Cn, double Dn) Jacobi(double u, double k)
    {
        k = Math.Abs(k);
        if (k > 1)
        {
            throw new ArgumentException("Modulus k must satisfy |k| <= 1");
        }

        if (k == 0)
        {
            return (Math.Sin(u), Math.Cos(u), 1.0);
        }

        if (k == 1)
        {
            var sech = 1 / Math.Cosh(u);
            return (Math.Tanh(u), sech, sech);
        }

        // descending Landen transformation (AGM): a_0 = 1, b_0 = √(1-k²), c_0 = k
        var a = new double[32];
        var c = new double[32];
        a[0] = 1;
        double b = Math.Sqrt(1 - k * k);
        c[0] = k;
        int n = 0;
        while (Math.Abs(c[n]) > 1e-16 && n < 31)
        {
            a[n + 1] = (a[n] + b) / 2;
            c[n + 1] = (a[n] - b) / 2;
            b = Math.Sqrt(a[n] * b);
            n++;
        }
        // φ_N = 2^N a_N u, then φ_{n-1} = (φ_n + asin(c_n/a_n · sin φ_n)) / 2
        double phi = Math.Pow(2, n) * a[n] * u;
        double phiPrev = phi;
        for (int i = n; i >= 1; i--)
        {
            phiPrev = phi;
            phi = (phi + Math.Asin(c[i] / a[i] * Math.Sin(phi))) / 2;
        }
        var sn = Math.Sin(phi);
        var cn = Math.Cos(phi);
        var dn = n >= 1 ? cn / Math.Cos(phiPrev - phi) : Math.Sqrt(1 - k * k * sn * sn);
        return (sn, cn, dn);
    }

    #endregion

    #region Zeta Functions

    /// <summary>Riemann zeta function $\zeta(s) = \sum_{n\ge 1} n^{-s}$ ($\operatorname{Re} s \gt 1$) and its analytic continuation.</summary>
    /// <remarks>For $\operatorname{Re} s \ge \tfrac12$ Borwein's accelerated alternating series of $\eta(s) = (1 - 2^{1-s})\zeta(s)$
    /// (50 terms, relative error about $10^{-15}$ for moderate $|\operatorname{Im} s|$); for $\operatorname{Re} s \lt \tfrac12$ the
    /// functional equation $\zeta(s) = 2^{s}\pi^{s-1}\sin(\pi s/2)\,\Gamma(1-s)\,\zeta(1-s)$.
    /// At the pole $s = 1$ the result is $+\infty$. $\zeta(2) = \pi^{2}/6$, $\zeta(0) = -\tfrac12$, $\zeta(-1) = -\tfrac1{12}$.</remarks>
    public static ComplexNumber RiemannZeta(ComplexNumber s)
    {
        if (s == ComplexNumber.One)
        {
            return new ComplexNumber(double.PositiveInfinity, 0);
        }

        if (s.Real < 0.5)
        {
            var one = ComplexNumber.One;
            return ComplexNumber.Pow(2, s) * ComplexNumber.Pow(Math.PI, s - one) * ComplexNumber.Sin(Math.PI * s / 2)
                   * Gamma(one - s) * RiemannZeta(one - s);
        }

        const int n = 50;
        var d = BorweinCoefficients(n);
        var sum = ComplexNumber.Zero;
        for (int k = 0; k < n; k++)
        {
            var t = (d[k] - d[n]) / ComplexNumber.Pow(k + 1, s);
            sum += k % 2 == 0 ? t : -t;
        }
        var eta = -sum / d[n];
        return eta / (ComplexNumber.One - ComplexNumber.Pow(2, ComplexNumber.One - s));
    }

    private static double[] BorweinCoefficients(int n)
    {
        // d_k = n Σ_{i=0}^{k} (n+i-1)! 4^i / ((n-i)! (2i)!)
        var d = new double[n + 1];
        double term = 1.0 / n;   // i = 0: (n-1)!/n! = 1/n
        double acc = 0;
        for (int i = 0; i <= n; i++)
        {
            if (i > 0)
            {
                term *= 4.0 * (n + i - 1) * (n - i + 1) / ((2.0 * i - 1) * (2.0 * i));
            }

            acc += term;
            d[i] = n * acc;
        }
        return d;
    }

    /// <summary>Hurwitz zeta function $\zeta(s,a) = \sum_{n\ge 0} (n+a)^{-s}$ for $s \ne 1$, $\operatorname{Re} a \gt 0$, by Euler–Maclaurin summation
    /// $\zeta(s,a) = \sum_{k=0}^{N-1}(k+a)^{-s} + \frac{(N+a)^{1-s}}{s-1} + \frac{(N+a)^{-s}}{2}
    /// + \sum_{j=1}^{m}\frac{B_{2j}}{(2j)!}\,s(s+1)\cdots(s+2j-2)\,(N+a)^{-s-2j+1}$ ($N = 20$, $m = 8$; relative error about $10^{-15}$).
    /// $\zeta(s,1) = \zeta(s)$.</summary>
    public static ComplexNumber HurwitzZeta(ComplexNumber s, ComplexNumber a)
    {
        if (s == ComplexNumber.One)
        {
            return new ComplexNumber(double.PositiveInfinity, 0);
        }

        const int N = 20;
        // B_2j / (2j)!
        double[] b = [1.0 / 6 / 2, -1.0 / 30 / 24, 1.0 / 42 / 720, -1.0 / 30 / 40320, 5.0 / 66 / 3628800,
                      -691.0 / 2730 / 479001600, 7.0 / 6 / 87178291200, -3617.0 / 510 / 20922789888000];
        var sum = ComplexNumber.Zero;
        for (int k = 0; k < N; k++)
        {
            sum += ComplexNumber.Pow(k + a, -s);
        }

        var w = N + a;
        sum += ComplexNumber.Pow(w, ComplexNumber.One - s) / (s - ComplexNumber.One) + ComplexNumber.Pow(w, -s) / 2;
        var rising = s;                       // s (s+1) ... (s+2j-2)
        var wPow = ComplexNumber.Pow(w, -s - 1);
        var invW2 = ComplexNumber.One / (w * w);
        for (int j = 1; j <= b.Length; j++)
        {
            sum += b[j - 1] * rising * wPow;
            rising *= (s + 2 * j - 1) * (s + 2 * j);
            wPow *= invW2;
        }
        return sum;
    }

    #endregion

    #region Orthogonal Polynomials

    /// <summary>Legendre polynomial $P_n(x)$ by the recurrence $kP_k = (2k-1)\,x\,P_{k-1} - (k-1)\,P_{k-2}$.</summary>
    public static double LegendreP(int n, double x)
    {
        if (n == 0)
        {
            return 1.0;
        }

        if (n == 1)
        {
            return x;
        }

        // Use recurrence: (n+1)P_{n+1}(x) = (2n+1)xP_n(x) - nP_{n-1}(x)
        var p0 = 1.0;
        var p1 = x;

        for (int k = 2; k <= n; k++)
        {
            var pk = ((2 * k - 1) * x * p1 - (k - 1) * p0) / k;
            p0 = p1;
            p1 = pk;
        }

        return p1;
    }

    /// <summary>Associated Legendre function $P_n^m(x) = (-1)^{m}(1-x^{2})^{m/2}\dfrac{d^{m}}{dx^{m}}P_n(x)$.</summary>
    public static double AssociatedLegendreP(int n, int m, double x)
    {
        if (m < 0)
        {
            return Math.Pow(-1, -m) * Gamma(n + m + 1) / Gamma(n - m + 1) * AssociatedLegendreP(n, -m, x);
        }

        if (m > n)
        {
            return 0.0;
        }

        if (m == 0)
        {
            return LegendreP(n, x);
        }

        // Use recursion and derivatives
        var factor = Math.Pow(-1, m) * Math.Pow(1 - x * x, m / 2.0);
        var poly = LegendreP(n, x);

        // Apply m derivatives (simplified)
        for (int i = 0; i < m; i++)
        {
            poly = DerivativeLegendre(poly, x, n - i);
        }

        return factor * poly;
    }

    private static double DerivativeLegendre(double poly, double x, int n)
    {
        // Simplified derivative computation
        return n * (x * poly - LegendreP(n - 1, x)) / (x * x - 1);
    }

    /// <summary>Hermite polynomial (physicists' convention) $H_n(x)$ by the recurrence $H_k = 2x\,H_{k-1} - 2(k-1)\,H_{k-2}$, so $H_3(x) = 8x^{3} - 12x$.</summary>
    public static double HermiteH(int n, double x)
    {
        if (n == 0)
        {
            return 1.0;
        }

        if (n == 1)
        {
            return 2 * x;
        }

        // Use recurrence: H_{n+1}(x) = 2xH_n(x) - 2nH_{n-1}(x)
        var h0 = 1.0;
        var h1 = 2 * x;

        for (int k = 2; k <= n; k++)
        {
            var hk = 2 * x * h1 - 2 * (k - 1) * h0;
            h0 = h1;
            h1 = hk;
        }

        return h1;
    }

    /// <summary>Laguerre polynomial $L_n(x)$ by the recurrence $kL_k = (2k-1-x)\,L_{k-1} - (k-1)\,L_{k-2}$.</summary>
    public static double LaguerreL(int n, double x)
    {
        if (n == 0)
        {
            return 1.0;
        }

        if (n == 1)
        {
            return 1 - x;
        }

        // Use recurrence: (n+1)L_{n+1}(x) = (2n+1-x)L_n(x) - nL_{n-1}(x)
        var l0 = 1.0;
        var l1 = 1 - x;

        for (int k = 2; k <= n; k++)
        {
            var lk = ((2 * k - 1 - x) * l1 - (k - 1) * l0) / k;
            l0 = l1;
            l1 = lk;
        }

        return l1;
    }

    /// <summary>Chebyshev polynomial of the first kind $T_n(x) = \cos(n\arccos x)$ by the recurrence $T_k = 2x\,T_{k-1} - T_{k-2}$.</summary>
    public static double ChebyshevT(int n, double x)
    {
        if (n == 0)
        {
            return 1.0;
        }

        if (n == 1)
        {
            return x;
        }

        // Use recurrence: T_{n+1}(x) = 2xT_n(x) - T_{n-1}(x)
        var t0 = 1.0;
        var t1 = x;

        for (int k = 2; k <= n; k++)
        {
            var tk = 2 * x * t1 - t0;
            t0 = t1;
            t1 = tk;
        }

        return t1;
    }

    /// <summary>Chebyshev polynomial of the second kind $U_n(x) = \sin((n+1)\arccos x)/\sqrt{1-x^{2}}$ by the recurrence $U_k = 2x\,U_{k-1} - U_{k-2}$.</summary>
    public static double ChebyshevU(int n, double x)
    {
        if (n == 0)
        {
            return 1.0;
        }

        if (n == 1)
        {
            return 2 * x;
        }

        // Use recurrence: U_{n+1}(x) = 2xU_n(x) - U_{n-1}(x)
        var u0 = 1.0;
        var u1 = 2 * x;

        for (int k = 2; k <= n; k++)
        {
            var uk = 2 * x * u1 - u0;
            u0 = u1;
            u1 = uk;
        }

        return u1;
    }

    #endregion

    #region Utility Functions

    /// <summary>Pochhammer symbol (rising factorial) $(a)_n = a(a+1)\cdots(a+n-1)$ with $(a)_0 = 1$.</summary>
    public static ComplexNumber Pochhammer(ComplexNumber a, int n)
    {
        if (n == 0)
        {
            return ComplexNumber.One;
        }

        if (n < 0)
        {
            throw new ArgumentException("n must be non-negative");
        }

        var result = ComplexNumber.One;
        for (int k = 0; k < n; k++)
        {
            result *= (a + new ComplexNumber(k, 0));
        }

        return result;
    }

    /// <summary>Binomial coefficient $\binom{n}{k} = \dfrac{n!}{k!\,(n-k)!}$ as <c>double</c>; $0$ for $k \lt 0$ or $k \gt n$.</summary>
    public static double Binomial(int n, int k)
    {
        if (k < 0 || k > n)
        {
            return 0.0;
        }

        if (k == 0 || k == n)
        {
            return 1.0;
        }

        // Use multiplicative formula to avoid large factorials
        var result = 1.0;
        for (int i = 0; i < k; i++)
        {
            result *= (double)(n - i) / (i + 1);
        }

        return result;
    }

    #endregion
}
