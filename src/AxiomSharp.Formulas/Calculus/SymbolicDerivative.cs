#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Formulas.Calculus;

/// <summary>
/// Symbolic differentiation by the sum, product $(fg)' = f'g + fg'$, quotient $(f/g)' = (f'g - fg')/g^{2}$, power and chain rules
/// for the elementary and special functions of the table of derivatives (<c>sin</c>, <c>cos</c>, <c>tan</c>, <c>sinh</c>, <c>arctan</c>, <c>ln</c>,
/// <c>log</c> = natural logarithm as in Core, <c>log10</c>, <c>exp</c>, <c>sqrt</c>, <c>erf</c>, <c>gamma</c>, ...). Unknown functions throw <see cref="NotSupportedException"/>.
/// </summary>
public sealed class SymbolicDerivative : IDerivative
{
    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public Expression Differentiate(Expression expression, VariableExpression variable)
        => SymbolIsolation.Run(expression, variable, (e__, n__) => Differentiate(e__, n__));

    /// <summary>
    /// Computes the derivative of an expression with respect to a variable and tidies it (constant folding, collected
    /// coefficients and powers: $\frac{d}{dx}x^3 = 3x^{2}$, not $3x^{3-1}$; no full normal form).
    /// </summary>
    public Expression Differentiate(Expression expression, string variable)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentException.ThrowIfNullOrEmpty(variable);
        return global::AxiomSharp.Calculus.ExpressionTidy.Tidy(Raw(expression, variable));
    }

    /// <summary>The derivative tree as produced by the rules, before simplification.</summary>
    private Expression Raw(Expression expression, string variable)
    {
        return expression switch
        {
            ConstantExpression => Expression.Constant(Rational.Zero),
            VariableExpression var => var.Name == variable
                ? Expression.Constant(Rational.One)
                : Expression.Constant(Rational.Zero),
            AddExpression or SubtractExpression => DifferentiateSum(expression, variable),
            MultiplyExpression mul => DifferentiateMultiply(mul, variable),
            DivideExpression div => DifferentiateDivide(div, variable),
            PowerExpression pow => DifferentiatePower(pow, variable),
            NegateExpression neg => DifferentiateNegate(neg, variable),
            FunctionExpression func => DifferentiateFunction(func, variable),
            _ => throw new NotSupportedException($"Differentiation not supported for {expression.GetType().Name}")
        };
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public Expression Differentiate(Expression expression, VariableExpression variable, int order)
        => SymbolIsolation.Run(expression, variable, (e__, n__) => Differentiate(e__, n__, order));

    /// <summary>
    /// Computes the nth derivative of an expression.
    /// </summary>
    public Expression Differentiate(Expression expression, string variable, int order)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentException.ThrowIfNullOrEmpty(variable);
        ArgumentOutOfRangeException.ThrowIfNegative(order);

        var result = expression;
        for (int i = 0; i < order; i++)
        {
            result = global::AxiomSharp.Calculus.ExpressionTidy.Tidy(Raw(result, variable));
        }

        return result;
    }

    /// <summary>
    /// Computes the partial derivative with respect to multiple variables.
    /// </summary>
    public Expression PartialDerivative(Expression expression, Dictionary<string, int> variables)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(variables);

        var result = expression;
        foreach (var (variable, order) in variables)
        {
            result = Differentiate(result, variable, order);
        }

        return global::AxiomSharp.Calculus.ExpressionTidy.Tidy(result);
    }

    // d/dx (f ± g) = f' ± g', along the left spine in a loop (long sums must not recurse per term).
    private Expression DifferentiateSum(Expression expression, string variable)
    {
        var spine = new Stack<BinaryExpression>();
        while (expression is AddExpression or SubtractExpression)
        {
            spine.Push((BinaryExpression)expression);
            expression = ((BinaryExpression)expression).Left;
        }

        var result = Raw(expression, variable);
        while (spine.TryPop(out var node))
        {
            result = node is AddExpression ? result + Raw(node.Right, variable) : result - Raw(node.Right, variable);
        }

        return result;
    }

    private Expression DifferentiateMultiply(MultiplyExpression mul, string variable)
    {
        // Product rule: d/dx (f * g) = f' * g + f * g'
        var left = mul.Left;
        var right = mul.Right;
        var leftDeriv = Raw(left, variable);
        var rightDeriv = Raw(right, variable);

        return (leftDeriv * right) + (left * rightDeriv);
    }

    private Expression DifferentiateDivide(DivideExpression div, string variable)
    {
        // Quotient rule: d/dx (f / g) = (f' * g - f * g') / g²
        var numerator = div.Left;
        var denominator = div.Right;
        var numeratorDeriv = Raw(numerator, variable);
        var denominatorDeriv = Raw(denominator, variable);

        var numeratorResult = (numeratorDeriv * denominator) - (numerator * denominatorDeriv);
        var denominatorResult = Expression.Pow(denominator, Expression.Constant(new Rational(2, 1)));

        return numeratorResult / denominatorResult;
    }

    private Expression DifferentiatePower(PowerExpression pow, string variable)
    {
        var baseExpr = pow.Base;
        var exponent = pow.Exponent;

        // Special case: constant exponent
        if (IsConstantWithRespectTo(exponent, variable))
        {
            // d/dx (f^n) = n * f^(n-1) * f'
            var baseDeriv = Raw(baseExpr, variable);
            var newExponent = exponent - Expression.Constant(Rational.One);
            return exponent * Expression.Pow(baseExpr, newExponent) * baseDeriv;
        }

        // General case: f^g = exp(g * ln(f))
        // d/dx (f^g) = f^g * (g' * ln(f) + g * f'/f)
        var generalBaseDeriv = Raw(baseExpr, variable);
        var exponentDeriv = Raw(exponent, variable);
        var lnBase = Expression.Function("ln", baseExpr);

        return pow * ((exponentDeriv * lnBase) + (exponent * generalBaseDeriv / baseExpr));
    }

    private Expression DifferentiateNegate(NegateExpression neg, string variable)
    {
        // d/dx (-f) = -d/dx f
        return -Raw(neg.Operand, variable);
    }

    private Expression DifferentiateFunction(FunctionExpression func, string variable)
    {
        // Chain rule: d/dx f(g(x)) = f'(g(x)) * g'(x)
        var argument = func.Argument;
        var argumentDeriv = Raw(argument, variable);

        return func.FunctionName.ToLowerInvariant() switch
        {
            "sin" => Expression.Function("cos", argument) * argumentDeriv,
            "cos" => -Expression.Function("sin", argument) * argumentDeriv,
            "tan" => Expression.Pow(Expression.Function("sec", argument), Expression.Constant(new Rational(2, 1))) * argumentDeriv,
            "ln" => argumentDeriv / argument,
            "log" => argumentDeriv / argument,   // Core evaluates log as the natural logarithm
            "log10" or "lg" => argumentDeriv / (argument * Expression.Function("ln", Expression.Constant(new Rational(10, 1)))),
            "exp" => Expression.Function("exp", argument) * argumentDeriv,
            "sqrt" => argumentDeriv / (Expression.Constant(new Rational(2, 1)) * Expression.Function("sqrt", argument)),
            "sin²" or "sin^2" => Expression.Constant(new Rational(2, 1)) * Expression.Function("sin", argument) * Expression.Function("cos", argument) * argumentDeriv,
            "cos²" or "cos^2" => Expression.Constant(new Rational(-2, 1)) * Expression.Function("sin", argument) * Expression.Function("cos", argument) * argumentDeriv,
            _ => (global::AxiomSharp.Calculus.SymbolicDifferentiation.FunctionDerivative(func.FunctionName, argument)
                  ?? throw new NotSupportedException($"Differentiation not supported for function: {func.FunctionName}")) * argumentDeriv
        };
    }

    private static bool IsConstantWithRespectTo(Expression expression, string variable)
    {
        return !expression.GetVariables().Contains(variable);
    }
}
