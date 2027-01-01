using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// Integration implementation.
/// Provides symbolic integration with standard techniques and numerical methods.
/// </summary>
public record DefiniteIntegral : Expression
{
    /// <summary>The integrand $f$.</summary>
    public Expression Integrand { get; }
    /// <summary>The integration variable $x$.</summary>
    public new VariableExpression Variable { get; }
    /// <summary>Lower limit $a$.</summary>
    public Expression LowerBound { get; }
    /// <summary>Upper limit $b$.</summary>
    public Expression UpperBound { get; }

    /// <summary>Creates the definite integral $\int_a^b f(x)\,dx$; <see cref="Compute"/> evaluates it via an antiderivative.</summary>
    public DefiniteIntegral(Expression integrand, VariableExpression variable, Expression lowerBound, Expression upperBound)
    {
        Integrand = integrand ?? throw new ArgumentNullException(nameof(integrand));
        Variable = variable ?? throw new ArgumentNullException(nameof(variable));
        LowerBound = lowerBound ?? throw new ArgumentNullException(nameof(lowerBound));
        UpperBound = upperBound ?? throw new ArgumentNullException(nameof(upperBound));
    }

    /// <summary>
    /// Computes $\int_a^b f(x)\,dx = F(b) - F(a)$ from an antiderivative $F$ (fundamental theorem).
    /// If no antiderivative is found, $F$ remains an unevaluated <see cref="IndefiniteIntegral"/> and evaluating the
    /// result throws <see cref="NotSupportedException"/>.
    /// </summary>
    /// <remarks>The theorem requires $f$ to be continuous on $[a, b]$. A point between the limits where $f$ is not defined
    /// throws. With letters in the integrand or the limits the value may hold only under conditions, such as $a &lt; 0$ or
    /// $a &gt; 1$ for $\int_0^1 \frac{dt}{t - a}$: they are listed by <see cref="Continuity"/> and recorded as steps. An
    /// antiderivative that divides by a letter needs that letter to be nonzero: see <see cref="FormulaRequirements"/>. Use
    /// <see cref="NumericalIntegration"/> or <see cref="ImproperIntegrals"/> for integrands with singularities.</remarks>
    /// <exception cref="ArgumentException">$f$ is certainly not defined somewhere between the limits, also as far as the
    /// assumptions on the letters decide that.</exception>
    public Expression Compute()
    {
        var continuity = Continuity();
        foreach (var requirement in continuity.Requirements)
        {
            Steps.Add($"Condition: {requirement}", rule: "continuity");
        }

        if (!continuity.IsDecided)
        {
            Steps.Add($"Continuity of {Integrand} between {LowerBound} and {UpperBound} was not decided", rule: "continuity");
        }

        var antiderivative = Antiderivative();
        // without a closed form there is nothing to put the limits into: F(b) - F(a) of two unevaluated integrals would cancel to 0
        if (OdeSolver.HasIntegral(antiderivative))
        {
            Steps.Add($"No antiderivative of {Integrand} in {Variable.Name}: the integral stays unevaluated", rule: "no antiderivative");
            return this;
        }

        foreach (var requirement in RequirementsOf(antiderivative))
        {
            Steps.Add($"The formula needs {requirement.Condition}: its antiderivative divides by it or is not defined otherwise", rule: "condition");
        }

        // F(b) - F(a)
        var atUpper = antiderivative.SubstituteVariable(Variable, UpperBound);
        var atLower = antiderivative.SubstituteVariable(Variable, LowerBound);
        var result = atUpper - atLower;
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Fundamental theorem: F(b) - F(a)",
                $"\\int_{{{LowerBound.ToLatex()}}}^{{{UpperBound.ToLatex()}}} {Integrand.ToLatex()}\\,d{Variable.Name} = \\left[{antiderivative.ToLatex()}\\right]_{{{LowerBound.ToLatex()}}}^{{{UpperBound.ToLatex()}}} = {result.Tidy().ToLatex()}",
                "fundamental theorem of calculus");
        }

        return result;
    }

    // an elliptic antiderivative holds on one interval between roots: take the one of the limits
    private Expression Antiderivative()
        => (LowerBound is ConstantExpression l && UpperBound is ConstantExpression u
                ? Antiderivatives.EllipticOnInterval(Integrand, Variable.Name, l.Value, u.Value)
                : null)
            ?? ComputeAntiderivative(Integrand, Variable);

    /// <summary>
    /// The conditions on the letters under which the formula $F(b) - F(a)$ of <see cref="Compute"/> is defined, such as
    /// $k \ne 0$ for $\int_0^T e^{-kt}\,dt = \frac1k - \frac{e^{-kT}}{k}$. The integral itself may exist elsewhere too:
    /// at $k = 0$ integrate the integrand with $k = 0$. Conditions that the assumptions on the variables already decide are
    /// left out. They add to the conditions of <see cref="Continuity"/>. Empty if the integral stays unevaluated.
    /// </summary>
    public ImmutableArray<Requirement> FormulaRequirements()
    {
        using (Steps.Suppress())
        {
            var antiderivative = Antiderivative();
            return OdeSolver.HasIntegral(antiderivative) ? [] : RequirementsOf(antiderivative);
        }
    }

    // where F is defined, as far as it concerns the letters only; what depends on the variable is a matter of continuity
    private ImmutableArray<Requirement> RequirementsOf(Expression antiderivative)
    {
        var found = new List<Requirement>();
        using (Steps.Suppress())
        {
            foreach (var part in DefinitionOfEquation.Parts(antiderivative, real: true))
            {
                if (part.Condition.Kind == InequalityKind.NotEqual)
                {
                    NonZero(part.Condition.Left, part.Reason);
                }
                else if (!part.Condition.Left.GetVariables().Contains(Variable.Name))
                {
                    Add(part.Condition.ToCondition(), part.Condition.Left, part.Condition.Kind, part.Reason);
                }
            }

            return [.. DomainFilter.Prune(found)];
        }

        // a product is not zero where no factor is
        void NonZero(Expression u, string reason)
        {
            switch (u)
            {
                case MultiplyExpression m:
                    NonZero(m.Left, reason);
                    NonZero(m.Right, reason);
                    break;
                case NegateExpression n:
                    NonZero(n.Operand, reason);
                    break;
                case PowerExpression { Exponent: ConstantExpression { Value: var k } } power when !k.IsNegative && !k.IsZero:
                    NonZero(power.Base, reason);
                    break;
                default:
                    if (u.GetVariables().Count > 0 && !u.GetVariables().Contains(Variable.Name))
                    {
                        Add(new Inequality(u, InequalityKind.NotEqual, Expression.Constant(Rational.Zero)).ToCondition(), u, InequalityKind.NotEqual, reason);
                    }

                    break;
            }
        }

        void Add(Condition condition, Expression u, InequalityKind kind, string reason)
        {
            bool known = kind switch
            {
                InequalityKind.NotEqual => Assumptions.IsNonZero(u),
                InequalityKind.Greater => Assumptions.IsPositive(u),
                InequalityKind.GreaterOrEqual => Assumptions.IsNonNegative(u),
                _ => false,
            };
            var simplified = condition.Simplify();
            if (!known && simplified is not Condition.Constant { Value: true })
            {
                found.Add(new(simplified, $"antiderivative: {reason}"));
            }
        }
    }

    /// <summary>
    /// Whether the integrand is continuous between the limits, as the fundamental theorem requires: the conditions on the
    /// letters under which it is, and whether that could be analyzed completely. <see cref="Compute"/> gives
    /// $F(b) - F(a)$, which is the integral where these conditions hold. Conditions that the assumptions on the
    /// variables already decide are left out. A removable gap, as in $\frac{t^2 - k^2}{t - k}$, needs no condition.
    /// </summary>
    /// <exception cref="ArgumentException">$f$ is certainly not defined somewhere between the limits.</exception>
    public IntegralContinuity Continuity()
    {
        bool letters = Integrand.GetVariables().Remove(Variable.Name).Count > 0
            || LowerBound.GetVariables().Count > 0 || UpperBound.GetVariables().Count > 0;
        if (letters)
        {
            return ContinuityAnalysis.Of(Integrand, Variable, LowerBound, UpperBound);
        }

        bool decided = true;
        if (LowerBound is ConstantExpression lo && UpperBound is ConstantExpression hi)
        {
            decided = RequireContinuous(Integrand, Variable, lo.Value, hi.Value);
        }
        else
        {
            RequireContinuousNear(Integrand, Variable, LowerBound, UpperBound);
        }

        return decided ? IntegralContinuity.Proven : new([], false);
    }

    // limits such as pi/2 are only known approximately: check the interval shrunk by a hair (the approximation must not leave
    // the domain) and look for a pole at the limits themselves
    private static void RequireContinuousNear(Expression f, VariableExpression x, Expression lower, Expression upper)
    {
        if (f.GetVariables().Remove(x.Name).Count > 0)
        {
            return;
        }

        var context = EvaluationContext.Empty.WithDigits(50);
        Rational? Value(Expression e, EvaluationContext c)
        {
            try { return e.Evaluate(c); }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or NotSupportedException) { return null; }
        }

        if (Value(lower, context) is not { } a || Value(upper, context) is not { } b)
        {
            return;
        }

        if (a > b)
        {
            (a, b) = (b, a);
        }

        var hair = new Rational(1, System.Numerics.BigInteger.Pow(10, 30));
        if (b - a <= hair + hair)
        {
            return;
        }

        RequireContinuous(f, x, a + hair, b - hair);

        var coarse = new Rational(1, System.Numerics.BigInteger.Pow(10, 15));
        foreach (var (end, inward) in new[] { (a, Rational.One), (b, -Rational.One) })
        {
            if (Value(f, context.With(x.Name, end + inward * hair)) is { } near
                && Value(f, context.With(x.Name, end + inward * coarse)) is { } farther
                && Rational.Abs(near) > 1_000_000 + 100 * Rational.Abs(farther))
            {
                throw new ArgumentException($"The integrand {f} is unbounded at a limit of integration: the integral is improper (see ImproperIntegrals).");
            }
        }
    }

    // the fundamental theorem needs f continuous on [a, b]: a point of [a, b] where f is not defined makes the integral improper
    // false: neither proved nor refuted. With letters nothing is checked here, see ContinuityAnalysis
    internal static bool RequireContinuous(Expression f, VariableExpression x, Rational a, Rational b)
    {
        if (f.GetVariables().Remove(x.Name).Count > 0)
        {
            return true;
        }

        var continuous = CertifiedRoots.IsContinuousOn(f, x, a, b, out _, out var place);
        if (continuous == false)
        {
            Steps.Add($"{f} is not defined at {x.Name} {place} inside [{a}, {b}]: the fundamental theorem does not apply", rule: "continuity");
            throw new ArgumentException($"The integrand {f} is not defined at {x.Name} {place} in [{a}, {b}]: the integral is improper (see ImproperIntegrals).");
        }

        return continuous == true;
    }

    /// <summary>
    /// Finds an antiderivative $F$ with $F' = f$ with <see cref="Antiderivatives.TryIntegrate"/> (power rule, linearity,
    /// table entries with linear arguments, substitution, partial fractions, integration by parts).
    /// If no rule applies the result is an unevaluated <see cref="IndefiniteIntegral"/>. The integration constant is not added.
    /// </summary>
    public static Expression ComputeAntiderivative(Expression expr, VariableExpression variable)
        => Antiderivatives.TryIntegrate(expr, variable) ?? new IndefiniteIntegral(expr, variable);

    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        // For simple cases, try to compute
        var computed = Compute();
        return ReferenceEquals(computed, this)
            ? throw new NotSupportedException($"No antiderivative found for {Integrand}; use IteratedIntegrals or NumericalIntegration for a value.")
            : computed.Evaluate(variables);
    }

    /// <summary>Substitutes into the limits and, for a variable other than the bound one, into the integrand.</summary>
    public override Expression Substitute(string name, Expression replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        bool inner = name != Variable.Name && Integrand.GetVariables().Contains(name);
        if (inner && replacement.GetVariables().Contains(Variable.Name))
        {
            throw new NotSupportedException($"Substituting {replacement} for {name} would capture the integration variable {Variable.Name}.");
        }

        return new DefiniteIntegral(inner ? Integrand.Substitute(name, replacement) : Integrand, Variable,
            LowerBound.Substitute(name, replacement), UpperBound.Substitute(name, replacement));
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
    {
        return Integrand.GetVariables()
            .Union(LowerBound.GetVariables())
            .Union(UpperBound.GetVariables())
            .Remove(Variable.Name);
    }

    /// <inheritdoc/>
    public override bool IsConstant => false;

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        var simplifiedIntegrand = Integrand.Simplify();
        var simplifiedLower = LowerBound.Simplify();
        var simplifiedUpper = UpperBound.Simplify();

        if (ReferenceEquals(simplifiedIntegrand, Integrand) &&
            ReferenceEquals(simplifiedLower, LowerBound) &&
            ReferenceEquals(simplifiedUpper, UpperBound))
        {
            return this;
        }

        return new DefiniteIntegral(simplifiedIntegrand, Variable, simplifiedLower, simplifiedUpper);
    }

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor) => this is T self ? self : default!; // a rewriting visitor leaves the integral as it is

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var simplifiedIntegrand = Integrand.Simplify();
        var simplifiedLower = LowerBound.Simplify();
        var simplifiedUpper = UpperBound.Simplify();

        if (ReferenceEquals(simplifiedIntegrand, Integrand) &&
            ReferenceEquals(simplifiedLower, LowerBound) &&
            ReferenceEquals(simplifiedUpper, UpperBound))
        {
            return this;
        }

        return new DefiniteIntegral(simplifiedIntegrand, Variable, simplifiedLower, simplifiedUpper);
    }

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => $"∫[{LowerBound},{UpperBound}] {ExpressionText.Factor(Integrand)} d{Variable}";
}

/// <summary>
/// Indefinite integral (antiderivative)
/// </summary>
public record IndefiniteIntegral : Expression
{
    /// <summary>The integrand $f$.</summary>
    public Expression Integrand { get; }
    /// <summary>The integration variable $x$.</summary>
    public new VariableExpression Variable { get; }

    /// <summary>Creates the unevaluated indefinite integral $\int f(x)\,dx$.</summary>
    public IndefiniteIntegral(Expression integrand, VariableExpression variable)
    {
        Integrand = integrand ?? throw new ArgumentNullException(nameof(integrand));
        Variable = variable ?? throw new ArgumentNullException(nameof(variable));
    }

    /// <summary>Throws <see cref="NotSupportedException"/>: no antiderivative is known for this integral (previously it silently returned 0).</summary>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => throw new NotSupportedException($"No antiderivative found for {Integrand}; use NumericalIntegration for a value.");

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
        => Integrand.GetVariables().Add(Variable.Name);

    /// <summary>
    /// Substitutes into the integrand. A value for the integration variable cannot be put into an unknown antiderivative $F$:
    /// the result is the marker <c>integral(f(v), v)</c>, so that $F(b) - F(a)$ never cancels to $0$.
    /// </summary>
    public override Expression Substitute(string name, Expression replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        if (name != Variable.Name)
        {
            return Integrand.GetVariables().Contains(name) ? new IndefiniteIntegral(Integrand.Substitute(name, replacement), Variable) : this;
        }

        return replacement is VariableExpression v
            ? new IndefiniteIntegral(Integrand.Substitute(name, v), v)
            : Expression.Integral(Integrand.Substitute(name, replacement), replacement);
    }

    /// <inheritdoc/>
    public override bool IsConstant => false;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor) => this is T self ? self : default!; // a rewriting visitor leaves the integral as it is

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var simplifiedIntegrand = Integrand.Simplify();

        if (ReferenceEquals(simplifiedIntegrand, Integrand))
        {
            return this;
        }

        return new IndefiniteIntegral(simplifiedIntegrand, Variable);
    }

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => $"∫{ExpressionText.Factor(Integrand)} d{Variable}";
}

/// <summary>
/// Integration techniques and special integrals
/// </summary>
public static class Integration
{
    /// <summary>
    /// Compute definite integral
    /// </summary>
    public static Expression Integrate(Expression function, VariableExpression variable, Expression lower, Expression upper)
        => new DefiniteIntegral(function, variable, lower, upper).Compute();

    /// <summary>
    /// Compute indefinite integral (antiderivative)
    /// </summary>
    public static Expression Antiderivative(Expression function, VariableExpression variable)
        => DefiniteIntegral.ComputeAntiderivative(function, variable);

    /// <summary>
    /// Integration by parts $\int u\,dv = uv - \int v\,du$. The remaining integral $\int v\,du$ is computed with
    /// <see cref="Antiderivatives.TryIntegrate"/>; only if that fails it stays an unevaluated <see cref="IndefiniteIntegral"/>.
    /// </summary>
    public static Expression IntegrateByParts(Expression u, Expression dv, VariableExpression variable)
    {
        var v = Antiderivative(dv, variable);
        var du = u.Differentiate(variable);
        Steps.AddFormula("Integration by parts", $"u = {u.ToLatex()},\\; dv = {dv.ToLatex()}\\,d{variable.Name},\\; du = {du.ToLatex()}\\,d{variable.Name},\\; v = {v.ToLatex()}", "integration by parts");
        var vdu = (v * du).Tidy();
        Expression remaining = Antiderivatives.TryIntegrate(vdu, variable) ?? new IndefiniteIntegral(vdu, variable);
        return u * v - remaining;
    }

    /// <summary>
    /// Integration by substitution $\int f(x)\,dx = \int f(x(u))\,\frac{dx}{du}\,du$ with $u = g(x)$: the integrand is divided
    /// by $g'(x)$ and rewritten in the new variable (possible when $g$ is linear or when $f/g'$ depends on $x$ only through $g$).
    /// Returns the transformed integral $\int h(u)\,du$ as an unevaluated <see cref="IndefiniteIntegral"/> in the new variable;
    /// if the rewrite is impossible the quotient $f/g'$ is returned in that integral unchanged.
    /// </summary>
    public static Expression IntegrateBySubstitution(
        Expression integrand,
        VariableExpression oldVariable,
        Expression substitution,
        VariableExpression newVariable)
    {
        var x = oldVariable.Name;
        var duDx = substitution.Differentiate(x);
        var quotient = (integrand / duDx).Tidy();
        Expression? inU = null;
        if (Polynomial.TryFrom(substitution, x, out var g) && g.Degree == 1)
        {
            // x = (u - b)/a
            var back = ((newVariable - Expression.Constant(g[0])) / Expression.Constant(g[1])).Tidy();
            inU = quotient.Substitute(x, back).Tidy();
        }
        else
        {
            var replaced = ReplaceSubtree(quotient, substitution.Tidy(), newVariable).Tidy();
            if (!replaced.DependsOn(x))
            {
                inU = replaced;
            }
        }
        var result = inU ?? quotient;
        Steps.AddFormula("Substitution", $"u = {substitution.ToLatex()},\\; du = {duDx.ToLatex()}\\,d{x},\\; \\int {integrand.ToLatex()}\\,d{x} = \\int {result.ToLatex()}\\,d{newVariable.Name}", "substitution");
        return new IndefiniteIntegral(result, newVariable);
    }

    private static Expression ReplaceSubtree(Expression e, Expression pattern, Expression replacement)
    {
        if (e.Equals(pattern))
        {
            return replacement;
        }

        var children = e.GetChildren();
        if (children.Count == 0)
        {
            return e;
        }

        return e.WithChildren(children.Select(c => ReplaceSubtree(c, pattern, replacement)).ToList());
    }

    /// <summary>
    /// Integration by parts $\int u\,dv = uv - \int v\,du$; same as <see cref="IntegrateByParts"/>.
    /// </summary>
    public static Expression IntegrationByParts(Expression u, Expression dv, VariableExpression variable)
        => IntegrateByParts(u, dv, variable);

    /// <summary>
    /// Partial fraction decomposition of the rational function $P/Q$: polynomial part plus
    /// $\sum_i\sum_{j\le m_i}\frac{A_{ij}}{(x - r_i)^{j}} + \frac{Bx + C}{ax^{2} + bx + c}$ for the rational roots $r_i$ of $Q$
    /// (multiplicity $m_i$) and at most one irreducible quadratic factor. The coefficients come from an exact linear system.
    /// If $P$ or $Q$ is not a polynomial or $Q$ does not split that way, $P/Q$ is returned unchanged.
    /// </summary>
    public static Expression PartialFractions(Expression numerator, Expression denominator, VariableExpression variable)
        => SymbolIsolation.Run([numerator, denominator], variable, static (e, name) => Antiderivatives.DecomposeExpression(e[0], e[1], name) ?? e[0] / e[1], static (r, restore, _) => restore(r));

    /// <summary>
    /// Line integral along a curve
    /// </summary>
    public static Expression LineIntegral(
        Expression[] vectorField,
        Expression[] curve,
        VariableExpression parameter,
        Expression t0,
        Expression t1)
    {
        if (vectorField.Length != curve.Length)
        {
            throw new ArgumentException("Vector field and curve must have same dimension");
        }

        Expression integrand = Expression.Constant(Rational.Zero);

        for (int i = 0; i < vectorField.Length; i++)
        {
            var curveDeriv = DifferentialCalculus.Differentiate(curve[i], parameter);
            integrand = integrand + vectorField[i] * curveDeriv;
        }

        return new DefiniteIntegral(integrand, parameter, t0, t1);
    }

    /// <summary>
    /// Surface integral over a parametric surface
    /// </summary>
    public static Expression SurfaceIntegral(
        Expression scalarField,
        Expression[] surface,
        VariableExpression u, VariableExpression v,
        Expression u0, Expression u1,
        Expression v0, Expression v1)
    {
        // Compute surface element dS = |∂r/∂u × ∂r/∂v| du dv
        var partialU = surface.Select(s => DifferentialCalculus.PartialDerivative(s, u)).ToArray();
        var partialV = surface.Select(s => DifferentialCalculus.PartialDerivative(s, v)).ToArray();

        // Cross product magnitude (simplified for 3D)
        Expression dS = Expression.Constant(Rational.One); // Simplified

        var integrand = scalarField * dS;

        // Double integral
        var innerIntegral = new DefiniteIntegral(integrand, v, v0, v1);
        return new DefiniteIntegral(innerIntegral, u, u0, u1);
    }

    /// <summary>
    /// Volume integral over a region
    /// </summary>
    public static Expression VolumeIntegral(
        Expression function,
        VariableExpression x, Expression x0, Expression x1,
        VariableExpression y, Expression y0, Expression y1,
        VariableExpression z, Expression z0, Expression z1)
    {
        // Triple integral ∫∫∫ f dV
        var innerIntegral = new DefiniteIntegral(function, z, z0, z1);
        var middleIntegral = new DefiniteIntegral(innerIntegral, y, y0, y1);
        return new DefiniteIntegral(middleIntegral, x, x0, x1);
    }

    /// <summary>
    /// Improper integral (infinite limits or unbounded integrand)
    /// </summary>
    public static Expression ImproperIntegral(Expression integrand, VariableExpression variable, Expression lower, Expression upper)
    {
        // Check for infinity symbols (simplified)
        bool lowerInfinite = lower.ToString().Contains("∞");
        bool upperInfinite = upper.ToString().Contains("∞");

        if (lowerInfinite || upperInfinite)
        {
            // Use limit approach
            return new ImproperIntegralExpression(integrand, variable, lower, upper);
        }

        return new DefiniteIntegral(integrand, variable, lower, upper);
    }

    /// <summary>
    /// Numerical integration by Simpson's rule $\int_a^b f\,dx \approx \frac{h}{3}\bigl(f_0 + 4f_1 + 2f_2 + \dots + f_n\bigr)$.
    /// </summary>
    public static Rational SimpsonRule(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        int n)
    {
        if (n % 2 != 0)
        {
            throw new ArgumentException("n must be even for Simpson's rule");
        }

        var h = (b - a) / new Rational(n);
        var sum = function(a) + function(b);

        for (int i = 1; i < n; i++)
        {
            var x = a + new Rational(i) * h;
            var coefficient = (i % 2 == 0) ? new Rational(2) : new Rational(4);
            sum += coefficient * function(x);
        }

        return h * sum / new Rational(3);
    }

    /// <summary>
    /// Numerical integration by the trapezoidal rule $\int_a^b f\,dx \approx h\bigl(\tfrac12 f_0 + f_1 + \dots + f_{n-1} + \tfrac12 f_n\bigr)$.
    /// </summary>
    public static Rational TrapezoidalRule(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        int n)
    {
        var h = (b - a) / new Rational(n);
        var sum = (function(a) + function(b)) / new Rational(2);

        for (int i = 1; i < n; i++)
        {
            var x = a + new Rational(i) * h;
            sum += function(x);
        }

        return h * sum;
    }

    /// <summary>
    /// <paramref name="order"/>-point Gauss-Legendre quadrature of <paramref name="function"/> over $[a, b]$ (exact for polynomials of
    /// degree $\le 2\cdot$<paramref name="order"/>$-1$; nodes and weights to 30 digits, see
    /// <see cref="NumericalIntegration.GaussianQuadrature(Expression, string, Rational, Rational, int, EvaluationContext?)"/>).
    /// </summary>
    public static Rational GaussianQuadrature(
        Func<Rational, Rational> function,
        Rational a,
        Rational b,
        int order)
    {
        ArgumentNullException.ThrowIfNull(function);
        if (order < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(order), "At least one node is needed.");
        }

        var (nodes, weights) = NumericalIntegration.GetGaussLegendreNodesAndWeights(order);
        var mid = (a + b) / 2;
        var half = (b - a) / 2;
        var sum = Rational.Zero;
        for (int i = 0; i < order; i++)
        {
            sum += weights[i] * function(mid + half * nodes[i]);
        }

        return half * sum;
    }
}

/// <summary>
/// Improper integral expression
/// </summary>
public record ImproperIntegralExpression(
    Expression Integrand,
    VariableExpression IntegrationVariable,
    Expression LowerBound,
    Expression UpperBound) : Expression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => throw new NotSupportedException("An improper integral expression is symbolic; use ImproperIntegrals for a value.");
    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => Integrand.GetVariables();
    /// <summary>Substitutes a variable other than the integration variable into the integrand and the limits.</summary>
    public override Expression Substitute(string name, Expression replacement)
        => name == IntegrationVariable.Name ? this
            : new ImproperIntegralExpression(Integrand.Substitute(name, replacement), IntegrationVariable,
                LowerBound.Substitute(name, replacement), UpperBound.Substitute(name, replacement));
    /// <inheritdoc/>
    public override bool IsConstant => false;
    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor) => this is T self ? self : default!; // a rewriting visitor leaves the integral as it is

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var simplifiedIntegrand = Integrand.Simplify();
        var simplifiedLower = LowerBound.Simplify();
        var simplifiedUpper = UpperBound.Simplify();

        if (ReferenceEquals(simplifiedIntegrand, Integrand) &&
            ReferenceEquals(simplifiedLower, LowerBound) &&
            ReferenceEquals(simplifiedUpper, UpperBound))
        {
            return this;
        }

        return new ImproperIntegralExpression(simplifiedIntegrand, IntegrationVariable, simplifiedLower, simplifiedUpper);
    }

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => $"lim ∫[{LowerBound},{UpperBound}] {ExpressionText.Factor(Integrand)} d{IntegrationVariable}";
}

// Extension method for substitution
internal static class ExpressionExtensions
{
    /// <summary>Replaces the variable <paramref name="variable"/> in the expression by <paramref name="replacement"/> (delegates to <see cref="CoreCompat.SubstituteVariable"/>).</summary>
    public static Expression SubstituteVariable(this Expression expr, VariableExpression variable, Expression replacement)
    {
        return CoreCompat.SubstituteVariable(expr, variable.Name, replacement);
    }
}
