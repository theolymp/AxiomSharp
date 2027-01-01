using AxiomSharp.Core.Expressions;
namespace AxiomSharp.Calculus;

/// <summary>
/// Derivatives (functions of one variable).
/// Provides symbolic differentiation with chain rule, product rule, and quotient rule.
/// </summary>
public record DerivativeExpression : Expression
{
    /// <summary>The function $f$ that is differentiated.</summary>
    public new Expression Function { get; }
    /// <summary>The variable $x$ with respect to which $f$ is differentiated.</summary>
    public new VariableExpression Variable { get; }
    /// <summary>Order $n$ of the derivative $f^{(n)}$ (at least 1).</summary>
    public int Order { get; }

    /// <summary>Creates the unevaluated derivative $\dfrac{d^{n}f}{dx^{n}}$; <see cref="Compute"/> evaluates it symbolically.</summary>
    public DerivativeExpression(Expression function, VariableExpression variable, int order = 1)
    {
        if (order <= 0)
        {
            throw new ArgumentException("Derivative order must be positive", nameof(order));
        }

        Function = function ?? throw new ArgumentNullException(nameof(function));
        Variable = variable ?? throw new ArgumentNullException(nameof(variable));
        Order = order;
    }

    /// <summary>
    /// Compute the derivative symbolically
    /// </summary>
    public Expression Compute()
    {
        var result = Function;
        for (int i = 0; i < Order; i++)
        {
            result = result.Differentiate(Variable);
        }
        return result;
    }

    /// <summary>
    /// Compute first derivative using differentiation rules
    /// </summary>
    private static Expression ComputeFirstDerivative(Expression expr, VariableExpression variable)
    {
        // Constant rule: d/dx(c) = 0
        if (expr is ConstantExpression)
        {
            return Expression.Constant(Rational.Zero);
        }

        // Variable rule: d/dx(x) = 1, d/dx(y) = 0
        if (expr is VariableExpression v)
        {
            if (v.Equals(variable))
            {
                return Expression.Constant(Rational.One);
            }
            else
            {
                return Expression.Constant(Rational.Zero);
            }
        }

        // Power rule: d/dx(x^n) = n*x^(n-1)
        if (expr is PowerExpression power)
        {
            if (power.Base.Equals(variable) && power.Exponent is ConstantExpression c)
            {
                return c * Expression.Pow(variable, Expression.Constant(c.Value - Rational.One));
            }
        }

        // General power rule (chain rule): d/dx(u^n) = n*u^(n-1)*u' for constant n,
        // and d/dx(u^v) = u^v * (v'*ln(u) + v*u'/u) otherwise
        if (expr is PowerExpression generalPower)
        {
            var u = generalPower.Base;
            var uPrime = ComputeFirstDerivative(u, variable);
            if (generalPower.Exponent is ConstantExpression n)
            {
                return n * Expression.Pow(u, Expression.Constant(n.Value - Rational.One)) * uPrime;
            }

            var vPrime = ComputeFirstDerivative(generalPower.Exponent, variable);
            return generalPower * (vPrime * new FunctionExpression(KnownFunctions.Ln, u) + generalPower.Exponent * uPrime / u);
        }

        // Negation rule: d/dx(-f) = -f'
        if (expr is NegateExpression negation)
        {
            return -ComputeFirstDerivative(negation.Operand, variable);
        }

        // Sum rule: d/dx(f + g) = f' + g'
        if (expr is AddExpression sum)
        {
            return ComputeFirstDerivative(sum.Left, variable) + ComputeFirstDerivative(sum.Right, variable);
        }

        // Difference rule: d/dx(f - g) = f' - g'
        if (expr is SubtractExpression diff)
        {
            return ComputeFirstDerivative(diff.Left, variable) - ComputeFirstDerivative(diff.Right, variable);
        }

        // Product rule: d/dx(f * g) = f'*g + f*g'
        if (expr is MultiplyExpression product)
        {
            return ComputeFirstDerivative(product.Left, variable) * product.Right +
                   product.Left * ComputeFirstDerivative(product.Right, variable);
        }

        // Quotient rule: d/dx(f/g) = (f'*g - f*g')/g^2
        if (expr is DivideExpression quotient)
        {
            var f = quotient.Left;
            var g = quotient.Right;
            var fPrime = ComputeFirstDerivative(f, variable);
            var gPrime = ComputeFirstDerivative(g, variable);
            return (fPrime * g - f * gPrime) / (g * g);
        }

        // a sum over the roots of a polynomial: term by term
        if (expr is Core.Solving.RootSumExpression { IsParametric: true } moving && moving.Coefficients.Any(c => c.DependsOn(variable.Name)))
        {
            throw new NotSupportedException("The roots of the sum depend on the variable.");
        }

        if (expr is Core.Solving.RootSumExpression roots)
        {
            return roots.WithTerm(ComputeFirstDerivative(roots.Term, variable).Tidy()).Simplify();
        }

        // Chain rule for functions: d/dx(f(g(x))) = f'(g(x)) * g'(x)
        if (expr is FunctionExpression func)
        {
            return ComputeFunctionDerivative(func, variable);
        }

        return new DerivativeExpression(expr, variable, 1);
    }

    /// <summary>
    /// Compute derivatives of standard functions
    /// </summary>
    private static Expression ComputeFunctionDerivative(FunctionExpression func, VariableExpression variable)
    {
        var argument = func.Argument;
        var argumentDerivative = ComputeFirstDerivative(argument, variable);

        Expression functionDerivative;
        switch (func.FunctionName)
        {
            // Trigonometric functions
            case "sin":
                functionDerivative = new FunctionExpression(KnownFunctions.Cos, argument);
                break;
            case "cos":
                functionDerivative = -new FunctionExpression(KnownFunctions.Sin, argument);
                break;
            case "tan":
                functionDerivative = Expression.Constant(Rational.One) /
                         (new FunctionExpression(KnownFunctions.Cos, argument) * new FunctionExpression(KnownFunctions.Cos, argument));
                break;
            case "cot":
                functionDerivative = -Expression.Constant(Rational.One) /
                         (new FunctionExpression(KnownFunctions.Sin, argument) * new FunctionExpression(KnownFunctions.Sin, argument));
                break;
            case "sec":
                functionDerivative = new FunctionExpression(KnownFunctions.Sec, argument) * new FunctionExpression(KnownFunctions.Tan, argument);
                break;
            case "csc":
                functionDerivative = -new FunctionExpression(KnownFunctions.Csc, argument) * new FunctionExpression(KnownFunctions.Cot, argument);
                break;

            // Inverse trigonometric functions
            case "asin" or "arcsin":
                functionDerivative = Expression.Constant(Rational.One) /
                          new FunctionExpression(KnownFunctions.Sqrt, Expression.Constant(Rational.One) - argument * argument);
                break;
            case "acos" or "arccos":
                functionDerivative = -Expression.Constant(Rational.One) /
                          new FunctionExpression(KnownFunctions.Sqrt, Expression.Constant(Rational.One) - argument * argument);
                break;
            case "atan" or "arctan":
                functionDerivative = Expression.Constant(Rational.One) /
                          (Expression.Constant(Rational.One) + argument * argument);
                break;

            case var li when li.StartsWith("polylog", StringComparison.Ordinal) && int.TryParse(li.AsSpan(7), out var order) && order >= 2:
                functionDerivative = Expression.PolyLog(order - 1, argument) / argument;
                break;

            case var li when Expression.IsFractionalPolyLog(li, out var fraction):
                functionDerivative = Expression.PolyLog(fraction - 1, argument) / argument;
                break;

            case "lambertw" or "lambertwm":
                var w = new FunctionExpression(func.FunctionName, argument);
                functionDerivative = new FunctionExpression(KnownFunctions.Exp, -w) / (Expression.Constant(Rational.One) + w);
                break;

            // Exponential and logarithmic functions
            case "exp":
                functionDerivative = new FunctionExpression(KnownFunctions.Exp, argument);
                break;
            case "ln" or "log": // "log" is the legacy alias of the natural logarithm (as in evaluation)
                functionDerivative = Expression.Constant(Rational.One) / argument;
                break;
            case "log10" or "lg":
                functionDerivative = Expression.Constant(Rational.One) /
                         (argument * new FunctionExpression(KnownFunctions.Ln, Expression.Constant(new Rational(10))));
                break;
            case "sqrt":
                functionDerivative = Expression.Constant(Rational.One) /
                          (Expression.Constant(new Rational(2)) * new FunctionExpression(KnownFunctions.Sqrt, argument));
                break;

            // Hyperbolic functions
            case "sinh":
                functionDerivative = new FunctionExpression(KnownFunctions.Cosh, argument);
                break;
            case "cosh":
                functionDerivative = new FunctionExpression(KnownFunctions.Sinh, argument);
                break;
            case "tanh":
                functionDerivative = Expression.Constant(Rational.One) -
                          new FunctionExpression(KnownFunctions.Tanh, argument) * new FunctionExpression(KnownFunctions.Tanh, argument);
                break;

            // Absolute value
            case "abs":
                functionDerivative = argument / new FunctionExpression(KnownFunctions.Abs, argument);
                break;

            default:
                functionDerivative = new DerivativeExpression(func, variable, 1);
                break;
        }

        // Apply chain rule
        return functionDerivative * argumentDerivative;
    }

    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
    {
        var computed = Compute();
        if (computed is DerivativeExpression)
        {
            throw new NotSupportedException($"Cannot evaluate the derivative {this}: no differentiation rule is available for it.");
        }

        return computed.Evaluate(variables);
    }

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables()
    {
        return Function.GetVariables().Add(Variable.Name);
    }

    /// <inheritdoc/>
    public override bool IsConstant => false;

    /// <inheritdoc/>
    public override Expression Simplify()
    {
        var simplifiedFunction = Function.Simplify();
        if (ReferenceEquals(simplifiedFunction, Function))
        {
            return this;
        }

        return new DerivativeExpression(simplifiedFunction, Variable, Order);
    }

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
    {
        return default(T)!;
    }

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        // Simplify the function first
        var simplifiedFunction = Function.Simplify();

        // If the function hasn't changed, return this unchanged
        if (ReferenceEquals(simplifiedFunction, Function))
        {
            return this;
        }

        // Return new derivative with simplified function
        return new DerivativeExpression(simplifiedFunction, Variable, Order);
    }

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
    {
        var orderString = Order switch
        {
            1 => "'",
            2 => "''",
            3 => "'''",
            _ => $"^({Order})"
        };
        return $"d{orderString}/d{Variable}{orderString}[{Function}]";
    }

    /// <inheritdoc/>
    public override string ToString() => ToString(null, null);
}

/// <summary>
/// Differential calculus operations and utilities
/// </summary>
public static class DifferentialCalculus
{
    /// <summary>
    /// Create a derivative expression
    /// </summary>
    public static DerivativeExpression Derivative(Expression function, VariableExpression variable, int order = 1)
        => new(function, variable, order);

    /// <summary>
    /// Compute the derivative directly
    /// </summary>
    public static Expression Differentiate(Expression function, VariableExpression variable, int order = 1)
        => new DerivativeExpression(function, variable, order).Compute();

    /// <summary>
    /// Partial derivative with respect to a variable
    /// </summary>
    public static Expression PartialDerivative(Expression function, VariableExpression variable)
        => Differentiate(function, variable);

    /// <summary>
    /// Gradient of a scalar function (nabla operator)
    /// Returns a vector of partial derivatives
    /// </summary>
    public static Expression[] Gradient(Expression function, params VariableList variables)
    {
        return variables.Select(v => PartialDerivative(function, v)).ToArray();
    }

    /// <summary>
    /// Directional derivative in direction of unit vector
    /// </summary>
    public static Expression DirectionalDerivative(Expression function, VariableList variables, Expression[] direction)
    {
        if (variables.Count != direction.Length)
        {
            throw new ArgumentException("Variables and direction must have same dimension");
        }

        var gradient = Gradient(function, variables);
        Expression result = Expression.Constant(Rational.Zero);

        for (int i = 0; i < gradient.Length; i++)
        {
            result = result + gradient[i] * direction[i];
        }

        return result;
    }

    /// <summary>
    /// Compute Jacobian matrix for vector function
    /// </summary>
    public static Expression[,] Jacobian(Expression[] functions, VariableList variables)
    {
        var m = functions.Length;
        var n = variables.Count;
        var jacobian = new Expression[m, n];

        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < n; j++)
            {
                jacobian[i, j] = PartialDerivative(functions[i], variables[j]);
            }
        }

        return jacobian;
    }

    /// <summary>
    /// Compute Hessian matrix (matrix of second partial derivatives)
    /// </summary>
    public static Expression[,] Hessian(Expression function, VariableList variables)
    {
        var n = variables.Count;
        var hessian = new Expression[n, n];

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                var firstPartial = PartialDerivative(function, variables[i]);
                hessian[i, j] = PartialDerivative(firstPartial, variables[j]);
            }
        }

        return hessian;
    }

    /// <summary>
    /// Taylor polynomial of the given order around $a$: $\sum_{n=0}^{N} \frac{f^{(n)}(a)}{n!}(x - a)^n$, with each
    /// coefficient simplified, terms with a zero coefficient left out and the powers in ascending order.
    /// </summary>
    public static Expression TaylorSeries(Expression function, VariableExpression variable, Expression a, int order)
    {
        var shift = a is ConstantExpression { Value.IsZero: true } ? (Expression)variable : variable - a;
        Expression? result = null;
        var coefficients = TaylorCoefficients(function, variable, a, order);
        for (int n = 0; n <= order; n++)
        {
            var c = coefficients[n];
            if (c is ConstantExpression { Value.IsZero: true })
            {
                continue;
            }
            // A leading negative factor becomes a subtraction: "1 - x/2" instead of "1 + -x/2".
            bool minus = result is not null && (c is ConstantExpression { Value.IsNegative: true } || c is MultiplyExpression { Left: ConstantExpression { Value.IsNegative: true } });
            if (minus)
            {
                c = (-c).Simplify();
            }

            var term = n == 0 ? c : n == 1 ? shift : Power(shift, n);
            if (n > 0 && c is not ConstantExpression { Value.IsOne: true })
            {
                term = c * term;
            }

            result = result is null ? term : minus ? result - term : result + term;
        }
        return result ?? Expression.Constant(Rational.Zero);
    }

    private const int MaxZeroOrder = 8;

    // f^(n)(a)/n! for n = 0..order
    private static Expression[] TaylorCoefficients(Expression function, VariableExpression variable, Expression a, int order)
    {
        if (function is DivideExpression quotient && IsZeroAt(quotient.Right, variable, a))
        {
            return RemovableQuotient(quotient, variable, a, order);
        }

        var coefficients = new Expression[order + 1];
        var factorial = Rational.One;
        var derivative = function;
        for (int n = 0; n <= order; n++)
        {
            if (n > 0) { factorial *= n; derivative = Differentiate(derivative, variable); }
            coefficients[n] = (derivative.SubstituteVar(variable, a) / Expression.Constant(factorial)).Simplify();
        }

        return coefficients;
    }

    private static bool IsZeroAt(Expression e, VariableExpression variable, Expression a)
    {
        try
        {
            return e.SubstituteVar(variable, a).Simplify() is ConstantExpression { Value.IsZero: true };
        }
        catch (ArithmeticException)
        {
            return false;
        }
    }

    // N/D with D(a) = 0: both series start with the same power (x - a)^k, which cancels; then the power series are divided.
    // Only rational coefficients are accepted: whether a symbolic coefficient vanishes is not decidable here.
    private static Expression[] RemovableQuotient(DivideExpression quotient, VariableExpression variable, Expression a, int order)
    {
        for (int k = 1; k <= MaxZeroOrder; k++)
        {
            var d = TaylorCoefficients(quotient.Right, variable, a, k);
            if (!d.All(c => c is ConstantExpression))
            {
                break;
            }

            if (d[k] is ConstantExpression { Value.IsZero: true })
            {
                continue;
            }

            d = TaylorCoefficients(quotient.Right, variable, a, order + k);
            var n = TaylorCoefficients(quotient.Left, variable, a, order + k);
            if (!d.Concat(n).All(c => c is ConstantExpression))
            {
                break;
            }

            var num = n.Select(c => ((ConstantExpression)c).Value).ToArray();
            var den = d.Select(c => ((ConstantExpression)c).Value).ToArray();
            if (num.Take(k).Any(c => !c.IsZero))
            {
                throw new ArgumentException($"{quotient} has a pole at {variable.Name} = {a}: it has no Taylor series there.", nameof(quotient));
            }

            var q = new Rational[order + 1];
            for (int i = 0; i <= order; i++)
            {
                var rest = num[i + k];
                for (int j = 1; j <= i; j++)
                {
                    rest -= den[k + j] * q[i - j];
                }

                q[i] = rest / den[k];
            }

            return [.. q.Select(c => (Expression)Expression.Constant(c))];
        }

        throw new NotSupportedException($"No Taylor series found for {quotient} at {variable.Name} = {a}: the zero of the denominator could not be cancelled.");
    }

    /// <summary>
    /// $\lim_{x\to a} f(x)/g(x)$ with L'Hôpital's rule for the indeterminate form $\frac00$ (see <see cref="Limits.Limit"/>):
    /// returns the limit as a constant expression. If the limit is infinite or does not exist, or if it could not be
    /// determined, the quotient $f'/g'$ is returned unevaluated.
    /// </summary>
    public static Expression LHopitalRule(Expression numerator, Expression denominator, VariableExpression variable, Expression limit)
    {
        var a = limit.Evaluate(EvaluationContext.Empty);
        var r = Limits.Limit(numerator / denominator, variable, a);
        if (r.IsFinite)
        {
            // Value is rounded when the limit is a term such as e or sqrt(2): the term is the exact answer
            return r.ToExpression();
        }

        return (Differentiate(numerator, variable) / Differentiate(denominator, variable)).Tidy();
    }

    /// <summary>
    /// Critical points: the real solutions of $f'(x) = 0$ (see <see cref="ExtremaFinder.FindCriticalPoints(Expression, string)"/>),
    /// as constant expressions.
    /// </summary>
    public static Expression[] FindCriticalPoints(Expression function, VariableExpression variable)
        => [.. ExtremaFinder.FindCriticalPoints(function, variable)];

    /// <summary>
    /// Test for local extrema using second derivative test
    /// </summary>
    public static string ClassifyExtremum(Expression function, VariableExpression variable, Expression point)
    {
        var firstDerivative = Differentiate(function, variable);
        var secondDerivative = Differentiate(firstDerivative, variable);

        var secondDerivativeAtPoint = secondDerivative.SubstituteVar(variable, point);
        var value = secondDerivativeAtPoint.Evaluate(new Dictionary<string, Rational>());

        if (value > Rational.Zero)
        {
            return "Local Minimum";
        }
        else if (value < Rational.Zero)
        {
            return "Local Maximum";
        }
        else
        {
            return "Inconclusive (need higher order test)";
        }
    }

    /// <summary>
    /// Compute arc length of curve
    /// </summary>
    public static Expression ArcLength(Expression function, VariableExpression variable, Expression a, Expression b)
    {
        var derivative = Differentiate(function, variable);
        var integrand = new FunctionExpression(KnownFunctions.Sqrt,
            Expression.Constant(Rational.One) + derivative * derivative);

        return new IntegralExpression(integrand, variable, a, b);
    }

    /// <summary>
    /// Compute curvature of curve
    /// </summary>
    public static Expression Curvature(Expression function, VariableExpression variable)
    {
        var firstDerivative = Differentiate(function, variable);
        var secondDerivative = Differentiate(firstDerivative, variable);

        var denominator = Power(
            Expression.Constant(Rational.One) + firstDerivative * firstDerivative,
            Expression.Constant(new Rational(3, 2))
        );

        return new FunctionExpression(KnownFunctions.Abs, secondDerivative) / denominator;
    }

    /// <summary>
    /// Helper method for power expressions
    /// </summary>
    private static Expression Power(Expression baseExpr, Expression exponent)
    {
        return Expression.Pow(baseExpr, exponent);
    }

    /// <summary>
    /// Helper method for substitution
    /// </summary>
    private static Expression SubstituteVar(this Expression expr, VariableExpression variable, Expression replacement)
        => SymbolIsolation.Distinct([expr, replacement], [variable], static (e, v) => CoreCompat.SubstituteVariable(e[0], v[0].Name, e[1]).Tidy(), static (r, back) => back(r));
}

/// <summary>
/// Integral expression placeholder (will be implemented in Integral.cs)
/// </summary>
public record IntegralExpression(Expression Integrand, VariableExpression IntegrationVariable, Expression? LowerBound, Expression? UpperBound) : Expression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => throw new NotSupportedException($"The integral of {Integrand} is symbolic; use NumericalIntegration for a value.");
    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => Integrand.GetVariables();
    /// <summary>Substitutes a variable other than the integration variable into the integrand and the limits.</summary>
    public override Expression Substitute(string name, Expression replacement)
        => name == IntegrationVariable.Name ? this
            : new IntegralExpression(Integrand.Substitute(name, replacement), IntegrationVariable,
                LowerBound?.Substitute(name, replacement), UpperBound?.Substitute(name, replacement));
    /// <inheritdoc/>
    public override bool IsConstant => false;
    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor) => default(T)!;

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
    {
        var simplifiedIntegrand = Integrand.Simplify();
        var simplifiedLower = LowerBound?.Simplify();
        var simplifiedUpper = UpperBound?.Simplify();

        if (ReferenceEquals(simplifiedIntegrand, Integrand) &&
            ReferenceEquals(simplifiedLower, LowerBound) &&
            ReferenceEquals(simplifiedUpper, UpperBound))
        {
            return this;
        }

        return new IntegralExpression(simplifiedIntegrand, IntegrationVariable, simplifiedLower, simplifiedUpper);
    }

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => $"∫{ExpressionText.Factor(Integrand)}d{IntegrationVariable}";
}
