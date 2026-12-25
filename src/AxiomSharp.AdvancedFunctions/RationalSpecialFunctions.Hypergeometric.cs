#nullable enable

using System.Numerics;

namespace AxiomSharp.AdvancedFunctions;

public static partial class RationalSpecialFunctions
{
    #region Hypergeometric functions

    /// <summary>
    /// Kummer's confluent hypergeometric function ${}_1F_1(a;b;x) = \sum_{n\ge 0}\dfrac{(a)_n}{(b)_n}\dfrac{x^{n}}{n!}$ for real
    /// (rational) $a$, $b$, $x$, with absolute error below $10^{-\text{digits}}$. Exact when $a$ is a non-positive integer
    /// (a polynomial) or $x = 0$.
    /// </summary>
    /// <remarks>
    /// For $x \lt 0$ Kummer's transformation ${}_1F_1(a;b;x) = e^{x}\,{}_1F_1(b-a;b;-x)$ replaces the alternating series, whose
    /// terms would cancel. The series is summed with guard digits for its largest term until the terms decrease by at least
    /// $\frac12$ per step and are below the accuracy.
    /// </remarks>
    /// <exception cref="ArgumentException">$b$ is a non-positive integer and the series does not end before the pole.</exception>
    public static Rational ConfluentHypergeometric1F1(Rational a, Rational b, Rational x, int digits = RationalMath.DefaultDigits)
    {
        bool polynomial = IsNonPositiveInteger(a);
        if (IsNonPositiveInteger(b) && !(polynomial && -a < -b))
        {
            throw new ArgumentException("b must not be a non-positive integer.", nameof(b));
        }

        if (x.IsZero)
        {
            return Rational.One;
        }

        if (polynomial)
        {
            return Polynomial1F1(a, b, x);
        }

        if (x.IsNegative)
        {
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Kummer's transformation", @"{}_1F_1(a;b;x) = e^{x}\,{}_1F_1(b-a;b;-x)", rule: "Kummer transformation");
            }

            var bma = b - a;
            var inner = IsNonPositiveInteger(bma) ? Polynomial1F1(bma, b, -x) : Series1F1(bma, b, -x, digits + 5);
            int magnitude = Math.Max(0, (int)Math.Ceiling(Log10Abs(inner)));
            var e = RationalMath.Exp(x, digits + 8 + magnitude);
            return RationalMath.Round(e * inner, digits + 5);
        }
        return RationalMath.Round(Series1F1(a, b, x, digits + 5), digits + 5);
    }

    /// <summary>
    /// Gauss's hypergeometric function ${}_2F_1(a,b;c;x) = \sum_{n\ge 0}\dfrac{(a)_n(b)_n}{(c)_n}\dfrac{x^{n}}{n!}$ for real
    /// (rational) parameters and $x \le 1$, with absolute error below $10^{-\text{digits}}$. Exact when $a$ or $b$ is a
    /// non-positive integer (a polynomial, for every $x$) or $x = 0$.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>$|x| \le \frac12$: the series (terms decrease at least like $(\frac12)^n$ eventually).</item>
    /// <item>$x \lt -\frac12$: Pfaff's transformation ${}_2F_1(a,b;c;x) = (1-x)^{-a}\,{}_2F_1\bigl(a, c-b; c; \frac{x}{x-1}\bigr)$
    /// with $\frac{x}{x-1} \in (\frac13, 1)$.</item>
    /// <item>$\frac12 \lt x \lt 1$: analytic continuation along the real axis by the differential equation
    /// $x(1-x)F'' + [c-(a+b+1)x]F' - abF = 0$, starting at $x_0 = \frac12$ with $F'(x) = \frac{ab}{c}\,{}_2F_1(a+1,b+1;c+1;x)$ and
    /// stepping by Taylor series with steps of at most half the distance to the singular point $1$ (no special treatment of the
    /// logarithmic cases $c-a-b \in \mathbb{Z}$ needed).</item>
    /// <item>$x = 1$: Gauss's theorem ${}_2F_1(a,b;c;1) = \frac{\Gamma(c)\Gamma(c-a-b)}{\Gamma(c-a)\Gamma(c-b)}$ for $c-a-b \gt 0$.</item>
    /// </list>
    /// For $x \gt 1$ the function is complex (branch cut); use <see cref="SpecialFunctions.GaussHypergeometric2F1"/>.
    /// </remarks>
    /// <exception cref="ArgumentException">$c$ is a non-positive integer (and the polynomial does not end first), or $x = 1$
    /// with $c - a - b \le 0$ (divergent).</exception>
    /// <exception cref="ArgumentOutOfRangeException">$x \gt 1$ (non-polynomial).</exception>
    public static Rational GaussHypergeometric2F1(Rational a, Rational b, Rational c, Rational x, int digits = RationalMath.DefaultDigits)
    {
        bool polyA = IsNonPositiveInteger(a), polyB = IsNonPositiveInteger(b);
        if (IsNonPositiveInteger(c))
        {
            bool endsFirst = (polyA && -a < -c) || (polyB && -b < -c);
            if (!endsFirst)
            {
                throw new ArgumentException("c must not be a non-positive integer.", nameof(c));
            }
        }
        if (polyA || polyB)
        {
            return Polynomial2F1(a, b, c, x);
        }

        if (x.IsZero)
        {
            return Rational.One;
        }

        if (x.IsOne)
        {
            var s = c - a - b;
            if (!s.IsPositive)
            {
                throw new ArgumentException("2F1(a,b;c;1) diverges unless c - a - b > 0.");
            }

            if (IsNonPositiveInteger(c - a) || IsNonPositiveInteger(c - b))
            {
                return Rational.Zero;
            }

            if (Steps.IsRecording)
            {
                Steps.AddFormula("Gauss's theorem", @"{}_2F_1(a,b;c;1) = \frac{\Gamma(c)\Gamma(c-a-b)}{\Gamma(c-a)\Gamma(c-b)}", rule: "Gauss summation");
            }

            int work = digits + 20;
            var value = Gamma(c, work) * Gamma(s, work) / (Gamma(c - a, work) * Gamma(c - b, work));
            return RationalMath.Round(value, digits + 5);
        }
        if (x > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "2F1 is complex for x > 1 (branch cut); use SpecialFunctions.GaussHypergeometric2F1.");
        }

        return RationalMath.Round(Real2F1(a, b, c, x, digits + 5), digits + 5);
    }

    // non-polynomial, x < 1, x != 0; absolute accuracy 10^-digits
    private static Rational Real2F1(Rational a, Rational b, Rational c, Rational x, int digits)
    {
        var half = new Rational(1, 2);
        if (Rational.Abs(x) <= half)
        {
            return Series2F1(a, b, c, x, digits);
        }

        if (x.IsNegative)
        {
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Pfaff's transformation", @"{}_2F_1(a,b;c;x) = (1-x)^{-a}\,{}_2F_1\!\left(a, c-b; c; \tfrac{x}{x-1}\right)", rule: "Pfaff transformation");
            }

            var w = x / (x - 1);
            var cmb = c - b;
            // the factor (1-x)^{-a} scales the absolute error of the inner function
            int f = (int)Math.Ceiling(-a.ToDouble() * Log10Abs(1 - x));
            var inner = IsNonPositiveInteger(cmb) ? Polynomial2F1(a, cmb, c, w) : Real2F1(a, cmb, c, w, digits + Math.Max(0, f) + 2);
            int g = Math.Max(0, (int)Math.Ceiling(Log10Abs(inner)));
            var factor = RationalMath.Pow(1 - x, -a, digits + g + 5);
            return RationalMath.Round(factor * inner, digits + 2);
        }
        return Continue2F1(a, b, c, x, digits);
    }

    /// <summary>Continuation of ${}_2F_1$ from $\frac12$ to $x \in (\frac12, 1)$ along the hypergeometric differential equation.</summary>
    private static Rational Continue2F1(Rational a, Rational b, Rational c, Rational x, int digits)
    {
        // log10 of 1/(2(1 - x)), from the exact difference: x may be closer to 1 than a double can tell
        double logDistance = Math.Max(0, Math.Log10(0.5) - Log10Abs(1 - x));
        int steps = (int)Math.Ceiling(logDistance * Math.Log2(10)) + 2;
        // the other solution near 1 grows like (1-x)^{c-a-b}: errors may be amplified by up to that factor
        double growth = Math.Max(0, (a + b - c).ToDouble()) * logDistance;
        int work = digits + 15 + (int)Math.Ceiling(growth + 2 * Math.Log10(steps + 1));
        var half = new Rational(1, 2);
        var f = Series2F1(a, b, c, half, work);
        var df = a * b / c * Series2F1(a + 1, b + 1, c + 1, half, work);
        var zeta = half;
        var ab = a * b;
        var q1 = -(a + b + 1);
        var eps = Epsilon(work + 2);
        int count = 0;
        while (zeta < x)
        {
            var delta = x - zeta < (1 - zeta) / 2 ? x - zeta : (1 - zeta) / 2;
            if (x - zeta <= (1 - zeta) * new Rational(3, 4))
            {
                delta = x - zeta;     // last step: ratio ≤ 3/4
            }

            var p0 = zeta * (1 - zeta);
            var p1 = 1 - 2 * zeta;
            var q0 = c - (a + b + 1) * zeta;
            // scaled Taylor coefficients d_k = c_k δ^k of F(ζ + t)
            Rational dk = f, dk1 = RationalMath.Round(df * delta, work + 5);
            Rational value = dk + dk1, derivative = dk1;
            int small = 0;
            for (int k = 0; k < 100_000; k++)
            {
                var dk2 = -((p1 * (k * (k + 1)) + q0 * (k + 1)) * dk1 * delta + (-(k * (k - 1)) + q1 * k - ab) * dk * delta * delta)
                          / (p0 * ((k + 1) * (k + 2)));
                dk2 = RationalMath.Round(dk2, work + 5);
                value += dk2;
                derivative += (k + 2) * dk2;
                small = Rational.Abs(dk2) < eps ? small + 1 : 0;
                if (small >= 3)
                {
                    break;
                }

                (dk, dk1) = (dk1, dk2);
            }
            f = RationalMath.Round(value, work + 3);
            df = RationalMath.Round(derivative / delta, work + 3);
            zeta += delta;
            count++;
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Continuation along the hypergeometric equation",
                $@"x(1-x)F'' + [c-(a+b+1)x]F' - abF = 0\ \text{{from }} \tfrac12 \text{{ in {count} Taylor steps}}", rule: "analytic continuation", approximate: true);
        }

        return f;
    }

    // Σ (a)_n (b)_n / (c)_n x^n / n! for |x| <= 1/2 (or as the start of the continuation), absolute accuracy 10^-digits
    private static Rational Series2F1(Rational a, Rational b, Rational c, Rational x, int digits)
    {
        double ad = a.ToDouble(), bd = b.ToDouble(), cd = c.ToDouble(), lx = Math.Log10(Math.Abs(x.ToDouble()));
        double logT = 0, maxLog = 0;
        int n;
        for (n = 0; n < 1_000_000; n++)
        {
            double ratio = Math.Log10(Math.Abs((ad + n) * (bd + n) / ((cd + n) * (n + 1)))) + lx;
            logT += ratio;
            maxLog = Math.Max(maxLog, logT);
            if (ratio < -0.2 && logT < maxLog - (digits + 10))
            {
                break;
            }
        }
        int work = digits + 8 + (int)Math.Ceiling(maxLog + 2 * Math.Log10(n + 2));
        var eps = Epsilon(digits + 5);
        Rational term = Rational.One, sum = Rational.One;
        for (int k = 0; k < 1_000_000; k++)
        {
            var factor = (a + k) * (b + k) / ((c + k) * (k + 1)) * x;
            term = RoundRelative(term * factor, work);
            sum += term;
            if (Rational.Abs(factor) < new Rational(2, 3) && Rational.Abs(term) < eps)
            {
                break;
            }
        }
        return RationalMath.Round(sum, digits + 3);
    }

    private static Rational Series1F1(Rational a, Rational b, Rational x, int digits)
    {
        double ad = a.ToDouble(), bd = b.ToDouble(), lx = Math.Log10(Math.Abs(x.ToDouble()));
        double logT = 0, maxLog = 0;
        int n;
        for (n = 0; n < 10_000_000; n++)
        {
            double ratio = Math.Log10(Math.Abs((ad + n) / ((bd + n) * (n + 1)))) + lx;
            logT += ratio;
            maxLog = Math.Max(maxLog, logT);
            if (ratio < -0.3 && logT < maxLog - (digits + 10))
            {
                break;
            }
        }
        int work = digits + 8 + (int)Math.Ceiling(maxLog + 2 * Math.Log10(n + 2));
        var eps = Epsilon(digits + 5);
        Rational term = Rational.One, sum = Rational.One;
        for (int k = 0; k < 10_000_000; k++)
        {
            var factor = (a + k) / ((b + k) * (k + 1)) * x;
            term = RoundRelative(term * factor, work);
            sum += term;
            if (Rational.Abs(factor) <= new Rational(1, 2) && Rational.Abs(term) < eps)
            {
                break;
            }
        }
        return RationalMath.Round(sum, digits + 3);
    }

    private static Rational Polynomial1F1(Rational a, Rational b, Rational x)
    {
        Rational term = Rational.One, sum = Rational.One;
        for (int k = 0; !(a + k).IsZero; k++)
        {
            term = term * (a + k) / ((b + k) * (k + 1)) * x;
            sum += term;
        }
        return sum;
    }

    private static Rational Polynomial2F1(Rational a, Rational b, Rational c, Rational x)
    {
        Rational term = Rational.One, sum = Rational.One;
        for (int k = 0; !(a + k).IsZero && !(b + k).IsZero; k++)
        {
            term = term * (a + k) * (b + k) / ((c + k) * (k + 1)) * x;
            sum += term;
        }
        return sum;
    }

    private static bool IsNonPositiveInteger(Rational r) => r.IsInteger && !r.IsPositive;

    private static double Log10Abs(Rational r) =>
        r.IsZero ? 0 : BigInteger.Log10(BigInteger.Abs(r.Numerator)) - BigInteger.Log10(r.Denominator);

    private static Rational RoundRelative(Rational r, int digits) =>
        r.IsZero ? r : RationalMath.Round(r, Math.Max(1, digits - (int)Math.Floor(Log10Abs(r))));

    #endregion
}
