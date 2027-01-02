using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>Result of a convergence test for a series $\sum_{n \ge k} a_n$.</summary>
/// <param name="Convergence">The decision.</param>
/// <param name="Absolute">True if the series is known to converge absolutely (meaningful for <see cref="Convergence.Convergent"/>). It is
/// <c>false</c>, too, for a sum of several conditionally convergent parts, where the absolute convergence of the whole stays open.</param>
/// <param name="Test">The test that decided.</param>
public sealed record SeriesTestResult(Convergence Convergence, bool Absolute, ConvergenceTest Test)
{
    internal SeriesTestResult(Convergence convergence, bool absolute, (ConvergenceTest Test, string Text) decision)
        : this(convergence, absolute, decision.Test) => Description = decision.Text;

    /// <summary>The deciding test as readable text, or why no test decides.</summary>
    public string Description { get => _description ?? Test.ToString(); init => _description = value; }

    private readonly string? _description;
}

/// <summary>Radius and interval of convergence of a power series $\sum a_n (x - x_0)^n$.</summary>
/// <param name="Radius">The radius $R$ (<c>null</c> for $R = \infty$).</param>
/// <param name="Interval">The interval of convergence (end points included where the series converges there).</param>
/// <param name="AtLeft">Behaviour at $x_0 - R$.</param>
/// <param name="AtRight">Behaviour at $x_0 + R$.</param>
public sealed record ConvergenceRegion(RealValue? Radius, IntervalSet Interval, SeriesTestResult? AtLeft, SeriesTestResult? AtRight);

/// <summary>
/// Exact convergence decisions and closed-form sums for series given by a formula for their terms, and radius and interval of
/// convergence of power series.
/// </summary>
/// <remarks>
/// <para><b>Tests</b> (in this order; every decision is a proof): the term test ($a_n \not\to 0$ diverges), the limit
/// comparison with $p$-series ($|a_n| \sim c\,n^{-p}$: convergent exactly for $p \gt 1$), the ratio test
/// ($\lim |a_{n+1}/a_n| = q$: convergent for $q \lt 1$, divergent for $q \gt 1$), the root test
/// ($\lim \sqrt[n]{|a_n|} = q$), Leibniz's test for alternating series $(-1)^n b_n$ with $b_n \downarrow 0$, and the
/// integral test ($\sum f(n)$ and $\int^\infty f(x)\,dx$ converge together for positive decreasing $f$). Limits are taken
/// with the algebra of limits, treating $n$ as a real variable; factorials and powers $c^{n}$ are shifted exactly
/// ($(n+1)! = (n+1)\,n!$, $c^{n+1} = c\cdot c^{n}$) before the ratio $a_{n+1}/a_n$ is simplified.</para>
/// <para><b>Sums</b>: geometric series $\sum_{n\ge k} c\,q^{n} = \frac{c\,q^{k}}{1 - q}$ ($|q| \lt 1$), telescoping rational
/// series (partial fractions $\sum_j \frac{c_j}{n + a_j}$ with $\sum c_j = 0$ and integer differences $a_i - a_j$),
/// $\sum \frac{c^{n}}{n!} = e^{c}$, $\sum \frac{1}{n^{2k}} = \zeta(2k)$ (rational multiples of $\pi^{2k}$),
/// $\sum \frac{(-1)^{n+1}}{n} = \ln 2$, $\sum \frac{(-1)^{n}}{2n+1} = \frac{\pi}{4}$, and every rational term $P/Q$ with
/// $\deg Q \ge \deg P + 2$ and rational roots of $Q$ through the digamma function and the (Hurwitz) zeta function. With
/// parameters in the denominator, a term $P(n)/\prod_i (a_i n + b_i)^{m_i}$ with $\deg Q \ge \deg P + 2$ is decomposed into
/// partial fractions over the parameters and summed with <c>digamma</c> and <c>polygamma</c> functions; the value is
/// undefined where an $a_i$ is $0$, where poles which differ for general parameters coincide, and where a pole is an index
/// $\ge k$.</para>
/// <para><b>Power series</b>: $R = \lim |a_n / a_{n+1}|$ (ratio) or $R = 1/\lim \sqrt[n]{|a_n|}$ (root, Cauchy–Hadamard); the
/// end points $x_0 \pm R$ are tested with the series tests.</para>
/// </remarks>
public static partial class SeriesAnalysis
{
    private static Expression C(Rational r) => Expression.Constant(r);

    /// <summary>Decides whether $\sum_{n\ge k} a_n$ converges (see <see cref="SeriesAnalysis"/>).</summary>
    public static SeriesTestResult Test(Expression term, Expression n, int start = 1)
    {
        ArgumentNullException.ThrowIfNull(term);
        var v = VariableNames.Of(n);
        Steps.AddFormula("Series", $"\\sum_{{{v}={start}}}^{{\\infty}} {term.ToLatex()}");
        var r = TestCore(term.Tidy(), v, start);
        Steps.Add($"Decision: {r.Convergence} ({r.Description})", null, r.Description);
        return r;
    }

    // factorials have no limit rules (L'Hôpital would differentiate the gamma function): they are left to the ratio test
    private static Lim Limit(Expression e, string n) =>
        HasFactorial(e) ? Lim.Unknown : Antiderivatives.Quiet(() => LimitAlgebra.Compute(e, n, Approach.Infinity(1)));

    // sign for large n; with factorials only at n = 30 (evaluating n! far out is expensive)
    private static int SampleSign(Expression e, string n)
    {
        if (!HasFactorial(e))
        {
            return LimitAlgebra.SampleSign(e, n, Approach.Infinity(1));
        }

        var context = EvaluationContext.Empty.WithDigits(20).With(n, 30);
        return BallEvaluator.Sign(e, context, SymbolicIdentity.ProofDigits, compared: true) switch
        {
            NumberSign.Positive => 1,
            NumberSign.Negative => -1,
            _ => 0,
        };
    }

    private static bool HasFactorial(Expression e) =>
        e is FunctionExpression { FunctionName: KnownFunctions.Factorial } || e.GetChildren().Any(HasFactorial);

    private static SeriesTestResult TestCore(Expression term, string n, int start)
    {
        var (alternating, b) = SplitAlternating(term, n);
        // term test
        var lb = Limit(b, n);
        if ((lb.IsFinite && !lb.IsZero) || lb.IsInfinite)
        {
            Steps.AddFormula("Term test: the terms do not tend to 0", $"\\lim |a_n| = {(lb.IsInfinite ? "\\infty" : lb.Value!.ToLatex())} \\ne 0", "term test");
            return new(Convergence.Divergent, false, (ConvergenceTest.TermTest, "term test"));
        }
        // |a_n| ~ c n^{-p}
        if (LimitAlgebra.Leading(b, n) is { } lead && lead.Approx != Rational.Zero)
        {
            var p = -lead.Power;
            if (p > 1)
            {
                Steps.AddFormula("Limit comparison with a convergent p-series", $"|a_n| \\sim {lead.Coefficient.ToLatex()} \\cdot n^{{{LatexFormatter.Format(-p)}}}, \\quad p = {LatexFormatter.Format(p)} > 1", "p-series");
                return new(Convergence.Convergent, true, (ConvergenceTest.LimitComparisonTest, "limit comparison with a p-series"));
            }
            if (!alternating)
            {
                Steps.AddFormula("Limit comparison with a divergent p-series", $"a_n \\sim {lead.Coefficient.ToLatex()} \\cdot n^{{{LatexFormatter.Format(-p)}}}, \\quad p = {LatexFormatter.Format(p)} \\le 1", "p-series");
                return new(Convergence.Divergent, false, (ConvergenceTest.LimitComparisonTest, "limit comparison with a p-series"));
            }
            // alternating with b ~ c n^{-p}, 0 < p ≤ 1: Leibniz if b decreases eventually
            if (p > 0 && Decreasing(b, n))
            {
                Steps.AddFormula("Leibniz's test: alternating, terms decrease to 0", $"b_n \\sim {lead.Coefficient.ToLatex()} \\cdot n^{{{LatexFormatter.Format(-p)}}}", "Leibniz's test");
                return new(Convergence.Convergent, false, (ConvergenceTest.LeibnizTest, "Leibniz's test (conditionally convergent)"));
            }
        }
        // ratio test
        if (Ratio(b, n) is { } q)
        {
            var lq = Limit(q, n);
            if (lq.IsFinite && lq.Approx < 1)
            {
                Steps.AddFormula("Ratio test", $"\\lim \\left|\\frac{{a_{{n+1}}}}{{a_n}}\\right| = {lq.Value!.ToLatex()} < 1", "ratio test");
                return new(Convergence.Convergent, true, (ConvergenceTest.RatioTest, "ratio test"));
            }
            if ((lq.IsFinite && lq.Approx > 1) || lq.IsInfinite)
            {
                Steps.AddFormula("Ratio test", $"\\lim \\left|\\frac{{a_{{n+1}}}}{{a_n}}\\right| = {(lq.IsInfinite ? "\\infty" : lq.Value!.ToLatex())} > 1", "ratio test");
                return new(Convergence.Divergent, false, (ConvergenceTest.RatioTest, "ratio test"));
            }
        }
        // root test
        var root = Limit(Expression.Pow(b, C(Rational.One) / Expression.Variable(n)), n);
        if (root.IsFinite && root.Approx < 1 && Rational.Abs(root.Approx - 1) > LimitAlgebra.ZeroTolerance)
        {
            Steps.AddFormula("Root test", $"\\lim \\sqrt[n]{{|a_n|}} = {root.Value!.ToLatex()} < 1", "root test");
            return new(Convergence.Convergent, true, (ConvergenceTest.RootTest, "root test"));
        }
        // growth test: a_n ~ K e^(A n ln n + B n) n^C with K > 0 (Stirling for factorials)
        if (HasFactorial(b) && LimitAlgebra.GrowthForm(b, n) is var (ga, gb, gc, gk))
        {
            var tol = LimitAlgebra.ZeroTolerance;
            var aZero = ga.IsZero;
            var bZero = Rational.Abs(gb) < tol;
            var form = $"a_n \\sim {gk.ToLatex()}\\, e^{{A n \\ln n + B n}}\\, n^{{C}}, \\quad A = {LatexFormatter.Format(ga)}, \\; B \\approx {gb.ToDouble().ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}, \\; C = {LatexFormatter.Format(gc)}";
            var tail = ga.IsNegative || (aZero && gb.IsNegative && !bZero) || (aZero && bZero && gc < -1);
            var big = ga.IsPositive || (aZero && gb.IsPositive && !bZero) || (aZero && bZero && gc >= -1 && !alternating);
            if (tail)
            {
                Steps.AddFormula("Growth test: the terms decay faster than a convergent geometric or p-series", form, "growth test");
                return new(Convergence.Convergent, true, (ConvergenceTest.GrowthTest, "growth test"));
            }
            if (big)
            {
                Steps.AddFormula("Growth test: the terms do not decay fast enough", form, "growth test");
                return new(Convergence.Divergent, false, (ConvergenceTest.GrowthTest, "growth test"));
            }
        }
        // Leibniz for other alternating series
        if (alternating && lb.IsZero && Decreasing(b, n))
        {
            Steps.Add("Leibniz's test: alternating, terms decrease to 0", null, "Leibniz's test");
            return new(Convergence.Convergent, false, (ConvergenceTest.LeibnizTest, "Leibniz's test"));
        }
        // integral test for positive decreasing terms
        if (!alternating && Decreasing(b, n))
        {
            var integral = Antiderivatives.Quiet(() => ImproperIntegrals.Evaluate(b, Expression.Variable(n), Math.Max(start, 2), null));
            if (integral.Convergence != Convergence.Undecided)
            {
                Steps.Add($"Integral test: the integral {(integral.Converges ? "converges" : "diverges")} ({integral.Reason})", null, "integral test");
                return new(integral.Convergence, integral.Converges, (ConvergenceTest.IntegralTest, "integral test"));
            }
        }
        var (expanded, reason) = ByExpansion(term, n);
        return expanded ?? Termwise(term, n, start)
            ?? new(Convergence.Undecided, false, (ConvergenceTest.None, reason.Length == 0 ? "no test decides" : $"no test decides: {reason}"));
    }

    // a sum of convergent series and at most one divergent one; several divergent parts need the common expansion
    private static SeriesTestResult? Termwise(Expression term, string n, int start)
    {
        var parts = new List<Expression>();
        Summands(term, false, parts);
        if (parts.Count < 2)
        {
            return null;
        }

        int divergent = 0, conditional = 0;
        foreach (var part in parts)
        {
            var result = TestCore(part.Tidy(), n, start);
            if (result.Convergence == Convergence.Undecided || (result.Convergence == Convergence.Divergent && ++divergent > 1))
            {
                return null;
            }

            if (result.Convergence == Convergence.Convergent && !result.Absolute)
            {
                conditional++;
            }
        }

        const string test = "termwise comparison";
        const ConvergenceTest kind = ConvergenceTest.TermwiseComparison;
        Steps.Add(divergent == 1
            ? "One part of the sum diverges and all others converge: the series diverges"
            : "Every part of the sum converges: so does the series", null, test);
        return divergent == 1
            ? new(Convergence.Divergent, false, (kind, test))
            : new(Convergence.Convergent, conditional == 0, (kind, test));

        static void Summands(Expression e, bool negated, List<Expression> list)
        {
            switch (e)
            {
                case AddExpression a when a.GetType() == typeof(AddExpression):
                    Summands(a.Left, negated, list);
                    Summands(a.Right, negated, list);
                    break;
                case SubtractExpression s when s.GetType() == typeof(SubtractExpression):
                    Summands(s.Left, negated, list);
                    Summands(s.Right, !negated, list);
                    break;
                case NegateExpression g:
                    Summands(g.Operand, !negated, list);
                    break;
                default:
                    list.Add(negated ? -e : e);
                    break;
            }
        }
    }

    // b_n eventually decreasing: the derivative of b is eventually negative (its limit sign or leading term)
    private static bool Decreasing(Expression b, string n)
    {
        var d = Antiderivatives.Quiet(() => b.Differentiate(n)).Tidy();
        if (LimitAlgebra.Leading(d, n) is { } lead)
        {
            return lead.Approx.IsNegative;
        }

        var l = Limit(d, n);
        if (l.IsFinite && l.IsZero)
        {
            return l.Side < 0;
        }

        return l.Sign < 0;
    }

    /// <summary>$a_n = (-1)^n b_n$ (or $(-1)^{n+1} b_n$) with $b_n \ge 0$ eventually; otherwise $b_n = |a_n|$.</summary>
    private static (bool Alternating, Expression B) SplitAlternating(Expression term, string n)
    {
        var factors = new List<Expression>();
        Factors(term, factors);
        int flips = 0;
        int constSign = 1;
        var rest = new List<Expression>();
        foreach (var f in factors)
        {
            if (f is PowerExpression { Base: ConstantExpression { Value: var c } } pw && c.IsNegative && pw.Exponent.GetVariables().Contains(n)
                && IsIntegerLinear(pw.Exponent, n, out var a, out var b0))
            {
                // c^{a n + b} = (-1)^{a n + b} |c|^{a n + b}
                if (a % 2 != 0)
                {
                    flips++;
                }

                if (b0 % 2 != 0)
                {
                    constSign = -constSign;
                }

                if (c != Rational.NegativeOne)
                {
                    rest.Add(Expression.Pow(C(-c), pw.Exponent));
                }

                continue;
            }
            if (f is ConstantExpression { Value: var k } && k.IsNegative) { constSign = -constSign; rest.Add(C(-k)); continue; }
            rest.Add(f);
        }
        var bExpr = rest.Count == 0 ? C(Rational.One) : rest.Aggregate((p, q) => p * q);
        var lim = Limit(bExpr, n);
        int sign = lim.Sign != 0 ? lim.Sign : SampleSign(bExpr, n);
        if (sign < 0)
        {
            bExpr = (-bExpr).Tidy();
        }

        bool alternating = flips % 2 == 1;
        if (!alternating && sign == 0)
        {
            bExpr = Expression.Abs(bExpr);
        }

        return (alternating, PolynomialSystems.Normal(bExpr));
    }

    private static void Factors(Expression e, List<Expression> list)
    {
        switch (e)
        {
            case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression): Factors(m.Left, list); Factors(m.Right, list); break;
            case DivideExpression d when d.GetType() == typeof(DivideExpression): Factors(d.Left, list); list.Add(C(Rational.One) / d.Right); break;
            case NegateExpression ng: list.Add(C(Rational.NegativeOne)); Factors(ng.Operand, list); break;
            default: list.Add(e); break;
        }
    }

    private static bool IsIntegerLinear(Expression e, string n, out BigInteger a, out BigInteger b)
    {
        a = b = 0;
        if (!Polynomial.TryFrom(e, n, out var p) || p.Degree > 1)
        {
            return false;
        }

        if (!p[0].IsInteger || !p[1].IsInteger)
        {
            return false;
        }

        a = p[1].Numerator;
        b = p[0].Numerator;
        return true;
    }

    /// <summary>$a_{n+1}/a_n$ with factorials and powers $c^{\alpha n + \beta}$ shifted exactly, normalised.</summary>
    internal static Expression? Ratio(Expression a, string n)
    {
        try
        {
            return PolynomialSystems.Normal(RatioOf(a, n));
        }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException)
        {
            return null;
        }
    }

    // a(n+1)/a(n) factor by factor; a power u^v with n in both parts is written as
    // u(n+1)^(v(n+1)) / u(n)^(v(n)) = u(n+1)^s * (u(n+1)/u(n))^(v(n)) with the slope s of the linear exponent v,
    // so that n^n/(n+1)^(n+1) takes the form (n/(n+1))^n / (n+1) whose limit rules apply
    private static Expression RatioOf(Expression e, string n)
    {
        var nv = Expression.Variable(n);
        switch (e)
        {
            case MultiplyExpression m: return RatioOf(m.Left, n) * RatioOf(m.Right, n);
            case DivideExpression d: return RatioOf(d.Left, n) / RatioOf(d.Right, n);
            case NegateExpression ng: return RatioOf(ng.Operand, n);
            case PowerExpression p when p.Base.GetVariables().Contains(n) && p.Exponent.GetVariables().Contains(n)
                && Polynomial.TryFrom(p.Exponent, n, out var v) && v.Degree == 1:
                {
                    var next = p.Base.Substitute(nv, nv + 1);
                    return Expression.Pow(next, C(v[1])) * Expression.Pow(next / p.Base, p.Exponent);
                }
        }
        return Shift(e, n) / e;
    }

    // a(n+1), written with factorial(αn+β) and c^(αn+β) of the original arguments
    private static Expression Shift(Expression e, string n)
    {
        var nv = Expression.Variable(n);
        switch (e)
        {
            case FunctionExpression { FunctionName: KnownFunctions.Factorial } f when IsIntegerLinear(f.Argument, n, out var a, out _) && a > 0 && a <= 6:
                {
                    // (u + α)! = (u + 1)(u + 2)…(u + α) u!
                    Expression product = f;
                    for (int j = 1; j <= (int)a; j++)
                    {
                        product = (f.Argument + j) * product;
                    }

                    return product;
                }
            case PowerExpression { Exponent: var ex } p when !p.Base.GetVariables().Contains(n) && IsIntegerLinear(ex, n, out var a2, out _):
                return Expression.Pow(p.Base, C(new Rational(a2))) * p;
            case VariableExpression v when v.Name == n:
                return nv + 1;
        }
        var children = e.GetChildren();
        if (children.Count == 0)
        {
            return e;
        }

        return e.WithChildren([.. children.Select(c => Shift(c, n))]);
    }

    // ---- sums --------------------------------------------------------------------------------------------

    /// <summary>
    /// The exact sum of $\sum_{n\ge k} a_n$ for geometric, telescoping (rational) and known series, or <c>null</c>
    /// (see <see cref="SeriesAnalysis"/>).
    /// </summary>
    /// <remarks>
    /// The term is simplified first, so common factors cancel: a removable singularity such as $(n-1)/((n-1)n^2)$
    /// at $n=1$ takes its limit instead of being reported as a pole. A ratio with letters gives a value only under conditions:
    /// use <see cref="SumCases(Expression, Expression, int)"/>.
    /// </remarks>
    public static Expression? Sum(Expression term, Expression n, int start = 1)
    {
        ArgumentNullException.ThrowIfNull(term);
        var v = VariableNames.Of(n);
        term = term.Tidy();
        Steps.AddFormula("Series", $"\\sum_{{{v}={start}}}^{{\\infty}} {term.ToLatex()}");
        // a rational function has a term ratio that tends to 1: it is neither geometric nor exponential, and normalising the
        // ratio of a high degree denominator is by far the most expensive step
        bool rational = RationalFunctions.TryParse(term, v, out var numerator, out _) && !numerator.IsZero;
        var s = (rational ? null : PolynomialGeometric(term, v, start) ?? Geometric(term, v, start)) ?? Telescoping(term, v, start) ?? Known(term, v, start, rational)
            ?? (rational ? null : LinearPolesGeometric(term, v, start)) ?? RationalSum(term, v, start) ?? ParameterRationalSum(term, v, start)
            ?? (rational ? null : AlternatingRootSum(term, v, start))
            ?? (!rational && SumCases(term, n, start) is { Requirements.IsEmpty: true } proved ? proved.Value : null);
        if (s is not null)
        {
            Steps.AddFormula("Sum", $"\\sum_{{{v}={start}}}^{{\\infty}} {term.ToLatex()} = {s.ToLatex()}");
        }
        else
        {
            Steps.Add("No closed form known for this series", null);
        }

        return s;
    }

    // Σ P(n) r^n with a polynomial P of positive degree, and Σ r^n / n, for rational |r| < 1
    private static Expression? PolynomialGeometric(Expression term, string n, int start)
    {
        if (start < 0 || !TrySplitGeometric(term, n, out var ratio, out var scale, out var numerator, out var denominator)
            || ratio.IsZero || Rational.Abs(ratio) >= 1 || denominator.Degree > 1)
        {
            return null;
        }

        var latexRatio = LatexFormatter.Format(ratio);
        if (denominator.Degree == 1)
        {
            // only c r^n / n
            if (start < 1 || numerator.Degree != 0 || !denominator[0].IsZero)
            {
                return null;
            }

            var c = scale * numerator[0] / denominator[1];
            var (partial, power) = (Rational.Zero, ratio);
            for (int k = 1; k < start; k++, power *= ratio)
            {
                partial += power / k;
            }

            Steps.AddFormula("Logarithmic series", $"\\sum_{{n \\ge 1}} \\frac{{r^{{n}}}}{{n}} = -\\ln(1 - r), \\quad r = {latexRatio}", "logarithmic series");
            return (C(-c) * Expression.Function("ln", C(1 - ratio)) - C(c * partial)).Tidy();
        }

        if (numerator.Degree < 1)
        {
            return null; // the geometric series itself
        }

        // S_k = Σ_{n≥0} n^k r^n: shifting the index gives (1 - r) S_k = r Σ_{j<k} binom(k, j) S_j
        var moments = new Rational[numerator.Degree + 1];
        moments[0] = 1 / (1 - ratio);
        var row = new List<Rational> { Rational.One };
        for (int k = 1; k < moments.Length; k++)
        {
            row = [Rational.One, .. row.Zip(row.Skip(1), (a, b) => a + b), Rational.One];
            var sum = Rational.Zero;
            for (int j = 0; j < k; j++)
            {
                sum += row[j] * moments[j];
            }

            moments[k] = ratio * sum / (1 - ratio);
        }

        var total = Rational.Zero;
        for (int k = 0; k < moments.Length; k++)
        {
            total += numerator[k] * moments[k];
        }

        var r = Rational.One;
        for (int k = 0; k < start; k++, r *= ratio)
        {
            total -= numerator.Evaluate(k) * r;
        }

        Steps.AddFormula("Arithmetic-geometric series", $"\\sum_{{n \\ge 0}} n^{{k}} r^{{n}} = \\left(r \\frac{{d}}{{dr}}\\right)^{{k}} \\frac{{1}}{{1 - r}}, \\quad r = {latexRatio}", "arithmetic-geometric series");
        return C(scale * total / denominator[0]);
    }

    // term = scale * numerator(n) / denominator(n) * ratio^n
    private static bool TrySplitGeometric(Expression term, string n, out Rational ratio, out Rational scale,
        out Polynomial<Rational> numerator, out Polynomial<Rational> denominator)
    {
        var (x, sc) = (Rational.One, Rational.One);
        var (num, den) = (Polynomial.Of(Rational.One), Polynomial.Of(Rational.One));
        var ok = Split(term, 1);
        (ratio, scale, numerator, denominator) = (x, sc, num, den);
        return ok;

        bool Split(Expression e, int sign)
        {
            switch (e)
            {
                case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression):
                    return Split(m.Left, sign) && Split(m.Right, sign);
                case DivideExpression d when d.GetType() == typeof(DivideExpression):
                    return Split(d.Left, sign) && Split(d.Right, -sign);
                case NegateExpression g:
                    sc = -sc;
                    return Split(g.Operand, sign);
                case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } k } } pw when k.Numerator >= -24 && k.Numerator <= 24:
                    for (int i = 0; i < Math.Abs((int)k.Numerator); i++)
                    {
                        if (!Split(pw.Base, k.IsNegative ? -sign : sign))
                        {
                            return false;
                        }
                    }

                    return true;
                case PowerExpression pw when pw.Base.Tidy() is ConstantExpression { Value: var b } && !b.IsZero:
                    if (!Polynomial.TryFrom(pw.Exponent, n, out var exponent) || exponent.Degree > 1
                        || !exponent[0].IsInteger || !exponent[1].IsInteger
                        || Rational.Abs(exponent[0]) > 1000 || Rational.Abs(exponent[1]) > 1000)
                    {
                        return false;
                    }

                    sc *= Rational.Pow(b, sign * (int)exponent[0].Numerator);
                    x *= Rational.Pow(b, sign * (int)exponent[1].Numerator);
                    return true;
                default:
                    if (!Polynomial.TryFrom(e, n, out var poly) || poly.IsZero || poly.Degree > 24)
                    {
                        return false;
                    }

                    if (sign > 0)
                    {
                        num *= poly;
                    }
                    else
                    {
                        den *= poly;
                    }

                    return num.Degree <= 24 && den.Degree <= 24;
            }
        }
    }

    private static Expression? Geometric(Expression term, string n, int start)
    {
        if (Ratio(term, n) is not ConstantExpression { Value: var q })
        {
            return null;
        }

        if (Rational.Abs(q) >= 1)
        {
            return null;
        }

        var first = PolynomialSystems.Normal(term.Substitute(n, C(start)));
        var s = PolynomialSystems.Normal(first / (1 - q));
        Steps.AddFormula("Geometric series", $"q = \\frac{{a_{{n+1}}}}{{a_n}} = {LatexFormatter.Format(q)}, \\quad \\sum = \\frac{{a_{{{start}}}}}{{1 - q}}", "geometric series");
        return s;
    }

    private static Expression? Telescoping(Expression term, string n, int start)
    {
        if (!RationalFunctions.TryParse(term, n, out var p, out var q) || q.Degree < 2 || p.Degree >= q.Degree - 1)
        {
            return null;
        }

        var (roots, rest) = q.RationalRootsWithMultiplicity();
        if (rest.Degree > 0 || roots.Any(r => r.Multiplicity > 1))
        {
            return null;
        }
        // P/Q = Σ c_j/(n - r_j), c_j = P(r_j)/Q'(r_j)
        var dq = q.Derivative();
        var parts = roots.Select(r => (Root: r.Root, Coefficient: p.Evaluate(r.Root) / dq.Evaluate(r.Root))).ToList();
        // group by the fractional part of -r_j (shifts by integers telescope)
        Expression total = C(Rational.Zero);
        foreach (var group in parts.GroupBy(t => -t.Root - Rational.Floor(-t.Root)))
        {
            if (!group.Aggregate(Rational.Zero, (acc, t) => acc + t.Coefficient).IsZero)
            {
                return null;
            }
            // 1/(n - r) = 1/(n + a + m) with a = frac(-r), m = -r - a
            var a = group.Key;
            var minM = group.Min(t => -t.Root - a);
            // Σ_{n≥k} Σ c_j f(n + m_j) = -Σ_j c_j Σ_{i=0}^{m_j - m_min - 1} f(k + m_min + i), f(t) = 1/(t + a)
            foreach (var (root, c) in group)
            {
                var m = -root - a - minM;
                for (var i = Rational.Zero; i < m; i += 1)
                {
                    var t = start + minM + i + a;
                    if (t.IsZero)
                    {
                        return null;
                    }

                    total -= C(c / t);
                }
            }
        }
        if (roots.Any(r => r.Root >= start && r.Root.IsInteger))
        {
            return null; // a pole inside the summation range
        }

        Steps.AddFormula("Telescoping series (partial fractions)",
            string.Join(" + ", parts.Select(t => $"\\frac{{{LatexFormatter.Format(t.Coefficient)}}}{{{(Expression.Variable(n) - C(t.Root)).Tidy().ToLatex()}}}")), "telescoping sum");
        return total.Tidy();
    }

    private static Expression? Known(Expression term, string n, int start, bool rational)
    {
        var nv = Expression.Variable(n);
        // c^n / n!  →  e^c - Σ_{n<k} c^n/n!
        if (!rational && Ratio(term, n) is { } r && Polynomial.TryFrom(PolynomialSystems.Normal(1 / r), n, out var inv) && inv.Degree == 1
            && inv[1] != Rational.Zero)
        {
            // a_{n+1}/a_n = c/(n + 1) ⇔ 1/r = (n + 1)/c
            var c = 1 / inv[1];
            if (inv[0] == inv[1] && ValueAt(term, n, 0) is { } a0)
            {
                Expression s = a0 * Expression.Exp(C(c));
                Rational partial = Rational.Zero, t = a0;
                for (int k = 0; k < start; k++) { partial += t; t = t * c / (k + 1); }
                Steps.AddFormula("Exponential series", $"\\sum_{{n \\ge 0}} \\frac{{c^{{n}}}}{{n!}} = e^{{c}}, \\quad c = {LatexFormatter.Format(c)}", "exponential series");
                return (s - partial).Tidy();
            }
        }
        if (RationalFunctions.TryParse(term, n, out var p, out var q))
        {
            // c / n^{2k}
            if (p.Degree == 0 && q.Degree is 2 or 4 or 6 or 8 && q.Equals(Polynomial.Monomial(Rational.One, q.Degree)) && start >= 1)
            {
                var zeta = Zeta(q.Degree);
                Expression s = C(p[0] * zeta) * Expression.Pow(Expression.Pi, C(q.Degree));
                Rational partial = Rational.Zero;
                for (int k = 1; k < start; k++)
                {
                    partial += p[0] / BigInteger.Pow(k, q.Degree);
                }

                Steps.AddFormula($"Value of the zeta function at {q.Degree}", $"\\sum_{{n\\ge1}} \\frac{{1}}{{n^{{{q.Degree}}}}} = {LatexFormatter.Format(zeta)}\\,\\pi^{{{q.Degree}}}", "zeta function");
                return (s - partial).Tidy();
            }
        }
        // (-1)^{n+1}/n, (-1)^n/(2n+1) and (-1)^{n+1}/n^{2k}
        var (alt, b) = SplitAlternating(term, n);
        if (alt && start >= 1 && RationalFunctions.TryParse(b, n, out var ep, out var eq) && ep.Degree == 0 && eq.Degree is 2 or 4 or 6 or 8
            && eq.Equals(Polynomial.Monomial(eq.LeadingCoefficient, eq.Degree)) && ValueAt(term, n, start) is { } leading)
        {
            // eta(2k) = (1 - 2^{1-2k}) zeta(2k); "leading" fixes the sign of the alternation
            var degree = eq.Degree;
            var cst = ep[0] / eq.LeadingCoefficient;
            var odd = (start % 2 == 1 ? leading : -leading) / (cst / BigInteger.Pow(start, degree)); // +1 for (-1)^{n+1}
            var eta = Zeta(degree) * (1 - new Rational(1, BigInteger.Pow(2, degree - 1)));
            var partial = Rational.Zero;
            for (int k = 1; k < start; k++)
            {
                partial += new Rational(k % 2 == 1 ? 1 : -1, BigInteger.Pow(k, degree));
            }

            Steps.AddFormula("Alternating zeta series", $"\\sum_{{n\\ge1}} \\frac{{(-1)^{{n+1}}}}{{n^{{{degree}}}}} = {LatexFormatter.Format(eta)}\\,\\pi^{{{degree}}}", "eta function");
            return (C(odd * cst * eta) * Expression.Pow(Expression.Pi, C(degree)) - C(odd * cst * partial)).Tidy();
        }

        if (alt && RationalFunctions.TryParse(b, n, out var bp, out var bq) && bp.Degree == 0 && bq.Degree == 1)
        {
            var sign = (term.Substitute(n, C(start)).Tidy() is ConstantExpression { Value: var first } && first.IsNegative) ? -1 : 1;
            var cst = bp[0] / bq[1];
            var shift = bq[0] / bq[1];   // b = cst/(n + shift)
            if (shift == 0 && start == 1)
            {
                Steps.AddFormula("Alternating harmonic series", "\\sum_{n\\ge1} \\frac{(-1)^{n+1}}{n} = \\ln 2", "known series");
                return (sign * cst * Expression.Function("ln", C(2))).Tidy();
            }
            if (shift == new Rational(1, 2) && start == 0)
            {
                Steps.AddFormula("Leibniz series", "\\sum_{n\\ge0} \\frac{(-1)^{n}}{2n+1} = \\frac{\\pi}{4}", "known series");
                return (sign * cst * 2 * Expression.Pi / 4).Tidy();
            }
        }
        return null;
    }

    private static Rational? ValueAt(Expression e, string n, int k)
    {
        try { return e.Substitute(n, C(k)).Evaluate(EvaluationContext.Empty); }
        catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException or KeyNotFoundException) { return null; }
    }

    // ζ(2k)/π^{2k} = (-1)^{k+1} B_{2k} 2^{2k-1} / (2k)!
    private static Rational Zeta(int twoK) => twoK switch
    {
        2 => new Rational(1, 6),
        4 => new Rational(1, 90),
        6 => new Rational(1, 945),
        _ => new Rational(1, 9450),
    };

    // ---- power series ------------------------------------------------------------------------------------

    /// <summary>
    /// Radius and interval of convergence of the lacunary series $\sum_{n\ge k} a_n (x - x_0)^{pn}$ (only every $p$-th power,
    /// for example $\sum x^{2n}/4^n$): with $w = (x - x_0)^p$ the series $\sum a_n w^n$ has the radius $R_w$, so
    /// $R = R_w^{1/p}$; the end points $x_0 \pm R$ give $w = (\pm R)^p$, that is $R_w$ for both when $p$ is even and $\mp R_w$ on the left
    /// when $p$ is odd.
    /// </summary>
    public static ConvergenceRegion PowerSeries(Expression coefficient, Expression n, Expression center, int start, int power)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(power, 1);
        if (power == 1)
        {
            return PowerSeries(coefficient, n, center, start);
        }

        ConvergenceRegion w;
        using (Steps.Section($"Substitute w = (x - x_0)^{power}"))
        {
            w = PowerSeries(coefficient, n, C(0), start);
        }

        var c = RealValue.Of(center);
        if (w.Radius is null)
        {
            return new ConvergenceRegion(null, IntervalSet.All, null, null);
        }

        if (w.Radius.Value.IsZero)
        {
            return new ConvergenceRegion(w.Radius, IntervalSet.Points(c.Value), null, null);
        }

        var radius = RealValue.Of(PolynomialSystems.Normal(Expression.Pow(w.Radius.Value, C(new Rational(1, power)))));
        var left = power % 2 == 0 ? w.AtRight : w.AtLeft;
        var right = w.AtRight;
        var lo = PolynomialSystems.Normal(c.Value - radius.Value);
        var hi = PolynomialSystems.Normal(c.Value + radius.Value);
        var interval = IntervalSet.Of(new RealInterval(lo, left!.Convergence == Convergence.Convergent, hi, right!.Convergence == Convergence.Convergent));
        Steps.AddFormula("Radius and interval for the powers (x - x_0)^{pn}", $"R = R_w^{{1/{power}}} = {radius.ToLatex()},\\quad {interval.ToLatex()}", "interval of convergence");
        return new ConvergenceRegion(radius, interval, left, right);
    }

    /// <summary>Radius and interval of convergence of $\sum_{n\ge k} a_n (x - x_0)^n$ (see <see cref="SeriesAnalysis"/>).</summary>
    public static ConvergenceRegion PowerSeries(Expression coefficient, Expression n, Expression center, int start = 0)
    {
        ArgumentNullException.ThrowIfNull(coefficient);
        var v = VariableNames.Of(n);
        var a = coefficient.Tidy();
        Steps.AddFormula("Power series", $"\\sum_{{{v}={start}}}^{{\\infty}} {a.ToLatex()} \\cdot (x - {center.ToLatex()})^{{{v}}}");
        RealValue? radius = null;
        bool infinite = false, zero = false;
        if (Ratio(a, v) is { } q)
        {
            var abs = Abs(q, v);
            var l = Limit(abs, v);
            if (l.IsFinite)
            {
                if (l.IsZero) { infinite = true; Steps.AddFormula("Ratio formula", "\\lim\\left|\\frac{a_{n+1}}{a_n}\\right| = 0 \\Rightarrow R = \\infty", "ratio formula"); }
                else
                {
                    radius = RealValue.Of(PolynomialSystems.Normal(1 / l.Value!));
                    Steps.AddFormula("Ratio formula", $"R = \\lim\\left|\\frac{{a_n}}{{a_{{n+1}}}}\\right| = {radius.ToLatex()}", "ratio formula");
                }
            }
            else if (l.IsInfinite) { zero = true; Steps.AddFormula("Ratio formula", "\\lim\\left|\\frac{a_{n+1}}{a_n}\\right| = \\infty \\Rightarrow R = 0", "ratio formula"); }
        }
        if (radius is null && !infinite && !zero)
        {
            var root = Limit(Expression.Pow(Abs(a, v), C(Rational.One) / Expression.Variable(v)), v);
            if (root.IsFinite && root.IsZero)
            {
                infinite = true;
            }
            else if (root.IsFinite)
            {
                radius = RealValue.Of(PolynomialSystems.Normal(1 / root.Value!));
            }
            else if (root.IsInfinite)
            {
                zero = true;
            }
            else
            {
                throw new NotSupportedException("Neither the ratio nor the root formula gives the radius of convergence.");
            }

            Steps.AddFormula("Root formula (Cauchy–Hadamard)", $"R = \\frac{{1}}{{\\lim \\sqrt[n]{{|a_n|}}}} = {(infinite ? "\\infty" : zero ? "0" : radius!.ToLatex())}", "root formula");
        }
        var c = RealValue.Of(center);
        if (infinite)
        {
            return new ConvergenceRegion(null, IntervalSet.All, null, null);
        }

        if (zero)
        {
            return new ConvergenceRegion(RealValue.Of(0), IntervalSet.Points(c.Value), null, null);
        }
        // end points x0 ± R: Σ a_n (±R)^n
        SeriesTestResult End(int sign)
        {
            using (Steps.Section($"End point x = {(sign < 0 ? "x_0 - R" : "x_0 + R")}"))
            {
                Expression powR = Expression.Pow(radius!.Value, Expression.Variable(v));
                var term = sign < 0 ? a * Expression.Pow(C(-1), Expression.Variable(v)) * powR : a * powR;
                return TestCore(PolynomialSystems.Normal(term), v, start);
            }
        }
        var left = End(-1);
        var right = End(1);
        var lo = PolynomialSystems.Normal(c.Value - radius!.Value);
        var hi = PolynomialSystems.Normal(c.Value + radius.Value);
        var interval = IntervalSet.Of(new RealInterval(lo, left.Convergence == Convergence.Convergent, hi, right.Convergence == Convergence.Convergent));
        Steps.AddFormula("Interval of convergence", interval.ToLatex(), "interval of convergence");
        return new ConvergenceRegion(radius, interval, left, right);
    }

    private static Expression Abs(Expression e, string n)
    {
        var l = Limit(e, n);
        int s = l.Sign != 0 ? l.Sign : SampleSign(e, n);
        return s > 0 ? e : s < 0 ? (-e).Tidy() : Expression.Abs(e);
    }
}
