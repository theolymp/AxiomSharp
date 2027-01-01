using System.Numerics;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Calculus;

/// <summary>
/// Comprehensive integral tables and symbolic integration lookup system
/// </summary>
public static partial class IntegralTables
{
    /// <summary>
    /// Result of integral table lookup
    /// </summary>
    public partial record IntegralResult(
        Expression? Integral,
        string IntegralForm,
        IntegrationRule Method,
        bool IsExact,
        IReadOnlyList<Expression>? Conditions = null
    )
    {
        internal IntegralResult(Expression? integral, string integralForm, (IntegrationRule Rule, string Text) method, bool isExact,
            IReadOnlyList<Expression>? conditions = null)
            : this(integral, integralForm, method.Rule, isExact, conditions) => Description = method.Text;

        /// <summary>The rule with its parameters as readable text.</summary>
        public string Description { get => _description ?? Method.ToString(); init => _description = value; }

        private readonly string? _description;
    }

    /// <summary>
    /// Integration pattern for table lookup
    /// </summary>
    public record IntegrationPattern(
        Func<Expression, string, bool> Matcher,
        Func<Expression, string, IntegralResult?> Integrator,
        string PatternName,
        int Priority = 0
    );

    private static readonly List<IntegrationPattern> _integralPatterns = InitializePatterns();

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult LookupIntegral(Expression integrand, VariableExpression variable)
        => SymbolIsolation.Run([integrand], variable, static (e, name) => LookupIntegral(e[0], name), Restore)!;

    private static IntegralResult? Restore(IntegralResult? r, Func<Expression, Expression> restore, Func<string, string> text) => r is null ? null : r with
    {
        Integral = r.Integral is null ? null : restore(r.Integral),
        IntegralForm = text(r.IntegralForm),
        Description = text(r.Description),
        Conditions = r.Conditions is null ? null : [.. r.Conditions.Select(restore)],
    };

    /// <summary>
    /// Look up integral in comprehensive table system
    /// </summary>
    public static IntegralResult LookupIntegral(Expression integrand, string variable)
    {
        if (integrand == null)
        {
            throw new ArgumentNullException(nameof(integrand));
        }

        if (string.IsNullOrWhiteSpace(variable))
        {
            throw new ArgumentException("Variable name cannot be null or empty", nameof(variable));
        }

        // Try patterns in priority order
        foreach (var pattern in _integralPatterns.OrderByDescending(p => p.Priority))
        {
            if (pattern.Matcher(integrand, variable))
            {
                try
                {
                    var result = pattern.Integrator(integrand, variable);
                    if (result != null && (result.Integral is null || !Contradicts(result.Integral, integrand, variable)))
                    {
                        return result;
                    }
                }
                catch
                {
                    // Continue to next pattern if this one fails
                    continue;
                }
            }
        }

        // no table pattern: combine the rules (linearity, substitution, partial fractions, by parts)
        var combined = Antiderivatives.TryIntegrate(integrand, variable);
        if (combined is not null)
        {
            return new IntegralResult(combined, $"∫{ExpressionText.Factor(integrand)} d{variable} = {combined}",
                (IntegrationRule.Combination, "Combination of integration rules (linearity, substitution, partial fractions, by parts)"), true);
        }

        return new IntegralResult(
            null,
            $"∫{ExpressionText.Factor(integrand)} d{variable}",
            (IntegrationRule.None, "No pattern matched"),
            false
        );
    }

    // the derivative of a table entry must be the integrand; compared numerically at points where both are defined
    private static bool Contradicts(Expression integral, Expression integrand, string variable)
    {
        Expression difference;
        try { difference = integral.Differentiate(variable) - integrand; }
        catch (NotSupportedException) { return false; }
        var others = difference.GetVariables().Where(v => v != variable).ToArray();
        foreach (var point in new Rational[] { new(1, 3), new(7, 5), new(-3, 7), new(16, 5) })
        {
            var values = new Dictionary<string, Rational> { [variable] = point };
            for (int i = 0; i < others.Length; i++)
            {
                values[others[i]] = new Rational(13 + 4 * i, 7);
            }

            try
            {
                if (Rational.Abs(difference.Evaluate(values)) > new Rational(1, 1_000_000))
                {
                    return true;
                }
            }
            catch (Exception e) when (e is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException) { }
        }
        return false;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult? IntegratePolynomial(Expression expr, VariableExpression variable)
        => SymbolIsolation.Run([expr], variable, static (e, name) => IntegratePolynomial(e[0], name), Restore);

    /// <summary>
    /// Integrate basic polynomial expressions
    /// </summary>
    public static IntegralResult? IntegratePolynomial(Expression expr, string variable)
    {
        // Handle constant
        if (!expr.ContainsVariable(variable))
        {
            var constantIntegral = expr * Expression.Variable(variable);
            return new IntegralResult(
                constantIntegral,
                $"∫{ExpressionText.Factor(expr)} d{variable} = {constantIntegral}",
                (IntegrationRule.Constant, "Constant integration"),
                true
            );
        }

        // Handle x^n
        if (expr is VariableExpression var && var.Name == variable)
        {
            var result = Expression.Power(Expression.Variable(variable), Expression.Constant(new Rational(2)))
                        / Expression.Constant(new Rational(2));
            return new IntegralResult(
                result,
                $"∫{variable} d{variable} = {variable}²/2",
                (IntegrationRule.PowerRule, "Power rule (n=1)"),
                true
            );
        }

        if (expr is PowerExpression power &&
            power.Base is VariableExpression baseVar &&
            baseVar.Name == variable &&
            power.Exponent is ConstantExpression expConst)
        {
            var n = expConst.Value;
            if (n == new Rational(-1))
            {
                // Special case: x^(-1) = 1/x
                var logResult = Expression.Function("ln", Expression.Function("abs", Expression.Variable(variable)));
                return new IntegralResult(
                    logResult,
                    $"∫x⁻¹ dx = ln|x|",
                    (IntegrationRule.Logarithmic, "Logarithmic integration"),
                    true
                );
            }

            var newExponent = n + Rational.One;
            var result = Expression.Power(Expression.Variable(variable), Expression.Constant(newExponent))
                        / Expression.Constant(newExponent);

            return new IntegralResult(
                result,
                $"∫x^{n} dx = x^{newExponent}/{newExponent}",
                (IntegrationRule.PowerRule, $"Power rule (n={n})"),
                true
            );
        }

        return null;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult? IntegrateExponential(Expression expr, VariableExpression variable)
        => SymbolIsolation.Run([expr], variable, static (e, name) => IntegrateExponential(e[0], name), Restore);

    /// <summary>
    /// Integrate exponential functions
    /// </summary>
    public static IntegralResult? IntegrateExponential(Expression expr, string variable)
    {
        // e^x
        if (expr is FunctionExpression func && func.Name == "exp" &&
            func.Arguments[0] is VariableExpression varArg && varArg.Name == variable)
        {
            return new IntegralResult(
                Expression.Function("exp", Expression.Variable(variable)),
                $"∫e^{variable} d{variable} = e^{variable}",
                (IntegrationRule.Exponential, "Basic exponential integration"),
                true
            );
        }

        // e^(ax)
        if (expr is FunctionExpression expFunc && expFunc.Name == "exp" &&
            expFunc.Arguments[0] is MultiplyExpression mult)
        {
            var constant = FindConstantFactor(mult, variable);
            if (constant != null)
            {
                var result = Expression.Function("exp", mult) / Expression.Constant(constant.Value);
                return new IntegralResult(
                    result,
                    $"∫e^({mult}) d{variable} = e^({mult})/{ExpressionText.Divisor(constant)}",
                    (IntegrationRule.Exponential, "Exponential with linear argument"),
                    true
                );
            }
        }

        // a^x where a is constant
        if (expr is PowerExpression powerExp &&
            !powerExp.Base.ContainsVariable(variable) &&
            powerExp.Exponent is VariableExpression expVar && expVar.Name == variable)
        {
            var a = powerExp.Base;
            var lnA = Expression.Function("ln", a);
            var result = Expression.Power(a, Expression.Variable(variable)) / lnA;

            return new IntegralResult(
                result,
                $"∫{ExpressionText.Base(a)}^{variable} d{variable} = {ExpressionText.Base(a)}^{variable}/ln({a})",
                (IntegrationRule.Exponential, "General exponential base"),
                true,
                new[] { Expression.Function("ne", a, Expression.Constant(Rational.One)) }
            );
        }

        return null;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult? IntegrateLogarithmic(Expression expr, VariableExpression variable)
        => SymbolIsolation.Run([expr], variable, static (e, name) => IntegrateLogarithmic(e[0], name), Restore);

    /// <summary>
    /// Integrate logarithmic functions
    /// </summary>
    public static IntegralResult? IntegrateLogarithmic(Expression expr, string variable)
    {
        // ln(x)
        if (expr is FunctionExpression func && func.Name == "ln" &&
            func.Arguments[0] is VariableExpression varArg && varArg.Name == variable)
        {
            var x = Expression.Variable(variable);
            var result = x * Expression.Function("ln", x) - x;

            return new IntegralResult(
                result,
                $"∫ln({variable}) d{variable} = {variable}·ln({variable}) - {variable}",
                (IntegrationRule.ByParts, "Integration by parts (ln integration)"),
                true,
                new[] { Expression.Function("gt", Expression.Variable(variable), Expression.Constant(Rational.Zero)) }
            );
        }

        // x * ln(x)
        if (expr is MultiplyExpression mult && mult.Operands.Count == 2)
        {
            var hasVar = mult.Operands.Any(op => op is VariableExpression v && v.Name == variable);
            var hasLn = mult.Operands.Any(op => op is FunctionExpression f && f.Name == "ln" &&
                f.Arguments[0] is VariableExpression lnVar && lnVar.Name == variable);

            if (hasVar && hasLn)
            {
                var x = Expression.Variable(variable);
                var result = (x * x / Expression.Constant(new Rational(2))) * Expression.Function("ln", x)
                            - x * x / Expression.Constant(new Rational(4));

                return new IntegralResult(
                    result,
                    $"∫{variable}·ln({variable}) d{variable} = ({variable}²/2)·ln({variable}) - {variable}²/4",
                    (IntegrationRule.ByParts, "Integration by parts (x·ln(x))"),
                    true
                );
            }
        }

        return null;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult? IntegrateTrigonometric(Expression expr, VariableExpression variable)
        => SymbolIsolation.Run([expr], variable, static (e, name) => IntegrateTrigonometric(e[0], name), Restore);

    /// <summary>
    /// Integrate trigonometric functions
    /// </summary>
    public static IntegralResult? IntegrateTrigonometric(Expression expr, string variable)
    {
        if (expr is FunctionExpression func)
        {
            var arg = func.Arguments[0];
            var isSimpleVar = arg is VariableExpression varExpr && varExpr.Name == variable;

            switch (func.Name.ToLowerInvariant())
            {
                case "sin" when isSimpleVar:
                    return new IntegralResult(
                        -Expression.Function("cos", Expression.Variable(variable)),
                        $"∫sin({variable}) d{variable} = -cos({variable})",
                        (IntegrationRule.Trigonometric, "Basic sine integration"),
                        true
                    );

                case "cos" when isSimpleVar:
                    return new IntegralResult(
                        Expression.Function("sin", Expression.Variable(variable)),
                        $"∫cos({variable}) d{variable} = sin({variable})",
                        (IntegrationRule.Trigonometric, "Basic cosine integration"),
                        true
                    );

                case "tan" when isSimpleVar:
                    return new IntegralResult(
                        -Expression.Function("ln", Expression.Function("abs", Expression.Function("cos", Expression.Variable(variable)))),
                        $"∫tan({variable}) d{variable} = -ln|cos({variable})|",
                        (IntegrationRule.Trigonometric, "Basic tangent integration"),
                        true
                    );

                case "sec" when isSimpleVar:
                    var secResult = Expression.Function("ln", Expression.Function("abs",
                        Expression.Function("sec", Expression.Variable(variable)) +
                        Expression.Function("tan", Expression.Variable(variable))));
                    return new IntegralResult(
                        secResult,
                        $"∫sec({variable}) d{variable} = ln|sec({variable}) + tan({variable})|",
                        (IntegrationRule.Trigonometric, "Basic secant integration"),
                        true
                    );

                case "csc" when isSimpleVar:
                    var cscResult = -Expression.Function("ln", Expression.Function("abs",
                        Expression.Function("csc", Expression.Variable(variable)) +
                        Expression.Function("cot", Expression.Variable(variable))));
                    return new IntegralResult(
                        cscResult,
                        $"∫csc({variable}) d{variable} = -ln|csc({variable}) + cot({variable})|",
                        (IntegrationRule.Trigonometric, "Basic cosecant integration"),
                        true
                    );

                case "cot" when isSimpleVar:
                    return new IntegralResult(
                        Expression.Function("ln", Expression.Function("abs", Expression.Function("sin", Expression.Variable(variable)))),
                        $"∫cot({variable}) d{variable} = ln|sin({variable})|",
                        (IntegrationRule.Trigonometric, "Basic cotangent integration"),
                        true
                    );
            }

            // Handle trigonometric functions with linear arguments sin(ax+b), cos(ax+b), etc.
            if (arg is AddExpression || arg is MultiplyExpression)
            {
                var coefficient = FindLinearCoefficient(arg, variable);
                if (coefficient != null && !coefficient.Value.IsZero)
                {
                    switch (func.Name.ToLowerInvariant())
                    {
                        case "sin":
                            var sinResult = -Expression.Function("cos", arg) / Expression.Constant(coefficient.Value);
                            return new IntegralResult(
                                sinResult,
                                $"∫sin({arg}) d{variable} = -cos({arg})/{ExpressionText.Divisor(coefficient)}",
                                (IntegrationRule.Trigonometric, "Linear argument sine integration"),
                                true
                            );

                        case "cos":
                            var cosResult = Expression.Function("sin", arg) / Expression.Constant(coefficient.Value);
                            return new IntegralResult(
                                cosResult,
                                $"∫cos({arg}) d{variable} = sin({arg})/{ExpressionText.Divisor(coefficient)}",
                                (IntegrationRule.Trigonometric, "Linear argument cosine integration"),
                                true
                            );
                    }
                }
            }
        }

        // Handle powers of trigonometric functions
        if (expr is PowerExpression power && power.Base is FunctionExpression trigFunc)
        {
            if (power.Exponent is ConstantExpression constExp && constExp.Value == new Rational(2))
            {
                var arg = trigFunc.Arguments[0];
                var isSimpleVar = arg is VariableExpression varExpr && varExpr.Name == variable;
                var x = Expression.Variable(variable);

                switch (trigFunc.Name.ToLowerInvariant())
                {
                    case "sin" when isSimpleVar:

                        var sin2Result = x / Expression.Constant(new Rational(2)) -
                                       Expression.Function("sin", Expression.Constant(new Rational(2)) * x) /
                                       Expression.Constant(new Rational(4));
                        return new IntegralResult(
                            sin2Result,
                            $"∫sin²({variable}) d{variable} = {variable}/2 - sin(2{variable})/4",
                            (IntegrationRule.Trigonometric, "Sin squared integration"),
                            true
                        );

                    case "cos" when isSimpleVar:
                        var cos2Result = x / Expression.Constant(new Rational(2)) +
                                       Expression.Function("sin", Expression.Constant(new Rational(2)) * x) /
                                       Expression.Constant(new Rational(4));
                        return new IntegralResult(
                            cos2Result,
                            $"∫cos²({variable}) d{variable} = {variable}/2 + sin(2{variable})/4",
                            (IntegrationRule.Trigonometric, "Cos squared integration"),
                            true
                        );

                    case "sec" when isSimpleVar:
                        return new IntegralResult(
                            Expression.Function("tan", Expression.Variable(variable)),
                            $"∫sec²({variable}) d{variable} = tan({variable})",
                            (IntegrationRule.Trigonometric, "Sec squared integration"),
                            true
                        );
                }
            }
        }

        return null;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult? IntegrateHyperbolic(Expression expr, VariableExpression variable)
        => SymbolIsolation.Run([expr], variable, static (e, name) => IntegrateHyperbolic(e[0], name), Restore);

    /// <summary>
    /// Integrate hyperbolic functions
    /// </summary>
    public static IntegralResult? IntegrateHyperbolic(Expression expr, string variable)
    {
        if (expr is FunctionExpression func)
        {
            var arg = func.Arguments[0];
            var isSimpleVar = arg is VariableExpression varExpr && varExpr.Name == variable;

            switch (func.Name.ToLowerInvariant())
            {
                case "sinh" when isSimpleVar:
                    return new IntegralResult(
                        Expression.Function("cosh", Expression.Variable(variable)),
                        $"∫sinh({variable}) d{variable} = cosh({variable})",
                        (IntegrationRule.Hyperbolic, "Basic sinh integration"),
                        true
                    );

                case "cosh" when isSimpleVar:
                    return new IntegralResult(
                        Expression.Function("sinh", Expression.Variable(variable)),
                        $"∫cosh({variable}) d{variable} = sinh({variable})",
                        (IntegrationRule.Hyperbolic, "Basic cosh integration"),
                        true
                    );

                case "tanh" when isSimpleVar:
                    return new IntegralResult(
                        Expression.Function("ln", Expression.Function("cosh", Expression.Variable(variable))),
                        $"∫tanh({variable}) d{variable} = ln(cosh({variable}))",
                        (IntegrationRule.Hyperbolic, "Basic tanh integration"),
                        true
                    );

                case "sech" when isSimpleVar:
                    return new IntegralResult(
                        Expression.Function("arctan", Expression.Function("sinh", Expression.Variable(variable))),
                        $"∫sech({variable}) d{variable} = arctan(sinh({variable}))",
                        (IntegrationRule.Hyperbolic, "Basic sech integration"),
                        true
                    );

                case "coth" when isSimpleVar:
                    return new IntegralResult(
                        Expression.Function("ln", Expression.Function("abs", Expression.Function("sinh", Expression.Variable(variable)))),
                        $"∫coth({variable}) d{variable} = ln|sinh({variable})|",
                        (IntegrationRule.Hyperbolic, "Basic coth integration"),
                        true
                    );

                case "csch" when isSimpleVar:
                    var cschResult = Expression.Function("ln", Expression.Function("abs",
                        Expression.Function("tanh", Expression.Variable(variable) / Expression.Constant(new Rational(2)))));
                    return new IntegralResult(
                        cschResult,
                        $"∫csch({variable}) d{variable} = ln|tanh({variable}/2)|",
                        (IntegrationRule.Hyperbolic, "Basic csch integration"),
                        true
                    );
            }
        }

        return null;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult? IntegrateTrigonometricProducts(Expression expr, VariableExpression variable)
        => SymbolIsolation.Run([expr], variable, static (e, name) => IntegrateTrigonometricProducts(e[0], name), Restore);

    /// <summary>
    /// Integrate products of trigonometric functions
    /// </summary>
    public static IntegralResult? IntegrateTrigonometricProducts(Expression expr, string variable)
    {
        if (expr is MultiplyExpression mult && mult.Operands.Count == 2)
        {
            var op1 = mult.Operands[0];
            var op2 = mult.Operands[1];

            // Check if both operands are trigonometric functions
            if (op1 is FunctionExpression func1 && op2 is FunctionExpression func2)
            {
                var arg1 = func1.Arguments[0];
                var arg2 = func2.Arguments[0];

                // Handle sin(ax)·cos(bx) products using product-to-sum formulas
                if (func1.Name == "sin" && func2.Name == "cos")
                {
                    if (arg1 is MultiplyExpression m1 && arg2 is MultiplyExpression m2)
                    {
                        // sin(ax)cos(bx) = [sin((a+b)x) + sin((a-b)x)]/2
                        var a = ExtractCoefficient(m1, variable);
                        var b = ExtractCoefficient(m2, variable);

                        if (a != null && b != null)
                        {
                            var x = Expression.Variable(variable);
                            var aPlusB = Expression.Constant(a.Value + b.Value);
                            var aMinusB = Expression.Constant(a.Value - b.Value);

                            Expression result;
                            if (aPlusB.Equals(Expression.Constant(Rational.Zero)))
                            {
                                // Special case: a = -b
                                result = -Expression.Function("cos", aMinusB * x) / (Expression.Constant(new Rational(2)) * aMinusB);
                            }
                            else if (aMinusB.Equals(Expression.Constant(Rational.Zero)))
                            {
                                // Special case: a = b
                                result = Expression.Function("sin", aPlusB * x) / (Expression.Constant(new Rational(2)) * aPlusB);
                            }
                            else
                            {
                                result = (Expression.Function("sin", aPlusB * x) / aPlusB -
                                         Expression.Function("sin", aMinusB * x) / aMinusB) /
                                        Expression.Constant(new Rational(2));
                            }

                            return new IntegralResult(
                                result,
                                $"∫sin({ExpressionText.Factor(a)}x)cos({ExpressionText.Factor(b)}x) dx = [sin({ExpressionText.Factor(aPlusB)}x)/{ExpressionText.Divisor(aPlusB)} - sin({ExpressionText.Factor(aMinusB)}x)/{ExpressionText.Divisor(aMinusB)}]/2",
                                (IntegrationRule.ProductToSum, "Product-to-sum formula"),
                                true
                            );
                        }
                    }
                    else if (arg1 is VariableExpression v1 && v1.Name == variable &&
                             arg2 is VariableExpression v2 && v2.Name == variable)
                    {
                        // sin(x)cos(x) = sin(2x)/2, integral = -cos(2x)/4
                        var x = Expression.Variable(variable);
                        var result = -Expression.Function("cos", Expression.Constant(new Rational(2)) * x) /
                                    Expression.Constant(new Rational(4));

                        return new IntegralResult(
                            result,
                            $"∫sin({variable})cos({variable}) d{variable} = -cos(2{variable})/4",
                            (IntegrationRule.ProductToSum, "sin(x)cos(x) product"),
                            true
                        );
                    }
                }

                // Handle sin(ax)·sin(bx) products
                if (func1.Name == "sin" && func2.Name == "sin")
                {
                    // sin(ax)sin(bx) = [cos((a-b)x) - cos((a+b)x)]/2
                    var a = ExtractCoefficient(arg1, variable);
                    var b = ExtractCoefficient(arg2, variable);

                    if (a != null && b != null && !a.Value.Equals(b.Value))
                    {
                        var x = Expression.Variable(variable);
                        var aPlusB = Expression.Constant(a.Value + b.Value);
                        var aMinusB = Expression.Constant(a.Value - b.Value);

                        var result = (Expression.Function("sin", aMinusB * x) / aMinusB -
                                     Expression.Function("sin", aPlusB * x) / aPlusB) /
                                    Expression.Constant(new Rational(2));

                        return new IntegralResult(
                            result,
                            $"∫sin({ExpressionText.Factor(a)}x)sin({ExpressionText.Factor(b)}x) dx = [sin({ExpressionText.Factor(aMinusB)}x)/{ExpressionText.Divisor(aMinusB)} - sin({ExpressionText.Factor(aPlusB)}x)/{ExpressionText.Divisor(aPlusB)}]/2",
                            (IntegrationRule.ProductToSum, "sin·sin product-to-sum"),
                            true
                        );
                    }
                }

                // Handle cos(ax)·cos(bx) products
                if (func1.Name == "cos" && func2.Name == "cos")
                {
                    // cos(ax)cos(bx) = [cos((a-b)x) + cos((a+b)x)]/2
                    var a = ExtractCoefficient(arg1, variable);
                    var b = ExtractCoefficient(arg2, variable);

                    if (a != null && b != null && !a.Value.Equals(b.Value))
                    {
                        var x = Expression.Variable(variable);
                        var aPlusB = Expression.Constant(a.Value + b.Value);
                        var aMinusB = Expression.Constant(a.Value - b.Value);

                        var result = (Expression.Function("sin", aMinusB * x) / aMinusB +
                                     Expression.Function("sin", aPlusB * x) / aPlusB) /
                                    Expression.Constant(new Rational(2));

                        return new IntegralResult(
                            result,
                            $"∫cos({ExpressionText.Factor(a)}x)cos({ExpressionText.Factor(b)}x) dx = [sin({ExpressionText.Factor(aMinusB)}x)/{ExpressionText.Divisor(aMinusB)} + sin({ExpressionText.Factor(aPlusB)}x)/{ExpressionText.Divisor(aPlusB)}]/2",
                            (IntegrationRule.ProductToSum, "cos·cos product-to-sum"),
                            true
                        );
                    }
                }
            }
        }

        return null;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult? IntegrateExponentialTrigonometric(Expression expr, VariableExpression variable)
        => SymbolIsolation.Run([expr], variable, static (e, name) => IntegrateExponentialTrigonometric(e[0], name), Restore);

    /// <summary>
    /// Integrate products of exponential and trigonometric functions
    /// </summary>
    public static IntegralResult? IntegrateExponentialTrigonometric(Expression expr, string variable)
    {
        if (expr is MultiplyExpression mult && mult.Operands.Count == 2)
        {
            var expPart = mult.Operands.FirstOrDefault(op => op is FunctionExpression f && f.Name == "exp");
            var trigPart = mult.Operands.FirstOrDefault(op => op is FunctionExpression f &&
                (f.Name == "sin" || f.Name == "cos"));

            if (expPart is FunctionExpression expFunc && trigPart is FunctionExpression trigFunc)
            {
                var expArg = expFunc.Arguments[0];
                var trigArg = trigFunc.Arguments[0];

                // Extract coefficients a and b from e^(ax) and sin(bx) or cos(bx)
                var a = ExtractCoefficient(expArg, variable);
                var b = ExtractCoefficient(trigArg, variable);

                if (a != null && b != null)
                {
                    var x = Expression.Variable(variable);
                    var denominator = Expression.Constant(a.Value * a.Value + b.Value * b.Value);

                    Expression result;
                    string formula;

                    if (trigFunc.Name == "sin")
                    {
                        // ∫e^(ax)sin(bx)dx = e^(ax)[a·sin(bx) - b·cos(bx)]/(a²+b²)
                        result = Expression.Function("exp", Expression.Constant(a.Value) * x) *
                                (Expression.Constant(a.Value) * Expression.Function("sin", Expression.Constant(b.Value) * x) -
                                 Expression.Constant(b.Value) * Expression.Function("cos", Expression.Constant(b.Value) * x)) /
                                denominator;

                        formula = $"∫e^({ExpressionText.Factor(a)}x)sin({ExpressionText.Factor(b)}x) dx = e^({ExpressionText.Factor(a)}x)[{ExpressionText.Factor(a)}·sin({ExpressionText.Factor(b)}x) - {ExpressionText.Factor(b)}·cos({ExpressionText.Factor(b)}x)]/({ExpressionText.Base(a)}²+{ExpressionText.Base(b)}²)";
                    }
                    else // cos
                    {
                        // ∫e^(ax)cos(bx)dx = e^(ax)[a·cos(bx) + b·sin(bx)]/(a²+b²)
                        result = Expression.Function("exp", Expression.Constant(a.Value) * x) *
                                (Expression.Constant(a.Value) * Expression.Function("cos", Expression.Constant(b.Value) * x) +
                                 Expression.Constant(b.Value) * Expression.Function("sin", Expression.Constant(b.Value) * x)) /
                                denominator;

                        formula = $"∫e^({ExpressionText.Factor(a)}x)cos({ExpressionText.Factor(b)}x) dx = e^({ExpressionText.Factor(a)}x)[{ExpressionText.Factor(a)}·cos({ExpressionText.Factor(b)}x) + {ExpressionText.Factor(b)}·sin({ExpressionText.Factor(b)}x)]/({ExpressionText.Base(a)}²+{ExpressionText.Base(b)}²)";
                    }

                    return new IntegralResult(
                        result,
                        formula,
                        (IntegrationRule.ExponentialTrigonometric, "Exponential-trigonometric integration"),
                        true
                    );
                }
            }
        }

        return null;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult? IntegrateRationalWithQuadratic(Expression expr, VariableExpression variable)
        => SymbolIsolation.Run([expr], variable, static (e, name) => IntegrateRationalWithQuadratic(e[0], name), Restore);

    /// <summary>
    /// Integrate rational functions with quadratic denominators
    /// </summary>
    public static IntegralResult? IntegrateRationalWithQuadratic(Expression expr, string variable)
    {
        // Handle 1/(x²+a²), 1/(x²-a²), 1/(a²-x²)
        if (expr is PowerExpression power &&
            power.Exponent is ConstantExpression exp && exp.Value == new Rational(-1))
        {
            var denominator = power.Base;

            // Check for x²+a² pattern
            if (IsQuadraticForm(denominator, variable, out var quadType, out var a))
            {
                var x = Expression.Variable(variable);
                Expression result;
                string formula;

                switch (quadType)
                {
                    case "x²+a²":
                        // ∫1/(x²+a²) dx = (1/a)arctan(x/a)
                        result = Expression.Function("arctan", x / Expression.Constant(a)) / Expression.Constant(a);
                        formula = $"∫1/({variable}²+{ExpressionText.Base(a)}²) d{variable} = (1/{ExpressionText.Divisor(a)})arctan({variable}/{ExpressionText.Divisor(a)})";
                        break;

                    case "x²-a²":
                        // ∫1/(x²-a²) dx = (1/2a)ln|(x-a)/(x+a)|
                        result = Expression.Function("ln", Expression.Function("abs",
                                    (x - Expression.Constant(a)) / (x + Expression.Constant(a)))) /
                                (Expression.Constant(new Rational(2)) * Expression.Constant(a));
                        formula = $"∫1/({variable}²-{ExpressionText.Base(a)}²) d{variable} = (1/2{ExpressionText.Base(a)})ln|({variable}-{ExpressionText.Factor(a)})/({variable}+{ExpressionText.Factor(a)})|";
                        break;

                    case "a²-x²":
                        // ∫1/(a²-x²) dx = (1/2a)ln|(a+x)/(a-x)|
                        result = Expression.Function("ln", Expression.Function("abs",
                                    (Expression.Constant(a) + x) / (Expression.Constant(a) - x))) /
                                (Expression.Constant(new Rational(2)) * Expression.Constant(a));
                        formula = $"∫1/({ExpressionText.Base(a)}²-{variable}²) d{variable} = (1/2{ExpressionText.Base(a)})ln|({ExpressionText.Factor(a)}+{variable})/({ExpressionText.Factor(a)}-{variable})|";
                        break;

                    default:
                        return null;
                }

                return new IntegralResult(
                    result,
                    formula,
                    (IntegrationRule.RationalFunction, "Rational with quadratic denominator"),
                    true,
                    quadType == "x²+a²" ? null :
                        new[] { Expression.Function("ne", x * x, Expression.Constant(a * a)) }
                );
            }
        }

        // Handle px+q/(ax²+bx+c)
        if (expr is DivideExpression div)
        {
            var numerator = div.Left;
            var denominator = div.Right;

            if (IsLinearIn(numerator, variable, out var p, out var q) &&
                IsQuadraticIn(denominator, variable, out var a, out var b, out var c))
            {
                // Decompose using partial fractions or complete the square
                // This is a complex case that requires more sophisticated handling
                return new IntegralResult(
                    Expression.Function("RationalIntegral", expr, Expression.Variable(variable)),
                    $"∫({numerator})/({denominator}) d{variable}",
                    (IntegrationRule.RationalFunction, "General rational function"),
                    false
                );
            }
        }

        return null;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult? IntegrateAlgebraicWithRoots(Expression expr, VariableExpression variable)
        => SymbolIsolation.Run([expr], variable, static (e, name) => IntegrateAlgebraicWithRoots(e[0], name), Restore);

    /// <summary>
    /// Integrate algebraic functions with roots
    /// </summary>
    public static IntegralResult? IntegrateAlgebraicWithRoots(Expression expr, string variable)
    {
        var x = Expression.Variable(variable);

        // Handle √(a²-x²)
        if (expr is FunctionExpression func && func.Name == "sqrt")
        {
            var arg = func.Arguments[0];

            if (IsQuadraticForm(arg, variable, out var quadType, out var a))
            {
                Expression result;
                string formula;

                switch (quadType)
                {
                    case "a²-x²":
                        // ∫√(a²-x²) dx = (x/2)√(a²-x²) + (a²/2)arcsin(x/a)
                        result = (x / Expression.Constant(new Rational(2))) * Expression.Function("sqrt",
                                    Expression.Constant(a * a) - x * x) +
                                (Expression.Constant(a * a) / Expression.Constant(new Rational(2))) *
                                Expression.Function("arcsin", x / Expression.Constant(a));
                        formula = $"∫√({ExpressionText.Base(a)}²-{variable}²) d{variable} = ({variable}/2)√({ExpressionText.Base(a)}²-{variable}²) + ({ExpressionText.Base(a)}²/2)arcsin({variable}/{a})";
                        break;

                    case "x²+a²":
                        // ∫√(x²+a²) dx = (x/2)√(x²+a²) + (a²/2)ln|x+√(x²+a²)|
                        result = (x / Expression.Constant(new Rational(2))) * Expression.Function("sqrt",
                                    x * x + Expression.Constant(a * a)) +
                                (Expression.Constant(a * a) / Expression.Constant(new Rational(2))) *
                                Expression.Function("ln", Expression.Function("abs",
                                    x + Expression.Function("sqrt", x * x + Expression.Constant(a * a))));
                        formula = $"∫√({variable}²+{ExpressionText.Base(a)}²) d{variable} = ({variable}/2)√({variable}²+{ExpressionText.Base(a)}²) + ({ExpressionText.Base(a)}²/2)ln|{variable}+√({variable}²+{ExpressionText.Base(a)}²)|";
                        break;

                    case "x²-a²":
                        // ∫√(x²-a²) dx = (x/2)√(x²-a²) - (a²/2)ln|x+√(x²-a²)|
                        result = (x / Expression.Constant(new Rational(2))) * Expression.Function("sqrt",
                                    x * x - Expression.Constant(a * a)) -
                                (Expression.Constant(a * a) / Expression.Constant(new Rational(2))) *
                                Expression.Function("ln", Expression.Function("abs",
                                    x + Expression.Function("sqrt", x * x - Expression.Constant(a * a))));
                        formula = $"∫√({variable}²-{ExpressionText.Base(a)}²) d{variable} = ({variable}/2)√({variable}²-{ExpressionText.Base(a)}²) - ({ExpressionText.Base(a)}²/2)ln|{variable}+√({variable}²-{ExpressionText.Base(a)}²)|";
                        break;

                    default:
                        return null;
                }

                return new IntegralResult(
                    result,
                    formula,
                    (IntegrationRule.SquareRoot, "Square root of quadratic"),
                    true,
                    quadType == "a²-x²" ?
                        new[] { Expression.Function("le", Expression.Function("abs", x), Expression.Constant(a)) } :
                        quadType == "x²-a²" ?
                        new[] { Expression.Function("ge", Expression.Function("abs", x), Expression.Constant(a)) } :
                        null
                );
            }
        }

        // Handle 1/√(quadratic) forms
        if (expr is DivideExpression divExpr &&
            divExpr.Left is ConstantExpression c && c.Value == Rational.One &&
            divExpr.Right is FunctionExpression sqrtFunc && sqrtFunc.Name == "sqrt")
        {
            var arg = sqrtFunc.Arguments[0];

            if (IsQuadraticForm(arg, variable, out var quadType, out var a))
            {
                Expression result;
                string formula;

                switch (quadType)
                {
                    case "a²-x²":
                        // ∫1/√(a²-x²) dx = arcsin(x/a)
                        result = Expression.Function("arcsin", x / Expression.Constant(a));
                        formula = $"∫1/√({ExpressionText.Base(a)}²-{variable}²) d{variable} = arcsin({variable}/{a})";
                        break;

                    case "x²+a²":
                        // ∫1/√(x²+a²) dx = ln|x+√(x²+a²)|
                        result = Expression.Function("ln", Expression.Function("abs",
                                    x + Expression.Function("sqrt", x * x + Expression.Constant(a * a))));
                        formula = $"∫1/√({variable}²+{ExpressionText.Base(a)}²) d{variable} = ln|{variable}+√({variable}²+{ExpressionText.Base(a)}²)|";
                        break;

                    case "x²-a²":
                        // ∫1/√(x²-a²) dx = ln|x+√(x²-a²)|
                        result = Expression.Function("ln", Expression.Function("abs",
                                    x + Expression.Function("sqrt", x * x - Expression.Constant(a * a))));
                        formula = $"∫1/√({variable}²-{ExpressionText.Base(a)}²) d{variable} = ln|{variable}+√({variable}²-{ExpressionText.Base(a)}²)|";
                        break;

                    default:
                        return null;
                }

                return new IntegralResult(
                    result,
                    formula,
                    (IntegrationRule.SquareRoot, "Reciprocal of square root"),
                    true,
                    quadType == "a²-x²" ?
                        new[] { Expression.Function("lt", Expression.Function("abs", x), Expression.Constant(a)) } :
                        quadType == "x²-a²" ?
                        new[] { Expression.Function("gt", Expression.Function("abs", x), Expression.Constant(a)) } :
                        null
                );
            }
        }

        return null;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult? IntegrateNthRoots(Expression expr, VariableExpression variable)
        => SymbolIsolation.Run([expr], variable, static (e, name) => IntegrateNthRoots(e[0], name), Restore);

    /// <summary>
    /// Integrate functions with nth roots
    /// </summary>
    public static IntegralResult? IntegrateNthRoots(Expression expr, string variable)
    {
        var x = Expression.Variable(variable);

        // Handle x^(m/n) where m/n is a rational exponent
        if (expr is PowerExpression power &&
            power.Base is VariableExpression v && v.Name == variable &&
            power.Exponent is ConstantExpression exp && exp.Value.Denominator != BigInteger.One)
        {
            var exponent = exp.Value;
            var newExponent = exponent + Rational.One;

            if (newExponent.IsZero)
            {
                // Special case: x^(-1) already handled elsewhere
                return null;
            }

            var result = Expression.Power(x, Expression.Constant(newExponent)) /
                        Expression.Constant(newExponent);

            return new IntegralResult(
                result,
                $"∫x^({exponent}) dx = x^({newExponent})/{newExponent}",
                (IntegrationRule.PowerRule, "Fractional power rule"),
                true,
                exponent < Rational.Zero ?
                    new[] { Expression.Function("ne", x, Expression.Constant(Rational.Zero)) } : null
            );
        }

        // Handle ∜x, ∛x, etc. (nth roots)
        if (expr is FunctionExpression func && func.Name.StartsWith("root"))
        {
            // Extract the root degree (e.g., "root3" for cube root)
            if (int.TryParse(func.Name.Substring(4), out var n) && n > 0)
            {
                if (func.Arguments[0] is VariableExpression varExpr && varExpr.Name == variable)
                {
                    // ∫ⁿ√x dx = ∫x^(1/n) dx = x^((n+1)/n) · n/(n+1)
                    var exponent = new Rational(1, n);
                    var newExponent = new Rational(n + 1, n);
                    var coefficient = new Rational(n, n + 1);

                    var result = coefficient * Expression.Power(x, Expression.Constant(newExponent));

                    return new IntegralResult(
                        result,
                        $"∫{n}√{variable} d{variable} = ({n}/{n + 1}){variable}^({n + 1}/{n})",
                        (IntegrationRule.PowerRule, $"{n}th root integration"),
                        true,
                        n % 2 == 0 ?
                            new[] { Expression.Function("ge", x, Expression.Constant(Rational.Zero)) } : null
                    );
                }
            }
        }

        return null;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult? IntegrateGeneralLogarithm(Expression expr, VariableExpression variable)
        => SymbolIsolation.Run([expr], variable, static (e, name) => IntegrateGeneralLogarithm(e[0], name), Restore);

    /// <summary>
    /// Integrate logarithmic functions with various bases
    /// </summary>
    public static IntegralResult? IntegrateGeneralLogarithm(Expression expr, string variable)
    {
        var x = Expression.Variable(variable);

        // Handle log_a(x) for arbitrary base a
        if (expr is FunctionExpression func && func.Name.StartsWith("log"))
        {
            // Extract base from function name (e.g., "log10", "log2")
            string basePart = func.Name.Substring(3);
            if (!string.IsNullOrEmpty(basePart) && int.TryParse(basePart, out var baseValue))
            {
                if (func.Arguments[0] is VariableExpression v && v.Name == variable)
                {
                    // ∫log_a(x) dx = x·log_a(x) - x/ln(a)
                    var lnBase = Expression.Function("ln", Expression.Constant(new Rational(baseValue)));
                    var result = x * func - x / lnBase;

                    return new IntegralResult(
                        result,
                        $"∫log_{baseValue}({variable}) d{variable} = {variable}·log_{baseValue}({variable}) - {variable}/ln({baseValue})",
                        (IntegrationRule.Logarithmic, $"Logarithm base {baseValue} integration"),
                        true,
                        new[] { Expression.Function("gt", x, Expression.Constant(Rational.Zero)) }
                    );
                }
            }
        }

        // Handle ln^n(x) (powers of natural logarithm)
        if (expr is PowerExpression power &&
            power.Base is FunctionExpression lnFunc && lnFunc.Name == "ln" &&
            power.Exponent is ConstantExpression exp)
        {
            var n = exp.Value;
            if (lnFunc.Arguments[0] is VariableExpression v && v.Name == variable)
            {
                if (n == new Rational(2))
                {
                    // ∫ln²(x) dx = x·ln²(x) - 2x·ln(x) + 2x
                    var lnX = Expression.Function("ln", x);
                    var result = x * power - Expression.Constant(new Rational(2)) * x * lnX +
                                Expression.Constant(new Rational(2)) * x;

                    return new IntegralResult(
                        result,
                        $"∫ln²({variable}) d{variable} = {variable}·ln²({variable}) - 2{variable}·ln({variable}) + 2{variable}",
                        (IntegrationRule.ByParts, "ln² integration by parts"),
                        true,
                        new[] { Expression.Function("gt", x, Expression.Constant(Rational.Zero)) }
                    );
                }
                else if (n.IsInteger && n > Rational.Zero)
                {
                    // General formula for ∫ln^n(x) dx requires recursion
                    var formula = $"∫ln^{n}({variable}) d{variable}";
                    return new IntegralResult(
                        Expression.Function("IntegralLnPower", Expression.Constant(n), x),
                        formula,
                        (IntegrationRule.ByParts, $"ln^{n} integration (recursive)"),
                        false
                    );
                }
            }
        }

        // Handle x^n·ln(x)
        if (expr is MultiplyExpression mult && mult.Operands.Count == 2)
        {
            var powerTerm = mult.Operands.FirstOrDefault(op =>
                op is PowerExpression p && p.Base is VariableExpression vp && vp.Name == variable);
            var lnTerm = mult.Operands.FirstOrDefault(op =>
                op is FunctionExpression f && f.Name == "ln" &&
                f.Arguments[0] is VariableExpression vl && vl.Name == variable);

            if (powerTerm is PowerExpression pow && lnTerm != null &&
                pow.Exponent is ConstantExpression expConst)
            {
                var n = expConst.Value;
                var nPlus1 = n + Rational.One;

                if (!nPlus1.IsZero)
                {
                    // ∫x^n·ln(x) dx = x^(n+1)/(n+1)·[ln(x) - 1/(n+1)]
                    var xPowNPlus1 = Expression.Power(x, Expression.Constant(nPlus1));
                    var result = (xPowNPlus1 / Expression.Constant(nPlus1)) *
                                (Expression.Function("ln", x) - Expression.Constant(Rational.One) / Expression.Constant(nPlus1));

                    return new IntegralResult(
                        result,
                        $"∫{variable}^{n}·ln({variable}) d{variable} = {variable}^{nPlus1}/{nPlus1}·[ln({variable}) - 1/{nPlus1}]",
                        (IntegrationRule.ByParts, "x^n·ln(x) integration by parts"),
                        true,
                        new[] { Expression.Function("gt", x, Expression.Constant(Rational.Zero)) }
                    );
                }
            }
        }

        return null;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult? EvaluateDefiniteIntegral(Expression integrand, VariableExpression variable, Expression lowerLimit, Expression upperLimit)
        => SymbolIsolation.Distinct([integrand, lowerLimit, upperLimit], [variable], static (e, v) => EvaluateDefiniteIntegral(e[0], v[0].Name, e[1], e[2]),
            static (r, back) => r is null ? null : Restore(r, back, static text => text));

    /// <summary>
    /// Integrate definite integrals with special limits
    /// </summary>
    public static IntegralResult? EvaluateDefiniteIntegral(Expression integrand, string variable,
        Expression lowerLimit, Expression upperLimit)
    {
        // Gaussian integral: ∫_{-∞}^{∞} e^(-x²) dx = √π
        if (integrand is FunctionExpression func && func.Name == "exp")
        {
            if (func.Arguments[0] is NegateExpression neg &&
                neg.Operand is PowerExpression pow &&
                pow.Base is VariableExpression v && v.Name == variable &&
                pow.Exponent is ConstantExpression exp && exp.Value == new Rational(2))
            {
                // Check for infinite limits
                if (IsNegativeInfinity(lowerLimit) && IsPositiveInfinity(upperLimit))
                {
                    var result = Expression.Function("sqrt", Expression.Function("pi", Expression.Constant(Rational.One)));
                    return new IntegralResult(
                        result,
                        "∫_{-∞}^{∞} e^(-x²) dx = √π",
                        (IntegrationRule.SpecialDefiniteIntegral, "Gaussian integral"),
                        true
                    );
                }

                // Half-Gaussian: ∫_0^∞ e^(-x²) dx = √π/2
                if (lowerLimit is ConstantExpression lower && lower.Value.IsZero &&
                    IsPositiveInfinity(upperLimit))
                {
                    var sqrtPi = Expression.Function("sqrt", Expression.Function("pi", Expression.Constant(Rational.One)));
                    var result = sqrtPi / Expression.Constant(new Rational(2));
                    return new IntegralResult(
                        result,
                        "∫_0^∞ e^(-x²) dx = √π/2",
                        (IntegrationRule.SpecialDefiniteIntegral, "Half-Gaussian integral"),
                        true
                    );
                }
            }
        }

        // Dirichlet integral: ∫_0^∞ sin(x)/x dx = π/2
        if (integrand is DivideExpression div &&
            div.Left is FunctionExpression sinFunc && sinFunc.Name == "sin" &&
            sinFunc.Arguments[0] is VariableExpression v1 && v1.Name == variable &&
            div.Right is VariableExpression v2 && v2.Name == variable)
        {
            if (lowerLimit is ConstantExpression lower && lower.Value.IsZero &&
                IsPositiveInfinity(upperLimit))
            {
                var result = Expression.Function("pi", Expression.Constant(Rational.One)) /
                            Expression.Constant(new Rational(2));
                return new IntegralResult(
                    result,
                    "∫_0^∞ sin(x)/x dx = π/2",
                    (IntegrationRule.SpecialDefiniteIntegral, "Dirichlet integral"),
                    true
                );
            }
        }

        // Fresnel integrals
        if (integrand is FunctionExpression trigFunc)
        {
            // ∫_0^∞ cos(x²) dx = √(π/2)/2
            if (trigFunc.Name == "cos" &&
                trigFunc.Arguments[0] is PowerExpression pow &&
                pow.Base is VariableExpression vp && vp.Name == variable &&
                pow.Exponent is ConstantExpression exp && exp.Value == new Rational(2))
            {
                if (lowerLimit is ConstantExpression lower && lower.Value.IsZero &&
                    IsPositiveInfinity(upperLimit))
                {
                    var sqrtPiOver2 = Expression.Function("sqrt",
                        Expression.Function("pi", Expression.Constant(Rational.One)) /
                        Expression.Constant(new Rational(2)));
                    var result = sqrtPiOver2 / Expression.Constant(new Rational(2));
                    return new IntegralResult(
                        result,
                        "∫_0^∞ cos(x²) dx = √(π/2)/2",
                        (IntegrationRule.SpecialDefiniteIntegral, "Fresnel cosine integral"),
                        true
                    );
                }
            }

            // ∫_0^∞ sin(x²) dx = √(π/2)/2
            if (trigFunc.Name == "sin" &&
                trigFunc.Arguments[0] is PowerExpression pow2 &&
                pow2.Base is VariableExpression vp2 && vp2.Name == variable &&
                pow2.Exponent is ConstantExpression exp2 && exp2.Value == new Rational(2))
            {
                if (lowerLimit is ConstantExpression lower && lower.Value.IsZero &&
                    IsPositiveInfinity(upperLimit))
                {
                    var sqrtPiOver2 = Expression.Function("sqrt",
                        Expression.Function("pi", Expression.Constant(Rational.One)) /
                        Expression.Constant(new Rational(2)));
                    var result = sqrtPiOver2 / Expression.Constant(new Rational(2));
                    return new IntegralResult(
                        result,
                        "∫_0^∞ sin(x²) dx = √(π/2)/2",
                        (IntegrationRule.SpecialDefiniteIntegral, "Fresnel sine integral"),
                        true
                    );
                }
            }
        }

        return null;
    }

    // Helper methods for special limits
    private static bool IsPositiveInfinity(Expression expr)
    {
        return expr is FunctionExpression func && func.Name == "infinity" &&
               (func.Arguments.Length == 0 ||
                (func.Arguments.Length == 1 && func.Arguments[0] is ConstantExpression c && c.Value > Rational.Zero));
    }

    private static bool IsNegativeInfinity(Expression expr)
    {
        return expr is NegateExpression neg &&
               neg.Operand is FunctionExpression func && func.Name == "infinity";
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult? IntegrateByParts(Expression u, Expression dv, VariableExpression variable)
        => SymbolIsolation.Run([u, dv], variable, static (e, name) => IntegrateByParts(e[0], e[1], name), Restore);

    /// <summary>
    /// Integrate using integration by parts
    /// </summary>
    public static IntegralResult? IntegrateByParts(Expression u, Expression dv, string variable)
    {
        // ∫u dv = uv - ∫v du
        var du = u.Differentiate(variable);
        var v = dv.Integrate(variable);

        var uv = u * v;
        var vdu = v * du;

        // The integral of v·du needs to be computed
        var integralVdu = vdu.Integrate(variable);

        if (integralVdu != null)
        {
            var result = uv - integralVdu;

            return new IntegralResult(
                result,
                $"∫{ExpressionText.Factor(u)}·d({v}) = {ExpressionText.Factor(u)}·{ExpressionText.Factor(v)} - ∫{ExpressionText.Factor(v)}·d({u})",
                (IntegrationRule.ByParts, "Integration by parts"),
                true
            );
        }

        return null;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult? ApplyReductionFormula(Expression expr, VariableExpression variable)
        => SymbolIsolation.Run([expr], variable, static (e, name) => ApplyReductionFormula(e[0], name), Restore);

    /// <summary>
    /// Apply reduction formulas for recurring integrals
    /// </summary>
    public static IntegralResult? ApplyReductionFormula(Expression expr, string variable)
    {
        // Handle ∫sin^n(x) dx reduction
        if (expr is PowerExpression power &&
            power.Base is FunctionExpression func && func.Name == "sin" &&
            power.Exponent is ConstantExpression exp && exp.Value.IsInteger && exp.Value > new Rational(2) && exp.Value <= int.MaxValue)
        {
            var n = (int)exp.Value.Numerator;
            var x = Expression.Variable(variable);

            // Reduction formula: ∫sin^n(x) dx = -sin^(n-1)(x)cos(x)/n + (n-1)/n ∫sin^(n-2)(x) dx
            var sinNMinus1 = Expression.Power(Expression.Function("sin", x),
                                             Expression.Constant(new Rational(n - 1)));
            var cosX = Expression.Function("cos", x);
            var firstTerm = -sinNMinus1 * cosX / Expression.Constant(new Rational(n));

            var coefficient = new Rational(n - 1, n);
            var reducedIntegrand = Expression.Power(Expression.Function("sin", x),
                                                   Expression.Constant(new Rational(n - 2)));

            return new IntegralResult(
                Expression.Function("ReductionFormula", firstTerm,
                                  Expression.Constant(coefficient), reducedIntegrand),
                $"∫sin^{n}(x) dx = -sin^{n - 1}(x)cos(x)/{n} + ({n - 1}/{n})∫sin^{n - 2}(x) dx",
                (IntegrationRule.ReductionFormula, "Sine power reduction formula"),
                false
            );
        }

        // Handle ∫cos^n(x) dx reduction
        if (expr is PowerExpression power2 &&
            power2.Base is FunctionExpression func2 && func2.Name == "cos" &&
            power2.Exponent is ConstantExpression exp2 && exp2.Value.IsInteger && exp2.Value > new Rational(2) && exp2.Value <= int.MaxValue)
        {
            var n = (int)exp2.Value.Numerator;
            var x = Expression.Variable(variable);

            // Reduction formula: ∫cos^n(x) dx = cos^(n-1)(x)sin(x)/n + (n-1)/n ∫cos^(n-2)(x) dx
            var cosNMinus1 = Expression.Power(Expression.Function("cos", x),
                                             Expression.Constant(new Rational(n - 1)));
            var sinX = Expression.Function("sin", x);
            var firstTerm = cosNMinus1 * sinX / Expression.Constant(new Rational(n));

            var coefficient = new Rational(n - 1, n);
            var reducedIntegrand = Expression.Power(Expression.Function("cos", x),
                                                   Expression.Constant(new Rational(n - 2)));

            return new IntegralResult(
                Expression.Function("ReductionFormula", firstTerm,
                                  Expression.Constant(coefficient), reducedIntegrand),
                $"∫cos^{n}(x) dx = cos^{n - 1}(x)sin(x)/{n} + ({n - 1}/{n})∫cos^{n - 2}(x) dx",
                (IntegrationRule.ReductionFormula, "Cosine power reduction formula"),
                false
            );
        }

        // Handle ∫x^n e^x dx reduction
        if (expr is MultiplyExpression mult && mult.Operands.Count == 2)
        {
            var powerTerm = mult.Operands.FirstOrDefault(op =>
                op is PowerExpression p && p.Base is VariableExpression v && v.Name == variable);
            var expTerm = mult.Operands.FirstOrDefault(op =>
                op is FunctionExpression f && f.Name == "exp" &&
                f.Arguments[0] is VariableExpression ve && ve.Name == variable);

            if (powerTerm is PowerExpression pow && expTerm != null &&
                pow.Exponent is ConstantExpression expConst && expConst.Value.IsInteger && expConst.Value > Rational.Zero && expConst.Value <= int.MaxValue)
            {
                var n = (int)expConst.Value.Numerator;
                var x = Expression.Variable(variable);

                // Reduction formula: ∫x^n e^x dx = x^n e^x - n∫x^(n-1) e^x dx
                var xPowN = Expression.Power(x, Expression.Constant(new Rational(n)));
                var expX = Expression.Function("exp", x);
                var firstTerm = xPowN * expX;

                var reducedIntegrand = Expression.Power(x, Expression.Constant(new Rational(n - 1))) * expX;

                return new IntegralResult(
                    Expression.Function("ReductionFormula", firstTerm,
                                      Expression.Constant(new Rational(-n)), reducedIntegrand),
                    $"∫x^{n} e^x dx = x^{n} e^x - {n}∫x^{n - 1} e^x dx",
                    (IntegrationRule.ReductionFormula, "x^n·e^x reduction formula"),
                    false
                );
            }
        }

        return null;
    }

    // Helper methods
    private static ConstantExpression? ExtractCoefficient(Expression expr, string variable)
    {
        if (expr is VariableExpression v && v.Name == variable)
        {
            return new ConstantExpression(Rational.One);
        }

        if (expr is MultiplyExpression mult && mult.Operands.Count == 2)
        {
            var constant = mult.Operands.FirstOrDefault(op => op is ConstantExpression) as ConstantExpression;
            var varPart = mult.Operands.FirstOrDefault(op => op is VariableExpression vr && vr.Name == variable);

            if (constant != null && varPart != null)
            {
                return constant;
            }
        }

        return null;
    }

    private static bool IsQuadraticForm(Expression expr, string variable, out string formType, out Rational a)
    {
        formType = "";
        a = Rational.Zero;

        // Check for x²+a², x²-a², a²-x² patterns
        if (expr is AddExpression add && add.Operands.Count == 2)
        {
            var hasXSquared = add.Operands.Any(op => IsSquareOf(op, variable));
            var constantSquare = add.Operands.FirstOrDefault(op => IsConstantSquare(op));

            if (hasXSquared && constantSquare != null)
            {
                a = ExtractSquareRoot(constantSquare);
                formType = "x²+a²";
                return true;
            }
        }
        else if (expr is SubtractExpression sub)
        {
            if (IsSquareOf(sub.Left, variable) && IsConstantSquare(sub.Right))
            {
                a = ExtractSquareRoot(sub.Right);
                formType = "x²-a²";
                return true;
            }
            else if (IsConstantSquare(sub.Left) && IsSquareOf(sub.Right, variable))
            {
                a = ExtractSquareRoot(sub.Left);
                formType = "a²-x²";
                return true;
            }
        }

        return false;
    }

    private static bool IsSquareOf(Expression expr, string variable)
    {
        if (expr is PowerExpression power &&
            power.Exponent is ConstantExpression exp && exp.Value == new Rational(2) &&
            power.Base is VariableExpression v && v.Name == variable)
        {
            return true;
        }

        if (expr is MultiplyExpression mult && mult.Operands.Count == 2)
        {
            return mult.Operands.All(op => op is VariableExpression v && v.Name == variable);
        }

        return false;
    }

    // a constant that is the square of a rational number
    private static bool IsConstantSquare(Expression expr) => SquareRoot(expr) is not null;

    private static Rational ExtractSquareRoot(Expression expr) => SquareRoot(expr) ?? throw new ArgumentException($"{expr} is not the square of a rational number.", nameof(expr));

    private static Rational? SquareRoot(Expression expr)
        => expr.GetVariables().IsEmpty && expr.Tidy() is ConstantExpression { Value: var c } && c > 0 ? TrigRationalNormalizer.ExactRoot(c, 2) : null;

    private static bool IsLinearIn(Expression expr, string variable, out Rational p, out Rational q)
    {
        p = Rational.Zero;
        q = Rational.Zero;

        // Check for px + q pattern
        if (expr is AddExpression add && add.Operands.Count == 2)
        {
            var varTerm = add.Operands.FirstOrDefault(op => op.ContainsVariable(variable));
            var constTerm = add.Operands.FirstOrDefault(op => !op.ContainsVariable(variable));

            if (varTerm != null && constTerm is ConstantExpression c)
            {
                q = c.Value;

                if (varTerm is VariableExpression)
                {
                    p = Rational.One;
                    return true;
                }
                else if (varTerm is MultiplyExpression mult && mult.Operands.Count == 2)
                {
                    var coefficient = mult.Operands.FirstOrDefault(op => op is ConstantExpression) as ConstantExpression;
                    if (coefficient != null)
                    {
                        p = coefficient.Value;
                        return true;
                    }
                }
            }
        }
        else if (expr is VariableExpression v && v.Name == variable)
        {
            p = Rational.One;
            q = Rational.Zero;
            return true;
        }
        else if (expr is ConstantExpression)
        {
            p = Rational.Zero;
            q = ((ConstantExpression)expr).Value;
            return true;
        }

        return false;
    }

    private static bool IsQuadraticIn(Expression expr, string variable, out Expression a, out Expression b, out Expression c)
    {
        a = Expression.Constant(Rational.Zero);
        b = Expression.Constant(Rational.Zero);
        c = Expression.Constant(Rational.Zero);

        // This is a simplified check - full implementation would analyze the expression tree
        // to extract coefficients of x², x, and constant terms
        return false;
    }

    private static ConstantExpression? FindConstantFactor(Expression expr, string variable)
    {
        if (!expr.ContainsVariable(variable))
        {
            return expr as ConstantExpression;
        }

        if (expr is MultiplyExpression mult)
        {
            foreach (var operand in mult.Operands)
            {
                if (!operand.ContainsVariable(variable) && operand is ConstantExpression c)
                {
                    return c;
                }
            }
        }

        return null;
    }

    private static ConstantExpression? FindLinearCoefficient(Expression expr, string variable)
    {
        // Extract coefficient 'a' from expressions like ax+b
        if (expr is AddExpression add)
        {
            var varTerm = add.Operands.FirstOrDefault(op => op.ContainsVariable(variable));
            if (varTerm is MultiplyExpression mult)
            {
                return mult.Operands.FirstOrDefault(op => !op.ContainsVariable(variable)) as ConstantExpression;
            }
            else if (varTerm is VariableExpression)
            {
                return new ConstantExpression(Rational.One);
            }
        }
        else if (expr is MultiplyExpression mult)
        {
            return mult.Operands.FirstOrDefault(op => !op.ContainsVariable(variable)) as ConstantExpression;
        }
        else if (expr is VariableExpression v && v.Name == variable)
        {
            return new ConstantExpression(Rational.One);
        }

        return null;
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IntegralResult? IntegrateInverseTrigonometric(Expression expr, VariableExpression variable)
        => SymbolIsolation.Run([expr], variable, static (e, name) => IntegrateInverseTrigonometric(e[0], name), Restore);

    /// <summary>
    /// Integrate inverse trigonometric functions
    /// </summary>
    public static IntegralResult? IntegrateInverseTrigonometric(Expression expr, string variable)
    {
        if (expr is FunctionExpression func)
        {
            var arg = func.Arguments[0];
            var isSimpleVar = arg is VariableExpression varExpr && varExpr.Name == variable;

            if (isSimpleVar)
            {
                var x = Expression.Variable(variable);

                switch (func.Name.ToLowerInvariant())
                {
                    case "arcsin":
                        var arcsinResult = x * Expression.Function("arcsin", x) +
                                         Expression.Function("sqrt", Expression.Constant(Rational.One) - x * x);
                        return new IntegralResult(
                            arcsinResult,
                            $"∫arcsin({variable}) d{variable} = {variable}·arcsin({variable}) + √(1-{variable}²)",
                            (IntegrationRule.InverseFunction, "Arcsin integration by parts"),
                            true,
                            new[] { Expression.Function("and",
                                Expression.Function("ge", x, Expression.Constant(new Rational(-1))),
                                Expression.Function("le", x, Expression.Constant(Rational.One))) }
                        );

                    case "arccos":
                        var arccosResult = x * Expression.Function("arccos", x) -
                                         Expression.Function("sqrt", Expression.Constant(Rational.One) - x * x);
                        return new IntegralResult(
                            arccosResult,
                            $"∫arccos({variable}) d{variable} = {variable}·arccos({variable}) - √(1-{variable}²)",
                            (IntegrationRule.InverseFunction, "Arccos integration by parts"),
                            true,
                            new[] { Expression.Function("and",
                                Expression.Function("ge", x, Expression.Constant(new Rational(-1))),
                                Expression.Function("le", x, Expression.Constant(Rational.One))) }
                        );

                    case "arctan":
                        var arctanResult = x * Expression.Function("arctan", x) -
                                         Expression.Constant(new Rational(1, 2)) *
                                         Expression.Function("ln", Expression.Constant(Rational.One) + x * x);
                        return new IntegralResult(
                            arctanResult,
                            $"∫arctan({variable}) d{variable} = {variable}·arctan({variable}) - ½ln(1+{variable}²)",
                            (IntegrationRule.InverseFunction, "Arctan integration by parts"),
                            true
                        );

                    case "arccot":
                        var arccotResult = x * Expression.Function("arccot", x) +
                                         Expression.Constant(new Rational(1, 2)) *
                                         Expression.Function("ln", Expression.Constant(Rational.One) + x * x);
                        return new IntegralResult(
                            arccotResult,
                            $"∫arccot({variable}) d{variable} = {variable}·arccot({variable}) + ½ln(1+{variable}²)",
                            (IntegrationRule.InverseFunction, "Arccot integration by parts"),
                            true
                        );

                    case "arcsec":
                        var arcsecResult = x * Expression.Function("arcsec", x) -
                                         Expression.Function("ln", Expression.Function("abs",
                                             x + Expression.Function("sqrt", x * x - Expression.Constant(Rational.One))));
                        return new IntegralResult(
                            arcsecResult,
                            $"∫arcsec({variable}) d{variable} = {variable}·arcsec({variable}) - ln|{variable}+√({variable}²-1)|",
                            (IntegrationRule.InverseFunction, "Arcsec integration by parts"),
                            true,
                            new[] { Expression.Function("or",
                                Expression.Function("le", x, Expression.Constant(new Rational(-1))),
                                Expression.Function("ge", x, Expression.Constant(Rational.One))) }
                        );

                    case "arccsc":
                        var arccscResult = x * Expression.Function("arccsc", x) +
                                         Expression.Function("ln", Expression.Function("abs",
                                             x + Expression.Function("sqrt", x * x - Expression.Constant(Rational.One))));
                        return new IntegralResult(
                            arccscResult,
                            $"∫arccsc({variable}) d{variable} = {variable}·arccsc({variable}) + ln|{variable}+√({variable}²-1)|",
                            (IntegrationRule.InverseFunction, "Arccsc integration by parts"),
                            true,
                            new[] { Expression.Function("or",
                                Expression.Function("le", x, Expression.Constant(new Rational(-1))),
                                Expression.Function("ge", x, Expression.Constant(Rational.One))) }
                        );

                    // Inverse hyperbolic functions
                    case "arcsinh":
                    case "sinh^-1":
                        var arcsinhResult = x * Expression.Function("arcsinh", x) -
                                          Expression.Function("sqrt", x * x + Expression.Constant(Rational.One));
                        return new IntegralResult(
                            arcsinhResult,
                            $"∫arcsinh({variable}) d{variable} = {variable}·arcsinh({variable}) - √({variable}²+1)",
                            (IntegrationRule.InverseFunction, "Arcsinh integration by parts"),
                            true
                        );

                    case "arccosh":
                    case "cosh^-1":
                        var arccoshResult = x * Expression.Function("arccosh", x) -
                                          Expression.Function("sqrt", x * x - Expression.Constant(Rational.One));
                        return new IntegralResult(
                            arccoshResult,
                            $"∫arccosh({variable}) d{variable} = {variable}·arccosh({variable}) - √({variable}²-1)",
                            (IntegrationRule.InverseFunction, "Arccosh integration by parts"),
                            true,
                            new[] { Expression.Function("ge", x, Expression.Constant(Rational.One)) }
                        );

                    case "arctanh":
                    case "tanh^-1":
                        var arctanhResult = x * Expression.Function("arctanh", x) +
                                          Expression.Constant(new Rational(1, 2)) *
                                          Expression.Function("ln", Expression.Constant(Rational.One) - x * x);
                        return new IntegralResult(
                            arctanhResult,
                            $"∫arctanh({variable}) d{variable} = {variable}·arctanh({variable}) + ½ln(1-{variable}²)",
                            (IntegrationRule.InverseFunction, "Arctanh integration by parts"),
                            true,
                            new[] { Expression.Function("and",
                                Expression.Function("gt", x, Expression.Constant(new Rational(-1))),
                                Expression.Function("lt", x, Expression.Constant(Rational.One))) }
                        );

                    case "arccoth":
                    case "coth^-1":
                        var arccothResult = x * Expression.Function("arccoth", x) +
                                          Expression.Constant(new Rational(1, 2)) *
                                          Expression.Function("ln", x * x - Expression.Constant(Rational.One));
                        return new IntegralResult(
                            arccothResult,
                            $"∫arccoth({variable}) d{variable} = {variable}·arccoth({variable}) + ½ln({variable}²-1)",
                            (IntegrationRule.InverseFunction, "Arccoth integration by parts"),
                            true,
                            new[] { Expression.Function("or",
                                Expression.Function("lt", x, Expression.Constant(new Rational(-1))),
                                Expression.Function("gt", x, Expression.Constant(Rational.One))) }
                        );

                    case "arcsech":
                    case "sech^-1":
                        var arcsechResult = x * Expression.Function("arcsech", x) +
                                          Expression.Function("arctan", Expression.Function("sqrt",
                                              (Expression.Constant(Rational.One) - x * x) / (x * x)));
                        return new IntegralResult(
                            arcsechResult,
                            $"∫arcsech({variable}) d{variable} = {variable}·arcsech({variable}) + arctan(√((1-{variable}²)/{variable}²))",
                            (IntegrationRule.InverseFunction, "Arcsech integration by parts"),
                            true,
                            new[] { Expression.Function("and",
                                Expression.Function("gt", x, Expression.Constant(Rational.Zero)),
                                Expression.Function("le", x, Expression.Constant(Rational.One))) }
                        );

                    case "arccsch":
                    case "csch^-1":
                        var arccschResult = x * Expression.Function("arccsch", x) +
                                          Expression.Function("ln", Expression.Function("abs",
                                              x + Expression.Function("sqrt",
                                                  Expression.Constant(Rational.One) + x * x) / Expression.Function("abs", x)));
                        return new IntegralResult(
                            arccschResult,
                            $"∫arccsch({variable}) d{variable} = {variable}·arccsch({variable}) + ln|{variable}+√(1+{variable}²)/|{variable}||",
                            (IntegrationRule.InverseFunction, "Arccsch integration by parts"),
                            true,
                            new[] { Expression.Function("ne", x, Expression.Constant(Rational.Zero)) }
                        );
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Initialize comprehensive pattern matching system
    /// </summary>
    private static List<IntegrationPattern> InitializePatterns()
    {
        return new List<IntegrationPattern>
        {
            // High priority: exact matches
            new IntegrationPattern(
                (expr, x) => expr is ConstantExpression,
                (expr, var) => IntegratePolynomial(expr, var),
                "Constant",
                100
            ),

            new IntegrationPattern(
                (expr, x) => expr is VariableExpression || (expr is PowerExpression p && p.Base is VariableExpression),
                (expr, var) => IntegratePolynomial(expr, var),
                "Polynomial",
                90
            ),

            // Exponential functions
            new IntegrationPattern(
                (expr, x) => expr is FunctionExpression f && f.Name == "exp",
                (expr, var) => IntegrateExponential(expr, var),
                "Exponential",
                85
            ),

            new IntegrationPattern(
                (expr, x) => expr is PowerExpression p && !p.Base.ContainsVariable(x) && p.Exponent.ContainsVariable(x),
                (expr, var) => IntegrateExponential(expr, var),
                "General Exponential",
                84
            ),

            // Products of exponential and trigonometric
            new IntegrationPattern(
                (expr, x) => expr is MultiplyExpression m &&
                    m.Operands.Any(op => op is FunctionExpression f && f.Name == "exp") &&
                    m.Operands.Any(op => op is FunctionExpression f2 &&
                        new[] { "sin", "cos" }.Contains(f2.Name.ToLowerInvariant())),
                (expr, var) => IntegrateExponentialTrigonometric(expr, var),
                "Exponential-Trigonometric Product",
                83
            ),

            // Products of trigonometric functions
            new IntegrationPattern(
                (expr, x) => expr is MultiplyExpression m && m.Operands.Count == 2 &&
                    m.Operands.All(op => op is FunctionExpression f &&
                        new[] { "sin", "cos", "tan", "cot", "sec", "csc" }.Contains(f.Name.ToLowerInvariant())),
                (expr, var) => IntegrateTrigonometricProducts(expr, var),
                "Trigonometric Products",
                82
            ),

            // Trigonometric functions
            new IntegrationPattern(
                (expr, x) => expr is FunctionExpression f &&
                    new[] { "sin", "cos", "tan", "cot", "sec", "csc" }.Contains(f.Name.ToLowerInvariant()),
                (expr, var) => IntegrateTrigonometric(expr, var),
                "Trigonometric",
                80
            ),

            // Powers of trigonometric functions
            new IntegrationPattern(
                (expr, x) => expr is PowerExpression p && p.Base is FunctionExpression f &&
                    new[] { "sin", "cos", "tan", "cot", "sec", "csc" }.Contains(f.Name.ToLowerInvariant()),
                (expr, var) => IntegrateTrigonometric(expr, var),
                "Trigonometric Powers",
                79
            ),

            // Hyperbolic functions
            new IntegrationPattern(
                (expr, x) => expr is FunctionExpression f &&
                    new[] { "sinh", "cosh", "tanh", "coth", "sech", "csch" }.Contains(f.Name.ToLowerInvariant()),
                (expr, var) => IntegrateHyperbolic(expr, var),
                "Hyperbolic",
                75
            ),

            // Inverse trigonometric and inverse hyperbolic functions
            new IntegrationPattern(
                (expr, x) => expr is FunctionExpression f &&
                    new[] { "arcsin", "arccos", "arctan", "arccot", "arcsec", "arccsc",
                            "arcsinh", "arccosh", "arctanh", "arccoth", "arcsech", "arccsch",
                            "sinh^-1", "cosh^-1", "tanh^-1", "coth^-1", "sech^-1", "csch^-1" }
                        .Contains(f.Name.ToLowerInvariant()),
                (expr, var) => IntegrateInverseTrigonometric(expr, var),
                "Inverse Trigonometric/Hyperbolic",
                70
            ),

            // Algebraic functions with square roots
            new IntegrationPattern(
                (expr, x) => (expr is FunctionExpression f && f.Name == "sqrt") ||
                    (expr is DivideExpression d && d.Right is FunctionExpression f2 && f2.Name == "sqrt"),
                (expr, var) => IntegrateAlgebraicWithRoots(expr, var),
                "Algebraic with Roots",
                65
            ),

            // Logarithmic functions
            new IntegrationPattern(
                (expr, x) => expr is FunctionExpression f && f.Name == "ln" ||
                    (expr is MultiplyExpression m && m.Operands.Any(op =>
                        op is FunctionExpression func && func.Name == "ln")),
                (expr, var) => IntegrateLogarithmic(expr, var),
                "Logarithmic",
                60
            ),

            // Rational functions with quadratic denominators
            new IntegrationPattern(
                (expr, x) => expr is PowerExpression p && p.Exponent is ConstantExpression c && c.Value == new Rational(-1) &&
                    IsQuadraticExpression(p.Base, x),
                (expr, var) => IntegrateRationalWithQuadratic(expr, var),
                "Rational with Quadratic",
                55
            ),

            // General rational functions (1/x, 1/(ax+b), etc.)
            new IntegrationPattern(
                (expr, x) => expr is PowerExpression p && p.Exponent is ConstantExpression c && c.Value < Rational.Zero,
                (expr, var) => IntegratePolynomial(expr, var),
                "Rational Functions",
                50
            ),

            // Partial fractions for complex rational functions
            new IntegrationPattern(
                (expr, x) => expr is DivideExpression,
                (expr, var) => IntegrateRationalWithQuadratic(expr, var),
                "Complex Rational",
                45
            )
        };
    }

    private static bool IsQuadraticExpression(Expression expr, string variable)
    {
        // Check if expression is a quadratic in the given variable
        // This is a helper for pattern matching
        if (expr is AddExpression || expr is SubtractExpression)
        {
            // Check for x²±a² patterns
            return true; // Simplified - would need proper analysis
        }

        return false;
    }

    /// <summary>
    /// Find constant factor in multiplication expression
    /// </summary>
    private static ConstantExpression? FindConstantFactor(MultiplyExpression mult, string variable)
    {
        return mult.Operands.OfType<ConstantExpression>().FirstOrDefault();
    }
}
