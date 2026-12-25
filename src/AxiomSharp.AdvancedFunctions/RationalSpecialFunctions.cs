#nullable enable

using System.Collections.Concurrent;
using System.Numerics;

namespace AxiomSharp.AdvancedFunctions;

/// <summary>
/// Special functions with <b>arbitrary precision</b>: arguments and results are exact <see cref="Rational"/>
/// numbers. A result is exact whenever the value is rational (for example $\Gamma(5) = 24$, $\zeta(-1) = -\tfrac{1}{12}$,
/// $B_{10} = \tfrac{5}{66}$); otherwise its absolute error is below $10^{-d}$ for the requested number of
/// decimal digits $d$ (default 30, as in <see cref="RationalMath"/>).
/// </summary>
/// <remarks>
/// <para>
/// All series are summed in rational arithmetic with a working precision of $d$ plus guard digits; the guard
/// digits compensate the cancellation of alternating series (for $J_n$, $Y_n$ the terms grow up to about
/// $e^{|x|}$, so roughly $0.43\,|x|$ extra digits are used).
/// </para>
/// <para>
/// The functions are registered with <see cref="FunctionRegistry"/> (see <see cref="SpecialFunctionRegistration"/>),
/// so <c>Expression.Function("gamma", x)</c> or <c>Expression.Function("erf", x)</c> can be evaluated.
/// </para>
/// </remarks>
public static partial class RationalSpecialFunctions
{
    private const double Log10E = 0.43429448190325182;

    #region Integers: factorials, Bernoulli numbers, harmonic numbers

    private static readonly List<Rational> BernoulliCache = [Rational.One, new Rational(-1, 2)];
    private static readonly Lock BernoulliGate = new();

    /// <summary>Factorial $n! = 1\cdot 2\cdots n$ (exact), $0! = 1$.</summary>
    public static BigInteger Factorial(int n)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        var f = BigInteger.One;
        for (int i = 2; i <= n; i++)
        {
            f *= i;
        }

        return f;
    }

    /// <summary>
    /// Bernoulli number $B_n$ (exact), defined by $\dfrac{t}{e^{t}-1} = \sum_{n\ge 0} B_n \dfrac{t^{n}}{n!}$.
    /// </summary>
    /// <remarks>
    /// This is the convention with $B_1 = -\tfrac12$ (the generating function $t/(e^t-1)$); the other
    /// common convention $t e^t/(e^t-1)$ only differs in the sign of $B_1$. $B_n = 0$ for odd $n \ge 3$;
    /// $B_2 = \tfrac16$, $B_4 = -\tfrac1{30}$, $B_{12} = -\tfrac{691}{2730}$. Computed from the recurrence
    /// $\sum_{k=0}^{m}\binom{m+1}{k}B_k = 0$ and cached.
    /// </remarks>
    public static Rational Bernoulli(int n)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        if (n > 1 && n % 2 == 1)
        {
            return Rational.Zero;
        }

        lock (BernoulliGate)
        {
            while (BernoulliCache.Count <= n)
            {
                int m = BernoulliCache.Count;          // compute B_m from B_0..B_{m-1}
                if (m > 1 && m % 2 == 1) { BernoulliCache.Add(Rational.Zero); continue; }
                Rational sum = Rational.Zero;
                BigInteger binom = BigInteger.One;      // C(m+1, k)
                for (int k = 0; k < m; k++)
                {
                    sum += BernoulliCache[k] * binom;
                    binom = binom * (m + 1 - k) / (k + 1);
                }
                BernoulliCache.Add(-sum / (m + 1));
            }
            return BernoulliCache[n];
        }
    }

    /// <summary>Harmonic number $H_n = 1 + \tfrac12 + \dots + \tfrac1n$ (exact), $H_0 = 0$.</summary>
    public static Rational Harmonic(int n)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        Rational h = Rational.Zero;
        for (int k = 1; k <= n; k++)
        {
            h += new Rational(1, k);
        }

        return h;
    }

    #endregion

    #region Constants

    private static readonly ConcurrentDictionary<int, Rational> EulerGammaCache = new();

    /// <summary>
    /// The Euler–Mascheroni constant $\gamma = \lim_{n\to\infty}(H_n - \ln n) = 0.5772156649\ldots$,
    /// computed as $\gamma = -\psi(1)$ with the asymptotic series of the digamma function.
    /// </summary>
    public static Rational EulerGamma(int digits = RationalMath.DefaultDigits)
        => EulerGammaCache.GetOrAdd(digits, d => -DigammaCore(Rational.One, d));

    #endregion

    #region Gamma, beta, digamma

    /// <summary>
    /// Gamma function $\Gamma(x)$ for real $x$ that is not $0, -1, -2, \dots$. Exact for positive integers
    /// ($\Gamma(n) = (n-1)!$); otherwise via Stirling's series for $\ln\Gamma(x+N)$ with a shift
    /// $\Gamma(x) = \Gamma(x+N)/\bigl(x(x+1)\cdots(x+N-1)\bigr)$.
    /// </summary>
    /// <exception cref="ArgumentException">$x$ is a pole ($0$ or a negative integer).</exception>
    public static Rational Gamma(Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (x.IsInteger)
        {
            if (x <= 0)
            {
                throw new ArgumentException($"Gamma has a pole at {x}.", nameof(x));
            }

            if (x.Numerator <= 10_000)
            {
                return Factorial((int)x.Numerator - 1);
            }
        }

        // Γ(x) = Γ(z) / P with z = x + N ≥ z0, P = x (x+1) ... (x+N-1)
        int n = ShiftFor(x, digits);
        Rational p = Rational.One;
        for (int k = 0; k < n; k++)
        {
            p *= x + k;
        }

        var z = x + n;

        double lnGammaZ = LnGammaDouble(z.ToDouble());
        double log10P = Math.Log10(Math.Abs(p.ToDouble()) + double.Epsilon);
        if (double.IsInfinity(log10P))
        {
            log10P = (double)BigInteger.Log10(BigInteger.Abs(p.Numerator)) - (double)BigInteger.Log10(p.Denominator);
        }
        // absolute error of exp(lnΓ) ≈ Γ(z)·δ, then divided by |P|
        int guard = Math.Max(0, (int)Math.Ceiling(lnGammaZ * Log10E - log10P)) + 10;
        int work = digits + guard;
        var lg = LnGammaStirling(z, work);
        var gz = RationalMath.Exp(lg, work);
        return RationalMath.Round(gz / p, digits + 5);
    }

    /// <summary>Natural logarithm of the gamma function $\ln\Gamma(x)$ for $x \gt 0$ (Stirling's series).</summary>
    public static Rational LnGamma(Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (!x.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "LnGamma requires x > 0.");
        }

        if (x.IsOne || x == 2)
        {
            return Rational.Zero;
        }

        int n = ShiftFor(x, digits);
        int work = digits + 10;
        Rational p = Rational.One;
        for (int k = 0; k < n; k++)
        {
            p *= x + k;
        }

        var lg = LnGammaStirling(x + n, work);
        return RationalMath.Round(lg - RationalMath.Ln(p, work), digits + 5);
    }

    /// <summary>Beta function $B(a,b) = \dfrac{\Gamma(a)\Gamma(b)}{\Gamma(a+b)}$; exact for positive integers.</summary>
    public static Rational Beta(Rational a, Rational b, int digits = RationalMath.DefaultDigits)
    {
        if (a.IsInteger && b.IsInteger && a.IsPositive && b.IsPositive)
        {
            return Gamma(a) * Gamma(b) / Gamma(a + b);
        }

        int work = digits + 10;
        var ga = Gamma(a, work);
        var gb = Gamma(b, work);
        var gab = Gamma(a + b, work + 10);
        return RationalMath.Round(ga * gb / gab, digits + 5);
    }

    /// <summary>
    /// Digamma function $\psi(x) = \Gamma'(x)/\Gamma(x)$ for $x$ not a pole, from
    /// $\psi(x) = \psi(x+N) - \sum_{k=0}^{N-1}\frac{1}{x+k}$ and
    /// $\psi(z) \sim \ln z - \frac{1}{2z} - \sum_{k\ge 1}\frac{B_{2k}}{2k\,z^{2k}}$.
    /// </summary>
    public static Rational Digamma(Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (x.IsInteger && x <= 0)
        {
            throw new ArgumentException($"Digamma has a pole at {x}.", nameof(x));
        }

        if (x.IsInteger && x.Numerator <= 10_000)
        {
            return Harmonic((int)x.Numerator - 1) - EulerGamma(digits + 5);   // ψ(n) = H_{n-1} - γ
        }

        return RationalMath.Round(DigammaCore(x, digits + 5), digits + 5);
    }

    /// <summary>
    /// Polygamma function $\psi^{(m)}(x) = (-1)^{m+1} m!\,\zeta(m+1, x)$ for $m \ge 1$ and $x$ not a pole (Hurwitz zeta function,
    /// with $\zeta(s, x) = \sum_{k=0}^{N-1} (x+k)^{-s} + \zeta(s, x+N)$ for $x \le 0$).
    /// </summary>
    public static Rational Polygamma(int m, Rational x, int digits = RationalMath.DefaultDigits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(m, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(m, 100);
        if (x.IsInteger && x <= 0)
        {
            throw new ArgumentException($"Polygamma has a pole at {x}.", nameof(x));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(x, -100_000);
        Rational scale = m % 2 == 1 ? 1 : -1;
        for (int i = 2; i <= m; i++)
        {
            scale *= i;
        }

        int work = digits + 5 + Rational.Abs(scale).Numerator.ToString(System.Globalization.CultureInfo.InvariantCulture).Length;
        var head = Rational.Zero;
        for (; x <= 0; x += 1)
        {
            head += RationalMath.Round(Rational.Pow(x, -(m + 1)), work);
        }

        return RationalMath.Round(scale * (head + HurwitzZeta((Rational)(m + 1), x, work)), digits + 5);
    }

    private static Rational DigammaCore(Rational x, int digits)
    {
        int n = ShiftFor(x, digits);
        Rational s = Rational.Zero;
        for (int k = 0; k < n; k++)
        {
            s += (x + k).Reciprocal();
        }

        var z = x + n;
        int work = digits + 5;
        var eps = Epsilon(work + 2);
        Rational sum = RationalMath.Ln(z, work) - (2 * z).Reciprocal();
        var z2 = z * z;
        var zp = z2;
        for (int k = 1; k < 4 * work + 20; k++)
        {
            var term = Bernoulli(2 * k) / (2 * k * zp);
            sum -= term;
            if (Rational.Abs(term) < eps)
            {
                break;
            }

            zp = RationalMath.Round(zp * z2, work + 10);
        }
        return RationalMath.Round(sum - s, work);
    }

    // ln Γ(z) = (z - 1/2) ln z - z + ln(2π)/2 + Σ B_2k / (2k (2k-1) z^(2k-1)) for large z
    private static Rational LnGammaStirling(Rational z, int work)
    {
        var eps = Epsilon(work + 2);
        var lnz = RationalMath.Ln(z, work + 5);
        Rational sum = (z - new Rational(1, 2)) * lnz - z + RationalMath.Ln(2 * RationalMath.Pi(work + 5), work + 5) / 2;
        var z2 = z * z;
        var zp = z;
        for (int k = 1; k < 4 * work + 20; k++)
        {
            var term = Bernoulli(2 * k) / ((2 * k) * (2 * k - 1) * zp);
            sum += term;
            if (Rational.Abs(term) < eps)
            {
                break;
            }

            zp = RationalMath.Round(zp * z2, work + 10);
        }
        return RationalMath.Round(sum, work + 2);
    }

    // shift so that x + N is large enough for the asymptotic series (minimal term ~ e^{-2π z})
    private static int ShiftFor(Rational x, int digits)
    {
        double target = Math.Max(10, 0.6 * digits + 5);
        double xd = x.ToDouble();
        return xd >= target ? 0 : (int)Math.Ceiling(target - xd);
    }

    private static double LnGammaDouble(double z)
    {
        // Stirling, good enough for magnitudes (z ≥ 10)
        return (z - 0.5) * Math.Log(z) - z + 0.5 * Math.Log(2 * Math.PI) + 1 / (12 * z);
    }

    #endregion

    #region Error function

    /// <summary>
    /// Error function $\operatorname{erf}(x) = \dfrac{2}{\sqrt\pi}\int_0^x e^{-t^{2}}\,dt$, exact for $x = 0$,
    /// from the series without cancellation
    /// $\operatorname{erf}(x) = \dfrac{2}{\sqrt\pi}\,e^{-x^{2}}\sum_{n\ge 0}\dfrac{2^{n}x^{2n+1}}{1\cdot 3\cdots(2n+1)}$.
    /// </summary>
    public static Rational Erf(Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (x.IsZero)
        {
            return Rational.Zero;
        }

        if (x.IsNegative)
        {
            return -Erf(-x, digits);
        }
        // erfc(x) < e^{-x²}: beyond that the value is 1 within 10^{-digits}
        if (x.ToDouble() * x.ToDouble() > (digits + 3) * 2.302585092994046 + 2)
        {
            return Rational.One;
        }

        int work = digits + 8;
        var x2 = x * x;
        var twoX2 = 2 * x2;
        // the sum is about e^{x²}·√π/2: absolute accuracy of the sum must be scaled by e^{-x²}
        var magnitude = (int)Math.Ceiling(x2.ToDouble() * Log10E);
        var sumEps = Epsilon(work - magnitude);
        Rational term = x, sum = x;
        for (int n = 1; n < 100_000; n++)
        {
            term = RationalMath.Round(term * twoX2 / (2 * n + 1), work + magnitude + 5);
            sum += term;
            if (term < sumEps && n > x2)
            {
                break;
            }
        }
        var factor = 2 * RationalMath.Exp(-x2, work + magnitude) / RationalMath.Sqrt(RationalMath.Pi(work + 5), work + 5);
        var result = RationalMath.Round(factor * sum, digits + 5);
        return result > Rational.One ? Rational.One : result;
    }

    /// <summary>Complementary error function $\operatorname{erfc}(x) = 1 - \operatorname{erf}(x)$.</summary>
    public static Rational Erfc(Rational x, int digits = RationalMath.DefaultDigits) => Rational.One - Erf(x, digits);

    /// <summary>
    /// Imaginary error function $\operatorname{erfi}(x) = \dfrac{2}{\sqrt\pi}\int_0^x e^{t^{2}}\,dt
    /// = \dfrac{2}{\sqrt\pi}\sum_{n\ge 0}\dfrac{x^{2n+1}}{n!\,(2n+1)}$ (terms of one sign).
    /// </summary>
    public static Rational Erfi(Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (x.IsZero)
        {
            return Rational.Zero;
        }

        if (x.IsNegative)
        {
            return -Erfi(-x, digits);
        }

        var x2 = x * x;
        int work = digits + 8;
        var eps = Epsilon(work);
        Rational power = x, sum = x;
        for (int n = 1; n < 100_000; n++)
        {
            power = RationalMath.Round(power * x2 / n, work + 5);
            var term = power / (2 * n + 1);
            sum = RationalMath.Round(sum + term, work + 5);
            if (term < eps && n > x2)
            {
                break;
            }
        }

        return RationalMath.Round(2 * sum / RationalMath.Sqrt(RationalMath.Pi(work + 5), work + 5), digits + 5);
    }

    /// <summary>
    /// Exponential integral $\operatorname{Ei}(x) = \gamma + \ln|x| + \sum_{k\ge1}\dfrac{x^k}{k\cdot k!}$ for $x \ne 0$ (principal
    /// value for $x \gt 0$); $E_1(x) = -\operatorname{Ei}(-x)$. For negative $x$ the series cancels down to about $e^{x}/|x|$, so it is
    /// summed with correspondingly more digits and the result keeps <paramref name="digits"/> significant places.
    /// </summary>
    public static Rational Ei(Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (x.IsZero)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "Ei has a logarithmic singularity at 0.");
        }

        var magnitude = Math.Abs(x.ToDouble());
        if (magnitude > 5000)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "Ei is evaluated for |x| <= 5000.");
        }

        // leading digits of e^{|x|} (cancellation) and, for x < 0, of the small result e^{x}
        int places = digits + (x.IsNegative ? (int)Math.Ceiling(magnitude * Log10E) + 3 : 0);
        int work = places + (int)Math.Ceiling(magnitude * Log10E) + 10;
        var eps = Epsilon(places + 5);
        Rational power = Rational.One, sum = Rational.Zero;
        for (int k = 1; k < 100_000; k++)
        {
            power = RationalMath.Round(power * x / k, work);
            var term = RationalMath.Round(power / k, work);
            sum += term;
            if (Rational.Abs(term) < eps && k > magnitude)
            {
                break;
            }
        }

        var minusGamma = Digamma(Rational.One, places + 5);
        return RationalMath.Round(sum + RationalMath.Ln(Rational.Abs(x), places + 5) - minusGamma, places + 2);
    }

    #endregion

    #region Bessel functions

    /// <summary>
    /// Bessel function of the first kind of integer order,
    /// $J_n(x) = \sum_{k\ge 0}\dfrac{(-1)^{k}}{k!\,(n+k)!}\left(\dfrac{x}{2}\right)^{2k+n}$, with $J_{-n} = (-1)^n J_n$.
    /// Exact for $x = 0$.
    /// </summary>
    public static Rational BesselJ(int n, Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (n < 0)
        {
            return (n % 2 == 0 ? 1 : -1) * BesselJ(-n, x, digits);
        }

        if (x.IsZero)
        {
            return n == 0 ? Rational.One : Rational.Zero;
        }

        if (x.IsNegative)
        {
            return (n % 2 == 0 ? 1 : -1) * BesselJ(n, -x, digits);     // J_n(-x) = (-1)^n J_n(x)
        }

        if (Hankel(n, x, digits) is { } large)
        {
            return large.J;
        }

        return BesselSeries(n, x, digits, alternating: true, weight: null);
    }

    /// <summary>
    /// Modified Bessel function of the first kind $I_n(x) = \sum_{k\ge 0}\dfrac{1}{k!\,(n+k)!}\left(\dfrac{x}{2}\right)^{2k+n}$,
    /// $I_{-n} = I_n$. Exact for $x = 0$.
    /// </summary>
    public static Rational BesselI(int n, Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (n < 0)
        {
            n = -n;
        }

        if (x.IsZero)
        {
            return n == 0 ? Rational.One : Rational.Zero;
        }

        if (x.IsNegative)
        {
            return (n % 2 == 0 ? 1 : -1) * BesselI(n, -x, digits);     // I_n(-x) = (-1)^n I_n(x)
        }

        if (ModifiedAsymptotic(n, x, digits, first: true) is { } large)
        {
            return large;
        }

        return BesselSeries(n, x, digits, alternating: false, weight: null);
    }

    /// <summary>
    /// Bessel function of the second kind (Neumann function) of integer order for $x \gt 0$:
    /// $Y_n(x) = \frac{2}{\pi}\bigl(\ln\frac{x}{2} + \gamma\bigr)J_n(x)
    /// - \frac{1}{\pi}\sum_{k=0}^{n-1}\frac{(n-k-1)!}{k!}\left(\frac{x}{2}\right)^{2k-n}
    /// - \frac{1}{\pi}\sum_{k\ge 0}(-1)^{k}\frac{H_k + H_{n+k}}{k!\,(n+k)!}\left(\frac{x}{2}\right)^{2k+n}$,
    /// $Y_{-n} = (-1)^n Y_n$.
    /// </summary>
    public static Rational BesselY(int n, Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (!x.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "BesselY requires x > 0.");
        }

        if (n < 0)
        {
            return (n % 2 == 0 ? 1 : -1) * BesselY(-n, x, digits);
        }

        if (Hankel(n, x, digits) is { } large)
        {
            return large.Y;
        }

        int work = digits + GuardFor(x) + 5;
        var half = x / 2;
        var j = BesselSeries(n, x, work, alternating: true, weight: null);
        var h = BesselSeries(n, x, work, alternating: true, weight: k => Harmonic(k) + Harmonic(n + k));
        Rational finite = Rational.Zero;
        for (int k = 0; k < n; k++)
        {
            finite += new Rational(Factorial(n - k - 1), Factorial(k)) * Rational.Pow(half, 2 * k - n);
        }

        var pi = RationalMath.Pi(work + 5);
        var log = RationalMath.Ln(half, work + 5) + EulerGamma(work + 5);
        var y = (2 * log * j - finite - h) / pi;
        return RationalMath.Round(y, digits + 5);
    }

    /// <summary>
    /// Modified Bessel function of the second kind of integer order for $x \gt 0$:
    /// $K_n(x) = (-1)^{n+1}\bigl(\ln\frac{x}{2} + \gamma\bigr)I_n(x)
    /// + \frac12\sum_{k=0}^{n-1}(-1)^{k}\frac{(n-k-1)!}{k!}\left(\frac{x}{2}\right)^{2k-n}
    /// + \frac{(-1)^{n}}{2}\sum_{k\ge 0}\frac{H_k + H_{n+k}}{k!\,(n+k)!}\left(\frac{x}{2}\right)^{2k+n}$, $K_{-n} = K_n$.
    /// </summary>
    public static Rational BesselK(int n, Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (!x.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "BesselK requires x > 0.");
        }

        if (n < 0)
        {
            n = -n;
        }

        if (ModifiedAsymptotic(n, x, digits, first: false) is { } large)
        {
            return large;
        }

        int work = digits + 2 * GuardFor(x) + 5;
        var half = x / 2;
        var i = BesselSeries(n, x, work, alternating: false, weight: null);
        var h = BesselSeries(n, x, work, alternating: false, weight: k => Harmonic(k) + Harmonic(n + k));
        Rational finite = Rational.Zero;
        for (int k = 0; k < n; k++)
        {
            finite += (k % 2 == 0 ? 1 : -1) * new Rational(Factorial(n - k - 1), Factorial(k)) * Rational.Pow(half, 2 * k - n);
        }

        var log = RationalMath.Ln(half, work + 5) + EulerGamma(work + 5);
        int sign = n % 2 == 0 ? 1 : -1;
        var result = -sign * log * i + finite / 2 + sign * h / 2;
        return RationalMath.Round(result, digits + 5);
    }

    /// <summary>
    /// Bessel function of the first kind of real (rational) order $\nu$ for $x \gt 0$:
    /// $J_\nu(x) = \sum_{k\ge 0}\dfrac{(-1)^{k}}{k!\,\Gamma(k+\nu+1)}\left(\dfrac{x}{2}\right)^{2k+\nu}$
    /// (integer $\nu$ delegates to <see cref="BesselJ(int, Rational, int)"/>, which also allows $x \le 0$).
    /// </summary>
    /// <remarks>For non-integer $\nu$ the power $(x/2)^\nu$ is real only for $x \ge 0$ ($J_\nu(0) = 0$ for $\nu \gt 0$); for $x \lt 0$ the
    /// value is complex, see <see cref="SpecialFunctions.BesselJ(System.Numerics.Complex, System.Numerics.Complex)"/>.
    /// $\Gamma(k+\nu+1)$ has no poles then, also for negative $\nu$. Example: $J_{1/2}(x) = \sqrt{\frac{2}{\pi x}}\sin x$.</remarks>
    public static Rational BesselJ(Rational nu, Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (nu.IsInteger)
        {
            return BesselJ((int)nu.Numerator, x, digits);
        }

        if (x.IsZero && nu.IsPositive)
        {
            return Rational.Zero;
        }

        if (x.IsPositive && Hankel(nu, x, digits) is { } large)
        {
            return large.J;
        }

        return FractionalBesselSeries(nu, x, digits, alternating: true);
    }

    /// <summary>
    /// Modified Bessel function of the first kind of real order, $I_\nu(x) = \sum_{k\ge 0}\dfrac{1}{k!\,\Gamma(k+\nu+1)}\left(\dfrac{x}{2}\right)^{2k+\nu}$,
    /// $x \gt 0$ for non-integer $\nu$ (example: $I_{1/2}(x) = \sqrt{\frac{2}{\pi x}}\sinh x$).
    /// </summary>
    public static Rational BesselI(Rational nu, Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (nu.IsInteger)
        {
            return BesselI((int)nu.Numerator, x, digits);
        }

        if (x.IsZero && nu.IsPositive)
        {
            return Rational.Zero;
        }

        if (x.IsPositive && ModifiedAsymptotic(nu, x, digits, first: true) is { } large)
        {
            return large;
        }

        return FractionalBesselSeries(nu, x, digits, alternating: false);
    }

    /// <summary>
    /// Bessel function of the second kind of real order for $x \gt 0$: $Y_\nu(x) = \dfrac{J_\nu(x)\cos\nu\pi - J_{-\nu}(x)}{\sin\nu\pi}$ for
    /// non-integer $\nu$ (integer orders: <see cref="BesselY(int, Rational, int)"/>, the limit of this quotient).
    /// </summary>
    public static Rational BesselY(Rational nu, Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (nu.IsInteger)
        {
            return BesselY((int)nu.Numerator, x, digits);
        }

        if (!x.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "BesselY requires x > 0.");
        }

        if (Hankel(nu, x, digits) is { } large)
        {
            return large.Y;
        }

        int work = digits + 10;
        var angle = nu * RationalMath.Pi(work + 5);
        var y = (BesselJ(nu, x, work) * RationalMath.Cos(angle, work) - BesselJ(-nu, x, work)) / RationalMath.Sin(angle, work);
        return RationalMath.Round(y, digits + 5);
    }

    /// <summary>
    /// Modified Bessel function of the second kind of real order for $x \gt 0$: $K_\nu(x) = \dfrac{\pi}{2}\,\dfrac{I_{-\nu}(x) - I_\nu(x)}{\sin\nu\pi}$
    /// for non-integer $\nu$ (integer orders: <see cref="BesselK(int, Rational, int)"/>).
    /// </summary>
    /// <remarks>The difference $I_{-\nu} - I_\nu$ cancels about $\frac{2x}{\ln 10}$ digits for large $x$; they are added as guard digits.</remarks>
    public static Rational BesselK(Rational nu, Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (nu.IsInteger)
        {
            return BesselK((int)nu.Numerator, x, digits);
        }

        if (!x.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "BesselK requires x > 0.");
        }

        if (ModifiedAsymptotic(nu, x, digits, first: false) is { } large)
        {
            return large;
        }

        int work = digits + 2 * GuardFor(x) + 10;
        var pi = RationalMath.Pi(work + 5);
        var k = pi / 2 * (BesselI(-nu, x, work) - BesselI(nu, x, work)) / RationalMath.Sin(nu * pi, work);
        return RationalMath.Round(k, digits + 5);
    }

    // (x/2)^ν Σ_k s^k (x/2)^{2k} / (k! Γ(k+ν+1)) for non-integer ν, x > 0
    private static Rational FractionalBesselSeries(Rational nu, Rational x, int digits, bool alternating)
    {
        if (!x.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(x), x.IsZero
                ? "A Bessel function of negative non-integer order is singular at x = 0."
                : "For x < 0 and non-integer order the value is complex; use SpecialFunctions.BesselJ/BesselI(Complex, Complex).");
        }

        int work = digits + (alternating ? GuardFor(x) : 0) + 8;
        var eps = Epsilon(work);
        var half = x / 2;
        var q = alternating ? -(half * half) : half * half;
        // first term (x/2)^ν / Γ(ν+1); the recurrence t_k = t_{k-1} q / (k (k + ν))
        var term = RationalMath.Round(RationalMath.Pow(half, nu, work + 5) / Gamma(nu + 1, work + 5), work + 5);
        var sum = term;
        double peak = Math.Abs(half.ToDouble()) + Math.Abs(nu.ToDouble());
        for (int k = 1; k < 1_000_000; k++)
        {
            term = RationalMath.Round(term * q / (k * (k + nu)), work + 5);
            sum += term;
            if (k > peak && Rational.Abs(term) < eps)
            {
                break;
            }
        }
        return RationalMath.Round(sum, digits + 5);
    }

    private static int GuardFor(Rational x) => (int)Math.Ceiling(Math.Abs(x.ToDouble()) * Log10E) + 2;

    /// <summary>
    /// Hankel's large-argument expansion of $J_\nu$ and $Y_\nu$ for $x \gt 0$, or <c>null</c> when it cannot reach the
    /// requested accuracy (then the power series is used).
    /// </summary>
    /// <remarks>
    /// With $\mu = 4\nu^2$, $\chi = x - \left(\frac{\nu}{2} + \frac14\right)\pi$ and the terms
    /// $t_k = \frac{(\mu - 1^2)(\mu - 3^2)\cdots(\mu - (2k-1)^2)}{k!\,(8x)^k}$:
    /// $J_\nu(x) = \sqrt{\frac{2}{\pi x}}\,(P\cos\chi - Q\sin\chi)$, $Y_\nu(x) = \sqrt{\frac{2}{\pi x}}\,(P\sin\chi + Q\cos\chi)$
    /// with $P = t_0 - t_2 + t_4 - \dots$ and $Q = t_1 - t_3 + t_5 - \dots$. The series diverges, but for $k \gt \nu - \frac12$ the
    /// error of the truncated sums is at most the first omitted term; the smallest term is about $e^{-2x}$, so the expansion is
    /// used only if a term below $10^{-(\text{digits}+5)}$ occurs before the terms start to grow.
    /// </remarks>
    private static (Rational J, Rational Y)? Hankel(Rational nu, Rational x, int digits)
    {
        if (!x.IsPositive || x.ToDouble() < 1.2 * (digits + 10) + Math.Abs(nu.ToDouble()))
        {
            return null;
        }

        int work = digits + 10;
        if (!AsymptoticTerms(nu, x, work, out var terms))
        {
            return null;
        }

        Rational p = Rational.Zero, q = Rational.Zero;
        for (int k = 0; k < terms.Count; k++)
        {
            int sign = (k / 2) % 2 == 0 ? 1 : -1;
            if (k % 2 == 0)
            {
                p += sign * terms[k];
            }
            else
            {
                q += sign * terms[k];
            }
        }
        var pi = RationalMath.Pi(work + 5);
        var chi = x - (nu / 2 + new Rational(1, 4)) * pi;
        var (sin, cos) = (RationalMath.Sin(chi, work), RationalMath.Cos(chi, work));
        var amplitude = RationalMath.Sqrt(2 / (pi * x), work);
        var j = RationalMath.Round(amplitude * (p * cos - q * sin), digits + 5);
        var y = RationalMath.Round(amplitude * (p * sin + q * cos), digits + 5);
        Steps.AddFormula("Hankel's asymptotic expansion", $@"J_{{{LatexFormatter.Format(nu)}}},\ Y_{{{LatexFormatter.Format(nu)}}}\ \text{{with {terms.Count} terms}}", rule: "asymptotic expansion", approximate: true);
        return (j, y);
    }

    /// <summary>
    /// Large-argument expansions of $I_\nu$ (<paramref name="first"/>) and $K_\nu$:
    /// $K_\nu(x) = \sqrt{\frac{\pi}{2x}}\,e^{-x}\sum_k t_k$ and $I_\nu(x) = \frac{e^{x}}{\sqrt{2\pi x}}\sum_k (-1)^k t_k$ with the $t_k$ of
    /// <see cref="Hankel"/>; the part of $I_\nu$ of relative size $e^{-2x}$ is below the requested accuracy. <c>null</c> if the
    /// accuracy cannot be reached.
    /// </summary>
    private static Rational? ModifiedAsymptotic(Rational nu, Rational x, int digits, bool first)
    {
        // I grows like e^x: an absolute error of 10^-digits needs the relative accuracy 10^-(digits + x log10 e), and the
        // smallest term (relative size about e^{-2x}) must be below it
        if (!x.IsPositive || x.ToDouble() < (first ? 2.4 : 1.2) * (digits + 10) + Math.Abs(nu.ToDouble()))
        {
            return null;
        }

        int work = digits + 10 + (first ? GuardFor(x) : 0);
        if (!AsymptoticTerms(nu, x, work, out var terms))
        {
            return null;
        }

        Rational sum = Rational.Zero;
        for (int k = 0; k < terms.Count; k++)
        {
            sum += first && k % 2 == 1 ? -terms[k] : terms[k];
        }

        var pi = RationalMath.Pi(work + 5);
        // relative accuracy: scale by e^{±x} afterwards
        var value = first
            ? RationalMath.Exp(x, work + GuardFor(x)) / RationalMath.Sqrt(2 * pi * x, work + GuardFor(x)) * sum
            : RationalMath.Sqrt(pi / (2 * x), work + GuardFor(x)) * RationalMath.Exp(-x, work + 2 * GuardFor(x)) * sum;
        Steps.AddFormula("Asymptotic expansion for large x", $@"{(first ? "I" : "K")}_{{{LatexFormatter.Format(nu)}}}\ \text{{with {terms.Count} terms}}", rule: "asymptotic expansion", approximate: true);
        return RationalMath.Round(value, digits + 5 + (first ? 0 : 2 * GuardFor(x)));
    }

    /// <summary>The terms $t_k$ until one is below $10^{-\text{work}}$; false if they grow first.</summary>
    private static bool AsymptoticTerms(Rational nu, Rational x, int work, out List<Rational> terms)
    {
        terms = [Rational.One];
        var eps = Epsilon(work);
        var mu = 4 * nu * nu;
        var term = Rational.One;
        double nuAbs = Math.Abs(nu.ToDouble());
        for (int k = 1; k < 10_000; k++)
        {
            var next = RationalMath.Round(term * (mu - (2 * k - 1) * (2 * k - 1)) / (8 * k * x), work + 5);
            if (next.IsZero)
            {
                return true;                                   // half-integer order: the series terminates
            }

            if (k > nuAbs && Rational.Abs(next) > Rational.Abs(term))
            {
                return false;
            }

            terms.Add(next);
            term = next;
            if (k > nuAbs && Rational.Abs(next) < eps)
            {
                return true;
            }
        }
        return false;
    }

    // Σ_k s^k w(k) (x/2)^{2k+n} / (k! (n+k)!), s = -1 (alternating) or +1
    private static Rational BesselSeries(int n, Rational x, int digits, bool alternating, Func<int, Rational>? weight)
    {
        int work = digits + (alternating ? GuardFor(x) : 0) + 8;
        var eps = Epsilon(work);
        var half = x / 2;
        var q = half * half;
        if (alternating)
        {
            q = -q;
        }

        Rational term = RationalMath.Round(Rational.Pow(half, n) / Factorial(n), work + 5);
        Rational sum = weight is null ? term : term * weight(0);
        double peak = Math.Abs(half.ToDouble());
        for (int k = 1; k < 1_000_000; k++)
        {
            term = RationalMath.Round(term * q / (k * (n + k)), work + 5);
            var t = weight is null ? term : term * weight(k);
            sum += t;
            if (k > peak && Rational.Abs(t) < eps)
            {
                break;
            }
        }
        return RationalMath.Round(sum, work);
    }

    #endregion

    #region Elliptic integrals

    /// <summary>
    /// Complete elliptic integral of the first kind with modulus $k$, $|k| \lt 1$:
    /// $K(k) = \dfrac{\pi}{2\,\operatorname{AGM}\bigl(1, \sqrt{1-k^{2}}\bigr)}$.
    /// </summary>
    public static Rational EllipticK(Rational k, int digits = RationalMath.DefaultDigits)
    {
        if (Rational.Abs(k) >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(k), "EllipticK requires |k| < 1.");
        }

        var (a, _) = Agm(k, digits + 10);
        return RationalMath.Round(RationalMath.Pi(digits + 10) / (2 * a), digits + 5);
    }

    /// <summary>
    /// Complete elliptic integral of the second kind with modulus $k$, $|k| \le 1$:
    /// $E(k) = K(k)\Bigl(1 - \sum_{n\ge 0} 2^{n-1}c_n^{2}\Bigr)$ with the AGM sequence $c_0 = k$,
    /// $c_{n+1} = (a_n - b_n)/2$. $E(1) = 1$.
    /// </summary>
    public static Rational EllipticE(Rational k, int digits = RationalMath.DefaultDigits)
    {
        if (Rational.Abs(k) > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(k), "EllipticE requires |k| ≤ 1.");
        }

        if (Rational.Abs(k) == 1)
        {
            return Rational.One;
        }

        var (a, sumC) = Agm(k, digits + 10);
        var kk = RationalMath.Pi(digits + 10) / (2 * a);
        return RationalMath.Round(kk * (1 - sumC), digits + 5);
    }

    /// <summary>
    /// Incomplete elliptic integral of the first kind $F(\varphi, k) = \int_0^{\varphi} \dfrac{d\theta}{\sqrt{1 - k^{2}\sin^{2}\theta}}$
    /// with modulus $k$ (not the parameter $m = k^2$), for $k^2\sin^2\varphi \lt 1$ on the whole path. With $\varphi = n\pi + \psi$,
    /// $|\psi| \le \frac\pi2$, the periodicity $F(\varphi) = 2nK + F(\psi)$ is used, and Carlson's form
    /// $F = \sin\psi\,R_F(\cos^2\psi, 1 - k^2\sin^2\psi, 1)$.
    /// </summary>
    public static Rational EllipticF(Rational phi, Rational k, int digits = RationalMath.DefaultDigits)
    {
        var (n, psi) = ReduceAmplitude(phi, digits + 10);
        var (s, c) = RationalMath.SinCos(psi, digits + 10);
        var d = 1 - k * k * s * s;
        if (d <= Rational.Zero && !(n == 0 && psi.IsZero) || k * k >= 1 && n != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(k), "EllipticF requires k²sin²φ < 1.");
        }

        var f = s * CarlsonRf(c * c, d, Rational.One, digits + 10);
        return RationalMath.Round(n == 0 ? f : 2 * n * EllipticK(k, digits + 10) + f, digits + 5);
    }

    /// <summary>
    /// Incomplete elliptic integral of the second kind $E(\varphi, k) = \int_0^{\varphi} \sqrt{1 - k^{2}\sin^{2}\theta}\,d\theta$
    /// with modulus $k$: $E = \sin\psi\,R_F - \frac{k^2}{3}\sin^3\psi\,R_D(\cos^2\psi, 1 - k^2\sin^2\psi, 1)$ plus $2nE(k)$ for $\varphi = n\pi + \psi$.
    /// </summary>
    public static Rational EllipticE(Rational phi, Rational k, int digits = RationalMath.DefaultDigits)
    {
        var (n, psi) = ReduceAmplitude(phi, digits + 10);
        var (s, c) = RationalMath.SinCos(psi, digits + 10);
        var d = 1 - k * k * s * s;
        if (d <= Rational.Zero && !(n == 0 && psi.IsZero) || k * k >= 1 && n != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(k), "EllipticE requires k²sin²φ < 1.");
        }

        var e = s * CarlsonRf(c * c, d, Rational.One, digits + 10) - k * k * s * s * s * CarlsonRd(c * c, d, Rational.One, digits + 10) / 3;
        return RationalMath.Round(n == 0 ? e : 2 * n * EllipticE(k, digits + 10) + e, digits + 5);
    }

    /// <summary>
    /// Incomplete elliptic integral of the third kind with characteristic $n$ and modulus $k$ (argument order $n, \varphi, k$):
    /// $\Pi(n; \varphi, k) = \int_0^{\varphi} \dfrac{d\theta}{(1 - n\sin^{2}\theta)\sqrt{1 - k^{2}\sin^{2}\theta}}$.
    /// The sign convention puts $-n\sin^2\theta$ in the denominator, so $\Pi(0; \varphi, k) = F(\varphi, k)$ and $\Pi(n; \varphi, 0) = \arctan(\sqrt{1-n}\tan\varphi)/\sqrt{1-n}$ for $n \lt 1$.
    /// With $\varphi = m\pi + \psi$, $|\psi| \le \frac\pi2$, Carlson's form
    /// $\Pi = \sin\psi\,R_F(\cos^2\psi, 1 - k^2\sin^2\psi, 1) + \frac n3\sin^3\psi\,R_J(\cos^2\psi, 1 - k^2\sin^2\psi, 1, 1 - n\sin^2\psi)$ is used, plus $2m\,\Pi(n; \tfrac\pi2, k)$.
    /// The integrand must stay finite on the whole path: $1 - n\sin^2\theta \gt 0$ and $k^2\sin^2\theta \lt 1$ (Cauchy principal values are not computed);
    /// beyond one half period $n \lt 1$ and $|k| \lt 1$ are required.
    /// </summary>
    public static Rational EllipticPi(Rational n, Rational phi, Rational k, int digits = RationalMath.DefaultDigits)
    {
        var (m, psi) = ReduceAmplitude(phi, digits + 10);
        var (s, c) = RationalMath.SinCos(psi, digits + 10);
        var d = 1 - k * k * s * s;
        var p = 1 - n * s * s;
        if (d <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(k), "EllipticPi requires k²sin²φ < 1.");
        }

        if (p <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "EllipticPi requires n sin²φ < 1 (principal values are not computed).");
        }

        int w = digits + 10;
        var s3 = s * s * s;
        var inc = s * CarlsonRf(c * c, d, Rational.One, w) + n * s3 * CarlsonRj(c * c, d, Rational.One, p, w) / 3;
        if (m.IsZero)
        {
            return RationalMath.Round(inc, digits + 5);
        }

        if (k * k >= 1 || n >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "EllipticPi beyond a half period requires n < 1 and |k| < 1.");
        }

        var q = 1 - k * k;
        var complete = CarlsonRf(Rational.Zero, q, Rational.One, w) + n * CarlsonRj(Rational.Zero, q, Rational.One, 1 - n, w) / 3;
        return RationalMath.Round(2 * new Rational(m) * complete + inc, digits + 5);
    }

    // Carlson's R_C(x, y) for x >= 0, y > 0 by duplication
    private static Rational CarlsonRc(Rational x, Rational y, int work)
    {
        var tol = Epsilon(work / 6 + 3);
        for (int i = 0; i < 400; i++)
        {
            var l = 2 * RationalMath.Sqrt(x, work + 5) * RationalMath.Sqrt(y, work + 5) + y;
            x = RationalMath.Round((x + l) / 4, work + 5); y = RationalMath.Round((y + l) / 4, work + 5);
            var a = (x + 2 * y) / 3;
            var sv = (y - a) / a;
            if (Rational.Abs(sv) < tol)
            {
                var series = 1 + sv * sv * (new Rational(3, 10) + sv * (new Rational(1, 7) + sv * (new Rational(3, 8) + sv * new Rational(9, 22))));
                return RationalMath.Round(series / RationalMath.Sqrt(a, work + 5), work + 5);
            }
        }
        throw new InvalidOperationException("R_C did not converge.");
    }

    // Carlson's R_J(x, y, z, p) for x, y, z >= 0 (at most one zero) and p > 0
    private static Rational CarlsonRj(Rational x, Rational y, Rational z, Rational p, int work)
    {
        var tol = Epsilon(work / 6 + 3);
        Rational sum = Rational.Zero, fac = Rational.One;
        for (int i = 0; i < 400; i++)
        {
            var sx = RationalMath.Sqrt(x, work + 5); var sy = RationalMath.Sqrt(y, work + 5); var sz = RationalMath.Sqrt(z, work + 5);
            var l = sx * (sy + sz) + sy * sz;
            var t = p * (sx + sy + sz) + sx * sy * sz;
            var alpha = t * t;
            var u = p + l;
            var beta = p * u * u;
            sum += fac * CarlsonRc(alpha, beta, work);
            fac /= 4;
            x = RationalMath.Round((x + l) / 4, work + 5); y = RationalMath.Round((y + l) / 4, work + 5);
            z = RationalMath.Round((z + l) / 4, work + 5); p = RationalMath.Round((p + l) / 4, work + 5);
            var a = (x + y + z + 2 * p) / 5;
            Rational dx = (a - x) / a, dy = (a - y) / a, dz = (a - z) / a, dp = (a - p) / a;
            if (Rational.Abs(Rational.MaxMagnitude(Rational.MaxMagnitude(dx, dy), Rational.MaxMagnitude(dz, dp))) < tol)
            {
                var ea = dx * (dy + dz) + dy * dz;
                var eb = dx * dy * dz;
                var ec = dp * dp;
                var ed = ea - 3 * ec;
                var ee = eb + 2 * dp * (ea - ec);
                Rational c1 = new(3, 14), c2 = new(1, 3), c3 = new(3, 22), c4 = new(3, 26), c5 = c3 * 3 / 4, c6 = c4 * 3 / 2, c7 = c2 / 2, c8 = c3 + c3;
                var tail = 1 + ed * (-c1 + c5 * ed - c6 * ee) + eb * (c7 + dp * (-c8 + dp * c4)) + dp * ea * (c2 - dp * c3) - c2 * dp * ec;
                return RationalMath.Round(3 * sum + fac * tail / (a * RationalMath.Sqrt(a, work + 5)), work + 5);
            }
        }
        throw new InvalidOperationException("R_J did not converge.");
    }

    private static (BigInteger N, Rational Psi) ReduceAmplitude(Rational phi, int work)
    {
        var pi = RationalMath.Pi(work);
        var n = Rational.Round(phi / pi).Numerator;
        return (n, phi - new Rational(n) * pi);
    }

    // Carlson's symmetric integral R_F(x, y, z) by duplication; the remaining error after the fifth-order series is below ε⁶
    private static Rational CarlsonRf(Rational x, Rational y, Rational z, int work)
    {
        var tol = Epsilon(work / 6 + 3);
        for (int i = 0; i < 400; i++)
        {
            var sx = RationalMath.Sqrt(x, work + 5); var sy = RationalMath.Sqrt(y, work + 5); var sz = RationalMath.Sqrt(z, work + 5);
            var l = sx * (sy + sz) + sy * sz;
            x = RationalMath.Round((x + l) / 4, work + 5); y = RationalMath.Round((y + l) / 4, work + 5); z = RationalMath.Round((z + l) / 4, work + 5);
            var a = (x + y + z) / 3;
            Rational dx = (a - x) / a, dy = (a - y) / a, dz = (a - z) / a;
            if (Rational.Abs(Rational.MaxMagnitude(dx, Rational.MaxMagnitude(dy, dz))) < tol)
            {
                var e2 = dx * dy - dz * dz;
                var e3 = dx * dy * dz;
                var series = 1 + (e2 / 24 - new Rational(1, 10) - new Rational(3, 44) * e3) * e3 + e2 / 14;
                return RationalMath.Round(series / RationalMath.Sqrt(a, work + 5), work + 5);
            }
        }
        throw new InvalidOperationException("R_F did not converge.");
    }

    // Carlson's R_D(x, y, z)
    private static Rational CarlsonRd(Rational x, Rational y, Rational z, int work)
    {
        var tol = Epsilon(work / 6 + 3);
        Rational sum = Rational.Zero, fac = Rational.One;
        for (int i = 0; i < 400; i++)
        {
            var sx = RationalMath.Sqrt(x, work + 5); var sy = RationalMath.Sqrt(y, work + 5); var sz = RationalMath.Sqrt(z, work + 5);
            var l = sx * (sy + sz) + sy * sz;
            sum += fac / (sz * (z + l));
            fac /= 4;
            x = RationalMath.Round((x + l) / 4, work + 5); y = RationalMath.Round((y + l) / 4, work + 5); z = RationalMath.Round((z + l) / 4, work + 5);
            var a = (x + y + 3 * z) / 5;
            Rational dx = (a - x) / a, dy = (a - y) / a, dz = (a - z) / a;
            if (Rational.Abs(Rational.MaxMagnitude(dx, Rational.MaxMagnitude(dy, dz))) < tol)
            {
                var ea = dx * dy; var eb = dz * dz; var ec = ea - eb; var ed = ea - 6 * eb; var ee = ed + ec + ec;
                Rational c1 = new(3, 14), c2 = new(1, 6), c3 = new(9, 22), c4 = new(3, 26), c5 = c3 / 4, c6 = c4 * 3 / 2;
                var tail = 1 + ed * (-c1 + c5 * ed - c6 * dz * ee) + dz * (c2 * ee + dz * (-c3 * ec + dz * c4 * ea));
                return RationalMath.Round(3 * sum + fac * tail / (a * RationalMath.Sqrt(a, work + 5)), work + 5);
            }
        }
        throw new InvalidOperationException("R_D did not converge.");
    }

    // AGM(1, √(1-k²)) and Σ 2^{n-1} c_n²
    private static (Rational A, Rational SumC) Agm(Rational k, int work)
    {
        var eps = Epsilon(work + 3);
        Rational a = Rational.One, b = RationalMath.Sqrt(1 - k * k, work + 5), c = k;
        Rational sum = c * c / 2, pow = Rational.One;   // 2^{n-1} for n = 1 is 1
        for (int i = 0; i < 200; i++)
        {
            var an = (a + b) / 2;
            var bn = RationalMath.Sqrt(RationalMath.Round(a * b, work + 10), work + 5);
            c = (a - b) / 2;
            sum += pow * c * c;
            pow *= 2;
            a = RationalMath.Round(an, work + 5);
            b = bn;
            if (Rational.Abs(c) < eps && Rational.Abs(a - b) < eps)
            {
                break;
            }
        }
        return (a, RationalMath.Round(sum, work + 5));
    }

    #endregion

    #region Zeta function

    /// <summary>
    /// Riemann zeta function $\zeta(s)$ for real $s \ne 1$. Exact for $s = 0, -1, -2, \dots$
    /// ($\zeta(-n) = (-1)^{n}B_{n+1}/(n+1)$); for $s \gt 0$ Borwein's accelerated alternating series of
    /// $\eta(s) = (1 - 2^{1-s})\,\zeta(s)$; for $s \lt 0$ the functional equation
    /// $\zeta(s) = 2^{s}\pi^{s-1}\sin\frac{\pi s}{2}\,\Gamma(1-s)\,\zeta(1-s)$.
    /// </summary>
    public static Rational Zeta(Rational s, int digits = RationalMath.DefaultDigits)
    {
        if (s.IsOne)
        {
            throw new ArgumentException("The zeta function has a pole at s = 1.", nameof(s));
        }

        if (s.IsInteger && s <= 0)
        {
            int m = (int)(-s.Numerator);
            if (m == 0)
            {
                return new Rational(-1, 2);
            }

            return (m % 2 == 0 ? 1 : -1) * Bernoulli(m + 1) / (m + 1);
        }
        if (s.IsNegative)
        {
            int work = digits + 10 + (int)Math.Ceiling(Math.Abs(s.ToDouble()) * 1.5);
            var pi = RationalMath.Pi(work);
            var oneMinus = 1 - s;
            var r = RationalMath.Pow(2, s, work) * RationalMath.Pow(pi, s - 1, work) * RationalMath.Sin(pi * s / 2, work)
                    * Gamma(oneMinus, work) * Zeta(oneMinus, work);
            return RationalMath.Round(r, digits + 5);
        }
        return ZetaBorwein(s, digits);
    }

    private static Rational ZetaBorwein(Rational s, int digits)
    {
        // 1 - 2^{1-s} is about (s - 1) ln 2 near s = 1: add guard digits for the exact distance to the pole
        int pole = Math.Max(0, (int)Math.Ceiling(-Log10Abs(s - 1)));
        int work = digits + 11 + pole;
        int n = (int)Math.Ceiling(work / 0.76555) + 2;      // error ≈ 3 / (3 + √8)^n
        // d_k = n Σ_{i=0}^{k} (n+i-1)! 4^i / ((n-i)! (2i)!)
        var d = new BigInteger[n + 1];
        BigInteger acc = BigInteger.Zero;
        for (int i = 0; i <= n; i++)
        {
            acc += n * Factorial(n + i - 1) * BigInteger.Pow(4, i) / (Factorial(n - i) * Factorial(2 * i));
            d[i] = acc;
        }
        Rational sum = Rational.Zero;
        for (int k = 0; k < n; k++)
        {
            var power = s.IsInteger ? Rational.Pow(k + 1, (int)s.Numerator) : RationalMath.Pow(k + 1, s, work + 10);
            var t = new Rational(d[k] - d[n]) / power;
            sum += k % 2 == 0 ? t : -t;
            sum = RationalMath.Round(sum, work + 10);
        }
        var eta = -sum / new Rational(d[n]);
        var factor = 1 - (s.IsInteger ? Rational.Pow(2, 1 - (int)s.Numerator) : RationalMath.Pow(2, 1 - s, work + pole + 10));   // the quotient is large: relative accuracy
        return RationalMath.Round(eta / factor, digits + 5);
    }

    #endregion

    private static Rational Epsilon(int digits) => new(BigInteger.One, BigInteger.Pow(10, Math.Max(1, digits)));
}
