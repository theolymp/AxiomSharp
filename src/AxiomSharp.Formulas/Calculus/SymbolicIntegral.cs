#nullable enable

using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Engine = global::AxiomSharp.Calculus.Antiderivatives;

namespace AxiomSharp.Formulas.Calculus;

/// <summary>
/// Symbolic integration with the rules of <see cref="Engine"/>: power rule, linearity, table entries with a linear
/// argument ($\int\sin 2x\,dx = -\tfrac12\cos 2x$), substitution, partial fractions and integration by parts.
/// Every antiderivative is verified by differentiation. If no rule applies, <see cref="NotSupportedException"/> is thrown
/// (no unevaluated placeholder is returned).
/// </summary>
public sealed class SymbolicIntegral : IIntegral
{
    private int _constantCounter = 1;

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public Expression Integrate(Expression expression, VariableExpression variable)
        => SymbolIsolation.Run(expression, variable, (e__, n__) => Integrate(e__, n__));

    /// <summary>
    /// Computes the indefinite integral $\int f\,dx = F(x) + C_k$; the constant of integration is a fresh variable
    /// <c>C1</c>, <c>C2</c>, … (numbered per instance).
    /// </summary>
    public Expression Integrate(Expression expression, string variable)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentException.ThrowIfNullOrEmpty(variable);
        var result = IntegrateCore(expression, variable);
        var constantName = $"C{_constantCounter++}";
        return result + Expression.Variable(constantName);
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public Rational DefiniteIntegral(Expression expression, VariableExpression variable, Rational lowerBound, Rational upperBound)
        => DefiniteIntegral(expression, variable.Name, lowerBound, upperBound);

    /// <summary>
    /// Computes $\int_a^b f(x)\,dx = F(b) - F(a)$ exactly (or to 30 digits for irrational values).
    /// </summary>
    /// <remarks>
    /// Isolated points of $[a, b]$ where $f$ is undefined but has a finite limit (removable singularities such as
    /// $\frac{x^2 - 1}{x - 1}$ at $1$) do not change the integral. At such points $p_1 \lt \dots \lt p_k$ the interval is split and
    /// $\int_a^b f = \sum_i \bigl(F(p_{i+1}^-) - F(p_i^+)\bigr)$ with $p_0 = a$, $p_{k+1} = b$; the one-sided limits of $F$
    /// replace $F(p)$ where the antiderivative is not defined itself.
    /// </remarks>
    /// <exception cref="ArgumentException">The integrand has a pole or is undefined on a subinterval of $[a, b]$ (a zero of a
    /// denominator with an infinite or no limit, $\ln x$ at $x \le 0$, $\tan x$ at $\frac\pi2 + k\pi$, a root of a negative
    /// number; the domain is computed by <c>CurveAnalysis.Domain</c>), so the fundamental theorem does not apply (for example
    /// $\int_{-1}^{1}x^{-2}\,dx$).</exception>
    /// <exception cref="NotSupportedException">No antiderivative was found.</exception>
    public Rational DefiniteIntegral(Expression expression, string variable, Rational lowerBound, Rational upperBound)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentException.ThrowIfNullOrEmpty(variable);
        bool reversed = lowerBound > upperBound;
        var (a, b) = reversed ? (upperBound, lowerBound) : (lowerBound, upperBound);
        var removable = RemovablePoints(expression, variable, a, b);
        var antiderivative = IntegrateCore(expression, variable);
        if (removable.Count == 0)
        {
            return EvaluateAt(antiderivative, variable, upperBound) - EvaluateAt(antiderivative, variable, lowerBound);
        }

        Steps.Add($"Removable singularities at {variable} = {string.Join(", ", removable)}: integrate piecewise", antiderivative, "removable singularity");
        var points = new List<Rational> { a };
        points.AddRange(removable.Where(p => p > a && p < b));
        points.Add(b);
        var total = Rational.Zero;
        for (int i = 0; i + 1 < points.Count; i++)
        {
            total += OneSided(antiderivative, variable, points[i + 1], fromLeft: true, removable)
                     - OneSided(antiderivative, variable, points[i], fromLeft: false, removable);
        }

        return reversed ? -total : total;
    }

    /// <summary>
    /// Computes the iterated integral $\int\!\cdots\!\int f\,dx_1\cdots dx_n$ in the order of <paramref name="integrationSpec"/>
    /// (innermost first). Each step integrates symbolically and substitutes the bounds, so the integrand may depend on all
    /// integration variables (for example $\int_0^2\!\int_0^1 xy\,dx\,dy = 1$), and the bounds of an inner integral may depend
    /// on the variables of the outer ones (<see cref="IntegrationBounds.Region"/>, for example
    /// $\int_0^1\!\int_0^{x} y\,dy\,dx = \int_0^1 \frac{x^2}{2}\,dx = \frac16$).
    /// </summary>
    /// <remarks>An integrand with a singularity on the interval of one variable is treated as an improper integral
    /// (<c>ImproperIntegrals</c>): $\int_0^1 x^{-1/2}\,dx = 2$, while $\int_{-1}^{1} x^{-2}\,dx$ throws. Inner integrals that
    /// depend on outer variables are checked at sample points of those. This also holds for integrands without an antiderivative;
    /// the quadrature of the remaining integrals throws if the integrand has no finite value or the error estimate stays large.</remarks>
    /// <exception cref="ArgumentException">A bound depends on its own variable or on the variable of an inner integral; the
    /// integral is improper and diverges or cannot be decided; or the quadrature does not converge.</exception>
    public Rational MultipleIntegral(Expression expression, List<IntegrationBounds> integrationSpec)
        => MultipleIntegralWithError(expression, integrationSpec).Value;

    /// <summary>
    /// <see cref="MultipleIntegral"/> together with an error estimate: <c>null</c> when every step had an antiderivative (the
    /// value is exact), otherwise the estimated absolute error of the adaptive Gauss–Kronrod quadrature of the remaining
    /// iterated integral.
    /// </summary>
    public (Rational Value, Rational? ErrorEstimate) MultipleIntegralWithError(Expression expression, List<IntegrationBounds> integrationSpec)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(integrationSpec);
        if (integrationSpec.Count == 0)
        {
            throw new ArgumentException("Integration specification cannot be empty", nameof(integrationSpec));
        }

        for (int i = 0; i < integrationSpec.Count; i++)
        {
            var used = integrationSpec[i].Lower.GetVariables().Union(integrationSpec[i].Upper.GetVariables());
            for (int j = 0; j <= i; j++)
            {
                if (used.Contains(integrationSpec[j].Variable))
                {
                    throw new ArgumentException($"The bounds of {integrationSpec[i].Variable} depend on {integrationSpec[j].Variable}, which is integrated before (inner integral or the variable itself).", nameof(integrationSpec));
                }
            }
        }

        var result = expression;
        var approximated = false;
        for (int k = 0; k < integrationSpec.Count; k++)
        {
            var bounds = integrationSpec[k];
            // the fundamental theorem and the quadrature both need a continuous integrand: decide improper integrals first
            if (Improper(result, bounds) is { } improper)
            {
                result = Expression.Constant(improper.Value);
                approximated |= !improper.Exact;
                continue;
            }

            CheckInnerIntegralAtSamples(result, integrationSpec, k);
            var antiderivative = Engine.TryIntegrate(result, bounds.Variable);
            if (antiderivative is null)
            {
                // No antiderivative: the remaining iterated integral is evaluated by nested adaptive Gauss–Kronrod quadrature.
                var limits = integrationSpec.Skip(k)
                    .Select(l => new global::AxiomSharp.Calculus.IntegrationLimits(Expression.Variable(l.Variable), l.Lower, l.Upper))
                    .ToArray();
                Steps.Add($"No antiderivative with respect to {bounds.Variable}: numerical quadrature of the remaining integral", result, "Gauss–Kronrod quadrature");
                var numeric = Quadrature(result, integrationSpec, k, limits);
                return (numeric.Value, numeric.ErrorEstimate);
            }
            result = antiderivative.Substitute(bounds.Variable, bounds.Upper) - antiderivative.Substitute(bounds.Variable, bounds.Lower);
            result = global::AxiomSharp.Calculus.ExpressionTidy.Tidy(result);
        }

        if (!result.GetVariables().IsEmpty)
        {
            throw new InvalidOperationException($"The integral still depends on {string.Join(", ", result.GetVariables())}; add bounds for these variables.");
        }

        var total = result.Evaluate(EvaluationContext.Empty);
        // a numerically evaluated improper integral is accurate to about 12 digits
        return (total, approximated ? Rational.Abs(total) * new Rational(1, 10_000_000_000) + new Rational(1, 1_000_000_000_000) : null);
    }

    /// <summary>
    /// Nested quadrature of the integrations from <paramref name="k"/> on; it throws instead of returning a number if the
    /// integrand cannot be evaluated or the estimated error stays large, as it does for divergent integrals.
    /// </summary>
    private static global::AxiomSharp.Calculus.MultipleIntegralResult Quadrature(Expression f, List<IntegrationBounds> spec, int k,
        global::AxiomSharp.Calculus.IntegrationLimits[] limits)
    {
        CheckOuterVariablesAtSamples(f, spec, k);
        global::AxiomSharp.Calculus.MultipleIntegralResult result;
        try
        {
            result = global::AxiomSharp.Calculus.IteratedIntegrals.Integrate(f, limits);
        }
        catch (ArithmeticException e)
        {
            throw new ArgumentException($"The integral of {f} could not be computed: the integrand has no finite value at a point of the region, so the integral is improper and may diverge.", e);
        }

        if (result.ErrorEstimate is { } error && error > (Rational.Abs(result.Value) + Rational.One) * new Rational(1, 1000))
        {
            throw new ArgumentException($"The quadrature of the integral of {f} did not converge (estimated error {error.ToDouble():G3}); the integral is probably divergent.");
        }

        return result;
    }

    /// <summary>
    /// For a box: the integrand as a function of one outer variable, the other ones fixed at sample points, must have an
    /// integral; otherwise the quadrature would return a meaningless number.
    /// </summary>
    private static void CheckOuterVariablesAtSamples(Expression f, List<IntegrationBounds> spec, int k)
    {
        if (spec.Skip(k).Any(b => b.Lower is not ConstantExpression || b.Upper is not ConstantExpression))
        {
            return;
        }

        for (int j = k + 1; j < spec.Count; j++)
        {
            foreach (var t in Samples)
            {
                var g = f;
                for (int i = k; i < spec.Count; i++)
                {
                    if (i != j)
                    {
                        var from = ((ConstantExpression)spec[i].Lower).Value;
                        var to = ((ConstantExpression)spec[i].Upper).Value;
                        g = g.Substitute(spec[i].Variable, Expression.Constant(from + t * (to - from)));
                    }
                }

                CheckAtSample(g, spec[j]);
            }
        }
    }

    // unusual fractions, so that a sample hardly ever hits a singularity that only occurs on a null set
    private static readonly Rational[] Samples = [new(237, 1000), new(511, 1000), new(791, 1000)];

    private static void CheckAtSample(Expression g, IntegrationBounds bounds)
    {
        try
        {
            using (Steps.Suppress())
            {
                Improper(global::AxiomSharp.Calculus.ExpressionTidy.Tidy(g), bounds);
            }
        }
        catch (Exception e) when (e is ArithmeticException or NotSupportedException)
        {
            // the sample could not be evaluated: nothing is proved
        }
    }

    /// <summary>
    /// For constant bounds and an integrand in the integration variable alone that is not continuous on the interval: the
    /// value of the improper (or removable) integral and whether it is exact; <c>null</c> if the integrand is not shown to be
    /// discontinuous.
    /// </summary>
    private static (Rational Value, bool Exact)? Improper(Expression f, IntegrationBounds bounds)
    {
        var x = bounds.Variable;
        var (lower, upper) = (bounds.Lower, bounds.Upper);
        if (f.GetVariables().Remove(x).Count > 0 || !lower.GetVariables().IsEmpty || !upper.GetVariables().IsEmpty)
        {
            return null;
        }

        if (lower is not ConstantExpression { Value: var from } || upper is not ConstantExpression { Value: var to })
        {
            // limits such as pi: throws for an integrand with a pole between or at them
            var definite = new global::AxiomSharp.Calculus.DefiniteIntegral(f, Expression.Variable(x), lower, upper);
            _ = Steps.IsRecording ? Steps.Capture(definite.Compute).Value : definite.Compute();
            return null;
        }

        if (from == to)
        {
            return null;
        }

        var (a, b) = from < to ? (from, to) : (to, from);
        if (IsContinuous(f, x, a, b))
        {
            return null;
        }

        var result = global::AxiomSharp.Calculus.ImproperIntegrals.Evaluate(f, Expression.Variable(x), a, b);
        return result is { Converges: true, Value: { } value }
            ? (from < to ? value : -value, result.IsExact)
            : throw new ArgumentException($"The integral of {f} over [{a}, {b}] with respect to {x} is improper and {(result.Convergence == global::AxiomSharp.Calculus.Convergence.Divergent ? "diverges" : result.Converges ? "converges, but no value could be verified" : "could not be decided")}: {result.Reason}");
    }

    /// <summary>False if <paramref name="f"/> has a gap or a pole in $[a, b]$ (removable or not).</summary>
    private static bool IsContinuous(Expression f, string x, Rational a, Rational b)
    {
        if (CertifiedRoots.IsContinuousOn(f, Expression.Variable(x), a, b, out _) is { } proved)
        {
            return proved;
        }

        try
        {
            using (Steps.Suppress())
            {
                return RemovablePoints(f, x, a, b).Count == 0;
            }
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (Exception e) when (e is ArithmeticException or NotSupportedException or InvalidOperationException)
        {
            return true; // nothing is shown either way
        }
    }

    /// <summary>
    /// An inner integral with parameters is only checked at sample points of the outer variables: if it diverges there, the
    /// iterated integral has no value.
    /// </summary>
    private static void CheckInnerIntegralAtSamples(Expression f, List<IntegrationBounds> spec, int k)
    {
        if (k == spec.Count - 1)
        {
            return;
        }

        foreach (var t in Samples)
        {
            var sample = EvaluationContext.Empty;
            var (g, lower, upper) = (f, spec[k].Lower, spec[k].Upper);
            try
            {
                for (int j = spec.Count - 1; j > k; j--)
                {
                    var from = spec[j].Lower.Evaluate(sample);
                    var value = from + t * (spec[j].Upper.Evaluate(sample) - from);
                    sample = sample.With(spec[j].Variable, value);
                    var constant = Expression.Constant(value);
                    g = g.Substitute(spec[j].Variable, constant);
                    lower = lower.Substitute(spec[j].Variable, constant);
                    upper = upper.Substitute(spec[j].Variable, constant);
                }

                var at = IntegrationBounds.Region(spec[k].Variable,
                    Expression.Constant(lower.Evaluate(EvaluationContext.Empty)), Expression.Constant(upper.Evaluate(EvaluationContext.Empty)));
                CheckAtSample(g, at);
            }
            catch (Exception e) when (e is ArithmeticException or NotSupportedException)
            {
                // the sample could not be evaluated: nothing is proved
            }
        }
    }

    private static Expression IntegrateCore(Expression expression, string variable)
        => Engine.TryIntegrate(expression, variable)
           ?? throw new NotSupportedException($"No antiderivative of {expression} with respect to {variable} was found by the integration rules.");

    /// <summary>
    /// The points of $[a, b]$ where the integrand is undefined but has a finite limit (removable singularities), ascending;
    /// throws for a pole or a gap that is not a single point.
    /// </summary>
    private static List<Rational> RemovablePoints(Expression f, string x, Rational a, Rational b)
    {
        var removable = new SortedSet<Rational>();
        bool IsRemovable(Rational p)
        {
            var direction = p == a && p != b ? global::AxiomSharp.Calculus.LimitDirection.Right
                : p == b && p != a ? global::AxiomSharp.Calculus.LimitDirection.Left
                : global::AxiomSharp.Calculus.LimitDirection.Both;
            var limit = Quiet(() => global::AxiomSharp.Calculus.Limits.Limit(f, x, p, direction));
            // proved: an exact value, or an exact term whose value is only printed rounded
            return limit is { IsFinite: true } && (limit.IsExact || limit.Symbolic is not null);
        }

        foreach (var den in Denominators(f))
        {
            if (!global::AxiomSharp.Core.Algebra.Polynomial.TryFrom(den, x, out var p) || p.Degree < 1)
            {
                continue;
            }

            var (roots, _) = p.RationalRootsWithMultiplicity();
            foreach (var (r, _) in roots)
            {
                if (r >= a && r <= b)
                {
                    if (!IsRemovable(r))
                    {
                        throw new ArgumentException($"The integrand has a pole at {x} = {r} inside [{a}, {b}]; the integral is improper.");
                    }

                    removable.Add(r);
                }
            }
            // irrational real roots: sign change of the denominator
            // (a root that cancels against the numerator is a removable singularity at an irrational point: F stays continuous there)
            var n = 200;
            var h = (b - a) / n;
            for (int i = 0; i < n && !h.IsZero; i++)
            {
                if (SignChange(p, a + i * h, a + (i + 1) * h)
                    && !(CancelledPolynomialDenominator(f, x) is { } reduced && !SignChange(reduced, a + i * h, a + (i + 1) * h)))
                {
                    throw new ArgumentException($"The integrand has a pole in [{a + i * h}, {a + (i + 1) * h}]; the integral is improper.");
                }
            }
        }
        // all other restrictions (logarithms, roots, tan/cot/sec/csc, transcendental denominators): [a, b] minus the domain
        // may only consist of removable points
        if (a == b)
        {
            return [.. removable];
        }

        var domain = global::AxiomSharp.Calculus.CurveAnalysis.Domain(f, Expression.Variable(x), a, b);
        var window = IntervalSet.Of(new RealInterval(Expression.Constant(a), true, Expression.Constant(b), true));
        foreach (var gap in window.Except(domain).Intervals)
        {
            if (gap.IsPoint && gap.Lower is { } irrational and not ConstantExpression && IrrationalRemovable(f, x, irrational))
            {
                continue;
            }

            if (gap.IsPoint && gap.Lower is ConstantExpression { Value: var p } && (removable.Contains(p) || IsRemovable(p)))
            {
                removable.Add(p);
                continue;
            }
            throw new ArgumentException(gap.IsPoint
                ? $"The integrand is not defined at {x} = {gap.Lower} and has no finite limit there; the integral is improper."
                : $"The integrand is not defined on all of [{a}, {b}] (domain there: {domain}); the integral is improper.");
        }
        return [.. removable];
    }

    /// <summary>The denominator of the cancelled quotient $\frac{N}{D}$ if $f$ is such a quotient of polynomials, else <c>null</c>.</summary>
    private static Polynomial<Rational>? CancelledPolynomialDenominator(Expression f, string x)
    {
        if (f is not DivideExpression d
            || !global::AxiomSharp.Core.Algebra.Polynomial.TryFrom(d.Left, x, out var num)
            || !global::AxiomSharp.Core.Algebra.Polynomial.TryFrom(d.Right, x, out var den)
            || num.IsZero)
        {
            return null;
        }

        var g = global::AxiomSharp.Core.Algebra.Euclid.Gcd(num, den);
        return g.Degree < 1 ? den : den / g;
    }

    private static bool SignChange(Polynomial<Rational> q, Rational lo, Rational hi)
        => q.Evaluate(lo).Numerator.Sign * q.Evaluate(hi).Numerator.Sign < 0;

    /// <summary>True if the excluded irrational point is a root of the denominator that cancels against the numerator.</summary>
    private static bool IrrationalRemovable(Expression f, string x, Expression point)
        => CancelledPolynomialDenominator(f, x) is { } reduced
           && Rational.Abs(reduced.Evaluate(point.Evaluate(EvaluationContext.Empty))) > new Rational(1, 1_000_000_000);

    /// <summary>$F(p)$, or the one-sided limit of $F$ at a removable point of the integrand.</summary>
    private static Rational OneSided(Expression antiderivative, string x, Rational p, bool fromLeft, IEnumerable<Rational> removable)
    {
        if (!removable.Contains(p))
        {
            try { return EvaluateAt(antiderivative, x, p); }
            catch (Exception e) when (e is ArithmeticException or ArgumentException) { }
        }
        var limit = Quiet(() => global::AxiomSharp.Calculus.Limits.Limit(antiderivative, x, p,
            fromLeft ? global::AxiomSharp.Calculus.LimitDirection.Left : global::AxiomSharp.Calculus.LimitDirection.Right));
        return limit is { IsFinite: true, Value: { } value } ? value
            : throw new ArgumentException($"The antiderivative has no finite limit at {x} = {p}; the integral is improper.");
    }

    private static T? Quiet<T>(Func<T> f) where T : class
    {
        try { return Steps.IsRecording ? Steps.Capture(f).Value : f(); }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException) { return null; }
    }

    private static IEnumerable<Expression> Denominators(Expression e)
    {
        switch (e)
        {
            case DivideExpression d:
                yield return d.Right;
                break;
            case PowerExpression { Exponent: ConstantExpression { Value.IsNegative: true } } p:
                yield return p.Base;
                break;
        }
        foreach (var c in e.GetChildren())
        {
            foreach (var d in Denominators(c))
            {
                yield return d;
            }
        }
    }

    private static Rational EvaluateAt(Expression expression, string variable, Rational value)
        => expression.Evaluate(EvaluationContext.Empty.With(variable, value));
}
