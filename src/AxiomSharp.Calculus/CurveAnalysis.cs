using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// Curve sketching of a function $y = f(x)$ of one real variable: domain, symmetry (even, odd, periodic, axis and point
/// symmetry), zeros, poles and removable gaps, asymptotes (vertical, horizontal, oblique), monotonicity and local extrema,
/// concavity and inflection points; plus tangent, normal, curvature, osculating circle and arc length.
/// </summary>
/// <remarks>
/// <para><b>Domain.</b> The conditions "denominator $\ne 0$", "radicand of an even root $\ge 0$", "argument of a logarithm
/// $\gt 0$", "argument of $\arcsin$/$\arccos$ in $[-1, 1]$", "$\cos u \ne 0$ for $\tan u$" are collected and solved with
/// <see cref="InequalitySolver"/>; conditions it does not support are solved by a sign chart over the zeros of the condition.</para>
/// <para><b>Zeros.</b> For rational functions $P/Q$ the real roots of the reduced numerator, exactly (rational roots, surds,
/// Cardano form; numerically isolated with a Sturm sequence only without a solution formula). Products, quotients, powers
/// and the elementary functions are split ($e^u \ne 0$, $\ln u = 0 \iff u = 1$, $\sin u = 0 \iff u = k\pi$, …); other
/// expressions are searched numerically on a window (default $[-10, 10]$, one period for periodic functions) and confirmed
/// exactly where the equation solver finds a closed form.</para>
/// <para><b>Asymptotes</b> come from one-sided limits at the excluded points and domain boundaries (vertical: an infinite
/// limit) and from $\lim_{x\to\pm\infty} f$ (horizontal), $m = \lim f(x)/x$, $n = \lim (f(x) - m x)$ (oblique), computed with
/// the algebra of limits (exact).</para>
/// <para><b>Extrema and inflection points.</b> The sign of $f'$ (and $f''$) is constant between consecutive critical points
/// (zeros and points where the derivative does not exist), so one sample point per interval decides monotonicity
/// (concavity). A stationary point is classified by the higher-derivative test: the first non-vanishing derivative
/// $f^{(k)}(x_0)$, $k \ge 2$, gives a minimum ($k$ even, $f^{(k)} \gt 0$), a maximum ($k$ even, $f^{(k)} \lt 0$) or a
/// saddle point ($k$ odd). Points without derivative are classified by the sign change of $f'$ (first-derivative test).</para>
/// <para>The complete discussion is reported as <see cref="Steps"/>.</para>
/// </remarks>
public static class CurveAnalysis
{
    /// <summary>Result of a complete curve discussion (see <see cref="CurveAnalysis"/>).</summary>
    public sealed class FunctionAnalysis
    {
        /// <summary>The analysed function $f$.</summary>
        public Expression? Function { get; set; }
        /// <summary>Name of the independent variable.</summary>
        public string? Variable { get; set; }
        /// <summary>The domain as a union of intervals (restricted to <see cref="SearchInterval"/> if that is set).</summary>
        public IntervalSet Domain { get; set; } = IntervalSet.All;
        /// <summary>The conditions that define the domain, as LaTeX.</summary>
        public List<string> DomainConditions { get; set; } = new();
        /// <summary>Zeros $f(x) = 0$, sorted.</summary>
        public List<ZeroInfo> Zeros { get; set; } = new();
        /// <summary>The $y$-intercept $f(0)$, if $0$ lies in the domain.</summary>
        public RealValue? YIntercept { get; set; }
        /// <summary>Poles (points with an infinite one-sided limit).</summary>
        public List<PoleInfo> Poles { get; set; } = new();
        /// <summary>Removable gaps: excluded points where the limit exists.</summary>
        public List<GapInfo> Gaps { get; set; } = new();
        /// <summary>Local extrema and saddle points.</summary>
        public List<ExtremumInfo> Extrema { get; set; } = new();
        /// <summary>Inflection points.</summary>
        public List<InflectionPointInfo> InflectionPoints { get; set; } = new();
        /// <summary>Asymptotes of the graph.</summary>
        public List<AsymptoteInfo> Asymptotes { get; set; } = new();
        /// <summary>Symmetry properties.</summary>
        public SymmetryInfo Symmetry { get; set; } = new();
        /// <summary>Maximal intervals of strict monotonicity.</summary>
        public List<MonotonicityInterval> Monotonicity { get; set; } = new();
        /// <summary>Maximal intervals of convexity / concavity.</summary>
        public List<ConcavityInterval> Concavity { get; set; } = new();
        /// <summary>
        /// The interval on which zeros were searched numerically ($[-10, 10]$, one period, or the given window), or <c>null</c>
        /// if all zeros were found exactly on the whole real line. Points outside it are not reported.
        /// </summary>
        public (Rational Start, Rational End)? SearchInterval { get; set; }
        /// <summary>True if every reported point is exact (no numerical root isolation).</summary>
        public bool IsExact { get; set; } = true;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static FunctionAnalysis AnalyzeFunction(Expression f, VariableExpression variable)
        => SymbolIsolation.Distinct(f, variable, (e, name) => AnalyzeFunction(e, name));

    /// <summary>Complete curve discussion of $f$ (see <see cref="CurveAnalysis"/>).</summary>
    public static FunctionAnalysis AnalyzeFunction(Expression f, string variable) => AnalyzeFunction(f, (Expression)Expression.Variable(variable));

    /// <summary>
    /// Complete curve discussion of $f$. Zeros that cannot be found by algebra are searched on
    /// [<paramref name="windowStart"/>, <paramref name="windowEnd"/>] (default $[-10, 10]$, one period $[0, T]$ for periodic
    /// functions).
    /// </summary>
    public static FunctionAnalysis AnalyzeFunction(Expression f, Expression variable, Rational? windowStart = null, Rational? windowEnd = null)
    {
        ArgumentNullException.ThrowIfNull(f);
        var d = new Discussion(f.Tidy(), VariableNames.Of(variable), windowStart, windowEnd);
        return d.Run();
    }

    /// <summary>The domain of $f$ (see <see cref="CurveAnalysis"/>).</summary>
    public static IntervalSet Domain(Expression f, Expression variable)
        => new Discussion(f.Tidy(), VariableNames.Of(variable), null, null).ComputeDomain(f.Tidy(), report: true).Set;

    /// <summary>
    /// The domain of $f$ intersected with $[a, b]$; conditions without an algebraic solution (for example $\cos x \ne 0$) are solved
    /// on $[a, b]$ instead of the default window $[-10, 10]$.
    /// </summary>
    public static IntervalSet Domain(Expression f, Expression variable, Rational windowStart, Rational windowEnd)
    {
        ArgumentNullException.ThrowIfNull(f);
        if (windowStart > windowEnd)
        {
            (windowStart, windowEnd) = (windowEnd, windowStart);
        }

        var set = new Discussion(f.Tidy(), VariableNames.Of(variable), windowStart, windowEnd).ComputeDomain(f.Tidy(), report: false).Set;
        return set.Intersect(IntervalSet.Of(RealInterval.Closed(Expression.Constant(windowStart), Expression.Constant(windowEnd))));
    }

    /// <summary>The real zeros of $f$ in its domain (see <see cref="CurveAnalysis"/>).</summary>
    public static List<RealValue> Zeros(Expression f, Expression variable)
    {
        var d = new Discussion(f.Tidy(), VariableNames.Of(variable), null, null);
        var domain = d.ComputeDomain(f.Tidy(), report: false).Set;
        return d.ZerosOf(f.Tidy()).Points.Select(z => z.Point).Where(p => Discussion.InSet(domain, p)).ToList();
    }

    // ---- curve discussion at a point --------------------------------------------------------------------

    /// <summary>Tangent line $y = f(x_0) + f'(x_0)\,(x - x_0)$ at $x_0$.</summary>
    public static Expression Tangent(Expression f, Expression variable, Expression x0)
    {
        var x = VariableNames.Of(variable);
        var y0 = f.Substitute(x, x0).Tidy();
        var m = Antiderivatives.Quiet(() => f.Differentiate(x)).Substitute(x, x0).Tidy();
        var t = (y0 + m * (variable - x0)).Tidy();
        Steps.AddFormula("Tangent line", $"y = f(x_0) + f'(x_0)(x - x_0) = {t.ToLatex()}", "tangent");
        return t;
    }

    /// <summary>
    /// Normal line $y = f(x_0) - \frac{1}{f'(x_0)}(x - x_0)$ at $x_0$, or <c>null</c> if $f'(x_0) = 0$ (then the normal is the
    /// vertical line $x = x_0$).
    /// </summary>
    public static Expression? Normal(Expression f, Expression variable, Expression x0)
    {
        var x = VariableNames.Of(variable);
        var y0 = f.Substitute(x, x0).Tidy();
        var m = Antiderivatives.Quiet(() => f.Differentiate(x)).Substitute(x, x0).Tidy();
        if (LimitAlgebra.Approximate(m) is { } mv && Rational.Abs(mv) < LimitAlgebra.ZeroTolerance)
        {
            Steps.AddFormula("Horizontal tangent: the normal is vertical", $"x = {x0.ToLatex()}", "normal");
            return null;
        }
        var n = (y0 - (variable - x0) / m).Tidy();
        Steps.AddFormula("Normal line", $"y = f(x_0) - \\frac{{1}}{{f'(x_0)}}(x - x_0) = {n.ToLatex()}", "normal");
        return n;
    }

    /// <summary>Signed curvature $\kappa = \dfrac{f''}{(1 + f'^2)^{3/2}}$ of the graph (positive where the graph is convex).</summary>
    public static Expression Curvature(Expression f, Expression variable)
    {
        var x = VariableNames.Of(variable);
        var d1 = Antiderivatives.Quiet(() => f.Differentiate(x)).Tidy();
        var d2 = Antiderivatives.Quiet(() => d1.Differentiate(x)).Tidy();
        var k = (d2 / Expression.Pow(1 + d1 * d1, Expression.Constant(new Rational(3, 2)))).Tidy();
        Steps.AddFormula("Curvature of a graph", $"\\kappa = \\frac{{f''}}{{(1 + f'^{{2}})^{{3/2}}}} = {k.ToLatex()}", "curvature");
        return k;
    }

    /// <summary>Signed curvature $\kappa = \dfrac{\dot x\ddot y - \dot y\ddot x}{(\dot x^2 + \dot y^2)^{3/2}}$ of a parametric curve.</summary>
    public static Expression ParametricCurvature(Expression xt, Expression yt, Expression parameter)
    {
        var t = VariableNames.Of(parameter);
        var (x1, x2, y1, y2) = ParametricDerivatives(xt, yt, t);
        var k = ((x1 * y2 - y1 * x2) / Expression.Pow(x1 * x1 + y1 * y1, Expression.Constant(new Rational(3, 2)))).Tidy();
        Steps.AddFormula("Curvature of a parametric curve", $"\\kappa = \\frac{{\\dot x\\ddot y - \\dot y\\ddot x}}{{(\\dot x^{{2}} + \\dot y^{{2}})^{{3/2}}}} = {k.ToLatex()}", "curvature");
        return k;
    }

    /// <summary>
    /// Osculating circle of the graph at $x_0$: radius $\rho = 1/|\kappa|$ and centre
    /// $\xi = x_0 - \dfrac{f'(1 + f'^2)}{f''}$, $\eta = f + \dfrac{1 + f'^2}{f''}$.
    /// </summary>
    /// <exception cref="ArgumentException">$f''(x_0) = 0$ (the curvature vanishes, there is no osculating circle).</exception>
    public static OsculatingCircle OsculatingCircle(Expression f, Expression variable, Expression x0)
    {
        var x = VariableNames.Of(variable);
        var d1 = Antiderivatives.Quiet(() => f.Differentiate(x));
        var d2 = Antiderivatives.Quiet(() => d1.Differentiate(x));
        var y0 = f.Substitute(x, x0).Tidy();
        var p = d1.Substitute(x, x0).Tidy();
        var q = d2.Substitute(x, x0).Tidy();
        return Circle(x0, y0, Expression.Constant(Rational.One), p, Expression.Constant(Rational.Zero), q);
    }

    /// <summary>Osculating circle of the parametric curve $(x(t), y(t))$ at $t_0$.</summary>
    public static OsculatingCircle ParametricOsculatingCircle(Expression xt, Expression yt, Expression parameter, Expression t0)
    {
        var t = VariableNames.Of(parameter);
        var (x1, x2, y1, y2) = ParametricDerivatives(xt, yt, t);
        Expression At(Expression e) => e.Substitute(t, t0).Tidy();
        return Circle(At(xt), At(yt), At(x1), At(y1), At(x2), At(y2));
    }

    // centre = (x, y) + (ẋ² + ẏ²)/(ẋÿ - ẏẍ) · (-ẏ, ẋ), radius = (ẋ² + ẏ²)^{3/2}/|ẋÿ - ẏẍ|
    private static OsculatingCircle Circle(Expression x, Expression y, Expression x1, Expression y1, Expression x2, Expression y2)
    {
        var speed2 = (x1 * x1 + y1 * y1).Tidy();
        var cross = (x1 * y2 - y1 * x2).Tidy();
        if (LimitAlgebra.Approximate(cross) is not { } cv || Rational.Abs(cv) < LimitAlgebra.ZeroTolerance)
        {
            throw new ArgumentException("The curvature vanishes at this point; there is no osculating circle.");
        }

        var kappa = (cross / Expression.Pow(speed2, Expression.Constant(new Rational(3, 2)))).Tidy();
        var radius = (Expression.Pow(speed2, Expression.Constant(new Rational(3, 2))) / Expression.Abs(cross)).Tidy();
        var cx = (x - speed2 * y1 / cross).Tidy();
        var cy = (y + speed2 * x1 / cross).Tidy();
        Steps.AddFormula("Curvature at the point", $"\\kappa = {kappa.ToLatex()}", "curvature");
        Steps.AddFormula("Radius of curvature", $"\\rho = \\frac{{1}}{{|\\kappa|}} = {radius.ToLatex()}", "radius of curvature");
        Steps.AddFormula("Centre of curvature", $"(\\xi, \\eta) = \\left({cx.ToLatex()}, {cy.ToLatex()}\\right)", "centre of curvature");
        return new OsculatingCircle(cx, cy, radius, kappa);
    }

    private static (Expression X1, Expression X2, Expression Y1, Expression Y2) ParametricDerivatives(Expression xt, Expression yt, string t)
    {
        var x1 = Antiderivatives.Quiet(() => xt.Differentiate(t)).Tidy();
        var y1 = Antiderivatives.Quiet(() => yt.Differentiate(t)).Tidy();
        var x2 = Antiderivatives.Quiet(() => x1.Differentiate(t)).Tidy();
        var y2 = Antiderivatives.Quiet(() => y1.Differentiate(t)).Tidy();
        return (x1, x2, y1, y2);
    }

    /// <summary>Arc length $s = \int_a^b \sqrt{1 + f'(x)^2}\,dx$ of the graph between $a$ and $b$.</summary>
    public static ArcLengthResult ArcLength(Expression f, Expression variable, Expression a, Expression b)
    {
        var x = VariableNames.Of(variable);
        var d1 = Antiderivatives.Quiet(() => f.Differentiate(x)).Tidy();
        var integrand = Expression.Sqrt((1 + d1 * d1).Tidy());
        Steps.AddFormula("Arc length of a graph", $"s = \\int_{{{a.ToLatex()}}}^{{{b.ToLatex()}}} \\sqrt{{1 + f'(x)^{{2}}}}\\,dx", "arc length");
        return Length(integrand, x, a, b);
    }

    /// <summary>Arc length $s = \int_a^b \sqrt{\dot x^2 + \dot y^2}\,dt$ of a parametric curve.</summary>
    public static ArcLengthResult ParametricArcLength(Expression xt, Expression yt, Expression parameter, Expression a, Expression b)
    {
        var t = VariableNames.Of(parameter);
        var (x1, _, y1, _) = ParametricDerivatives(xt, yt, t);
        var integrand = Expression.Sqrt((x1 * x1 + y1 * y1).Tidy());
        Steps.AddFormula("Arc length of a parametric curve", $"s = \\int_{{{a.ToLatex()}}}^{{{b.ToLatex()}}} \\sqrt{{\\dot x^{{2}} + \\dot y^{{2}}}}\\,dt", "arc length");
        return Length(integrand, t, a, b);
    }

    private static ArcLengthResult Length(Expression integrand, string x, Expression a, Expression b)
    {
        var simplified = SimplifyRoot(integrand, x, a, b);
        var F = Antiderivatives.Quiet(() => Antiderivatives.TryIntegrate(simplified, x));
        if (F is not null)
        {
            var exact = (F.Substitute(x, b) - F.Substitute(x, a)).Tidy();
            if (LimitAlgebra.Approximate(exact) is { } v)
            {
                Steps.AddFormula("Antiderivative of the integrand", $"\\int {simplified.ToLatex()}\\,d{x} = {F.ToLatex()}", "fundamental theorem");
                Steps.AddFormula("Arc length", $"s = {exact.ToLatex()}");
                return new ArcLengthResult(exact, v, true);
            }
        }
        var lo = LimitAlgebra.Approximate(a.Tidy()) ?? throw new ArgumentException("The bounds must be numbers.", nameof(a));
        var hi = LimitAlgebra.Approximate(b.Tidy()) ?? throw new ArgumentException("The bounds must be numbers.", nameof(b));
        var numeric = NumericalIntegration.AdaptiveSimpsonsRule(integrand, x, lo, hi).Value;
        Steps.AddValue("No antiderivative found: adaptive Simpson rule", "s", numeric, approximate: true);
        return new ArcLengthResult(null, numeric, false);
    }

    // sqrt(u) with u = v² for a rational function v without sign change on (a, b): sqrt(u) = ±v
    private static Expression SimplifyRoot(Expression root, string x, Expression a, Expression b)
    {
        if (root is not PowerExpression { Exponent: ConstantExpression { Value: var h } } pw || h != new Rational(1, 2))
        {
            return root;
        }

        if (!RationalFunctions.TryParse(pw.Base, x, out var num, out var den))
        {
            return root;
        }

        if (SquareRoot(num) is not { } sn || SquareRoot(den) is not { } sd)
        {
            return root;
        }

        if (LimitAlgebra.Approximate(a.Tidy()) is not { } lo || LimitAlgebra.Approximate(b.Tidy()) is not { } hi)
        {
            return root;
        }

        if (lo > hi)
        {
            (lo, hi) = (hi, lo);
        }

        foreach (var poly in new[] { sn, sd })
        {
            foreach (var (r, _) in RealNumbers.RealRoots(poly))
            {
                if (r.Approximation > lo && r.Approximation < hi)
                {
                    return root;
                }
            }
        }

        var mid = (lo + hi) / 2;
        var sign = (sn.Evaluate(mid) / sd.Evaluate(mid)).Numerator.Sign;
        var v = RationalFunctions.ToExpression(sign < 0 ? -sn : sn, sd, Expression.Variable(x));
        Steps.AddFormula("The radicand is a perfect square", $"{root.ToLatex()} = {v.ToLatex()}", "perfect square");
        return v;
    }

    private static Polynomial<Rational>? SquareRoot(Polynomial<Rational> p)
    {
        if (p.Degree % 2 != 0 || !p.LeadingCoefficient.IsPositive)
        {
            return null;
        }

        if (!AlgebraicRoots.IsSquare(p.LeadingCoefficient, out var lc))
        {
            return null;
        }
        // Newton-like coefficient recursion for r with r² = p
        int n = p.Degree / 2;
        var r = new Rational[n + 1];
        Array.Fill(r, Rational.Zero);
        r[n] = lc;
        for (int k = n - 1; k >= 0; k--)
        {
            // coefficient of x^{n+k} in r²: 2 r_n r_k + sum_{i+j=n+k, k<i,j<n} r_i r_j
            var s = p[n + k];
            for (int i = k + 1; i < n; i++)
            {
                int j = n + k - i;
                if (j > k && j < n + 1 && j != n)
                {
                    s -= r[i] * r[j];
                }
            }
            r[k] = s / (2 * r[n]);
        }
        var poly = Polynomial.Of(r);
        return (poly * poly).Equals(p) ? poly : null;
    }

    // ==== the discussion ===================================================================================

    internal sealed class Discussion(Expression f, string x, Rational? windowStart, Rational? windowEnd)
    {
        private readonly Expression _f = f;
        private readonly string _x = x;
        private Rational _lo = windowStart ?? -10, _hi = windowEnd ?? 10;
        private bool _windowUsed;
        private bool _exact = true;
        private readonly FunctionAnalysis _a = new() { Function = f, Variable = x };

        public FunctionAnalysis Run()
        {
            Steps.AddFormula("Curve discussion", $"f({_x}) = {_f.ToLatex()}");
            var d1 = Derivative(_f);
            var d2 = Derivative(d1);

            using (Steps.Section("Symmetry and periodicity"))
            {
                if (Period() is { } period && windowStart is null && windowEnd is null)
                {
                    _a.Symmetry.Period = period.Value;
                    _lo = Rational.Zero;
                    _hi = RationalMath.Round(period.Approximation, 40);
                    _windowUsed = true;
                    Steps.AddFormula("Periodic function: discuss one period", $"f(x + T) = f(x), \\quad T = {period.ToLatex()}", "periodicity");
                }
            }

            using (Steps.Section("Domain"))
            {
                var (set, conditions) = ComputeDomain(_f, report: true);
                _a.Domain = set;
                _a.DomainConditions = conditions;
            }
            var domain = _a.Domain;

            using (Steps.Section("Symmetry"))
            {
                _a.Symmetry.IsEven = IsIdentity(_f.Substitute(_x, -Expression.Variable(_x)) - _f, domain);
                _a.Symmetry.IsOdd = !_a.Symmetry.IsEven && IsIdentity(_f.Substitute(_x, -Expression.Variable(_x)) + _f, domain);
                if (_a.Symmetry.IsEven)
                {
                    Steps.AddFormula("f(-x) = f(x): the graph is symmetric to the y-axis", "f(-x) = f(x)", "even function");
                }
                else if (_a.Symmetry.IsOdd)
                {
                    Steps.AddFormula("f(-x) = -f(x): the graph is symmetric to the origin", "f(-x) = -f(x)", "odd function");
                    _a.Symmetry.HasPointSymmetry = true;
                    _a.Symmetry.SymmetryCenter = (Expression.Constant(Rational.Zero), Expression.Constant(Rational.Zero));
                }
                else
                {
                    Steps.Add("Neither f(-x) = f(x) nor f(-x) = -f(x)", null, "no symmetry to the axis or the origin");
                }
            }

            using (Steps.Section("Zeros and y-intercept"))
            {
                var zs = ZerosOf(_f);
                foreach (var (p, m) in zs.Points.Where(z => InSet(domain, z.Point)))
                {
                    var sign = m is { } k ? k % 2 == 1 : SignChanges(_f, p, domain);
                    _a.Zeros.Add(new ZeroInfo(p, m, sign));
                    Steps.AddFormula(m is > 1 ? $"Zero of multiplicity {m}" : "Zero", $"{_x}_0 = {p.ToLatex()}", sign ? "sign change" : "touching zero");
                    _exact &= p.IsExact;
                }
                if (_a.Zeros.Count == 0)
                {
                    Steps.Add("No zeros", null);
                }

                if (InSet(domain, RealValue.Of(0)) && RealNumbers.At(_f, _x, RealValue.Of(0)) is { } y0)
                {
                    _a.YIntercept = y0;
                    Steps.AddFormula("y-intercept", $"f(0) = {y0.ToLatex()}");
                }
            }

            using (Steps.Section("Poles, gaps and asymptotes"))
            {
                Boundaries(domain);
                AtInfinity(domain);
            }

            var dom1 = ComputeDomain(d1, report: false).Set.Intersect(domain);
            using (Steps.Section("First derivative: monotonicity and extrema"))
            {
                Steps.AddFormula("First derivative", $"f'({_x}) = {d1.ToLatex()}", "differentiation");
                var stationary = ZerosOf(d1).Points.Select(z => z.Point).Where(p => Interior(domain, p)).ToList();
                var singular = Excluded(dom1, domain);
                var chart = Chart(d1, domain, stationary.Concat(singular));
                _a.Monotonicity = chart.Select(c => new MonotonicityInterval
                {
                    Start = c.Lo?.Value,
                    End = c.Hi?.Value,
                    IsIncreasing = c.Sign > 0,
                    IsDecreasing = c.Sign < 0,
                }).ToList();
                foreach (var c in chart)
                {
                    Steps.AddFormula(c.Sign > 0 ? "f' > 0: strictly increasing" : c.Sign < 0 ? "f' < 0: strictly decreasing" : "f' = 0: constant",
                        IntervalLatex(c.Lo, c.Hi), "monotonicity criterion");
                }

                foreach (var p in stationary)
                {
                    ClassifyStationary(d1, p);
                }

                foreach (var p in singular)
                {
                    ClassifyBySignChange(p, _a.Monotonicity);
                }

                _a.Extrema.Sort((u, v) => u.X!.CompareTo(v.X));
            }

            var dom2 = ComputeDomain(d2, report: false).Set.Intersect(dom1);
            using (Steps.Section("Second derivative: concavity and inflection points"))
            {
                Steps.AddFormula("Second derivative", $"f''({_x}) = {d2.ToLatex()}", "differentiation");
                var flat = ZerosOf(d2).Points.Select(z => z.Point).Where(p => Interior(domain, p)).ToList();
                var singular = Excluded(dom2, domain);
                var chart = Chart(d2, domain, flat.Concat(singular));
                _a.Concavity = chart.Select(c => new ConcavityInterval
                {
                    Start = c.Lo?.Value,
                    End = c.Hi?.Value,
                    IsConvex = c.Sign > 0,
                    IsConcave = c.Sign < 0,
                }).ToList();
                foreach (var c in chart)
                {
                    Steps.AddFormula(c.Sign > 0 ? "f'' > 0: convex (curved upwards)" : c.Sign < 0 ? "f'' < 0: concave (curved downwards)" : "f'' = 0: straight",
                        IntervalLatex(c.Lo, c.Hi), "convexity criterion");
                }

                foreach (var p in flat.Concat(singular).OrderBy(p => p))
                {
                    if (!ConcavityChanges(p))
                    {
                        continue;
                    }

                    var y = RealNumbers.At(_f, _x, p);
                    var slope = RealNumbers.At(d1, _x, p);
                    _a.InflectionPoints.Add(new InflectionPointInfo
                    {
                        Point = p.Value,
                        Value = y?.Value,
                        IsInflectionPoint = true,
                        X = p,
                        Y = y,
                        Slope = slope,
                        IsSaddlePoint = slope is { Sign: 0 },
                    });
                    Steps.AddFormula(slope is { Sign: 0 } ? "Saddle point (inflection point with horizontal tangent)" : "Inflection point: f'' changes sign",
                        $"W\\left({p.ToLatex()}, {y?.ToLatex()}\\right)", "sign change of f''");
                }
            }

            using (Steps.Section("Further symmetry"))
            {
                FurtherSymmetry(domain);
            }

            _a.IsExact = _exact;
            if (_windowUsed)
            {
                _a.SearchInterval = (_lo, _hi);
            }

            if (_windowUsed)
            {
                Steps.AddFormula("Zeros were searched on a finite interval", $"[{LatexFormatter.Format(_lo)}, {LatexFormatter.Format(_hi)}]", "search interval");
            }

            return _a;
        }

        private Expression Derivative(Expression g)
        {
            var d = Antiderivatives.Quiet(() => g.Differentiate(_x)).Tidy();
            var n = TrigRationalNormalizer.Normalize(d);
            return ExpressionTidy.Size(n) <= ExpressionTidy.Size(d) + 4 ? n : d;
        }

        // ---- domain --------------------------------------------------------------------------------

        private readonly record struct Condition(Expression U, InequalityKind Kind);

        public (IntervalSet Set, List<string> Conditions) ComputeDomain(Expression g, bool report)
        {
            var conditions = new List<Condition>();
            Collect(g, conditions);
            var latex = new List<string>();
            var set = IntervalSet.All;
            foreach (var c in conditions.Distinct())
            {
                var tex = $"{c.U.ToLatex()} {Symbol(c.Kind)} 0";
                latex.Add(tex);
                var s = Solve(c);
                if (report)
                {
                    Steps.AddFormula($"Condition {tex}", $"{_x} \\in {s.ToLatex()}", "domain condition");
                }

                set = set.Intersect(s);
            }
            if (_windowUsed)
            {
                set = set.Intersect(IntervalSet.Of(RealInterval.Closed(Expression.Constant(_lo), Expression.Constant(_hi))));
            }

            if (report)
            {
                Steps.AddFormula(conditions.Count == 0 ? "No restrictions: defined for all real numbers" : "Domain", $"D = {(set.IsAll ? "\\mathbb{R}" : set.ToLatex())}", "domain");
            }

            return (set, latex);
        }

        private static string Symbol(InequalityKind k) => k switch
        {
            InequalityKind.Greater => ">",
            InequalityKind.GreaterOrEqual => "\\ge",
            InequalityKind.Less => "<",
            InequalityKind.LessOrEqual => "\\le",
            _ => "\\ne",
        };

        private void Collect(Expression e, List<Condition> list)
        {
            switch (e)
            {
                case DivideExpression d when d.Right.GetVariables().Contains(_x):
                    list.Add(new(d.Right.Tidy(), InequalityKind.NotEqual));
                    break;
                case PowerExpression { Exponent: ConstantExpression { Value: var r } } p when p.Base.GetVariables().Contains(_x):
                    if (!r.IsInteger && r.Denominator.IsEven)
                    {
                        list.Add(new(p.Base.Tidy(), r.IsNegative ? InequalityKind.Greater : InequalityKind.GreaterOrEqual));
                    }
                    else if (r.IsNegative)
                    {
                        list.Add(new(p.Base.Tidy(), InequalityKind.NotEqual));
                    }
                    else if (!r.IsInteger)
                    {
                        list.Add(new(p.Base.Tidy(), InequalityKind.GreaterOrEqual));
                    }

                    break;
                case PowerExpression p when p.Exponent.GetVariables().Contains(_x) && p.Base.GetVariables().Contains(_x):
                    list.Add(new(p.Base.Tidy(), InequalityKind.Greater));
                    break;
                case FunctionExpression fn when fn.Argument.GetVariables().Contains(_x):
                    {
                        var u = fn.Argument.Tidy();
                        switch (fn.FunctionName)
                        {
                            case "sqrt": list.Add(new(u, InequalityKind.GreaterOrEqual)); break;
                            case "ln" or "log" or "log10" or "lg" or "log2" or "ld" or "lb": list.Add(new(u, InequalityKind.Greater)); break;
                            case "arcsin" or "arccos" or "asin" or "acos":
                                list.Add(new((1 - u).Tidy(), InequalityKind.GreaterOrEqual));
                                list.Add(new((1 + u).Tidy(), InequalityKind.GreaterOrEqual));
                                break;
                            case "arcosh" or "acosh" or "arccosh": list.Add(new((u - 1).Tidy(), InequalityKind.GreaterOrEqual)); break;
                            case "artanh" or "atanh" or "arctanh":
                                list.Add(new((1 - u).Tidy(), InequalityKind.Greater));
                                list.Add(new((1 + u).Tidy(), InequalityKind.Greater));
                                break;
                            case "tan" or "sec": list.Add(new(Expression.Cos(u), InequalityKind.NotEqual)); break;
                            case "cot" or "csc": list.Add(new(Expression.Sin(u), InequalityKind.NotEqual)); break;
                            case "coth" or "csch": list.Add(new(u, InequalityKind.NotEqual)); break;
                        }
                        break;
                    }
            }
            foreach (var c in e.GetChildren())
            {
                Collect(c, list);
            }
        }

        private IntervalSet Solve(Condition c)
        {
            if (!HasTranscendental(c.U))
            {
                try
                {
                    var r = Antiderivatives.Quiet(() => InequalitySolver.Solve(c.U, c.Kind, Expression.Constant(Rational.Zero), _x));
                    _exact &= r.IsExact;
                    return r.Solution;
                }
                catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidOperationException or ArithmeticException)
                {
                }
            }
            return SignChart(c.U, c.Kind);
        }

        private bool HasTranscendental(Expression e) =>
            e is FunctionExpression { FunctionName: not ("abs" or "sqrt") } fn && fn.GetVariables().Contains(_x)
            || (e is PowerExpression { Exponent: var ex } && ex.GetVariables().Contains(_x))
            || e.GetChildren().Any(HasTranscendental);

        // solution set of u R 0 from the zeros of u and the sign of u between them
        private IntervalSet SignChart(Expression u, InequalityKind kind)
        {
            var zeros = ZerosOf(u);
            var points = zeros.Points.Select(z => z.Point).Distinct().OrderBy(p => p).ToList();
            RealValue? lo = zeros.Global ? null : RealValue.Of(_lo);
            RealValue? hi = zeros.Global ? null : RealValue.Of(_hi);
            points = points.Where(p => (lo is null || p.CompareTo(lo) > 0) && (hi is null || p.CompareTo(hi) < 0)).ToList();
            var cuts = new List<RealValue?> { lo };
            cuts.AddRange(points);
            cuts.Add(hi);
            var intervals = new List<RealInterval>();
            bool allowZero = kind is InequalityKind.GreaterOrEqual or InequalityKind.LessOrEqual;
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                var sample = RealNumbers.Between(cuts[i]?.Approximation, cuts[i + 1]?.Approximation);
                if (RealNumbers.ValueAt(u, _x, sample) is not { } v)
                {
                    continue;
                }

                int s = v.Numerator.Sign;
                bool ok = kind switch
                {
                    InequalityKind.Greater or InequalityKind.GreaterOrEqual => s > 0,
                    InequalityKind.Less or InequalityKind.LessOrEqual => s < 0,
                    _ => s != 0,
                };
                if (ok)
                {
                    intervals.Add(new RealInterval(cuts[i]?.Value, i == 0 && lo is not null, cuts[i + 1]?.Value, i + 2 == cuts.Count && hi is not null));
                }
            }
            var set = IntervalSet.Of(intervals);
            if (allowZero)
            {
                set = set.Union(IntervalSet.Points(points.Select(p => p.Value)));
            }

            if (!zeros.Global)
            {
                _windowUsed = true;
            }

            return set;
        }

        internal static bool InSet(IntervalSet set, RealValue p)
        {
            foreach (var i in set.Intervals)
            {
                int lower = i.Lower is null ? 1 : p.CompareTo(RealValue.Of(i.Lower));
                int upper = i.Upper is null ? -1 : p.CompareTo(RealValue.Of(i.Upper));
                if ((lower > 0 || (lower == 0 && i.LowerClosed)) && (upper < 0 || (upper == 0 && i.UpperClosed)))
                {
                    return true;
                }
            }
            return false;
        }

        // inside the domain and not an end point of one of its intervals
        private static bool Interior(IntervalSet set, RealValue p)
            => set.Intervals.Any(i => (i.Lower is null || p.CompareTo(RealValue.Of(i.Lower)) > 0) && (i.Upper is null || p.CompareTo(RealValue.Of(i.Upper)) < 0));

        // interior points of `outer` that are missing from `inner` (finite end points of inner's intervals)
        private static List<RealValue> Excluded(IntervalSet inner, IntervalSet outer)
        {
            var list = new List<RealValue>();
            foreach (var i in inner.Intervals)
            {
                foreach (var e in new[] { i.Lower, i.Upper })
                {
                    if (e is not null && RealValue.Of(e) is var p && Interior(outer, p) && !InSet(inner, p) && !list.Any(q => q.SameAs(p)))
                    {
                        list.Add(p);
                    }
                }
            }

            return list;
        }

        // ---- zeros -------------------------------------------------------------------------------------

        internal sealed record ZeroSet(List<(RealValue Point, int? Multiplicity)> Points, bool Global);

        public ZeroSet ZerosOf(Expression g)
        {
            g = g.Tidy();
            if (!g.GetVariables().Contains(_x))
            {
                return new([], true);
            }

            if (RationalFunctions.TryParse(g, _x, out var p, out _))
            {
                return new(RealNumbers.RealRoots(p).Select(r => (r.Root, (int?)r.Multiplicity)).ToList(), true);
            }

            switch (g)
            {
                case NegateExpression n: return ZerosOf(n.Operand);
                case MultiplyExpression m: return Union(ZerosOf(m.Left), ZerosOf(m.Right));
                case DivideExpression d: return Drop(ZerosOf(d.Left));
                case PowerExpression { Exponent: ConstantExpression { Value: var r } } pw:
                    return r.IsPositive ? Drop(ZerosOf(pw.Base)) : new([], true);
                case PowerExpression pw when pw.Exponent.GetVariables().Contains(_x):
                    return new([], true); // b^e = e^{e ln b} > 0
                case FunctionExpression fn when fn.GetType() == typeof(FunctionExpression):
                    {
                        var u = fn.Argument;
                        switch (fn.FunctionName)
                        {
                            case "exp" or "cosh": return new([], true);
                            case "ln" or "log": return Drop(ZerosOf(u - 1));
                            case "sqrt" or "abs" or "sinh" or "tanh" or "arctan" or "atan" or "arsinh" or "asinh" or "erf" or "arcsin" or "asin" or "artanh" or "atanh":
                                return Drop(ZerosOf(u));
                            case "arccos" or "acos": return Drop(ZerosOf(u - 1));
                            case "sin" or "tan" or "cos" or "cot" when Linear(u) is { } lin:
                                return Trigonometric(fn.FunctionName, lin.A, lin.B);
                        }
                        break;
                    }
            }
            if (CommonFactor(g) is { } factored)
            {
                return factored;
            }

            if (Isolate(SeparateRationalPart(g)) is { } isolated)
            {
                return isolated;
            }

            return Numeric(g);
        }

        // additive terms with signs
        private static void Terms(Expression e, int sign, List<(int Sign, Expression Term)> list)
        {
            switch (e)
            {
                case AddExpression a when a.GetType() == typeof(AddExpression): Terms(a.Left, sign, list); Terms(a.Right, sign, list); break;
                case SubtractExpression s when s.GetType() == typeof(SubtractExpression): Terms(s.Left, sign, list); Terms(s.Right, -sign, list); break;
                case NegateExpression n: Terms(n.Operand, -sign, list); break;
                default: list.Add((sign, e)); break;
            }
        }

        private static void Factors(Expression e, List<Expression> list)
        {
            switch (e)
            {
                case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression): Factors(m.Left, list); Factors(m.Right, list); break;
                case NegateExpression n: list.Add(Expression.Constant(Rational.NegativeOne)); Factors(n.Operand, list); break;
                case DivideExpression d when d.GetType() == typeof(DivideExpression):
                    Factors(d.Left, list);
                    list.Add(Expression.Constant(Rational.One) / d.Right);
                    break;
                default: list.Add(e); break;
            }
        }

        private static Expression Product(IEnumerable<Expression> factors)
        {
            var list = factors.ToList();
            return list.Count == 0 ? Expression.Constant(Rational.One) : list.Aggregate((a, b) => a * b);
        }

        // Σ ±c_i·F = F·Σ ±c_i for a factor F (containing x) common to all terms
        private ZeroSet? CommonFactor(Expression g)
        {
            var terms = new List<(int Sign, Expression Term)>();
            Terms(g, 1, terms);
            if (terms.Count < 2)
            {
                return null;
            }

            var factorLists = terms.Select(t => { var l = new List<Expression>(); Factors(t.Term, l); return l; }).ToList();
            var common = factorLists[0].Where(f => f.GetVariables().Contains(_x)).Distinct()
                .Where(f => factorLists.All(l => l.Contains(f))).ToList();
            if (common.Count == 0)
            {
                return null;
            }

            var rest = terms.Select((t, i) =>
            {
                var l = new List<Expression>(factorLists[i]);
                foreach (var c in common)
                {
                    l.Remove(c);
                }

                var p = Product(l);
                return t.Sign < 0 ? -p : p;
            }).Aggregate((a, b) => a + b).Tidy();
            Steps.AddFormula("Factor out the common factor", $"{g.ToLatex()} = {Product(common).ToLatex()} \\cdot \\left({rest.ToLatex()}\\right)", "common factor");
            return Union(Drop(ZerosOf(Product(common))), ZerosOf(rest));
        }

        // R(x) + T(x) with a rational function R: written as (R) + (T) so that a constant R can be isolated
        private Expression SeparateRationalPart(Expression g)
        {
            var terms = new List<(int Sign, Expression Term)>();
            Terms(g, 1, terms);
            if (terms.Count < 2)
            {
                return g;
            }

            Expression Sum(IEnumerable<(int Sign, Expression Term)> ts) =>
                ts.Select(t => t.Sign < 0 ? -t.Term : t.Term).DefaultIfEmpty(Expression.Constant(Rational.Zero)).Aggregate((a, b) => a + b);
            var rational = terms.Where(t => RationalFunctions.TryParse(t.Term, _x, out _, out _)).ToList();
            var other = terms.Except(rational).ToList();
            if (rational.Count == 0 || other.Count == 0)
            {
                return g;
            }

            var r = Sum(rational);
            if (RationalFunctions.TryParse(r, _x, out var num, out var den) && num.Degree <= 0 && den.Degree == 0)
            {
                r = Expression.Constant(num[0] / den[0]);
            }

            return r + Sum(other);
        }

        // h(x) + c = 0 with c free of x: invert the outer functions of h
        private ZeroSet? Isolate(Expression g)
        {
            if (g is not (AddExpression or SubtractExpression) || g is not BinaryExpression bin)
            {
                return null;
            }

            bool leftHas = bin.Left.GetVariables().Contains(_x), rightHas = bin.Right.GetVariables().Contains(_x);
            if (leftHas == rightHas)
            {
                return null;
            }
            // L + R = 0: h = -(other side); L - R = 0: L = R
            var h = leftHas ? bin.Left : bin.Right;
            var other = leftHas ? bin.Right : bin.Left;
            Expression c = g is AddExpression ? -other : other;
            c = c.Tidy();
            for (int depth = 0; depth < 8; depth++)
            {
                if (LimitAlgebra.Approximate(c) is not { } cv)
                {
                    return null;
                }

                switch (h)
                {
                    case VariableExpression v when v.Name == _x:
                        return new([(RealValue.Of(c), 1)], true);
                    case NegateExpression n: h = n.Operand; c = (-c).Tidy(); continue;
                    case MultiplyExpression { Left: var k } m when !k.GetVariables().Contains(_x): h = m.Right; c = (c / k).Tidy(); continue;
                    case MultiplyExpression { Right: var k } m when !k.GetVariables().Contains(_x): h = m.Left; c = (c / k).Tidy(); continue;
                    case DivideExpression { Right: var k } d when !k.GetVariables().Contains(_x): h = d.Left; c = (c * k).Tidy(); continue;
                    case AddExpression or SubtractExpression when h is BinaryExpression b2
                        && (b2.Left.GetVariables().Contains(_x) != b2.Right.GetVariables().Contains(_x)):
                        {
                            var inner = b2.Left.GetVariables().Contains(_x) ? b2.Left : b2.Right;
                            var k = b2.Left.GetVariables().Contains(_x) ? b2.Right : b2.Left;
                            if (h is AddExpression) { c = (c - k).Tidy(); h = inner; }
                            else if (ReferenceEquals(inner, b2.Left)) { c = (c + k).Tidy(); h = inner; }
                            else { c = (k - c).Tidy(); h = inner; }
                            continue;
                        }
                    case FunctionExpression { FunctionName: KnownFunctions.Ln or "log" } fn:
                        Steps.AddFormula("Invert the logarithm", $"{fn.Argument.ToLatex()} = e^{{{c.ToLatex()}}}", "inverse function");
                        return Drop(ZerosOf((fn.Argument - Expression.Exp(c)).Tidy()));
                    case FunctionExpression { FunctionName: KnownFunctions.Exp } fn:
                        if (!cv.IsPositive)
                        {
                            return new([], true);
                        }

                        return Drop(ZerosOf((fn.Argument - Expression.Function("ln", c)).Tidy()));
                    case FunctionExpression { FunctionName: KnownFunctions.Sqrt } fn:
                        if (cv.IsNegative)
                        {
                            return new([], true);
                        }

                        return Drop(ZerosOf((fn.Argument - c * c).Tidy()));
                    case PowerExpression { Exponent: ConstantExpression { Value: var r } } pw when r == new Rational(1, 2):
                        if (cv.IsNegative)
                        {
                            return new([], true);
                        }

                        return Drop(ZerosOf((pw.Base - c * c).Tidy()));
                    case FunctionExpression { FunctionName: "arctan" or KnownFunctions.Atan } fn:
                        return Drop(ZerosOf((fn.Argument - Expression.Tan(c)).Tidy()));
                    case FunctionExpression { FunctionName: KnownFunctions.Sinh or KnownFunctions.Asinh or KnownFunctions.Tanh } fn when fn.FunctionName != KnownFunctions.Tanh || Rational.Abs(cv) < 1:
                        {
                            var inverse = fn.FunctionName switch { "sinh" => "arsinh", "arsinh" => "sinh", _ => "artanh" };
                            return Drop(ZerosOf((fn.Argument - Expression.Function(inverse, c)).Tidy()));
                        }
                    default:
                        return null;
                }
            }
            return null;
        }

        private static ZeroSet Drop(ZeroSet z) => new(z.Points.Select(p => (p.Point, (int?)null)).ToList(), z.Global);

        private static ZeroSet Union(ZeroSet a, ZeroSet b)
        {
            var list = new List<(RealValue, int?)>();
            foreach (var p in a.Points.Concat(b.Points))
            {
                int k = list.FindIndex(q => q.Item1.SameAs(p.Point));
                if (k < 0)
                {
                    list.Add(p);
                }
                else
                {
                    list[k] = (list[k].Item1, list[k].Item2 is { } m1 && p.Multiplicity is { } m2 ? m1 + m2 : null);
                }
            }
            list.Sort((u, v) => u.Item1.CompareTo(v.Item1));
            return new(list, a.Global && b.Global);
        }

        private (Rational A, Expression B)? Linear(Expression u)
        {
            var t = u.Tidy();
            var d = Antiderivatives.Quiet(() => t.Differentiate(_x)).Tidy();
            if (d is not ConstantExpression { Value: var a } || a.IsZero)
            {
                return null;
            }

            // the variable of u itself: the shared one of that name is another variable
            var b = (t - Expression.Constant(a) * SymbolIsolation.Meant(u.GetSymbols(), _x)).Tidy();
            return b.GetVariables().Contains(_x) ? null : (a, b);
        }

        // sin u = 0 ⇔ u = kπ, cos u = 0 ⇔ u = π/2 + kπ, with u = a x + b; solutions in the window
        private ZeroSet Trigonometric(string name, Rational a, Expression b)
        {
            _windowUsed = true;
            var pi = RationalMath.Pi(45);
            var bv = LimitAlgebra.Approximate(b) ?? Rational.Zero;
            var offset = name is "cos" or "cot" ? new Rational(1, 2) : Rational.Zero;
            // x = ((k + offset) π - b)/a in [lo, hi]
            var k1 = (a * _lo + bv) / pi - offset;
            var k2 = (a * _hi + bv) / pi - offset;
            var (kmin, kmax) = (Rational.Floor(Rational.Min(k1, k2)) - 1, Rational.Ceiling(Rational.Max(k1, k2)) + 1);
            var list = new List<(RealValue, int?)>();
            for (var k = kmin; k <= kmax; k += 1)
            {
                var value = ((Expression.Constant(k + offset) * Expression.Pi - b) / Expression.Constant(a)).Tidy();
                var rv = RealValue.Of(value);
                if (rv.Approximation >= _lo - LimitAlgebra.ZeroTolerance && rv.Approximation <= _hi + LimitAlgebra.ZeroTolerance)
                {
                    list.Add((rv, 1));
                }
            }
            return new(list, false);
        }

        // all roots on the line if that can be proved, otherwise those on the window
        private ZeroSet Numeric(Expression g)
        {
            List<RealValue>? formulas = null;
            try
            {
                var x = Expression.Variable(_x);
                var found = Antiderivatives.Quiet(() => CertifiedRoots.Find(g, x));
                if (found.IsComplete)
                {
                    return new(found.Roots.Select(Proved).ToList(), true);
                }

                found = Antiderivatives.Quiet(() => CertifiedRoots.Find(g, x, _lo, _hi));
                if (found.IsComplete)
                {
                    _windowUsed = true;
                    return new(found.Roots.Select(Proved).ToList(), false);
                }
            }
            catch (Exception e) when (e is NotSupportedException or ArgumentException) { }

            _windowUsed = true;
            var roots = Antiderivatives.Quiet(() => RealRoots.Find(g, _x, _lo, _hi));
            var list = new List<(RealValue, int?)>();
            foreach (var r in roots)
            {
                // a rational candidate with g(r) = 0 exactly
                var v = RealNumbers.ValueAt(g, _x, RationalMath.Round(r, 12));
                if (v is { IsZero: true })
                {
                    list.Add((RealValue.Of(RationalMath.Round(r, 12)), null));
                    continue;
                }
                formulas ??= SolverCandidates(g);
                var exact = formulas.FirstOrDefault(f => Rational.Abs(f.Approximation - r) < new Rational(1, BigInteger.Pow(10, 20)));
                if (exact is null)
                {
                    _exact = false;
                }

                list.Add((exact ?? RealValue.Approximate(r), null));
            }
            return new(list, false);

            (RealValue, int?) Proved(RealRoot root)
            {
                if (root.Exact is { } e)
                {
                    return (RealValue.Of(e.Tidy()), root.Multiplicity);
                }

                formulas ??= SolverCandidates(g);
                var formula = formulas.FirstOrDefault(f => Rational.Abs(f.Approximation - root.Value) < new Rational(1, BigInteger.Pow(10, 20)));
                if (formula is null)
                {
                    _exact = false;
                }

                return (formula ?? RealValue.Approximate(root.Value), root.Multiplicity);
            }
        }

        private List<RealValue> SolverCandidates(Expression g)
        {
            var list = new List<RealValue>();
            try
            {
                var s = Antiderivatives.Quiet(() => new EquationSolver().Solve(g, _x));
                foreach (var e in s.Solutions)
                {
                    if (e.GetVariables().Count == 0 && LimitAlgebra.Approximate(e) is { } a
                        && RealNumbers.ValueAt(g, _x, a) is { } check && Rational.Abs(check) < new Rational(1, BigInteger.Pow(10, 25)))
                    {
                        list.Add(new RealValue(e.Tidy(), a, true));
                    }
                }
            }
            catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException or KeyNotFoundException)
            {
            }
            return list;
        }

        private bool SignChanges(Expression g, RealValue p, IntervalSet domain)
        {
            var eps = new Rational(1, BigInteger.Pow(10, 20));
            var l = RealNumbers.ValueAt(g, _x, p.Approximation - eps);
            var r = RealNumbers.ValueAt(g, _x, p.Approximation + eps);
            return l is { } a && r is { } b && a.Numerator.Sign * b.Numerator.Sign < 0;
        }

        // ---- sign charts -------------------------------------------------------------------------------

        internal readonly record struct Piece(RealValue? Lo, RealValue? Hi, int Sign);

        // sign of g on the pieces of the domain cut at the given points; adjacent pieces with the same sign are merged
        private List<Piece> Chart(Expression g, IntervalSet domain, IEnumerable<RealValue> cutPoints)
        {
            var cuts = cutPoints.Distinct().OrderBy(p => p).ToList();
            var pieces = new List<Piece>();
            foreach (var interval in domain.Intervals)
            {
                if (interval.IsPoint)
                {
                    continue;
                }

                RealValue? lo = interval.Lower is null ? null : RealValue.Of(interval.Lower);
                RealValue? hi = interval.Upper is null ? null : RealValue.Of(interval.Upper);
                var inner = cuts.Where(c => (lo is null || c.CompareTo(lo) > 0) && (hi is null || c.CompareTo(hi) < 0)).ToList();
                var bounds = new List<RealValue?> { lo };
                bounds.AddRange(inner);
                bounds.Add(hi);
                var local = new List<Piece>();
                for (int i = 0; i + 1 < bounds.Count; i++)
                {
                    var sample = RealNumbers.Between(bounds[i]?.Approximation, bounds[i + 1]?.Approximation);
                    int sign = RealNumbers.ValueAt(g, _x, sample) is { } v ? (Rational.Abs(v) < LimitAlgebra.ZeroTolerance ? 0 : v.Numerator.Sign) : 0;
                    if (local.Count > 0 && local[^1].Sign == sign)
                    {
                        local[^1] = local[^1] with { Hi = bounds[i + 1] };
                    }
                    else
                    {
                        local.Add(new Piece(bounds[i], bounds[i + 1], sign));
                    }
                }
                pieces.AddRange(local);
            }
            return pieces;
        }

        private static string IntervalLatex(RealValue? lo, RealValue? hi)
            => $"\\left({(lo is null ? "-\\infty" : lo.ToLatex())}, {(hi is null ? "\\infty" : hi.ToLatex())}\\right)";

        // ---- extrema -----------------------------------------------------------------------------------

        private void ClassifyStationary(Expression d1, RealValue p)
        {
            var d = d1;
            for (int order = 2; order <= 8; order++)
            {
                d = Derivative(d);
                var v = RealNumbers.At(d, _x, p);
                if (v is null)
                {
                    break;
                }

                if (v.Sign == 0)
                {
                    continue;
                }

                var type = order % 2 == 1 ? ExtremumType.SaddlePoint : v.Sign > 0 ? ExtremumType.LocalMinimum : ExtremumType.LocalMaximum;
                AddExtremum(p, type, $"f^{{({order})}}({p.ToLatex()}) = {v.ToLatex()}", order);
                return;
            }
            ClassifyBySignChange(p, _a.Monotonicity);
        }

        private void ClassifyBySignChange(RealValue p, List<MonotonicityInterval> chart)
        {
            int before = 0, after = 0;
            foreach (var m in chart)
            {
                int s = m.IsIncreasing ? 1 : m.IsDecreasing ? -1 : 0;
                if (m.End is not null && RealValue.Of(m.End).SameAs(p))
                {
                    before = s;
                }

                if (m.Start is not null && RealValue.Of(m.Start).SameAs(p))
                {
                    after = s;
                }

                if ((m.Start is null || RealValue.Of(m.Start).CompareTo(p) < 0) && (m.End is null || RealValue.Of(m.End).CompareTo(p) > 0))
                {
                    before = after = s;   // p lies inside a piece of strict monotonicity
                }
            }
            var type = before > 0 && after < 0 ? ExtremumType.LocalMaximum
                : before < 0 && after > 0 ? ExtremumType.LocalMinimum
                : before == after && before != 0 ? ExtremumType.SaddlePoint : ExtremumType.Unknown;
            AddExtremum(p, type, $"f' \\text{{ changes sign from }} {SignLatex(before)} \\text{{ to }} {SignLatex(after)}", 1);
        }

        private static string SignLatex(int s) => s > 0 ? "+" : s < 0 ? "-" : "0";

        private void AddExtremum(RealValue p, ExtremumType type, string reason, int order)
        {
            var y = RealNumbers.At(_f, _x, p);
            _exact &= p.IsExact;
            _a.Extrema.Add(new ExtremumInfo
            {
                Point = p.Value,
                Type = type,
                Value = y?.Value ?? Expression.Constant(Rational.Zero),
                X = p,
                Y = y,
                DerivativeOrder = order,
            });
            var name = type switch
            {
                ExtremumType.LocalMinimum => "Local minimum",
                ExtremumType.LocalMaximum => "Local maximum",
                ExtremumType.SaddlePoint => "Saddle point (no extremum)",
                _ => "Not classified",
            };
            Steps.AddFormula($"{name} ({(order == 1 ? "first-derivative test" : "higher-derivative test")})",
                $"{reason} \\Rightarrow \\left({p.ToLatex()}, {y?.ToLatex()}\\right)", order == 1 ? "sign change of f'" : "higher-derivative test");
        }

        private bool ConcavityChanges(RealValue p)
        {
            int before = 0, after = 0;
            foreach (var c in _a.Concavity)
            {
                int s = c.IsConvex ? 1 : c.IsConcave ? -1 : 0;
                if (c.End is not null && RealValue.Of(c.End).SameAs(p))
                {
                    before = s;
                }

                if (c.Start is not null && RealValue.Of(c.Start).SameAs(p))
                {
                    after = s;
                }
            }
            return before * after < 0;
        }

        // ---- poles, gaps, asymptotes ---------------------------------------------------------------------

        private Lim LimitAt(Expression g, RealValue a, int side)
        {
            if (a.RationalValue is { } r)
            {
                return Antiderivatives.Quiet(() => LimitAlgebra.Compute(g, _x, new Approach(r, side)));
            }

            const string t = "t⁣";
            var shifted = g.Substitute(_x, a.Value + Expression.Variable(t));
            return Antiderivatives.Quiet(() => LimitAlgebra.Compute(shifted, t, new Approach(Rational.Zero, side)));
        }

        private void Boundaries(IntervalSet domain)
        {
            var points = new List<RealValue>();
            foreach (var i in domain.Intervals)
            {
                foreach (var e in new[] { i.Lower, i.Upper })
                {
                    if (e is not null && RealValue.Of(e) is var p && !points.Any(q => q.SameAs(p)))
                    {
                        points.Add(p);
                    }
                }
            }

            points.Sort();
            Polynomial<Rational>? reducedDen = RationalFunctions.TryParse(_f, _x, out _, out var den) ? den : null;
            foreach (var p in points)
            {
                if (_windowUsed && (p.Approximation == _lo || p.Approximation == _hi))
                {
                    continue;
                }

                if (InSet(domain, p))
                {
                    continue;
                }

                var eps = new Rational(1, BigInteger.Pow(10, 25));
                bool left = InSet(domain, RealValue.Of(p.Approximation - eps));
                bool right = InSet(domain, RealValue.Of(p.Approximation + eps));
                var l = left ? LimitAt(_f, p, -1) : (Lim?)null;
                var r = right ? LimitAt(_f, p, 1) : (Lim?)null;
                bool infinite = (l?.IsInfinite ?? false) || (r?.IsInfinite ?? false);
                if (infinite)
                {
                    int? order = null;
                    if (reducedDen is not null)
                    {
                        foreach (var (root, m) in RealNumbers.RealRoots(reducedDen))
                        {
                            if (root.SameAs(p))
                            {
                                order = m;
                            }
                        }
                    }

                    bool change = l is { IsInfinite: true } && r is { IsInfinite: true } && l.Value.InfinitySign != r.Value.InfinitySign;
                    _a.Poles.Add(new PoleInfo(p, order, change));
                    _a.Asymptotes.Add(new AsymptoteInfo
                    {
                        Type = AsymptoteType.Vertical,
                        Equation = p.Value,
                        IsAsymptote = true,
                        LeftLimit = l is { IsInfinite: true } ? l.Value.InfinitySign : 0,
                        RightLimit = r is { IsInfinite: true } ? r.Value.InfinitySign : 0,
                    });
                    Steps.AddFormula(order is { } o and > 0 ? $"Pole of order {o}: vertical asymptote" : "Infinite limit: vertical asymptote",
                        $"{Side(l, "-", p)}{(l is not null && r is not null ? ", \\quad " : "")}{Side(r, "+", p)} \\Rightarrow x = {p.ToLatex()}", "vertical asymptote");
                }
                else if (left && right && l is { IsFinite: true } ll && r is { IsFinite: true } rr && Rational.Abs(ll.Approx - rr.Approx) < LimitAlgebra.ZeroTolerance)
                {
                    var value = new RealValue(ll.Value!, ll.Approx, true);
                    if (ll.Value is ConstantExpression c)
                    {
                        value = RealValue.Of(c.Value);
                    }

                    _a.Gaps.Add(new GapInfo(p, value));
                    Steps.AddFormula("Removable gap (the limit exists)", $"\\lim_{{x \\to {p.ToLatex()}}} f(x) = {value.ToLatex()}", "removable discontinuity");
                }
            }
        }

        private static string Side(Lim? l, string side, RealValue p)
        {
            if (l is not { } v)
            {
                return "";
            }

            var value = v.Kind switch
            {
                LimitKind.PlusInfinity => "\\infty",
                LimitKind.MinusInfinity => "-\\infty",
                LimitKind.Finite => v.Value!.ToLatex(),
                _ => "\\text{?}",
            };
            return $"\\lim_{{x \\to {p.ToLatex()}^{side}}} f(x) = {value}";
        }

        private void AtInfinity(IntervalSet domain)
        {
            if (_windowUsed)
            {
                return;
            }

            var x = Expression.Variable(_x);
            foreach (var sign in new[] { -1, 1 })
            {
                bool unbounded = sign < 0 ? domain.Intervals.Any(i => i.Lower is null) : domain.Intervals.Any(i => i.Upper is null);
                if (!unbounded)
                {
                    continue;
                }

                var inf = sign > 0 ? "\\infty" : "-\\infty";
                var l = Antiderivatives.Quiet(() => LimitAlgebra.Compute(_f, _x, Approach.Infinity(sign)));
                if (l.IsFinite)
                {
                    AddAsymptote(AsymptoteType.Horizontal, l.Value!, sign);
                    Steps.AddFormula("Finite limit: horizontal asymptote", $"\\lim_{{x \\to {inf}}} f(x) = {l.Value!.ToLatex()}", "horizontal asymptote");
                    continue;
                }
                if (l.IsInfinite)
                {
                    var m = Antiderivatives.Quiet(() => LimitAlgebra.Compute(_f / x, _x, Approach.Infinity(sign)));
                    if (m.IsFinite && !m.IsZero)
                    {
                        var n = Antiderivatives.Quiet(() => LimitAlgebra.Compute(_f - m.Value! * x, _x, Approach.Infinity(sign)));
                        if (n.IsFinite)
                        {
                            var line = (m.Value! * x + n.Value!).Tidy();
                            AddAsymptote(AsymptoteType.Oblique, line, sign);
                            Steps.AddFormula("Oblique asymptote y = mx + n",
                                $"m = \\lim_{{x \\to {inf}}} \\frac{{f(x)}}{{x}} = {m.Value!.ToLatex()}, \\quad n = \\lim_{{x \\to {inf}}} (f(x) - mx) = {n.Value!.ToLatex()}", "oblique asymptote");
                            continue;
                        }
                    }
                    Steps.AddFormula("No asymptote", $"\\lim_{{x \\to {inf}}} f(x) = {(l.InfinitySign > 0 ? "\\infty" : "-\\infty")}", "behaviour at infinity");
                }
                else
                {
                    Steps.AddFormula("No limit", $"x \\to {inf}: \\text{{{(l.Kind == LimitKind.Oscillates ? "f oscillates" : "not decided")}}}", "behaviour at infinity");
                }
            }
        }

        private void AddAsymptote(AsymptoteType type, Expression equation, int direction)
        {
            var existing = _a.Asymptotes.FirstOrDefault(a => a.Type == type && a.Equation is not null && SameExpression(a.Equation, equation));
            if (existing is not null) { existing.Direction = 0; return; }
            _a.Asymptotes.Add(new AsymptoteInfo { Type = type, Equation = equation, IsAsymptote = true, Direction = direction });
        }

        private bool SameExpression(Expression a, Expression b)
            => a.Equals(b) || IsIdentity((a - b).Tidy(), IntervalSet.All);

        // ---- symmetry ----------------------------------------------------------------------------------

        private RealValue? Period()
        {
            var periods = new List<Rational>();
            bool ok = true;
            Expression Replace(Expression e)
            {
                if (e is FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Tan or KnownFunctions.Cot or KnownFunctions.Sec or KnownFunctions.Csc } fn && fn.Argument.GetVariables().Contains(_x))
                {
                    if (Linear(fn.Argument) is { } lin)
                    {
                        periods.Add((fn.FunctionName is KnownFunctions.Tan or KnownFunctions.Cot ? 1 : 2) / Rational.Abs(lin.A));
                    }
                    else
                    {
                        ok = false;
                    }

                    return Expression.Variable("⁣trig");
                }
                var children = e.GetChildren();
                return children.Count == 0 ? e : e.WithChildren([.. children.Select(Replace)]);
            }
            var rest = Replace(_f);
            if (!ok || periods.Count == 0 || rest.GetVariables().Contains(_x))
            {
                return null;
            }

            var lcm = periods.Aggregate(Lcm);
            for (int k = 12; k >= 1; k--)
            {
                var candidate = lcm / k;
                var shifted = _f.Substitute(_x, Expression.Variable(_x) + Expression.Constant(candidate) * Expression.Pi) - _f;
                if (IsIdentity(shifted, IntervalSet.All))
                {
                    var value = RealValue.Of((Expression.Constant(candidate) * Expression.Pi).Tidy());
                    return value;
                }
            }
            return null;
        }

        private static Rational Lcm(Rational a, Rational b)
        {
            var num = BigInteger.Abs(a.Numerator * b.Numerator) / BigInteger.GreatestCommonDivisor(a.Numerator, b.Numerator);
            var den = BigInteger.GreatestCommonDivisor(a.Denominator, b.Denominator);
            return new Rational(num, den);
        }

        // g ≡ 0 on the domain: exactly for rational functions, otherwise at sample points (40 digits)
        private bool IsIdentity(Expression g, IntervalSet domain)
        {
            var t = g.Tidy();
            if (!t.GetVariables().Contains(_x))
            {
                return LimitAlgebra.Approximate(t) is { } c && Rational.Abs(c) < LimitAlgebra.ZeroTolerance;
            }

            if (RationalFunctions.TryParse(t, _x, out var p, out _))
            {
                return p.IsZero;
            }

            int ok = 0;
            foreach (var s in Samples(domain))
            {
                var v = RealNumbers.ValueAt(t, _x, s);
                if (v is null)
                {
                    continue;
                }

                if (Rational.Abs(v.Value) > new Rational(1, BigInteger.Pow(10, 25)))
                {
                    return false;
                }

                ok++;
            }
            return ok >= 4;
        }

        private IEnumerable<Rational> Samples(IntervalSet domain)
        {
            Rational[] fractions = [new(3, 7), new(5, 11), new(2, 13), new(9, 10), new(1, 17)];
            Rational[] offsets = [new(1, 3), new(7, 5), new(13, 4), new(5, 9), new(11, 6)];
            foreach (var i in domain.Intervals)
            {
                if (i.IsPoint)
                {
                    continue;
                }

                var lo = i.Lower is null ? (Rational?)null : RealValue.Of(i.Lower).Approximation;
                var hi = i.Upper is null ? (Rational?)null : RealValue.Of(i.Upper).Approximation;
                for (int k = 0; k < fractions.Length; k++)
                {
                    if (lo is { } a && hi is { } b)
                    {
                        yield return RationalMath.Round(a + (b - a) * fractions[k], 30);
                    }
                    else if (lo is { } a2)
                    {
                        yield return RationalMath.Round(a2 + offsets[k], 30);
                    }
                    else if (hi is { } b2)
                    {
                        yield return RationalMath.Round(b2 - offsets[k], 30);
                    }
                    else
                    {
                        yield return (k % 2 == 0 ? 1 : -1) * offsets[k];
                    }
                }
            }
        }

        private void FurtherSymmetry(IntervalSet domain)
        {
            if (_a.Symmetry.IsEven || _a.Symmetry.IsOdd) { Steps.Add("See above", null); return; }
            const string h = "h⁣";
            var hv = Expression.Variable(h);
            foreach (var e in _a.Extrema.Where(e => e.Type is ExtremumType.LocalMinimum or ExtremumType.LocalMaximum && e.X is not null))
            {
                var g = _f.Substitute(_x, e.X!.Value + hv) - _f.Substitute(_x, e.X.Value - hv);
                if (Shifted(g, h))
                {
                    _a.Symmetry.AxisOfSymmetry = e.X.Value;
                    Steps.AddFormula("Axis symmetry", $"f({e.X.ToLatex()} + h) = f({e.X.ToLatex()} - h)", "symmetry to a vertical line");
                    return;
                }
            }
            var centres = _a.InflectionPoints.Where(i => i.X is not null && i.Y is not null).Select(i => (i.X!, i.Y!.Value)).ToList();
            var both = _a.Asymptotes.FirstOrDefault(a => a.Type is AsymptoteType.Horizontal or AsymptoteType.Oblique && a.Direction == 0);
            if (both?.Equation is { } line)
            {
                foreach (var pole in _a.Poles)
                {
                    centres.Add((pole.Point, line.Substitute(_x, pole.Point.Value).Tidy()));
                }
            }

            foreach (var (a, b) in centres)
            {
                var g = _f.Substitute(_x, a.Value + hv) + _f.Substitute(_x, a.Value - hv) - 2 * b;
                if (Shifted(g, h))
                {
                    _a.Symmetry.HasPointSymmetry = true;
                    _a.Symmetry.SymmetryCenter = (a.Value, b);
                    Steps.AddFormula("Point symmetry", $"f({a.ToLatex()} + h) + f({a.ToLatex()} - h) = 2 \\cdot {b.ToLatex()}", "symmetry to a point");
                    return;
                }
            }
            Steps.Add("No axis or point symmetry found", null);
        }

        private bool Shifted(Expression g, string h)
        {
            var t = g.Tidy();
            if (RationalFunctions.TryParse(t, h, out var p, out _))
            {
                return p.IsZero;
            }

            int ok = 0;
            foreach (var s in new Rational[] { new(1, 3), new(5, 7), new(11, 9), new(2, 1), new(13, 5), new(1, 11) })
            {
                var v = RealNumbers.ValueAt(t, h, s);
                if (v is null)
                {
                    continue;
                }

                if (Rational.Abs(v.Value) > new Rational(1, BigInteger.Pow(10, 25)))
                {
                    return false;
                }

                ok++;
            }
            return ok >= 3;
        }
    }
}

/// <summary>Osculating circle (circle of curvature) of a curve at a point.</summary>
/// <param name="CenterX">$\xi$, abscissa of the centre of curvature.</param>
/// <param name="CenterY">$\eta$, ordinate of the centre of curvature.</param>
/// <param name="Radius">Radius of curvature $\rho = 1/|\kappa|$.</param>
/// <param name="Curvature">Signed curvature $\kappa$ at the point.</param>
public sealed record OsculatingCircle(Expression CenterX, Expression CenterY, Expression Radius, Expression Curvature);

/// <summary>Result of an arc length computation.</summary>
/// <param name="Exact">The exact length (fundamental theorem), or <c>null</c> if no antiderivative was found.</param>
/// <param name="Value">The length (exact or 30 digits if <see cref="Exact"/> is set, otherwise adaptive Simpson).</param>
/// <param name="IsExact">True if <see cref="Exact"/> is set.</param>
public sealed record ArcLengthResult(Expression? Exact, Rational Value, bool IsExact);

/// <summary>A zero $x_0$ of a function.</summary>
/// <param name="Point">The zero.</param>
/// <param name="Multiplicity">Multiplicity for rational functions, otherwise <c>null</c>.</param>
/// <param name="SignChange">True if the function changes sign at $x_0$.</param>
public sealed record ZeroInfo(RealValue Point, int? Multiplicity, bool SignChange);

/// <summary>A pole: a point with an infinite one-sided limit.</summary>
/// <param name="Point">The pole.</param>
/// <param name="Order">Order of the pole of a rational function, otherwise <c>null</c>.</param>
/// <param name="SignChange">True if the one-sided limits are $+\infty$ and $-\infty$.</param>
public sealed record PoleInfo(RealValue Point, int? Order, bool SignChange);

/// <summary>A removable gap: an excluded point $x_0$ at which $\lim_{x\to x_0} f(x)$ exists.</summary>
/// <param name="Point">The excluded point.</param>
/// <param name="Limit">The limit (the value of the continuous extension).</param>
public sealed record GapInfo(RealValue Point, RealValue Limit);

/// <summary>Describes an inflection point: $f''$ changes sign at $x_0$.</summary>
public class InflectionPointInfo
{
    /// <summary>Abscissa $x_0$ of the inflection point.</summary>
    public Expression? Point { get; set; }
    /// <summary>Ordinate $f(x_0)$ at the inflection point.</summary>
    public Expression? Value { get; set; }
    /// <summary><c>true</c> if the candidate was confirmed as an inflection point.</summary>
    public bool IsInflectionPoint { get; set; }
    /// <summary>$x_0$ with its approximation.</summary>
    public RealValue? X { get; set; }
    /// <summary>$f(x_0)$ with its approximation.</summary>
    public RealValue? Y { get; set; }
    /// <summary>Slope $f'(x_0)$ of the inflectional tangent.</summary>
    public RealValue? Slope { get; set; }
    /// <summary>True if $f'(x_0) = 0$ (saddle point, terrace point).</summary>
    public bool IsSaddlePoint { get; set; }
}

/// <summary>Describes an asymptote of a curve.</summary>
public class AsymptoteInfo
{
    /// <summary>Kind of asymptote.</summary>
    public AsymptoteType Type { get; set; }
    /// <summary>For a vertical asymptote $x = a$ the value $a$; otherwise the right-hand side of $y = c$ or $y = mx + n$.</summary>
    public Expression? Equation { get; set; }
    /// <summary><c>true</c> if the candidate was confirmed as an asymptote.</summary>
    public bool IsAsymptote { get; set; }
    /// <summary>For horizontal and oblique asymptotes: $+1$ for $x\to\infty$, $-1$ for $x\to-\infty$, $0$ for both.</summary>
    public int Direction { get; set; }
    /// <summary>For vertical asymptotes: sign of the infinite left-hand limit ($\pm1$), $0$ if it is finite or not defined.</summary>
    public int LeftLimit { get; set; }
    /// <summary>For vertical asymptotes: sign of the infinite right-hand limit ($\pm1$), $0$ if it is finite or not defined.</summary>
    public int RightLimit { get; set; }
}

/// <summary>Kind of asymptote of a curve.</summary>
public enum AsymptoteType
{
    /// <summary>Vertical asymptote $x = a$.</summary>
    Vertical,
    /// <summary>Horizontal asymptote $y = c$.</summary>
    Horizontal,
    /// <summary>Oblique asymptote $y = mx + n$.</summary>
    Oblique
}

/// <summary>Symmetry properties of a function graph.</summary>
public class SymmetryInfo
{
    /// <summary><c>true</c> if $f(-x) = f(x)$ (symmetric to the $y$-axis).</summary>
    public bool IsEven { get; set; }
    /// <summary><c>true</c> if $f(-x) = -f(x)$ (symmetric to the origin).</summary>
    public bool IsOdd { get; set; }
    /// <summary><c>true</c> if the graph is point-symmetric to <see cref="SymmetryCenter"/>.</summary>
    public bool HasPointSymmetry { get; set; }
    /// <summary>Centre $(a, b)$ of the point symmetry $f(a + h) + f(a - h) = 2b$, if any.</summary>
    public (Expression X, Expression Y)? SymmetryCenter { get; set; }
    /// <summary>Axis $x = a$ of a symmetry $f(a + h) = f(a - h)$ with $a \ne 0$, if any.</summary>
    public Expression? AxisOfSymmetry { get; set; }
    /// <summary>Smallest period $T$ with $f(x + T) = f(x)$ for trigonometric functions, if any.</summary>
    public Expression? Period { get; set; }
}

/// <summary>A maximal interval on which $f$ is strictly monotonic (end points <c>null</c> mean $\mp\infty$).</summary>
public class MonotonicityInterval
{
    /// <summary>Left end of the interval (<c>null</c>: $-\infty$).</summary>
    public Expression? Start { get; set; }
    /// <summary>Right end of the interval (<c>null</c>: $+\infty$).</summary>
    public Expression? End { get; set; }
    /// <summary><c>true</c> if $f' \gt 0$ inside the interval.</summary>
    public bool IsIncreasing { get; set; }
    /// <summary><c>true</c> if $f' \lt 0$ inside the interval.</summary>
    public bool IsDecreasing { get; set; }
}

/// <summary>A maximal interval of constant curvature direction (end points <c>null</c> mean $\mp\infty$).</summary>
public class ConcavityInterval
{
    /// <summary>Left end of the interval (<c>null</c>: $-\infty$).</summary>
    public Expression? Start { get; set; }
    /// <summary>Right end of the interval (<c>null</c>: $+\infty$).</summary>
    public Expression? End { get; set; }
    /// <summary><c>true</c> if $f'' \gt 0$ inside the interval (convex, curved upwards).</summary>
    public bool IsConvex { get; set; }
    /// <summary><c>true</c> if $f'' \lt 0$ inside the interval (concave, curved downwards).</summary>
    public bool IsConcave { get; set; }
}

/// <summary>Curvature of graphs $y = f(x)$ (see also <see cref="CurveAnalysis"/>).</summary>
public static class CurvatureAnalysis
{
    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Expression Curvature(Expression f, VariableExpression variable)
        => SymbolIsolation.Run(f, variable, (e__, n__) => Curvature(e__, n__));

    /// <summary>Signed curvature $\kappa(x) = f''(x)/(1 + f'(x)^2)^{3/2}$.</summary>
    public static Expression Curvature(Expression f, string variable) => CurveAnalysis.Curvature(f, Expression.Variable(variable));

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Expression RadiusOfCurvature(Expression f, VariableExpression variable)
        => SymbolIsolation.Run(f, variable, (e__, n__) => RadiusOfCurvature(e__, n__));

    /// <summary>Radius of curvature $\rho(x) = 1/|\kappa(x)|$.</summary>
    public static Expression RadiusOfCurvature(Expression f, string variable)
        => (Expression.Constant(Rational.One) / Expression.Abs(Curvature(f, variable))).Tidy();

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static (Expression x, Expression y) CenterOfCurvature(Expression f, VariableExpression variable, Expression point)
        => SymbolIsolation.Distinct([f, point], [variable], static (e, v) => CenterOfCurvature(e[0], v[0].Name, e[1]), static (r, back) => (back(r.x), back(r.y)));

    /// <summary>Centre of curvature $(\xi, \eta)$ of the graph at $x_0$ (see <see cref="CurveAnalysis.OsculatingCircle"/>).</summary>
    public static (Expression x, Expression y) CenterOfCurvature(Expression f, string variable, Expression point)
    {
        var c = CurveAnalysis.OsculatingCircle(f, Expression.Variable(variable), point);
        return (c.CenterX, c.CenterY);
    }
}

/// <summary>Newton's and the secant method on <c>double</c> (inherently floating point; for exact work use the
/// root finders of NumericalAnalysis).</summary>
public static class NumericalMethods
{
    /// <summary>
    /// Newton's method in rational arithmetic until the step is below $10^{-d}$ for $d$ = <paramref name="digits"/>.
    /// </summary>
    public static Rational NewtonMethod(Expression f, VariableExpression variable, Rational startValue, int digits, int maxIterations = 100)
    {
        ArgumentNullException.ThrowIfNull(f);
        var fPrime = f.Differentiate(variable);
        var context = EvaluationContext.Empty.WithDigits(digits + 10);
        var tolerance = Rational.Pow(new Rational(1, 10), digits);
        var current = startValue;
        Rational At(Expression e) => e.Substitute(variable.Name, Expression.Constant(current)).Evaluate(context);
        for (int i = 0; i < maxIterations; i++)
        {
            var slope = At(fPrime);
            if (slope.IsZero)
            {
                throw new InvalidOperationException("Derivative too close to zero");
            }

            var step = At(f) / slope;
            current = RationalMath.Round(current - step, digits + 5);
            if (Rational.Abs(step) < tolerance)
            {
                return RationalMath.Round(current, digits);
            }
        }

        throw new InvalidOperationException("Newton's method did not converge");
    }

    /// <summary>The secant method in rational arithmetic until the step is below $10^{-d}$ for $d$ = <paramref name="digits"/>.</summary>
    public static Rational SecantMethod(Expression f, VariableExpression variable, Rational x0, Rational x1, int digits, int maxIterations = 100)
    {
        ArgumentNullException.ThrowIfNull(f);
        var context = EvaluationContext.Empty.WithDigits(digits + 10);
        var tolerance = Rational.Pow(new Rational(1, 10), digits);
        Rational At(Rational v) => f.Substitute(variable.Name, Expression.Constant(v)).Evaluate(context);
        var (f0, f1) = (At(x0), At(x1));
        for (int i = 0; i < maxIterations; i++)
        {
            if (f1.IsZero)
            {
                return RationalMath.Round(x1, digits);
            }

            if (f1 == f0)
            {
                throw new InvalidOperationException("Function values too close");
            }

            var x2 = RationalMath.Round(x1 - f1 * (x1 - x0) / (f1 - f0), digits + 5);
            (x0, f0, x1, f1) = (x1, f1, x2, At(x2));
            if (Rational.Abs(x1 - x0) < tolerance)
            {
                return RationalMath.Round(x1, digits);
            }
        }

        throw new InvalidOperationException("The secant method did not converge");
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static double NewtonMethod(Expression f, VariableExpression variable, double startValue, double tolerance = 1e-10, int maxIterations = 100)
        => SymbolIsolation.Run([f], variable, (e, name) => NewtonMethod(e[0], name, startValue, tolerance, maxIterations), static (r, _, _) => r);

    /// <summary>Newton's method $x_{k+1} = x_k - f(x_k)/f'(x_k)$.</summary>
    public static double NewtonMethod(Expression f, string variable, double startValue, double tolerance = 1e-10, int maxIterations = 100)
    {
        var fPrime = f.Differentiate(variable);
        var current = startValue;
        for (int i = 0; i < maxIterations; i++)
        {
            var fValue = EvaluateAt(f, variable, current);
            var fPrimeValue = EvaluateAt(fPrime, variable, current);
            if (Math.Abs(fPrimeValue) < tolerance)
            {
                throw new InvalidOperationException("Derivative too close to zero");
            }

            var next = current - fValue / fPrimeValue;
            if (Math.Abs(next - current) < tolerance)
            {
                return next;
            }

            current = next;
        }
        throw new InvalidOperationException($"Newton's method did not converge after {maxIterations} iterations");
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static double SecantMethod(Expression f, VariableExpression variable, double x0, double x1, double tolerance = 1e-10, int maxIterations = 100)
        => SymbolIsolation.Run([f], variable, (e, name) => SecantMethod(e[0], name, x0, x1, tolerance, maxIterations), static (r, _, _) => r);

    /// <summary>Secant method $x_{k+1} = x_k - f(x_k)\dfrac{x_k - x_{k-1}}{f(x_k) - f(x_{k-1})}$ (no derivative needed).</summary>
    public static double SecantMethod(Expression f, string variable, double x0, double x1, double tolerance = 1e-10, int maxIterations = 100)
    {
        var f0 = EvaluateAt(f, variable, x0);
        var f1 = EvaluateAt(f, variable, x1);
        for (int i = 0; i < maxIterations; i++)
        {
            if (Math.Abs(f1 - f0) < tolerance)
            {
                throw new InvalidOperationException("Function values too close");
            }

            var x2 = x1 - f1 * (x1 - x0) / (f1 - f0);
            var f2 = EvaluateAt(f, variable, x2);
            if (Math.Abs(f2) < tolerance)
            {
                return x2;
            }

            x0 = x1;
            f0 = f1;
            x1 = x2;
            f1 = f2;
        }
        throw new InvalidOperationException($"Secant method did not converge after {maxIterations} iterations");
    }

    private static double EvaluateAt(Expression expr, string variable, double value)
        => expr.Evaluate(EvaluationContext.Empty.WithDigits(20).With(variable, Rational.FromDouble(value))).ToDouble();
}
