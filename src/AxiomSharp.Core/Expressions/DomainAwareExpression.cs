using System.Collections.Immutable;
using AxiomSharp.Core.Domains;
using AxiomSharp.Core.NumberSystems;
using static AxiomSharp.Core.Domains.Domains;

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// Associates a variable with the domain $D$ its values must belong to.
/// </summary>
/// <param name="Domain">The domain the value has to belong to</param>
public record DomainConstraint<T>(IDomain<T> Domain) where T : IEquatable<T>;

/// <summary>
/// Base class of expressions that carry domain constraints on their variables and validate them before evaluation.
/// </summary>
public abstract record DomainAwareExpression : Expression
{
    /// <summary>
    /// Returns the domain required for each constrained variable, keyed by variable name.
    /// </summary>
    public abstract IReadOnlyDictionary<string, object> GetDomainConstraints();

    /// <summary>
    /// Checks that every constrained variable has an assigned value inside its domain.
    /// </summary>
    public virtual bool ValidateDomainsForVariables(IReadOnlyDictionary<string, Rational> variables)
    {
        var constraints = GetDomainConstraints();

        foreach (var (variableName, value) in variables)
        {
            if (constraints.TryGetValue(variableName, out var constraintObj) &&
                constraintObj is DomainConstraint<Rational> constraint)
            {
                if (!constraint.Domain.Contains(value))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        if (!ValidateDomainsForVariables(variables))
        {
            throw new ArgumentException("Variable values do not satisfy domain constraints");
        }

        return EvaluateInternal(variables);
    }

    /// <summary>
    /// Evaluates the expression after the domain constraints were validated.
    /// </summary>
    protected abstract Rational EvaluateInternal(IReadOnlyDictionary<string, Rational> variables);

    /// <summary>
    /// Wraps <paramref name="expression"/> with a domain constraint for one variable.
    /// </summary>
    public static DomainAwareExpression WithDomainConstraint(Expression expression, string variableName, IDomain<Rational> domain)
    {
        return new DomainConstrainedExpression(expression, new Dictionary<string, object>
        {
            [variableName] = new DomainConstraint<Rational>(domain)
        });
    }

    /// <summary>Wraps <paramref name="expression"/> with a domain constraint for a typed variable.</summary>
    public static DomainAwareExpression WithDomainConstraint(Expression expression, VariableExpression variable, IDomain<Rational> domain)
        => WithDomainConstraint(expression, variable.Name, domain);

    /// <summary>
    /// Wraps <paramref name="expression"/> with domain constraints for several variables.
    /// </summary>
    public static DomainAwareExpression WithDomainConstraints(Expression expression,
        IReadOnlyDictionary<string, IDomain<Rational>> domainConstraints)
    {
        var constraints = domainConstraints.ToDictionary(
            kvp => kvp.Key,
            kvp => (object)new DomainConstraint<Rational>(kvp.Value)
        );

        return new DomainConstrainedExpression(expression, constraints);
    }
}

/// <summary>
/// An expression together with the domains its variables must stay in.
/// </summary>
/// <param name="InnerExpression">The wrapped expression</param>
/// <param name="Constraints">The required domain for each variable, keyed by variable name</param>
public partial record DomainConstrainedExpression(
    Expression InnerExpression,
    IReadOnlyDictionary<string, object> Constraints
) : DomainAwareExpression
{
    /// <inheritdoc/>
    public override IReadOnlyDictionary<string, object> GetDomainConstraints() => Constraints;

    /// <inheritdoc/>
    protected override Rational EvaluateInternal(IReadOnlyDictionary<string, Rational> variables)
    {
        return InnerExpression.Evaluate(variables);
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => InnerExpression.GetVariables();

    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => InnerExpression.Simplify();

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor) => InnerExpression.Accept(visitor);

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) =>
        InnerExpression.ToString(format, formatProvider);
}

/// <summary>
/// Infers value domains of functions and expressions (e.g. $\ln x$ requires $x > 0$).
/// </summary>
public static class ExpressionDomainInference
{
    /// <summary>
    /// Returns the domain the argument of a function has to lie in (for example $(0,\infty)$ for <c>log</c>), or <c>null</c> if unrestricted.
    /// </summary>
    public static IDomain<Rational>? InferDomainForFunction(string functionName, Expression argument,
        IReadOnlyDictionary<string, IDomain<Rational>> variableDomains)
    {
        return functionName switch
        {
            "log" or "ln" or "log10" or "log2" => InferLogDomain(argument, variableDomains),
            "sqrt" => InferSqrtDomain(argument, variableDomains),
            "sin" or "cos" or "tan" => RealNumbers,
            "exp" => RealNumbers,
            _ => null
        };
    }

    private static IDomain<Rational>? InferLogDomain(Expression argument,
        IReadOnlyDictionary<string, IDomain<Rational>> variableDomains)
    {
        var argDomain = InferExpressionDomain(argument, variableDomains);

        if (argDomain == PositiveRealNumbers ||
            (argDomain is IntervalDomain interval && interval.Lower > Rational.Zero))
        {
            return RealNumbers;
        }

        return null;
    }

    private static IDomain<Rational>? InferSqrtDomain(Expression argument,
        IReadOnlyDictionary<string, IDomain<Rational>> variableDomains)
    {
        var argDomain = InferExpressionDomain(argument, variableDomains);

        if (argDomain == PositiveRealNumbers ||
            argDomain == NaturalNumbers ||
            (argDomain is IntervalDomain interval && interval.Lower >= Rational.Zero))
        {
            return PositiveRealNumbers;
        }

        return null;
    }

    /// <summary>
    /// Infers the domain of the values of an expression from the domains of its variables, or <c>null</c> if unknown.
    /// </summary>
    public static IDomain<Rational>? InferExpressionDomain(Expression expression,
        IReadOnlyDictionary<string, IDomain<Rational>> variableDomains)
    {
        return expression switch
        {
            ConstantExpression constant => InferConstantDomain(constant.Value),
            VariableExpression variable => variableDomains.TryGetValue(variable.Name, out var domain) ? domain : RealDomain.Instance.AsGeneric(),
            AddExpression add => InferBinaryOperationDomain(add.Left, add.Right, variableDomains, InferAdditionDomain),
            SubtractExpression sub => InferBinaryOperationDomain(sub.Left, sub.Right, variableDomains, InferSubtractionDomain),
            MultiplyExpression mul => InferBinaryOperationDomain(mul.Left, mul.Right, variableDomains, InferMultiplicationDomain),
            DivideExpression div => InferBinaryOperationDomain(div.Left, div.Right, variableDomains, InferDivisionDomain),
            PowerExpression pow => InferBinaryOperationDomain(pow.Base, pow.Exponent, variableDomains, InferPowerDomain),
            FunctionExpression func => InferDomainForFunction(func.FunctionName, func.Argument, variableDomains),
            NegateExpression neg => InferNegateDomain(neg.Operand, variableDomains),
            _ => null
        };
    }

    private static IDomain<Rational> InferConstantDomain(Rational value)
    {
        if (value > Rational.Zero)
        {
            return PositiveRealNumbers;
        }

        if (value < Rational.Zero)
        {
            return NegativeRealNumbers;
        }

        return RealNumbers;
    }

    private static IDomain<Rational>? InferBinaryOperationDomain(Expression left, Expression right,
        IReadOnlyDictionary<string, IDomain<Rational>> variableDomains,
        Func<IDomain<Rational>?, IDomain<Rational>?, IDomain<Rational>?> operationInference)
    {
        var leftDomain = InferExpressionDomain(left, variableDomains);
        var rightDomain = InferExpressionDomain(right, variableDomains);
        return operationInference(leftDomain, rightDomain);
    }

    private static IDomain<Rational>? InferAdditionDomain(IDomain<Rational>? left, IDomain<Rational>? right)
    {
        if (left == null || right == null)
        {
            return null;
        }

        if (left == PositiveRealNumbers && right == PositiveRealNumbers)
        {
            return PositiveRealNumbers;
        }

        if (left == NegativeRealNumbers && right == NegativeRealNumbers)
        {
            return NegativeRealNumbers;
        }

        return RealNumbers;
    }

    private static IDomain<Rational>? InferSubtractionDomain(IDomain<Rational>? left, IDomain<Rational>? right)
    {
        if (left == null || right == null)
        {
            return null;
        }

        return RealNumbers;
    }

    private static IDomain<Rational>? InferMultiplicationDomain(IDomain<Rational>? left, IDomain<Rational>? right)
    {
        if (left == null || right == null)
        {
            return null;
        }

        if (left == PositiveRealNumbers && right == PositiveRealNumbers)
        {
            return PositiveRealNumbers;
        }

        if ((left == PositiveRealNumbers && right == NegativeRealNumbers) ||
            (left == NegativeRealNumbers && right == PositiveRealNumbers))
        {
            return NegativeRealNumbers;
        }

        if (left == NegativeRealNumbers && right == NegativeRealNumbers)
        {
            return PositiveRealNumbers;
        }

        return RealNumbers;
    }

    private static IDomain<Rational>? InferDivisionDomain(IDomain<Rational>? left, IDomain<Rational>? right)
    {
        if (left == null || right == null)
        {
            return null;
        }

        if (left == PositiveRealNumbers && right == PositiveRealNumbers)
        {
            return PositiveRealNumbers;
        }

        return RealNumbers;
    }

    private static IDomain<Rational>? InferPowerDomain(IDomain<Rational>? baseDomain, IDomain<Rational>? exponentDomain)
    {
        if (baseDomain == null || exponentDomain == null)
        {
            return null;
        }

        if (baseDomain == PositiveRealNumbers)
        {
            return PositiveRealNumbers;
        }

        return RealNumbers;
    }

    private static IDomain<Rational>? InferNegateDomain(Expression operand,
        IReadOnlyDictionary<string, IDomain<Rational>> variableDomains)
    {
        var operandDomain = InferExpressionDomain(operand, variableDomains);

        return operandDomain switch
        {
            var d when d == PositiveRealNumbers => NegativeRealNumbers,
            var d when d == NegativeRealNumbers => PositiveRealNumbers,
            _ => RealNumbers
        };
    }
}

/// <summary>
/// Factory methods for expressions that guard against domain errors.
/// </summary>
public static class DomainAwareOperations
{
    /// <summary>
    /// Creates $\ln x$ guarded by the constraint $x > 0$.
    /// </summary>
    public static Expression CreateSafeLog(Expression argument)
    {
        var constraints = new Dictionary<string, IDomain<Rational>>();

        foreach (var variable in argument.GetVariables())
        {
            constraints[variable] = PositiveRealNumbers;
        }

        var domainAware = DomainAwareExpression.WithDomainConstraints(argument, constraints);
        return Expression.Log(domainAware);
    }

    /// <summary>
    /// Creates $\sqrt{x}$ guarded by the constraint $x \ge 0$.
    /// </summary>
    public static Expression CreateSafeSqrt(Expression argument)
    {
        var constraints = new Dictionary<string, IDomain<Rational>>();

        foreach (var variable in argument.GetVariables())
        {
            constraints[variable] = new IntervalDomain(Rational.Zero, null, true, false).AsGeneric();
        }

        var domainAware = DomainAwareExpression.WithDomainConstraints(argument, constraints);
        return Expression.Sqrt(domainAware);
    }

    /// <summary>
    /// Creates $a / b$ guarded by the constraint $b \ne 0$.
    /// </summary>
    public static Expression CreateSafeDivision(Expression numerator, Expression denominator)
    {
        var constraints = new Dictionary<string, IDomain<Rational>>();

        foreach (var variable in denominator.GetVariables())
        {
            constraints[variable] = new ExclusionDomain<Rational>(RealNumbers, new[] { Rational.Zero });
        }

        var domainAwareDenominator = DomainAwareExpression.WithDomainConstraints(denominator, constraints);
        return numerator / domainAwareDenominator;
    }
}
