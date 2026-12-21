#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Formulas.Calculus;

/// <summary>
/// Strict (throwing) calculus extensions on expressions: <c>DifferentiateStrict</c> and <c>IntegrateStrict</c> throw
/// <see cref="NotSupportedException"/> instead of returning unevaluated results. The lenient, canonical
/// <c>Differentiate</c>/<c>Integrate</c> extensions live in <c>AxiomSharp.Calculus</c> (no name clash when both namespaces are imported).
/// </summary>
public static class CalculusExtensions
{
    private static readonly SymbolicDerivative DefaultDerivative = new();
    private static readonly SymbolicIntegral DefaultIntegral = new();

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Expression DifferentiateStrict(this Expression expression, VariableExpression variable)
        => SymbolIsolation.Run(expression, variable, (e__, n__) => DifferentiateStrict(e__, n__));

    /// <summary>
    /// Computes the derivative $\dfrac{d}{dx}f$ of this expression with respect to the variable named <paramref name="variable"/>.
    /// </summary>
    /// <param name="expression">The expression to differentiate</param>
    /// <param name="variable">The variable to differentiate with respect to</param>
    /// <returns>The derivative expression</returns>
    public static Expression DifferentiateStrict(this Expression expression, string variable)
    {
        return DefaultDerivative.Differentiate(expression, variable);
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Expression DifferentiateStrict(this Expression expression, VariableExpression variable, int order)
        => SymbolIsolation.Run(expression, variable, (e__, n__) => DifferentiateStrict(e__, n__, order));

    /// <summary>
    /// Computes the $n$-th derivative $f^{(n)}$ by repeated differentiation and simplifies the result.
    /// </summary>
    /// <param name="expression">The expression to differentiate</param>
    /// <param name="variable">The variable to differentiate with respect to</param>
    /// <param name="order">The order of the derivative</param>
    /// <returns>The nth derivative expression</returns>
    public static Expression DifferentiateStrict(this Expression expression, string variable, int order)
    {
        return DefaultDerivative.Differentiate(expression, variable, order);
    }

    /// <summary>
    /// Computes a mixed partial derivative such as $\dfrac{\partial^{3} f}{\partial x\,\partial y^{2}}$; the dictionary maps each variable to its derivative order.
    /// </summary>
    /// <param name="expression">The expression to differentiate</param>
    /// <param name="variables">The variables and their orders</param>
    /// <returns>The partial derivative expression</returns>
    public static Expression PartialDerivative(this Expression expression, Dictionary<string, int> variables)
    {
        return DefaultDerivative.PartialDerivative(expression, variables);
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Expression IntegrateStrict(this Expression expression, VariableExpression variable)
        => SymbolIsolation.Run(expression, variable, (e__, n__) => IntegrateStrict(e__, n__));

    /// <summary>
    /// Computes an antiderivative $\int f\,dx = F(x) + C$ and adds an integration constant as a fresh variable <c>C&lt;n&gt;</c>.
    /// </summary>
    /// <param name="expression">The expression to integrate</param>
    /// <param name="variable">The variable to integrate with respect to</param>
    /// <returns>The antiderivative expression</returns>
    public static Expression IntegrateStrict(this Expression expression, string variable)
    {
        return DefaultIntegral.Integrate(expression, variable);
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static Rational DefiniteIntegral(this Expression expression, VariableExpression variable, Rational lowerBound, Rational upperBound)
        => SymbolIsolation.Run([expression], variable, (e, name) => DefiniteIntegral(e[0], name, lowerBound, upperBound), static (r, _, _) => r);

    /// <summary>
    /// Computes $\int_a^b f(x)\,dx = F(b) - F(a)$ exactly; throws if no antiderivative is available or the result cannot be evaluated.
    /// </summary>
    /// <param name="expression">The expression to integrate</param>
    /// <param name="variable">The variable to integrate with respect to</param>
    /// <param name="lowerBound">The lower bound of integration</param>
    /// <param name="upperBound">The upper bound of integration</param>
    /// <returns>The definite integral value</returns>
    public static Rational DefiniteIntegral(this Expression expression, string variable, Rational lowerBound, Rational upperBound)
    {
        return DefaultIntegral.DefiniteIntegral(expression, variable, lowerBound, upperBound);
    }

    /// <summary>
    /// Computes an iterated integral $\int\!\cdots\!\int f\,dx_1\cdots dx_n$ over the given bounds, innermost first.
    /// </summary>
    /// <param name="expression">The expression to integrate</param>
    /// <param name="integrationSpec">Specification of variables and their bounds</param>
    /// <returns>The multiple integral result</returns>
    public static Rational MultipleIntegral(this Expression expression, List<IntegrationBounds> integrationSpec)
    {
        return DefaultIntegral.MultipleIntegral(expression, integrationSpec);
    }

    /// <summary>
    /// <see cref="MultipleIntegral"/> with an error estimate (<c>null</c> for an exact value, otherwise the estimated absolute error
    /// of the adaptive Gauss–Kronrod quadrature fallback).
    /// </summary>
    public static (Rational Value, Rational? ErrorEstimate) MultipleIntegralWithError(this Expression expression, List<IntegrationBounds> integrationSpec)
        => new SymbolicIntegral().MultipleIntegralWithError(expression, integrationSpec);

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegrationBounds Bounds(VariableExpression variable, Rational lower, Rational upper)
        => Bounds(variable.Name, lower, upper);

    /// <summary>
    /// Creates convenient integration bounds.
    /// </summary>
    /// <param name="variable">The variable name</param>
    /// <param name="lower">The lower bound</param>
    /// <param name="upper">The upper bound</param>
    /// <returns>Integration bounds for the variable</returns>
    public static IntegrationBounds Bounds(string variable, Rational lower, Rational upper)
    {
        return new IntegrationBounds(variable, lower, upper);
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegrationBounds Bounds(VariableExpression variable, decimal lower, decimal upper)
        => Bounds(variable.Name, lower, upper);

    /// <summary>
    /// Creates convenient integration bounds from decimal values.
    /// </summary>
    /// <param name="variable">The variable name</param>
    /// <param name="lower">The lower bound</param>
    /// <param name="upper">The upper bound</param>
    /// <returns>Integration bounds for the variable</returns>
    public static IntegrationBounds Bounds(string variable, decimal lower, decimal upper)
    {
        return new IntegrationBounds(variable, Rational.FromDecimal(lower), Rational.FromDecimal(upper));
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegrationBounds Bounds(VariableExpression variable, int lower, int upper)
        => Bounds(variable.Name, lower, upper);

    /// <summary>
    /// Creates convenient integration bounds from integer values.
    /// </summary>
    /// <param name="variable">The variable name</param>
    /// <param name="lower">The lower bound</param>
    /// <param name="upper">The upper bound</param>
    /// <returns>Integration bounds for the variable</returns>
    public static IntegrationBounds Bounds(string variable, int lower, int upper)
    {
        return new IntegrationBounds(variable, new Rational(lower, 1), new Rational(upper, 1));
    }
}
