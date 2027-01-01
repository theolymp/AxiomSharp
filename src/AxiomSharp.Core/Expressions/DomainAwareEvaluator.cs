using System.Collections.Immutable;
using AxiomSharp.Core.Domains;
using AxiomSharp.Core.NumberSystems;
using static AxiomSharp.Core.Domains.Domains;

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// Evaluates expressions with domain validation and constraint checking.
/// Ensures mathematical correctness by validating that all operations respect their domains.
/// </summary>
public class DomainAwareEvaluator
{
    private readonly IReadOnlyDictionary<string, IDomain<Rational>> _variableDomains;

    /// <summary>
    /// Creates an evaluator that checks variable assignments against the given variable domains.
    /// </summary>
    public DomainAwareEvaluator(IReadOnlyDictionary<string, IDomain<Rational>>? variableDomains = null)
    {
        _variableDomains = variableDomains ?? new Dictionary<string, IDomain<Rational>>();
    }

    /// <summary>
    /// Evaluates an expression with domain validation.
    /// </summary>
    /// <param name="expression">Expression to evaluate</param>
    /// <param name="variables">Variable assignments</param>
    /// <returns>Evaluated result</returns>
    /// <exception cref="DomainViolationException">When domain constraints are violated</exception>
    public Rational Evaluate(Expression expression, IReadOnlyDictionary<string, Rational> variables)
    {
        // First validate all variable assignments against their domains
        ValidateVariableAssignments(variables);

        // Check if the expression is valid given the variable domains
        ValidateExpressionDomains(expression, variables);

        // Perform the evaluation
        return EvaluateWithDomainChecks(expression, variables);
    }

    /// <summary>
    /// Infers the result domain of an expression given variable domains.
    /// </summary>
    public IDomain<Rational>? InferResultDomain(Expression expression)
    {
        return ExpressionDomainInference.InferExpressionDomain(expression, _variableDomains);
    }

    private void ValidateVariableAssignments(IReadOnlyDictionary<string, Rational> variables)
    {
        foreach (var (variableName, value) in variables)
        {
            if (_variableDomains.TryGetValue(variableName, out var domain))
            {
                if (!domain.Contains(value))
                {
                    throw new DomainViolationException(
                        $"Variable '{variableName}' = {value} is not in required domain {domain}");
                }
            }
        }
    }

    private void ValidateExpressionDomains(Expression expression, IReadOnlyDictionary<string, Rational> variables)
    {
        switch (expression)
        {
            case FunctionExpression func:
                ValidateFunctionDomain(func, variables);
                break;

            case DivideExpression div:
                ValidateDivisionDomain(div, variables);
                break;

            case PowerExpression pow:
                ValidatePowerDomain(pow, variables);
                break;

            case BinaryExpression binary:
                ValidateExpressionDomains(binary.Left, variables);
                ValidateExpressionDomains(binary.Right, variables);
                break;

            case NegateExpression neg:
                ValidateExpressionDomains(neg.Operand, variables);
                break;
        }
    }

    private void ValidateFunctionDomain(FunctionExpression func, IReadOnlyDictionary<string, Rational> variables)
    {
        ValidateExpressionDomains(func.Argument, variables);

        switch (func.FunctionName)
        {
            case "log" or "ln" or "log10" or "log2":
                ValidateLogDomain(func.Argument, variables);
                break;
            case "sqrt":
                ValidateSqrtDomain(func.Argument, variables);
                break;
            case "asin" or "arcsin":
            case "acos" or "arccos":
                ValidateInverseTrigDomain(func.Argument, variables);
                break;
        }
    }

    private void ValidateLogDomain(Expression argument, IReadOnlyDictionary<string, Rational> variables)
    {
        if (argument is ConstantExpression constant)
        {
            if (constant.Value <= Rational.Zero)
            {
                throw new DomainViolationException($"log({constant.Value}) is undefined - argument must be positive");
            }
        }
        else
        {
            // For non-constant expressions, check if we can infer they're positive
            var argDomain = ExpressionDomainInference.InferExpressionDomain(argument, _variableDomains);
            if (argDomain != null && argDomain != PositiveRealNumbers)
            {
                var argValue = argument.Evaluate(variables);
                if (argValue <= Rational.Zero)
                {
                    throw new DomainViolationException($"log({argValue}) is undefined - argument must be positive");
                }
            }
        }
    }

    private void ValidateSqrtDomain(Expression argument, IReadOnlyDictionary<string, Rational> variables)
    {
        if (argument is ConstantExpression constant)
        {
            if (constant.Value < Rational.Zero)
            {
                throw new DomainViolationException($"sqrt({constant.Value}) is undefined in real domain - argument must be non-negative");
            }
        }
        else
        {
            var argValue = argument.Evaluate(variables);
            if (argValue < Rational.Zero)
            {
                throw new DomainViolationException($"sqrt({argValue}) is undefined in real domain - argument must be non-negative");
            }
        }
    }

    private void ValidateInverseTrigDomain(Expression argument, IReadOnlyDictionary<string, Rational> variables)
    {
        var argValue = argument.Evaluate(variables);
        if (Rational.Abs(argValue) > Rational.One)
        {
            throw new DomainViolationException($"Inverse trig function argument {argValue} must be in [-1, 1]");
        }
    }

    private void ValidateDivisionDomain(DivideExpression div, IReadOnlyDictionary<string, Rational> variables)
    {
        ValidateExpressionDomains(div.Left, variables);
        ValidateExpressionDomains(div.Right, variables);

        if (div.Right is ConstantExpression constant && constant.Value == Rational.Zero)
        {
            throw new DomainViolationException("Division by zero");
        }

        var denomValue = div.Right.Evaluate(variables);
        if (denomValue == Rational.Zero)
        {
            throw new DomainViolationException($"Division by zero: denominator evaluates to {denomValue}");
        }
    }

    private void ValidatePowerDomain(PowerExpression pow, IReadOnlyDictionary<string, Rational> variables)
    {
        ValidateExpressionDomains(pow.Base, variables);
        ValidateExpressionDomains(pow.Exponent, variables);

        if (pow.Base is ConstantExpression baseConst && pow.Exponent is ConstantExpression expConst)
        {
            // Check for problematic cases
            if (baseConst.Value == Rational.Zero && expConst.Value <= Rational.Zero)
            {
                throw new DomainViolationException("0^0 or 0^(negative) is undefined");
            }

            if (baseConst.Value < Rational.Zero && !expConst.Value.IsInteger)
            {
                throw new DomainViolationException("Negative base with fractional exponent requires complex domain");
            }
        }
        else
        {
            var baseValue = pow.Base.Evaluate(variables);
            var expValue = pow.Exponent.Evaluate(variables);

            if (baseValue == Rational.Zero && expValue <= Rational.Zero)
            {
                throw new DomainViolationException($"{baseValue}^{expValue} is undefined");
            }

            if (baseValue < Rational.Zero && !expValue.IsInteger)
            {
                throw new DomainViolationException($"({baseValue})^({expValue}) requires complex domain for negative base with fractional exponent");
            }
        }
    }

    private Rational EvaluateWithDomainChecks(Expression expression, IReadOnlyDictionary<string, Rational> variables)
    {
        try
        {
            var result = expression.Evaluate(variables);

            // Validate that the result is in the expected codomain
            var expectedDomain = InferResultDomain(expression);
            if (expectedDomain != null && !expectedDomain.Contains(result))
            {
                throw new DomainViolationException($"Expression result {result} is not in expected domain {expectedDomain}");
            }

            return result;
        }
        catch (Exception ex) when (!(ex is DomainViolationException))
        {
            throw new DomainViolationException($"Domain-related evaluation error: {ex.Message}", ex);
        }
    }
}

/// <summary>
/// Represents a domain constraint violation during expression evaluation.
/// </summary>
public class DomainViolationException : InvalidOperationException
{
    /// <summary>
    /// Creates the exception with a message.
    /// </summary>
    public DomainViolationException(string message) : base(message) { }
    /// <summary>
    /// Creates the exception with a message and an inner exception.
    /// </summary>
    public DomainViolationException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// Factory for creating domain-aware expressions and evaluators.
/// </summary>
public static class DomainMath
{
    /// <summary>
    /// Creates a logarithm expression with automatic domain constraints.
    /// </summary>
    public static DomainAwareExpression Log(Expression argument)
    {
        var constraints = ExtractDomainConstraints(argument, PositiveRealNumbers);
        return DomainAwareExpression.WithDomainConstraints(Expression.Log(argument), constraints);
    }

    /// <summary>
    /// Creates a square root expression with automatic domain constraints.
    /// </summary>
    public static DomainAwareExpression Sqrt(Expression argument)
    {
        var constraints = ExtractDomainConstraints(argument, NonNegativeRealNumbers);
        return DomainAwareExpression.WithDomainConstraints(Expression.Sqrt(argument), constraints);
    }

    /// <summary>
    /// Creates a division expression with automatic domain constraints.
    /// </summary>
    public static DomainAwareExpression Divide(Expression numerator, Expression denominator)
    {
        var constraints = ExtractDomainConstraints(denominator, new ExclusionDomain<Rational>(RealNumbers, new[] { Rational.Zero }));
        return DomainAwareExpression.WithDomainConstraints(numerator / denominator, constraints);
    }

    /// <summary>
    /// Creates an inverse sine expression with automatic domain constraints.
    /// </summary>
    public static DomainAwareExpression ArcSin(Expression argument)
    {
        var constraints = ExtractDomainConstraints(argument, new IntervalDomain(Rational.NegativeOne, Rational.One).AsGeneric());
        return DomainAwareExpression.WithDomainConstraints(Expression.Function("asin", argument), constraints);
    }

    /// <summary>
    /// Creates an inverse cosine expression with automatic domain constraints.
    /// </summary>
    public static DomainAwareExpression ArcCos(Expression argument)
    {
        var constraints = ExtractDomainConstraints(argument, new IntervalDomain(Rational.NegativeOne, Rational.One).AsGeneric());
        return DomainAwareExpression.WithDomainConstraints(Expression.Function("acos", argument), constraints);
    }

    /// <summary>
    /// Creates a domain-aware evaluator with specified variable domains.
    /// </summary>
    public static DomainAwareEvaluator CreateEvaluator(IDictionary<string, IDomain<Rational>> variableDomains)
    {
        return new DomainAwareEvaluator(variableDomains.AsReadOnly());
    }

    /// <summary>
    /// Creates a domain-aware evaluator with variable domain constraints.
    /// </summary>
    public static DomainAwareEvaluator CreateEvaluator(params (string variableName, IDomain<Rational> domain)[] variableDomains)
    {
        var domainDict = variableDomains.ToDictionary(vd => vd.variableName, vd => vd.domain);
        return new DomainAwareEvaluator(domainDict);
    }

    private static Dictionary<string, IDomain<Rational>> ExtractDomainConstraints(Expression expression, IDomain<Rational> requiredDomain)
    {
        var constraints = new Dictionary<string, IDomain<Rational>>();

        foreach (var variable in expression.GetVariables())
        {
            constraints[variable] = requiredDomain;
        }

        return constraints;
    }
}

/// <summary>
/// Extension methods for working with domain-aware expressions.
/// </summary>
public static class ExpressionDomainExtensions
{
    /// <summary>
    /// Evaluates an expression with domain validation.
    /// </summary>
    public static Rational EvaluateWithDomains(this Expression expression,
        IReadOnlyDictionary<string, Rational> variables,
        IReadOnlyDictionary<string, IDomain<Rational>>? variableDomains = null)
    {
        var evaluator = new DomainAwareEvaluator(variableDomains);
        return evaluator.Evaluate(expression, variables);
    }

    /// <summary>
    /// Infers the domain of an expression given variable domains.
    /// </summary>
    public static IDomain<Rational>? InferDomain(this Expression expression,
        IReadOnlyDictionary<string, IDomain<Rational>>? variableDomains = null)
    {
        return ExpressionDomainInference.InferExpressionDomain(expression, variableDomains ?? new Dictionary<string, IDomain<Rational>>());
    }

    /// <summary>
    /// Creates a domain-constrained version of this expression.
    /// </summary>
    public static DomainAwareExpression WithDomainConstraint(this Expression expression,
        string variableName, IDomain<Rational> domain)
    {
        return DomainAwareExpression.WithDomainConstraint(expression, variableName, domain);
    }

    /// <summary>
    /// Creates a domain-constrained version of this expression with multiple constraints.
    /// </summary>
    public static DomainAwareExpression WithDomainConstraints(this Expression expression,
        IReadOnlyDictionary<string, IDomain<Rational>> domainConstraints)
    {
        return DomainAwareExpression.WithDomainConstraints(expression, domainConstraints);
    }
}
