using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

public static partial class SeriesAnalysis
{
    private const int MaxShiftDenominator = 12;
    private const int MaxPoleOrder = 21;            // polygamma functions are registered up to order 20

    /// <summary>
    /// $\sum_{n\ge k} \frac{P(n)}{Q(n)}\,x^n$ for rational $-1 \le x \lt 1$, where $Q$ splits into rational linear factors after cancelling
    /// ($\deg P \lt \deg Q$ for $x = -1$). <c>null</c> for every other term, a pole in the range
    /// and a shift without a real closed form here.
    /// </summary>
    /// <remarks>
    /// Division with remainder and partial fractions reduce the sum to geometric moments and to
    /// $\Phi(a) = \sum_{m\ge0}\frac{x^m}{m+a}$; the shift recurrence $\Phi(a) = \frac1a + x\,\Phi(a+1)$ moves $a$ to $b = \frac pq \in (0, 1]$.
    /// With $t = x^{1/q}$ and $\omega = e^{2\pi i/q}$ one has $\Phi(b) = -t^{-p}\sum_{j=0}^{q-1}\omega^{-jp}\ln(1 - \omega^j t)$, and for $x = -1$
    /// the same sum runs over the roots of $\zeta^q = -1$ on the unit circle. A pole of order $m \ge 2$ needs $\sum_{i\ge0} x^i/(i+b)^m$:
    /// $\operatorname{Li}_m(x)/x$ for $b = 1$, $2^{m-1}\bigl(\operatorname{Li}_m(s) - \operatorname{Li}_m(-s)\bigr)/s$ with $s = \sqrt x$ for $b = \frac12$
    /// and $x \gt 0$, and for $x = -1$ the Hurwitz zeta difference $2^{-m}\bigl(\zeta(m, \frac b2) - \zeta(m, \frac{b+1}2)\bigr)$, written with
    /// polygamma functions, or for $b = \frac12$ and odd $m$ the rational multiple of $\pi^m$.
    /// </remarks>
    private static Expression? LinearPolesGeometric(Expression term, string n, int start)
    {
        if (!TrySplitGeometric(term, n, out var x, out var scale, out var numerator, out var denominator)
            || x < -1 || x >= 1 || x.IsZero || denominator.Degree < 1 || start is < -1000 or > 1000)
        {
            return null;
        }

        if (denominator.RationalRootsWithMultiplicity().Roots.Any(r => r.Root.IsInteger && r.Root >= start))
        {
            return null;            // a pole inside the summation range
        }

        var (p, q) = RationalFunctions.Reduce(numerator, denominator);
        var (roots, rest) = q.RationalRootsWithMultiplicity();
        if (rest.Degree > 0 || roots.Any(r => r.Multiplicity > MaxPoleOrder) || (x == -1 && p.Degree >= q.Degree))
        {
            return null;
        }

        var (quotient, remainder) = p.DivRem(q);
        var constant = Rational.Zero;
        if (!quotient.IsZero)
        {
            // Σ_{n≥k} S(n) x^n = x^k Σ_j s_j M_j with S(k + m) = Σ_j s_j m^j and M_j = Σ_{m≥0} m^j x^m
            var moments = GeometricMoments(x, quotient.Degree);
            var shifted = quotient;
            Rational factorial = 1;
            for (int j = 0; j <= quotient.Degree; j++)
            {
                constant += shifted.Evaluate(start) / factorial * moments[j];
                shifted = shifted.Derivative();
                factorial *= j + 1;
            }

            constant *= Rational.Pow(x, start);
        }

        var phi = new SortedDictionary<(int Order, Rational B), Rational>();       // Σ x^i/(i+b)^order, b ∈ (0, 1] -> coefficient
        foreach (var (root, multiplicity) in roots)
        {
            var coefficients = PartialFractionCoefficients(remainder, q, root, multiplicity);    // c_m/(n - root)^m
            var a = start - root;
            var b = a - Rational.Ceiling(a) + 1;
            var shift = a - b;
            if (Rational.Abs(shift) > 1000 || b.Denominator > MaxShiftDenominator)
            {
                return null;
            }

            var steps = (int)shift.Numerator;
            for (int order = 1; order <= multiplicity; order++)
            {
                var c = coefficients[order - 1];
                if (c.IsZero)
                {
                    continue;
                }

                var factor = c * Rational.Pow(x, start);
                // a = b + L:  Φ(a) = x^{-L} (Φ(b) - Σ_{i<L} x^i/(b+i)^m)  and for L < 0  Φ(a) = Σ_{i<-L} x^i/(a+i)^m + x^{-L} Φ(b)
                var power = Rational.Pow(x, -steps);
                for (int i = 0; i < steps; i++)
                {
                    constant -= factor * power * Rational.Pow(x, i) / Rational.Pow(b + i, order);
                }

                for (int i = 0; i < -steps; i++)
                {
                    constant += factor * Rational.Pow(x, i) / Rational.Pow(a + i, order);
                }

                phi[(order, b)] = phi.GetValueOrDefault((order, b), Rational.Zero) + factor * power;
            }
        }

        Expression total = C(scale * constant);
        foreach (var ((order, b), c) in phi)
        {
            if (c.IsZero)
            {
                continue;
            }

            if ((order == 1 ? ShiftedLogarithm(x, b) : ShiftedPolyLogarithm(x, order, b)) is not { } value)
            {
                return null;
            }

            total += C(scale * c) * value;
        }

        if (phi.Keys.Any(k => k.Order > 1))
        {
            Steps.AddFormula("Poles of higher order: polylogarithms",
                $"\\sum_{{i \\ge 0}} \\frac{{x^{{i}}}}{{(i + 1)^{{m}}}} = \\frac{{\\mathrm{{Li}}_m(x)}}{{x}}, \\quad x = {LatexFormatter.Format(x)}", "polylogarithm");
        }

        Steps.AddFormula("Partial fractions and the logarithmic series",
            $"\\sum_{{m \\ge 0}} \\frac{{x^{{m}}}}{{m + p/q}} = -t^{{-p}} \\sum_{{\\omega^{{q}} = 1}} \\omega^{{-p}} \\ln(1 - \\omega t), \\quad t^{{q}} = x = {LatexFormatter.Format(x)}",
            "logarithmic series");
        return total.Tidy();
    }

    /// <summary>$\sum_{i\ge0} x^i/(i+b)^m$, $m \ge 2$, $-1 \le x \lt 1$, $x \ne 0$, $0 \lt b \le 1$, or <c>null</c>.</summary>
    private static Expression? ShiftedPolyLogarithm(Rational x, int m, Rational b)
    {
        if (b.IsOne)
        {
            return (C(1 / x) * Expression.PolyLog(m, C(x)).Simplify()).Tidy();
        }

        if (x == -1)
        {
            if (b == Rational.Half && m % 2 == 1)
            {
                // Σ (-1)^i/(i + 1/2)^m = 2^m β(m) and β(2k+1) = |E_2k| π^(2k+1)/(4^(k+1) (2k)!)
                var k = m / 2;
                var factorial = Rational.One;
                for (int i = 2; i <= 2 * k; i++)
                {
                    factorial *= i;
                }

                return (C(Rational.Abs(EulerNumber(k)) * Rational.Pow(2, m) / (Rational.Pow(4, k + 1) * factorial)) * Expression.Pow(Expression.Pi, C(m))).Tidy();
            }

            // ζ(m, a) = (-1)^m ψ^(m-1)(a)/(m-1)!
            var scale = Rational.Pow(2, -m) * (m % 2 == 0 ? 1 : -1);
            for (int i = 2; i < m; i++)
            {
                scale /= i;
            }

            var name = "polygamma" + (m - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            AxiomSharp.AdvancedFunctions.SpecialFunctionRegistration.EnsureRegistered();
            return (C(scale) * (Expression.Function(name, C(b / 2)) - Expression.Function(name, C((b + 1) / 2)))).Tidy();
        }

        if (b != Rational.Half || x.IsNegative)
        {
            return null;            // a Lerch function without a real form in polylogarithms
        }

        var root = Expression.Pow(C(x), C(Rational.Half)).Tidy();
        var difference = Expression.PolyLog(m, root).Simplify() - Expression.PolyLog(m, (-root).Tidy()).Simplify();
        return (C(Rational.Pow(2, m - 1)) * difference / root).Tidy();
    }

    // E_0 = 1 and Σ_{j≤k} binom(2k, 2j) E_2j = 0
    private static Rational EulerNumber(int k)
    {
        var e = new Rational[k + 1];
        e[0] = Rational.One;
        for (int n = 1; n <= k; n++)
        {
            var sum = Rational.Zero;
            var binomial = Rational.One;                // binom(2n, 2j)
            for (int j = 0; j < n; j++)
            {
                sum += binomial * e[j];
                binomial = binomial * (2 * n - 2 * j) * (2 * n - 2 * j - 1) / ((2 * j + 1) * (2 * j + 2));
            }

            e[n] = -sum;
        }

        return e[k];
    }

    // M_j = Σ_{m≥0} m^j x^m: shifting the index gives (1 - x) M_j = x Σ_{i<j} binom(j, i) M_i
    private static Rational[] GeometricMoments(Rational x, int degree)
    {
        var moments = new Rational[degree + 1];
        moments[0] = 1 / (1 - x);
        var row = new List<Rational> { Rational.One };
        for (int k = 1; k <= degree; k++)
        {
            row = [Rational.One, .. row.Zip(row.Skip(1), (a, b) => a + b), Rational.One];
            var sum = Rational.Zero;
            for (int j = 0; j < k; j++)
            {
                sum += row[j] * moments[j];
            }

            moments[k] = x * sum / (1 - x);
        }

        return moments;
    }

    /// <summary>$\Phi(p/q) = \sum_{m\ge0} x^m/(m + p/q)$ for $-1 \le x \lt 1$, $x \ne 0$, $0 \lt p/q \le 1$, or <c>null</c>.</summary>
    private static Expression? ShiftedLogarithm(Rational x, Rational b)
    {
        int p = (int)b.Numerator, q = (int)b.Denominator;
        var pi = Expression.Pi;
        Expression total = C(0);
        if (x == -1)
        {
            // Σ (-1)^m/(m + p/q) = Σ_{θ<π} ((π - θ) sin pθ - 2 cos pθ ln(2 sin θ/2)) - [q odd] (-1)^p ln 2, θ = (2j+1)π/q
            for (int j = 1; j < q; j += 2)
            {
                var angle = C(new Rational((long)p * j, q)) * pi;
                total += C(1 - new Rational(j, q)) * pi * Expression.Sin(angle)
                    - 2 * Expression.Cos(angle) * Expression.Function("ln", 2 * Expression.Sin(C(new Rational(j, 2 * q)) * pi));
            }

            if (q % 2 == 1)
            {
                total += C(p % 2 == 0 ? -1 : 1) * Expression.Function("ln", C(2));
            }

            return total.Simplify().Tidy();
        }

        if (x.IsNegative && q % 2 == 0)
        {
            if (q != 2)
            {
                return null;                        // t is not real and the logarithms do not pair into real ones
            }

            var s = Expression.Sqrt(C(-x));
            return (2 * Expression.Function("atan", s) / s).Tidy();
        }

        Expression t = q == 1 ? C(x) : Expression.Pow(C(Rational.Abs(x)), C(new Rational(1, q))).Tidy();
        if (q > 1 && x.IsNegative)
        {
            t = -t;
        }

        total = -Expression.Function("ln", (1 - t).Tidy());
        if (q % 2 == 0)
        {
            total -= C(p % 2 == 0 ? 1 : -1) * Expression.Function("ln", (1 + t).Tidy());
        }

        for (int j = 1; 2 * j < q; j++)
        {
            var theta = C(new Rational(2 * j, q)) * pi;
            var phi = C(new Rational(2L * j * p, q)) * pi;
            total += -Expression.Cos(phi) * Expression.Function("ln", (1 - 2 * t * Expression.Cos(theta) + t * t).Tidy())
                + 2 * Expression.Sin(phi) * Expression.Function("atan", (t * Expression.Sin(theta) / (1 - t * Expression.Cos(theta))).Tidy());
        }

        return (total.Simplify() * Expression.Pow(t, C(-p))).Tidy();
    }
}
