using BigInteger = System.Numerics.BigInteger;

namespace AxiomSharp.Calculus;

/// <summary>
/// Exact values of classical definite integrals that lead to special functions.
/// </summary>
/// <remarks>
/// <para>Gamma and beta function: $\Gamma(s) = \int_0^\infty x^{s-1}e^{-x}\,dx$ ($s \gt 0$), $\Gamma(s+1) = s\,\Gamma(s)$, so
/// $\Gamma(n) = (n-1)!$ and $\Gamma(n + \tfrac12) = \frac{(2n)!}{4^n n!}\sqrt\pi$;
/// $B(a, b) = \int_0^1 x^{a-1}(1-x)^{b-1}\,dx = \frac{\Gamma(a)\Gamma(b)}{\Gamma(a+b)}$.</para>
/// <para>Gaussian moments (substitute $t = ax^2$): $\int_0^\infty x^{n}e^{-ax^2}\,dx = \frac{\Gamma(\frac{n+1}{2})}{2a^{(n+1)/2}}$;
/// Laplace-type moments $\int_0^\infty x^n e^{-ax}\,dx = \frac{n!}{a^{n+1}}$.</para>
/// <para>Wallis: $\int_0^{\pi/2}\sin^m x\,dx = \frac{m-1}{m}\int_0^{\pi/2}\sin^{m-2}x\,dx$, i.e. $\frac{(m-1)!!}{m!!}\cdot\frac\pi2$ for
/// even and $\frac{(m-1)!!}{m!!}$ for odd $m$ (equal to $\frac12 B(\frac{m+1}{2}, \frac12)$).</para>
/// <para>Dirichlet and Fresnel: $\int_0^\infty \frac{\sin ax}{x}\,dx = \frac\pi2\operatorname{sgn}a$,
/// $\int_0^\infty \sin x^2\,dx = \int_0^\infty \cos x^2\,dx = \sqrt{\frac{\pi}{8}}$.</para>
/// <para>Bessel functions: from $(x^n J_n)' = x^n J_{n-1}$ and $(x^{-n}J_n)' = -x^{-n}J_{n+1}$,
/// $\int x^n J_{n-1}(x)\,dx = x^n J_n(x) + C$ and $\int x^{-n} J_{n+1}(x)\,dx = -x^{-n}J_n(x) + C$.</para>
/// </remarks>
public static partial class SpecialFunctionIntegrals
{
    private static Expression K(Rational r) => Expression.Constant(r);

    private static BigInteger BigFactorial(int n)
    {
        BigInteger f = BigInteger.One;
        for (int k = 2; k <= n; k++)
        {
            f *= k;
        }

        return f;
    }

    /// <summary>$\Gamma(s)$ in closed form for positive integers and half-integers, otherwise the symbolic <c>gamma(s)</c>.</summary>
    public static Expression Gamma(Rational s)
    {
        if (s.IsInteger && s.IsPositive)
        {
            return K(new Rational(BigFactorial((int)s.Numerator - 1)));
        }

        if (s.Denominator == 2 && s.IsPositive)
        {
            int n = (int)((s.Numerator - 1) / 2);   // s = n + 1/2
            var c = new Rational(BigFactorial(2 * n), BigInteger.Pow(4, n) * BigFactorial(n));
            return (K(c) * Expression.Sqrt(Expression.Pi)).Tidy();
        }
        return Expression.Function("gamma", K(s));
    }

    /// <summary>$\int_0^\infty x^{s-1}e^{-x}\,dx = \Gamma(s)$ for $s \gt 0$.</summary>
    public static Expression GammaIntegral(Rational s)
    {
        if (!s.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(s), "The integral converges only for s > 0.");
        }

        var r = Gamma(s);
        Steps.AddFormula("Gamma integral", $"\\int_0^\\infty x^{{{LatexFormatter.Format(s - 1)}}} e^{{-x}}\\,dx = \\Gamma({LatexFormatter.Format(s)}) = {r.ToLatex()}", "gamma function");
        return r;
    }

    /// <summary>$\int_0^1 x^{a-1}(1-x)^{b-1}\,dx = B(a, b) = \frac{\Gamma(a)\Gamma(b)}{\Gamma(a+b)}$ for $a, b \gt 0$.</summary>
    public static Expression BetaIntegral(Rational a, Rational b)
    {
        if (!a.IsPositive || !b.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(a), "The integral converges only for a, b > 0.");
        }

        var r = PolynomialSystems.Normal(Gamma(a) * Gamma(b) / Gamma(a + b));
        Steps.AddFormula("Beta integral", $"B({LatexFormatter.Format(a)}, {LatexFormatter.Format(b)}) = \\frac{{\\Gamma(a)\\Gamma(b)}}{{\\Gamma(a+b)}} = {r.ToLatex()}", "beta function");
        return r;
    }

    /// <summary>$\int_0^\infty x^{n}e^{-ax^2}\,dx = \frac{\Gamma(\frac{n+1}{2})}{2a^{(n+1)/2}}$ for $n \ge 0$, $a \gt 0$.</summary>
    public static Expression GaussianMoment(int n, Rational a)
    {
        if (n < 0 || !a.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        var s = new Rational(n + 1, 2);
        var r = PolynomialSystems.Normal(Gamma(s) / (2 * Expression.Pow(K(a), K(s))));
        Steps.AddFormula("Gaussian moment (t = a x^2)", $"\\int_0^\\infty x^{{{n}}} e^{{-{LatexFormatter.Format(a)} x^2}}\\,dx = {r.ToLatex()}", "gamma function");
        return r;
    }

    /// <summary>$\int_0^\infty x^{n}e^{-ax}\,dx = \frac{n!}{a^{n+1}}$ for $n \ge 0$, $a \gt 0$.</summary>
    public static Expression ExponentialMoment(int n, Rational a)
    {
        if (n < 0 || !a.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        return K(new Rational(BigFactorial(n)) / Rational.Pow(a, n + 1));
    }

    /// <summary>$\int_0^{\pi/2}\sin^m x\,dx = \int_0^{\pi/2}\cos^m x\,dx$ (Wallis).</summary>
    public static Expression WallisIntegral(int m)
    {
        if (m < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(m));
        }

        var c = Rational.One;
        for (int k = m; k >= 2; k -= 2)
        {
            c *= new Rational(k - 1, k);
        }

        return m % 2 == 0 ? (K(c / 2) * Expression.Pi).Tidy() : K(c);
    }

    /// <summary>$\int_0^\infty \frac{\sin ax}{x}\,dx = \frac\pi2\operatorname{sgn}a$ (Dirichlet integral, conditionally convergent).</summary>
    public static Expression DirichletIntegral(Rational a) => a.IsZero ? K(Rational.Zero) : (K(new Rational(a.Numerator.Sign, 2)) * Expression.Pi).Tidy();

    /// <summary>$\int_0^\infty \sin x^2\,dx = \int_0^\infty \cos x^2\,dx = \sqrt{\pi/8}$ (complete Fresnel integrals).</summary>
    public static Expression FresnelComplete() => Expression.Sqrt(Expression.Pi / 8);

    /// <summary>$\int x^n J_{n-1}(x)\,dx = x^n J_n(x)$ ($n \ge 1$); $J_n$ is the registered function <c>besselj{n}</c> ($n \le 20$).</summary>
    public static Expression BesselRaisingIntegral(int n, Expression x)
    {
        if (n < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        return Expression.Pow(x, K(n)) * Expression.Function($"besselj{n}", x);
    }

    /// <summary>$\int x^{-n} J_{n+1}(x)\,dx = -x^{-n}J_n(x)$ ($n \ge 0$).</summary>
    public static Expression BesselLoweringIntegral(int n, Expression x)
    {
        if (n < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        return -(Expression.Function($"besselj{n}", x) / Expression.Pow(x, K(n)));
    }
}
