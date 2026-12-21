#nullable enable

using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Formulas.Calculus;

/// <summary>
/// Interface for computing derivatives of mathematical expressions.
/// </summary>
public interface IDerivative
{
    /// <summary>
    /// Computes the derivative $f'(x)$ of an expression with respect to a variable.
    /// </summary>
    /// <param name="expression">The expression to differentiate</param>
    /// <param name="variable">The variable to differentiate with respect to</param>
    /// <returns>The derivative expression</returns>
    Expression Differentiate(Expression expression, string variable);

    /// <summary>
    /// Computes the $n$-th derivative $f^{(n)}(x)$ of an expression.
    /// </summary>
    /// <param name="expression">The expression to differentiate</param>
    /// <param name="variable">The variable to differentiate with respect to</param>
    /// <param name="order">The order of the derivative (n)</param>
    /// <returns>The nth derivative expression</returns>
    Expression Differentiate(Expression expression, string variable, int order);

    /// <summary>
    /// Computes partial derivatives with respect to several variables, each with its order.
    /// </summary>
    /// <param name="expression">The expression to differentiate</param>
    /// <param name="variables">The variables and their orders</param>
    /// <returns>The partial derivative expression</returns>
    Expression PartialDerivative(Expression expression, Dictionary<string, int> variables);
}
