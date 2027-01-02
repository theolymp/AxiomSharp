using System.Numerics;

namespace AxiomSharp.Statistics;

/// <summary>
/// Special functions needed by the probability distributions: Gamma, Beta, error function and the
/// regularised incomplete Gamma and Beta functions.
/// </summary>
/// <remarks>
/// <para>
/// All functions return <see cref="Rational"/> values that are accurate to <c>digits</c> decimal digits
/// (absolute error $\lt 10^{-\text{digits}}$; the Beta function and the regularised incomplete functions count the digits
/// relative to the size of values below about $10^{-5}$, so that far tails are not 0; values below $10^{-2000}$ are 0) and exact whenever the result is a rational number
/// (e.g. $\Gamma(5)=24$, $\operatorname{erf}(0)=0$, $I_x(1,1)=x$).
/// </para>
/// <para>
/// Algorithms: $\ln\Gamma$ by the Stirling series after shifting the argument upwards with the recurrence
/// $\Gamma(z+1)=z\,\Gamma(z)$; $\Gamma(n)=(n-1)!$ and $\Gamma(n+\tfrac12)=\frac{(2n)!}{4^n n!}\sqrt\pi$ exactly;
/// the regularised incomplete Gamma function $P(a,x)$ by its power series for $x \lt a+1$ and by the
/// Legendre continued fraction for $Q(a,x)=1-P(a,x)$ otherwise; the regularised incomplete Beta function
/// $I_x(a,b)$ by its continued fraction (modified Lentz algorithm) with the symmetry
/// $I_x(a,b)=1-I_{1-x}(b,a)$; $\operatorname{erf}(x)=\operatorname{sgn}(x)\,P(\tfrac12,x^2)$.
/// </para>
/// </remarks>
public static class SpecialFunctions
{
    private const int MaxIterations = 200_000;

    private static Rational R(Rational x, int digits) => RationalMath.Round(x, digits);

    // e^x below 10^-2000 is returned as 0
    private const int TailLimit = 2000;

    // e^log with `digits` places, counted relative to the size below about 1e-5 (a plain rounding would give 0 far out)
    internal static Rational ExpRelative(Rational log, int digits)
    {
        if (log < -TailLimit * new Rational(2303, 1000))
        {
            return Rational.Zero;
        }

        int extra = log.IsNegative ? (int)Rational.Floor(-log * new Rational(4343, 10000)).Numerator + 1 : 0;
        return RationalMath.RoundRelative(RationalMath.Exp(log, digits + 4 + extra), digits);
    }

    private static Rational Eps(int digits) => new(BigInteger.One, BigInteger.Pow(10, digits));

    // the decimal places before the first significant digit of r (0 for |r| >= 1), at most the tail limit plus 100
    internal static int LeadingZeros(Rational r)
    {
        if (r.IsZero)
        {
            return TailLimit + 100;
        }

        long bits = r.Denominator.GetBitLength() - BigInteger.Abs(r.Numerator).GetBitLength();
        return bits < 0 ? 0 : (int)Math.Min(TailLimit + 100, bits * 30103 / 100000 + 1);
    }

    #region Bernoulli numbers

    private static readonly List<Rational> BernoulliCache = [Rational.One];
    private static readonly object BernoulliLock = new();

    // BernoulliCache[k] = B_{2k} through the recurrence sum_{j=0}^{m} C(m+1, j) B_j = 0.
    internal static Rational Bernoulli2k(int k)
    {
        lock (BernoulliLock)
        {
            while (BernoulliCache.Count <= k)
            {
                int m = 2 * BernoulliCache.Count;          // compute B_m for even m
                // B_1 = -1/2, B_odd = 0 for odd > 1.
                var sum = Rational.Zero;
                BigInteger binom = 1;                       // C(m+1, 0)
                for (int j = 0; j < m; j++)
                {
                    Rational bj = j == 0 ? Rational.One
                        : j == 1 ? new Rational(-1, 2)
                        : (j % 2 == 1 ? Rational.Zero : BernoulliCache[j / 2]);
                    sum += new Rational(binom) * bj;
                    binom = binom * (m + 1 - j) / (j + 1);
                }
                BernoulliCache.Add(-sum / new Rational(m + 1));
            }
            return BernoulliCache[k];
        }
    }

    #endregion

    #region Gamma function

    /// <summary>
    /// Natural logarithm of the Gamma function $\ln\Gamma(x)$ for $x \gt 0$.
    /// </summary>
    public static Rational LnGamma(Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (x <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "LnGamma requires a positive argument.");
        }

        if (x.IsInteger && x <= new Rational(2))
        {
            return Rational.Zero;
        }

        int d = digits + 8;
        // Shift: ln G(x) = ln G(x+m) - ln(x (x+1) ... (x+m-1)), so that z = x+m is large.
        var target = new Rational(digits / 2 + 12);
        var z = x;
        var product = Rational.One;
        while (z < target)
        {
            product = RationalMath.RoundRelative(product * z, d + 4);
            z += Rational.One;
        }

        var lnz = RationalMath.Ln(z, d);
        var sum = R((z - Rational.Half) * lnz - z + Rational.Half * RationalMath.Ln(new Rational(2) * RationalMath.Pi(d), d), d);

        // Stirling series: sum_k B_2k / (2k (2k-1) z^(2k-1)), stop when the terms are negligible.
        var eps = Eps(d);
        var zInv = R(Rational.One / z, d + 4);
        var zInv2 = R(zInv * zInv, d + 4);
        var power = zInv;                                  // z^-(2k-1)
        for (int k = 1; k < 400; k++)
        {
            var term = R(Bernoulli2k(k) * power / new Rational(2 * k * (2 * k - 1)), d + 4);
            if (Rational.Abs(term) < eps)
            {
                break;
            }

            sum += term;
            power = R(power * zInv2, d + 4);
        }

        if (!product.IsOne)
        {
            sum -= RationalMath.Ln(product, d);
        }

        return R(sum, digits);
    }

    /// <summary>
    /// Gamma function $\Gamma(x)$ for $x \gt 0$. Exact for integers ($\Gamma(n)=(n-1)!$) and half-integers
    /// ($\Gamma(n+\frac12)=\frac{(2n)!}{4^n\,n!}\sqrt\pi$, exact multiple of $\sqrt\pi$ evaluated to the requested accuracy).
    /// </summary>
    public static Rational Gamma(Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (x <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "Gamma requires a positive argument.");
        }

        if (x.IsInteger && x < new Rational(400))
        {
            BigInteger f = 1;
            for (int i = 2; i < (int)x.Numerator; i++)
            {
                f *= i;
            }

            return new Rational(f);
        }

        if (x.Denominator == 2 && x < new Rational(400))
        {
            // Gamma(1/2) = sqrt(pi); Gamma(n + 1/2) = prod_{j=1}^{n} (j - 1/2) * sqrt(pi)
            int n = (int)(x.Numerator / 2);                 // x = n + 1/2
            var factor = Rational.One;
            for (int j = 1; j <= n; j++)
            {
                factor *= new Rational(2 * j - 1, 2);
            }

            return R(factor * StatSteps.Sqrt(RationalMath.Pi(digits + 6), digits + 6), digits);
        }

        double approx = LnGammaDouble(x.ToDouble());
        int extra = approx > 0 ? (int)(approx / Math.Log(10)) + 2 : 2;
        return R(RationalMath.Exp(LnGamma(x, digits + extra), digits + extra), digits);
    }

    private static double LnGammaDouble(double x)
    {
        if (x < 0.5)
        {
            return Math.Log(Math.PI / Math.Sin(Math.PI * x)) - LnGammaDouble(1 - x);
        }

        x -= 1;
        double a = 0.99999999999980993;
        double[] c = [676.5203681218851, -1259.1392167224028, 771.32342877765313, -176.61502916214059,
            12.507343278686905, -0.13857109526572012, 9.9843695780195716e-6, 1.5056327351493116e-7];
        double t = x + 7.5;
        for (int i = 0; i < c.Length; i++)
        {
            a += c[i] / (x + i + 1);
        }

        return 0.5 * Math.Log(2 * Math.PI) + (x + 0.5) * Math.Log(t) - t + Math.Log(a);
    }

    /// <summary>Beta function $B(a,b)=\frac{\Gamma(a)\Gamma(b)}{\Gamma(a+b)}$ for $a,b \gt 0$.</summary>
    public static Rational Beta(Rational a, Rational b, int digits = RationalMath.DefaultDigits)
    {
        if (a <= Rational.Zero || b <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(a), "Beta requires positive arguments.");
        }

        int d = digits + 6;
        // When all three Gamma values are exact multiples of sqrt(pi), the pi factors cancel or combine exactly;
        // the generic product is accurate enough and simple.
        return RationalMath.RoundRelative(Gamma(a, d) * Gamma(b, d) / Gamma(a + b, d), digits);
    }

    #endregion

    #region Incomplete gamma, error function

    /// <summary>
    /// Regularised lower incomplete Gamma function $P(a,x)=\frac{1}{\Gamma(a)}\int_0^x t^{a-1}e^{-t}\,dt$.
    /// </summary>
    public static Rational RegularizedGammaP(Rational a, Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (a <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(a));
        }

        if (x <= Rational.Zero)
        {
            return Rational.Zero;
        }

        if (x < a + Rational.One)
        {
            return RationalMath.RoundRelative(GammaSeries(a, x, digits), digits);
        }

        return R(Rational.One - GammaContinuedFraction(a, x, digits), digits);
    }

    /// <summary>
    /// Regularised upper incomplete Gamma function $Q(a,x)=1-P(a,x)$ (computed without cancellation for large $x$).
    /// </summary>
    public static Rational RegularizedGammaQ(Rational a, Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (a <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(a));
        }

        if (x <= Rational.Zero)
        {
            return Rational.One;
        }

        if (x < a + Rational.One)
        {
            // for a tiny a the difference 1 - P is about a: as many more places as a has leading zeros
            return RationalMath.RoundRelative(Rational.One - GammaSeries(a, x, digits + LeadingZeros(a)), digits);
        }

        return RationalMath.RoundRelative(GammaContinuedFraction(a, x, digits), digits);
    }

    // ln of the common prefactor x^a e^-x / Gamma(a)
    private static Rational GammaPrefactor(Rational a, Rational x, int d)
    {
        return ExpRelative(a * RationalMath.Ln(x, d + 6) - x - LnGamma(a, d + 6), d + 2);
    }

    private static Rational GammaSeries(Rational a, Rational x, int digits)
    {
        int d = digits + 8;
        var eps = Eps(d);
        var term = R(Rational.One / a, d);
        var sum = term;
        for (int n = 1; n < MaxIterations; n++)
        {
            term = R(term * x / (a + new Rational(n)), d);
            sum += term;
            if (term < eps * sum)
            {
                break;
            }
        }
        return RationalMath.RoundRelative(sum * GammaPrefactor(a, x, d), d);
    }

    // Q(a,x) by the modified Lentz algorithm for the continued fraction
    private static Rational GammaContinuedFraction(Rational a, Rational x, int digits)
    {
        int d = digits + 8;
        var tiny = Eps(d + 30);
        var eps = Eps(d);
        var b = x + Rational.One - a;
        var c = Rational.One / tiny;
        var dd = Rational.One / b;
        var h = dd;
        for (int i = 1; i < MaxIterations; i++)
        {
            var an = -new Rational(i) * (new Rational(i) - a);
            b += new Rational(2);
            dd = R(an * dd + b, d + 4);
            if (dd.IsZero)
            {
                dd = tiny;
            }

            c = R(b + an / c, d + 4);
            if (c.IsZero)
            {
                c = tiny;
            }

            dd = R(Rational.One / dd, d + 4);
            var delta = R(dd * c, d + 4);
            h = R(h * delta, d + 4);
            if (Rational.Abs(delta - Rational.One) < eps)
            {
                break;
            }
        }
        return RationalMath.RoundRelative(h * GammaPrefactor(a, x, d), d);
    }

    /// <summary>
    /// Error function $\operatorname{erf}(x)=\frac{2}{\sqrt\pi}\int_0^x e^{-t^2}\,dt$.
    /// </summary>
    public static Rational Erf(Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (x.IsZero)
        {
            return Rational.Zero;
        }

        var p = RegularizedGammaP(Rational.Half, x * x, digits);
        return x.IsNegative ? -p : p;
    }

    /// <summary>Complementary error function $\operatorname{erfc}(x)=1-\operatorname{erf}(x)$ (accurate in the tails).</summary>
    public static Rational Erfc(Rational x, int digits = RationalMath.DefaultDigits)
    {
        if (x.IsZero)
        {
            return Rational.One;
        }

        return x.IsNegative
            ? R(Rational.One + RegularizedGammaP(Rational.Half, x * x, digits), digits)
            : RegularizedGammaQ(Rational.Half, x * x, digits);
    }

    #endregion

    #region Incomplete beta

    /// <summary>
    /// Regularised incomplete Beta function $I_x(a,b)=\frac{1}{B(a,b)}\int_0^x t^{a-1}(1-t)^{b-1}\,dt$ for $0\le x\le1$.
    /// </summary>
    public static Rational RegularizedBeta(Rational x, Rational a, Rational b, int digits = RationalMath.DefaultDigits)
    {
        if (a <= Rational.Zero || b <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(a), "Shape parameters must be positive.");
        }

        if (x <= Rational.Zero)
        {
            return Rational.Zero;
        }

        if (x >= Rational.One)
        {
            return Rational.One;
        }

        if (a.IsOne && b.IsOne)
        {
            return x;
        }

        if (a.IsOne)
        {
            // for a tiny x the difference 1 - (1-x)^b is about b x: as many more places as x has leading zeros
            int zeros = (int)Math.Min(TailLimit, Math.Max(0, (x.Denominator.GetBitLength() - x.Numerator.GetBitLength()) * 0.30103));
            return RationalMath.RoundRelative(Rational.One - RationalMath.Pow(Rational.One - x, b, digits + zeros + 4), digits);
        }

        // the complement 1 - I_{1-x}(b, a) below is about b for a tiny b: as many more places as b has leading zeros
        bool direct = x < (a + Rational.One) / (a + b + new Rational(2));
        // a and b multiply the errors of the logarithms: as many more places as they have digits
        int d = digits + 8 + (direct ? 0 : LeadingZeros(b)) + LeadingZeros(Rational.One / (a + b));
        var q = Rational.One - x;
        var logFront = LnGamma(a + b, d + 4) - LnGamma(a, d + 4) - LnGamma(b, d + 4)
                       + a * RationalMath.Ln(x, d + 4) + b * RationalMath.Ln(q, d + 4);
        var front = ExpRelative(logFront, d + 2);

        if (direct)
        {
            return RationalMath.RoundRelative(front * BetaContinuedFraction(x, a, b, d) / a, digits);
        }

        return RationalMath.RoundRelative(Rational.One - front * BetaContinuedFraction(q, b, a, d) / b, digits);
    }

    private static Rational BetaContinuedFraction(Rational x, Rational a, Rational b, int d)
    {
        var tiny = Eps(d + 30);
        var eps = Eps(d);
        var qab = a + b;
        var qap = a + Rational.One;
        var qam = a - Rational.One;
        var c = Rational.One;
        var dd = Rational.One - qab * x / qap;
        if (Rational.Abs(dd) < tiny)
        {
            dd = tiny;
        }

        dd = Rational.One / dd;
        var h = dd;
        for (int m = 1; m < MaxIterations; m++)
        {
            var mm = new Rational(m);
            var m2 = new Rational(2 * m);
            var aa = mm * (b - mm) * x / ((qam + m2) * (a + m2));
            dd = R(Rational.One + aa * dd, d + 4);
            if (Rational.Abs(dd) < tiny)
            {
                dd = tiny;
            }

            c = R(Rational.One + aa / c, d + 4);
            if (Rational.Abs(c) < tiny)
            {
                c = tiny;
            }

            dd = R(Rational.One / dd, d + 4);
            h = R(h * dd * c, d + 4);

            aa = -(a + mm) * (qab + mm) * x / ((a + m2) * (qap + m2));
            dd = R(Rational.One + aa * dd, d + 4);
            if (Rational.Abs(dd) < tiny)
            {
                dd = tiny;
            }

            c = R(Rational.One + aa / c, d + 4);
            if (Rational.Abs(c) < tiny)
            {
                c = tiny;
            }

            dd = R(Rational.One / dd, d + 4);
            var delta = R(dd * c, d + 4);
            h = R(h * delta, d + 4);
            if (Rational.Abs(delta - Rational.One) < eps)
            {
                break;
            }
        }
        return h;
    }

    #endregion
}
