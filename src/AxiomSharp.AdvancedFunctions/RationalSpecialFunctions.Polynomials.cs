#nullable enable

using System.Numerics;

namespace AxiomSharp.AdvancedFunctions;

public static partial class RationalSpecialFunctions
{
    /// <summary>Binomial coefficient $\binom{n}{k}$ (exact); $0$ for $k \lt 0$ or $k \gt n$.</summary>
    public static BigInteger Binomial(int n, int k)
    {
        if (k < 0 || k > n)
        {
            return BigInteger.Zero;
        }

        k = Math.Min(k, n - k);
        var b = BigInteger.One;
        for (int i = 0; i < k; i++)
        {
            b = b * (n - i) / (i + 1);
        }

        return b;
    }

    /// <summary>Pochhammer symbol $(a)_n = a(a+1)\cdots(a+n-1)$ (exact).</summary>
    public static Rational Pochhammer(Rational a, int n)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        var p = Rational.One;
        for (int k = 0; k < n; k++)
        {
            p *= a + k;
        }

        return p;
    }

    /// <summary>Legendre polynomial $P_n(x)$ (exact).</summary>
    public static Rational LegendreP(int n, Rational x) =>
        Recurrence(n, x, (k, p1, p0) => ((2 * k - 1) * x * p1 - (k - 1) * p0) / k);

    /// <summary>Physicists' Hermite polynomial $H_n(x)$ (exact).</summary>
    public static Rational HermiteH(int n, Rational x) =>
        Recurrence(n, 2 * x, (k, h1, h0) => 2 * x * h1 - 2 * (k - 1) * h0);

    /// <summary>Laguerre polynomial $L_n(x)$ (exact).</summary>
    public static Rational LaguerreL(int n, Rational x) =>
        Recurrence(n, 1 - x, (k, l1, l0) => ((2 * k - 1 - x) * l1 - (k - 1) * l0) / k);

    /// <summary>Chebyshev polynomial of the first kind $T_n(x)$ (exact).</summary>
    public static Rational ChebyshevT(int n, Rational x) => Recurrence(n, x, (_, t1, t0) => 2 * x * t1 - t0);

    /// <summary>Chebyshev polynomial of the second kind $U_n(x)$ (exact).</summary>
    public static Rational ChebyshevU(int n, Rational x) => Recurrence(n, 2 * x, (_, u1, u0) => 2 * x * u1 - u0);

    /// <summary>
    /// Associated Legendre function $P_n^m(x) = (-1)^{m}(1-x^{2})^{m/2}\dfrac{d^{m}}{dx^{m}}P_n(x)$ for $|x| \le 1$; exact when
    /// $m$ is even, otherwise to <paramref name="digits"/> decimal places.
    /// </summary>
    public static Rational AssociatedLegendreP(int n, int m, Rational x, int digits = RationalMath.DefaultDigits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        if (Math.Abs(m) > n)
        {
            return Rational.Zero;
        }

        if (m < 0)
        {
            // P_n^{-m} = (-1)^m (n-m)!/(n+m)! P_n^m
            int k = -m;
            var factor = new Rational(Factorial(n - k), Factorial(n + k));
            return (k % 2 == 0 ? factor : -factor) * AssociatedLegendreP(n, k, x, digits + 5);
        }

        // m-th derivative of P_n(x) = 2^-n sum_j (-1)^j C(n,j) C(2n-2j,n) x^(n-2j)
        var sum = Rational.Zero;
        for (int j = 0; n - 2 * j >= m; j++)
        {
            int e = n - 2 * j;
            var falling = Factorial(e) / Factorial(e - m);
            var term = new Rational(Binomial(n, j) * Binomial(2 * n - 2 * j, n) * falling, BigInteger.Pow(2, n)) * Rational.Pow(x, e - m);
            sum += j % 2 == 0 ? term : -term;
        }

        var square = 1 - x * x;
        if (square < Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "|x| <= 1 is required.");
        }

        var value = Rational.Pow(square, m / 2) * sum;
        if (m % 2 == 1)
        {
            value = square.IsZero ? Rational.Zero : -RationalMath.Round(value * RationalMath.Sqrt(square, digits + 10), digits);
        }

        return value;
    }

    /// <summary>
    /// The inverse error function for $|x| \lt 1$ to <paramref name="digits"/> decimal places (Newton's iteration on
    /// <see cref="Erf(Rational, int)"/>).
    /// </summary>
    public static Rational InverseErf(Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (Rational.Abs(x) >= Rational.One)
        {
            throw new ArgumentException("The inverse error function needs |x| < 1.", nameof(x));
        }

        if (x.IsZero)
        {
            return Rational.Zero;
        }

        int work = digits + 15;
        double start = SpecialFunctions.InverseErrorFunction(Math.Clamp(x.ToDouble(), -1 + 1e-15, 1 - 1e-15));
        var y = Rational.FromDouble(start, 0);
        var half = RationalMath.Sqrt(RationalMath.Pi(work), work) / 2;
        var tolerance = Rational.Pow(new Rational(1, 10), digits + 2);
        for (int i = 0; i < 100; i++)
        {
            var step = (Erf(y, work) - x) * half * RationalMath.Exp(y * y, work);
            y = RationalMath.Round(y - step, work);
            if (Rational.Abs(step) < tolerance)
            {
                return RationalMath.Round(y, digits);
            }
        }

        throw new ArithmeticException("Newton's iteration for the inverse error function does not converge.");
    }

    /// <summary>
    /// Regularised incomplete beta function $I_x(a,b) = \dfrac{x^{a}(1-x)^{b}}{a\,B(a,b)}\,{}_2F_1(a+b, 1; a+1; x)$ for
    /// $0 \le x \le 1$ and $a, b \gt 0$, to about <paramref name="digits"/> decimal places.
    /// </summary>
    public static Rational IncompleteBeta(Rational x, Rational a, Rational b, int digits = RationalMath.DefaultDigits)
    {
        if (x < Rational.Zero || x > Rational.One || a <= Rational.Zero || b <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "0 <= x <= 1 and a, b > 0 are required.");
        }

        if (x.IsZero || x.IsOne)
        {
            return x;
        }

        // the series converges faster below the mean
        if (x > (a + 1) / (a + b + 2))
        {
            return 1 - IncompleteBeta(1 - x, b, a, digits);
        }

        int work = digits + 15;
        var sum = Rational.One;
        var term = Rational.One;
        var tolerance = Rational.Pow(new Rational(1, 10), work);
        for (int k = 0; k < 100_000; k++)
        {
            term = RationalMath.Round(term * (a + b + k) * x / (a + 1 + k), work + 10);
            sum += term;
            if (Rational.Abs(term) < tolerance)
            {
                break;
            }
        }

        var factor = RationalMath.Exp(a * RationalMath.Ln(x, work) + b * RationalMath.Ln(1 - x, work), work);
        return RationalMath.Round(factor * sum / (a * Beta(a, b, work)), digits);
    }

    /// <summary>
    /// The Jacobi elliptic functions $(\operatorname{sn}, \operatorname{cn}, \operatorname{dn})(u,k)$, $0 \le |k| \le 1$, to about
    /// <paramref name="digits"/> decimal places (descending Landen transformation).
    /// </summary>
    public static (Rational Sn, Rational Cn, Rational Dn) Jacobi(Rational u, Rational k, int digits = RationalMath.DefaultDigits)
    {
        k = Rational.Abs(k);
        if (k > Rational.One)
        {
            throw new ArgumentException("Modulus k must satisfy |k| <= 1.", nameof(k));
        }

        int work = digits + 15;
        Rational R(Rational v) => RationalMath.Round(v, work);
        if (k.IsZero)
        {
            return (RationalMath.Sin(u, digits), RationalMath.Cos(u, digits), Rational.One);
        }

        if (k.IsOne)
        {
            var e = RationalMath.Exp(u, work);
            var sech = 2 / (e + 1 / e);
            return (RationalMath.Round((e - 1 / e) / (e + 1 / e), digits), RationalMath.Round(sech, digits), RationalMath.Round(sech, digits));
        }

        var a = new List<Rational> { Rational.One };
        var c = new List<Rational> { k };
        var b = RationalMath.Sqrt(1 - k * k, work);
        var tolerance = Rational.Pow(new Rational(1, 10), digits + 5);
        while (Rational.Abs(c[^1]) > tolerance && c.Count < 40)
        {
            var last = a[^1];
            a.Add(R((last + b) / 2));
            c.Add(R((last - b) / 2));
            b = RationalMath.Sqrt(last * b, work);
        }

        int n = c.Count - 1;
        var phi = R((BigInteger.One << n) * a[n] * u);
        for (int i = n; i >= 1; i--)
        {
            phi = R((phi + RationalMath.Asin(R(c[i] / a[i] * RationalMath.Sin(phi, work)), work)) / 2);
        }

        var sn = RationalMath.Sin(phi, work);
        var cn = RationalMath.Cos(phi, work);
        var dn = RationalMath.Sqrt(1 - k * k * sn * sn, work);
        return (RationalMath.Round(sn, digits), RationalMath.Round(cn, digits), RationalMath.Round(dn, digits));
    }

    /// <summary>$\operatorname{sn}(u,k)$ to about <paramref name="digits"/> decimal places.</summary>
    public static Rational JacobiSN(Rational u, Rational k, int digits = RationalMath.DefaultDigits) => Jacobi(u, k, digits).Sn;

    /// <summary>$\operatorname{cn}(u,k)$ to about <paramref name="digits"/> decimal places.</summary>
    public static Rational JacobiCN(Rational u, Rational k, int digits = RationalMath.DefaultDigits) => Jacobi(u, k, digits).Cn;

    /// <summary>$\operatorname{dn}(u,k)$ to about <paramref name="digits"/> decimal places.</summary>
    public static Rational JacobiDN(Rational u, Rational k, int digits = RationalMath.DefaultDigits) => Jacobi(u, k, digits).Dn;

    /// <summary>Same as <see cref="Erf(Rational, int)"/>.</summary>
    public static Rational ErrorFunction(Rational x, int digits = RationalMath.DefaultDigits) => Erf(x, digits);

    /// <summary>Same as <see cref="Erfc(Rational, int)"/>.</summary>
    public static Rational ComplementaryErrorFunction(Rational x, int digits = RationalMath.DefaultDigits) => Erfc(x, digits);

    /// <summary>Same as <see cref="InverseErf(Rational, int)"/>.</summary>
    public static Rational InverseErrorFunction(Rational x, int digits = RationalMath.DefaultDigits) => InverseErf(x, digits);

    /// <summary>$\ln\Gamma(x)$, $x \gt 0$; same as <see cref="LnGamma(Rational, int)"/>.</summary>
    public static Rational LogGamma(Rational x, int digits = RationalMath.DefaultDigits) => LnGamma(x, digits);

    /// <summary>$\zeta(s)$; same as <see cref="Zeta(Rational, int)"/>.</summary>
    public static Rational RiemannZeta(Rational s, int digits = RationalMath.DefaultDigits) => Zeta(s, digits);

    // p_0 = 1, p_1 = first, p_k = next(k, p_{k-1}, p_{k-2})
    private static Rational Recurrence(int n, Rational first, Func<int, Rational, Rational, Rational> next)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        var (p0, p1) = (Rational.One, first);
        for (int k = 2; k <= n; k++)
        {
            (p0, p1) = (p1, next(k, p1, p0));
        }

        return n == 0 ? Rational.One : p1;
    }
}
