#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Formulas.Calculus;

/// <summary>
/// Interface for computing integrals of mathematical expressions.
/// </summary>
public interface IIntegral
{
    /// <summary>
    /// Computes an antiderivative $\int f\,dx$ of an expression.
    /// </summary>
    /// <param name="expression">The expression to integrate</param>
    /// <param name="variable">The variable to integrate with respect to</param>
    /// <returns>The antiderivative expression</returns>
    Expression Integrate(Expression expression, string variable);

    /// <summary>
    /// Computes the definite integral $\int_a^b f(x)\,dx$ over a specified range.
    /// </summary>
    /// <param name="expression">The expression to integrate</param>
    /// <param name="variable">The variable to integrate with respect to</param>
    /// <param name="lowerBound">The lower bound of integration</param>
    /// <param name="upperBound">The upper bound of integration</param>
    /// <returns>The definite integral value</returns>
    Rational DefiniteIntegral(Expression expression, string variable, Rational lowerBound, Rational upperBound);

    /// <summary>
    /// Computes a multiple integral over specified variables and bounds.
    /// </summary>
    /// <param name="expression">The expression to integrate</param>
    /// <param name="integrationSpec">Specification of variables and their bounds</param>
    /// <returns>The multiple integral result</returns>
    Rational MultipleIntegral(Expression expression, List<IntegrationBounds> integrationSpec);
}

/// <summary>
/// Represents integration bounds for a single variable: constant bounds, or (through <see cref="Region"/>) bounds that are
/// expressions in the variables of the outer integrals, for example $\int_0^1\!\int_0^{x} f\,dy\,dx$.
/// </summary>
/// <param name="Variable">The variable name</param>
/// <param name="LowerBound">The lower bound of integration (constant bounds)</param>
/// <param name="UpperBound">The upper bound of integration (constant bounds)</param>
public readonly record struct IntegrationBounds(
    string Variable,
    Rational LowerBound,
    Rational UpperBound)
{
    /// <summary>Lower bound as an expression (set by <see cref="Region"/>), otherwise <c>null</c>.</summary>
    public Expression? LowerExpression { get; init; }

    /// <summary>Upper bound as an expression (set by <see cref="Region"/>), otherwise <c>null</c>.</summary>
    public Expression? UpperExpression { get; init; }

    /// <summary>The lower bound as an expression (constant bounds become constants).</summary>
    public Expression Lower => LowerExpression ?? Expression.Constant(LowerBound);

    /// <summary>The upper bound as an expression (constant bounds become constants).</summary>
    public Expression Upper => UpperExpression ?? Expression.Constant(UpperBound);

    /// <summary>
    /// Bounds $g(\dots) \le$ <paramref name="variable"/> $\le h(\dots)$ that may depend on the variables of the <b>outer</b>
    /// integrals (later entries of the specification), for regions such as the triangle $0 \le y \le x \le 1$.
    /// </summary>
    public static IntegrationBounds Region(string variable, Expression lower, Expression upper)
    {
        ArgumentException.ThrowIfNullOrEmpty(variable);
        ArgumentNullException.ThrowIfNull(lower);
        ArgumentNullException.ThrowIfNull(upper);
        return new IntegrationBounds(variable, Rational.Zero, Rational.Zero) { LowerExpression = lower, UpperExpression = upper };
    }
}
