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
    /// <exception cref="ArgumentException">A bound depends on its own variable or on the variable of an inner integral.</exception>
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
        for (int k = 0; k < integrationSpec.Count; k++)
        {
            var bounds = integrationSpec[k];
            var antiderivative = Engine.TryIntegrate(result, bounds.Variable);
            if (antiderivative is null)
            {
                // No antiderivative: the remaining iterated integral is evaluated by nested adaptive Gauss–Kronrod quadrature.
                var limits = integrationSpec.Skip(k)
                    .Select(l => new global::AxiomSharp.Calculus.IntegrationLimits(Expression.Variable(l.Variable), l.Lower, l.Upper))
                    .ToArray();
                Steps.Add($"No antiderivative with respect to {bounds.Variable}: numerical quadrature of the remaining integral", result, "Gauss–Kronrod quadrature");
                var numeric = global::AxiomSharp.Calculus.IteratedIntegrals.Integrate(result, limits);
                return (numeric.Value, numeric.ErrorEstimate);
            }
            result = antiderivative.Substitute(bounds.Variable, bounds.Upper) - antiderivative.Substitute(bounds.Variable, bounds.Lower);
            result = global::AxiomSharp.Calculus.ExpressionTidy.Tidy(result);
        }

        if (!result.GetVariables().IsEmpty)
        {
            throw new InvalidOperationException($"The integral still depends on {string.Join(", ", result.GetVariables())}; add bounds for these variables.");
        }

        return (result.Evaluate(EvaluationContext.Empty), null);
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
            return limit is { IsFinite: true, IsExact: true };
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
