using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

/// <summary>
/// Extended integral rules and integral tables
/// </summary>
public static class IntegralRules
{
    /// <summary>
    /// Try to compute antiderivative using extended rules
    /// </summary>
    public static Expression? TryComputeAntiderivative(Expression expr, VariableExpression variable)
    {
        // Try product rules first
        if (TryProductIntegral(expr, variable, out var productResult))
        {
            return productResult;
        }
        // the product patterns expect the power of the variable first: also try the swapped order (exp(x) * x)
        if (expr is MultiplyExpression swap && TryProductIntegral(new MultiplyExpression(swap.Right, swap.Left), variable, out var swapped))
        {
            return swapped;
        }

        // Try rational function integration
        if (TryRationalIntegral(expr, variable, out var rationalResult))
        {
            return rationalResult;
        }

        // Try square root integrals
        if (TrySqrtIntegral(expr, variable, out var sqrtResult))
        {
            return sqrtResult;
        }

        // Try exponential-trigonometric combinations
        if (TryExpTrigIntegral(expr, variable, out var expTrigResult))
        {
            return expTrigResult;
        }

        return null;
    }

    /// <summary>
    /// Product integrals: ∫x^n * f(x) dx
    /// </summary>
    private static bool TryProductIntegral(Expression expr, VariableExpression variable, out Expression? result)
    {
        result = null;

        if (expr is not MultiplyExpression product)
        {
            return false;
        }

        // Check for x^n * sin(x) or x^n * cos(x)
        if (IsPowerOfVariable(product.Left, variable, out var power) &&
            product.Right is FunctionExpression func)
        {
            if (func.Argument.Equals(variable))
            {
                switch (func.FunctionName)
                {
                    case "sin":
                        // ∫x*sin(x) dx = sin(x) - x*cos(x)
                        if (power == 1)
                        {
                            result = new FunctionExpression(KnownFunctions.Sin, variable) -
                                    variable * new FunctionExpression(KnownFunctions.Cos, variable);
                            return true;
                        }
                        // ∫x²*sin(x) dx = 2x*sin(x) - (x²-2)*cos(x)
                        else if (power == 2)
                        {
                            result = 2 * variable * new FunctionExpression(KnownFunctions.Sin, variable) -
                                    (variable * variable - 2) * new FunctionExpression(KnownFunctions.Cos, variable);
                            return true;
                        }
                        break;

                    case "cos":
                        // ∫x*cos(x) dx = cos(x) + x*sin(x)
                        if (power == 1)
                        {
                            result = new FunctionExpression(KnownFunctions.Cos, variable) +
                                    variable * new FunctionExpression(KnownFunctions.Sin, variable);
                            return true;
                        }
                        // ∫x²*cos(x) dx = 2x*cos(x) + (x²-2)*sin(x)
                        else if (power == 2)
                        {
                            result = 2 * variable * new FunctionExpression(KnownFunctions.Cos, variable) +
                                    (variable * variable - 2) * new FunctionExpression(KnownFunctions.Sin, variable);
                            return true;
                        }
                        break;

                    case "exp":
                        // ∫x*e^x dx = (x-1)*e^x
                        if (power == 1)
                        {
                            result = (variable - 1) * new FunctionExpression(KnownFunctions.Exp, variable);
                            return true;
                        }
                        // ∫x²*e^x dx = (x²-2x+2)*e^x
                        else if (power == 2)
                        {
                            result = (variable * variable - 2 * variable + 2) *
                                    new FunctionExpression(KnownFunctions.Exp, variable);
                            return true;
                        }
                        break;

                    case "ln":
                        // ∫x*ln(x) dx = x²/2 * ln(x) - x²/4
                        if (power == 1)
                        {
                            var xSquaredHalf = variable * variable / 2;
                            result = xSquaredHalf * new FunctionExpression(KnownFunctions.Ln, variable) - xSquaredHalf / 2;
                            return true;
                        }
                        // ∫x²*ln(x) dx = x³/3 * ln(x) - x³/9
                        else if (power == 2)
                        {
                            var xCubedThird = variable * variable * variable / 3;
                            result = xCubedThird * new FunctionExpression(KnownFunctions.Ln, variable) - xCubedThird / 3;
                            return true;
                        }
                        break;
                }
            }
        }

        // Check for sin(x)*cos(x) products and other trigonometric combinations
        if (product.Left is FunctionExpression f1 && product.Right is FunctionExpression f2)
        {
            if (f1.Argument.Equals(variable) && f2.Argument.Equals(variable))
            {
                switch ((f1.FunctionName, f2.FunctionName))
                {
                    case ("sin", "cos"):
                        // ∫sin(x)*cos(x) dx = sin²(x)/2
                        result = Expression.Pow(new FunctionExpression(KnownFunctions.Sin, variable), 2) / 2;
                        return true;

                    case ("cos", "sin"):
                        // Same as sin*cos
                        result = Expression.Pow(new FunctionExpression(KnownFunctions.Sin, variable), 2) / 2;
                        return true;

                    case ("sec", "tan"):
                        // ∫sec(x)*tan(x) dx = sec(x)
                        result = new FunctionExpression(KnownFunctions.Sec, variable);
                        return true;

                    case ("tan", "sec"):
                        // Same as sec*tan
                        result = new FunctionExpression(KnownFunctions.Sec, variable);
                        return true;

                    case ("csc", "cot"):
                        // ∫csc(x)*cot(x) dx = -csc(x)
                        result = -new FunctionExpression(KnownFunctions.Csc, variable);
                        return true;

                    case ("cot", "csc"):
                        // Same as csc*cot
                        result = -new FunctionExpression(KnownFunctions.Csc, variable);
                        return true;
                }
            }
        }

        // Erweiterte Produktintegrale
        return TryExtendedProductIntegrals(expr, variable, out result);
    }

    /// <summary>
    /// Extended product integrals
    /// </summary>
    private static bool TryExtendedProductIntegrals(Expression expr, VariableExpression variable, out Expression? result)
    {
        result = null;

        if (expr is not MultiplyExpression product)
        {
            return false;
        }

        // x^n * e^(ax) Integrale
        if (IsPowerOfVariable(product.Left, variable, out var power) &&
            product.Right is FunctionExpression { FunctionName: KnownFunctions.Exp } exp)
        {
            // Check for e^(ax) where a is constant
            if (exp.Argument is MultiplyExpression { Left: ConstantExpression { Value: var a }, Right: var x } && x.Equals(variable))
            {
                switch (power)
                {
                    case 1:
                        // ∫x*e^(ax) dx = e^(ax)/a² * (ax - 1)
                        result = (new FunctionExpression(KnownFunctions.Exp, exp.Argument) / (Expression.Constant(a) * Expression.Constant(a))) *
                                (exp.Argument - Expression.Constant(Rational.One));
                        return true;

                    case 2:
                        // ∫x²*e^(ax) dx = e^(ax)/a³ * (a²x² - 2ax + 2)
                        var ax = exp.Argument;
                        result = (new FunctionExpression(KnownFunctions.Exp, exp.Argument) / (Expression.Constant(a) * Expression.Constant(a) * Expression.Constant(a))) *
                                (Expression.Constant(a) * Expression.Constant(a) * variable * variable -
                                 Expression.Constant(new Rational(2)) * Expression.Constant(a) * variable +
                                 Expression.Constant(new Rational(2)));
                        return true;
                }
            }
        }

        // x^n * sin(ax), cos(ax) Integrale
        if (IsPowerOfVariable(product.Left, variable, out var powTrig) &&
            product.Right is FunctionExpression trigFunc)
        {
            if (trigFunc.Argument is MultiplyExpression { Left: ConstantExpression { Value: var a }, Right: var x } && x.Equals(variable))
            {
                if (powTrig == 1)
                {
                    switch (trigFunc.FunctionName)
                    {
                        case "sin":
                            // ∫x*sin(ax) dx = sin(ax)/a² - x*cos(ax)/a
                            result = new FunctionExpression(KnownFunctions.Sin, trigFunc.Argument) / (Expression.Constant(a) * Expression.Constant(a)) -
                                    variable * new FunctionExpression(KnownFunctions.Cos, trigFunc.Argument) / Expression.Constant(a);
                            return true;

                        case "cos":
                            // ∫x*cos(ax) dx = cos(ax)/a² + x*sin(ax)/a
                            result = new FunctionExpression(KnownFunctions.Cos, trigFunc.Argument) / (Expression.Constant(a) * Expression.Constant(a)) +
                                    variable * new FunctionExpression(KnownFunctions.Sin, trigFunc.Argument) / Expression.Constant(a);
                            return true;
                    }
                }
            }
        }

        // e^(ax) * sin(bx), cos(bx) Kombinationen
        if (product.Left is FunctionExpression { FunctionName: KnownFunctions.Exp } expFunc &&
            product.Right is FunctionExpression trigComb)
        {
            // Check for e^(ax) * sin(bx) or e^(ax) * cos(bx)
            if (expFunc.Argument is MultiplyExpression { Left: ConstantExpression { Value: var a }, Right: var xExp } && xExp.Equals(variable) &&
                trigComb.Argument is MultiplyExpression { Left: ConstantExpression { Value: var b }, Right: var xTrig } && xTrig.Equals(variable))
            {
                var expTerm = new FunctionExpression(KnownFunctions.Exp, expFunc.Argument);
                var denominator = Expression.Constant(a * a + b * b);

                switch (trigComb.FunctionName)
                {
                    case "sin":
                        // ∫e^(ax)*sin(bx) dx = e^(ax)/(a²+b²) * (a*sin(bx) - b*cos(bx))
                        result = expTerm / denominator *
                                (Expression.Constant(a) * new FunctionExpression(KnownFunctions.Sin, trigComb.Argument) -
                                 Expression.Constant(b) * new FunctionExpression(KnownFunctions.Cos, trigComb.Argument));
                        return true;

                    case "cos":
                        // ∫e^(ax)*cos(bx) dx = e^(ax)/(a²+b²) * (a*cos(bx) + b*sin(bx))
                        result = expTerm / denominator *
                                (Expression.Constant(a) * new FunctionExpression(KnownFunctions.Cos, trigComb.Argument) +
                                 Expression.Constant(b) * new FunctionExpression(KnownFunctions.Sin, trigComb.Argument));
                        return true;
                }
            }
        }

        // x^n * ln(x), higher powers
        if (IsPowerOfVariable(product.Left, variable, out var powLn) &&
            product.Right is FunctionExpression { FunctionName: KnownFunctions.Ln } lnFunc && lnFunc.Argument.Equals(variable))
        {
            if (powLn == 3)
            {
                // ∫x³*ln(x) dx = x⁴/4 * ln(x) - x⁴/16
                var x4 = Expression.Pow(variable, Expression.Constant(new Rational(4)));
                result = x4 / Expression.Constant(new Rational(4)) * new FunctionExpression(KnownFunctions.Ln, variable) -
                        x4 / Expression.Constant(new Rational(16));
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Rational function integration
    /// </summary>
    private static bool TryRationalIntegral(Expression expr, VariableExpression variable, out Expression? result)
    {
        result = null;

        if (expr is not DivideExpression division)
        {
            return false;
        }

        // Simple cases: 1/(x+a)
        if (division.Left is ConstantExpression { Value: var c } && c == Rational.One)
        {
            // 1/x → ln|x|
            if (division.Right.Equals(variable))
            {
                result = new FunctionExpression(KnownFunctions.Ln, new FunctionExpression(KnownFunctions.Abs, variable));
                return true;
            }

            // 1/(x+a) → ln|x+a|
            if (division.Right is AddExpression { Left: var left, Right: ConstantExpression })
            {
                if (left.Equals(variable))
                {
                    result = new FunctionExpression(KnownFunctions.Ln, new FunctionExpression(KnownFunctions.Abs, division.Right));
                    return true;
                }
            }

            // 1/(x²+a²) → (1/a)*arctan(x/a)
            if (division.Right is AddExpression sum)
            {
                if (IsSquareOfVariable(sum.Left, variable) &&
                    sum.Right is ConstantExpression { Value: var a } && a > Rational.Zero)
                {
                    var sqrtA = new FunctionExpression(KnownFunctions.Sqrt, sum.Right);
                    result = new FunctionExpression(KnownFunctions.Atan, variable / sqrtA) / sqrtA;
                    return true;
                }
            }

            // 1/(x²-a²) → (1/2a)*ln|(x-a)/(x+a)|
            if (division.Right is SubtractExpression diff)
            {
                if (IsSquareOfVariable(diff.Left, variable) &&
                    diff.Right is ConstantExpression { Value: var a } && a > Rational.Zero)
                {
                    var sqrtA = new FunctionExpression(KnownFunctions.Sqrt, diff.Right);
                    var fraction = (variable - sqrtA) / (variable + sqrtA);
                    result = new FunctionExpression(KnownFunctions.Ln, new FunctionExpression(KnownFunctions.Abs, fraction)) / (2 * sqrtA);
                    return true;
                }
            }
        }

        // x/(x²+a²) → (1/2)*ln(x²+a²)
        if (division.Left.Equals(variable) && division.Right is AddExpression add)
        {
            if (IsSquareOfVariable(add.Left, variable) && add.Right is ConstantExpression)
            {
                result = new FunctionExpression(KnownFunctions.Ln, division.Right) / 2;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Square root integrals
    /// </summary>
    private static bool TrySqrtIntegral(Expression expr, VariableExpression variable, out Expression? result)
    {
        result = null;

        if (expr is not FunctionExpression { FunctionName: KnownFunctions.Sqrt } sqrt)
        {
            return false;
        }

        // √x → (2/3)*x^(3/2)
        if (sqrt.Argument.Equals(variable))
        {
            result = Expression.Constant(new Rational(2, 3)) *
                    Expression.Pow(variable, Expression.Constant(new Rational(3, 2)));
            return true;
        }

        // √(a²-x²) → (x/2)*√(a²-x²) + (a²/2)*arcsin(x/a)
        if (sqrt.Argument is SubtractExpression { Left: ConstantExpression { Value: var a }, Right: var right })
        {
            if (IsSquareOfVariable(right, variable))
            {
                var sqrtExpr = new FunctionExpression(KnownFunctions.Sqrt, sqrt.Argument);
                var arcsinArg = variable / new FunctionExpression(KnownFunctions.Sqrt, Expression.Constant(a));
                result = (variable / 2) * sqrtExpr +
                        (Expression.Constant(a) / 2) * new FunctionExpression(KnownFunctions.Asin, arcsinArg);
                return true;
            }
        }

        // √(x²+a²) → (x/2)*√(x²+a²) + (a²/2)*ln(x+√(x²+a²))
        if (sqrt.Argument is AddExpression { Left: var left, Right: ConstantExpression { Value: var a2 } })
        {
            if (IsSquareOfVariable(left, variable))
            {
                var sqrtExpr = new FunctionExpression(KnownFunctions.Sqrt, sqrt.Argument);
                var lnArg = variable + sqrtExpr;
                result = (variable / 2) * sqrtExpr +
                        (Expression.Constant(a2) / 2) * new FunctionExpression(KnownFunctions.Ln, lnArg);
                return true;
            }
        }

        // 1/√x → 2*√x
        if (expr is DivideExpression { Left: ConstantExpression { Value: var c }, Right: FunctionExpression sqrtDiv })
        {
            if (c == Rational.One && sqrtDiv.FunctionName == KnownFunctions.Sqrt && sqrtDiv.Argument.Equals(variable))
            {
                result = 2 * new FunctionExpression(KnownFunctions.Sqrt, variable);
                return true;
            }
        }

        // Erweiterte irrationale Integrale
        return TryExtendedIrrationalIntegrals(expr, variable, out result);
    }

    /// <summary>
    /// Extended integrals of irrational functions
    /// </summary>
    private static bool TryExtendedIrrationalIntegrals(Expression expr, VariableExpression variable, out Expression? result)
    {
        result = null;

        // x/√(a²-x²) → -√(a²-x²)
        if (expr is DivideExpression { Left: var numerator, Right: FunctionExpression { FunctionName: KnownFunctions.Sqrt } sqrtDenom })
        {
            if (numerator.Equals(variable) && sqrtDenom.Argument is SubtractExpression { Left: ConstantExpression, Right: var xSquared })
            {
                if (IsSquareOfVariable(xSquared, variable))
                {
                    result = -new FunctionExpression(KnownFunctions.Sqrt, sqrtDenom.Argument);
                    return true;
                }
            }

            // x/√(x²+a²) → √(x²+a²)
            if (numerator.Equals(variable) && sqrtDenom.Argument is AddExpression { Left: var leftAdd, Right: ConstantExpression })
            {
                if (IsSquareOfVariable(leftAdd, variable))
                {
                    result = new FunctionExpression(KnownFunctions.Sqrt, sqrtDenom.Argument);
                    return true;
                }
            }

            // 1/√(a²-x²) → arcsin(x/a)
            if (numerator is ConstantExpression { Value: var c } && c == Rational.One)
            {
                if (sqrtDenom.Argument is SubtractExpression { Left: ConstantExpression { Value: var a }, Right: var xSq })
                {
                    if (IsSquareOfVariable(xSq, variable))
                    {
                        var sqrtA = new FunctionExpression(KnownFunctions.Sqrt, Expression.Constant(a));
                        result = new FunctionExpression(KnownFunctions.Asin, variable / sqrtA);
                        return true;
                    }
                }

                // 1/√(x²+a²) → ln(x + √(x²+a²))
                if (sqrtDenom.Argument is AddExpression { Left: var xSqAdd, Right: ConstantExpression })
                {
                    if (IsSquareOfVariable(xSqAdd, variable))
                    {
                        var sqrtExpr = new FunctionExpression(KnownFunctions.Sqrt, sqrtDenom.Argument);
                        result = new FunctionExpression(KnownFunctions.Ln, variable + sqrtExpr);
                        return true;
                    }
                }
            }
        }

        // √(ax+b) → (2/3a) * (ax+b)^(3/2)
        if (expr is FunctionExpression { FunctionName: KnownFunctions.Sqrt } sqrtLinear)
        {
            if (sqrtLinear.Argument is AddExpression add)
            {
                // Check for ax+b pattern
                if (add.Left is MultiplyExpression { Left: ConstantExpression { Value: var a }, Right: var x } && add.Right is ConstantExpression)
                {
                    if (x.Equals(variable) && !a.IsZero)
                    {
                        result = (Expression.Constant(new Rational(2, 3)) / Expression.Constant(a)) *
                                Expression.Pow(sqrtLinear.Argument, Expression.Constant(new Rational(3, 2)));
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Exponential-trigonometric combinations
    /// </summary>
    private static bool TryExpTrigIntegral(Expression expr, VariableExpression variable, out Expression? result)
    {
        result = null;

        if (expr is not MultiplyExpression product)
        {
            return false;
        }

        // e^(ax) * sin(bx) or e^(ax) * cos(bx)
        if (product.Left is FunctionExpression { FunctionName: KnownFunctions.Exp } exp &&
            product.Right is FunctionExpression trig)
        {
            // Simple case: e^x * sin(x) → (e^x/2) * (sin(x) - cos(x))
            if (exp.Argument.Equals(variable) && trig.Argument.Equals(variable))
            {
                var expX = new FunctionExpression(KnownFunctions.Exp, variable);

                switch (trig.FunctionName)
                {
                    case "sin":
                        result = (expX / 2) * (new FunctionExpression(KnownFunctions.Sin, variable) -
                                              new FunctionExpression(KnownFunctions.Cos, variable));
                        return true;

                    case "cos":
                        result = (expX / 2) * (new FunctionExpression(KnownFunctions.Sin, variable) +
                                              new FunctionExpression(KnownFunctions.Cos, variable));
                        return true;
                }
            }
        }

        // sin²(x) → x/2 - sin(2x)/4
        if (expr is PowerExpression { Exponent: ConstantExpression { Value: var n } } power && n == new Rational(2))
        {
            if (power.Base is FunctionExpression { FunctionName: KnownFunctions.Sin } sin && sin.Argument.Equals(variable))
            {
                result = variable / 2 - new FunctionExpression(KnownFunctions.Sin, 2 * variable) / 4;
                return true;
            }

            // cos²(x) → x/2 + sin(2x)/4
            if (power.Base is FunctionExpression { FunctionName: KnownFunctions.Cos } cos && cos.Argument.Equals(variable))
            {
                result = variable / 2 + new FunctionExpression(KnownFunctions.Sin, 2 * variable) / 4;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Helper: Check if expression is x^n for specific n
    /// </summary>
    private static bool IsPowerOfVariable(Expression expr, VariableExpression variable, out int power)
    {
        power = 0;

        if (expr.Equals(variable))
        {
            power = 1;
            return true;
        }

        if (expr is PowerExpression pow &&
            pow.Base.Equals(variable) &&
            pow.Exponent is ConstantExpression { Value: var exp })
        {
            if (exp.IsInteger && exp > 0 && exp <= 10)
            {
                power = (int)exp.Numerator;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Helper: Check if expression is x²
    /// </summary>
    private static bool IsSquareOfVariable(Expression expr, VariableExpression variable)
    {
        return expr is PowerExpression { Exponent: ConstantExpression { Value: var exp } } power &&
               power.Base.Equals(variable) && exp == new Rational(2);
    }

    /// <summary>
    /// Symbolic markers for special functions that keep every argument (multi-parameter functions are
    /// <see cref="MultiArgFunctionExpression"/>s). <c>beta(p, q)</c>, <c>besselj(n, x)</c> and <c>besseli(n, x)</c> evaluate numerically.
    /// </summary>
    public static class SpecialFunctions
    {
        /// <summary>
        /// Error function: erf(x) = (2/√π) * ∫₀ˣ e^(-t²) dt
        /// </summary>
        public static Expression ErrorFunction(Expression x)
        {
            return new FunctionExpression(KnownFunctions.Erf, x);
        }

        /// <summary>
        /// Sine integral: Si(x) = ∫₀ˣ sin(t)/t dt
        /// </summary>
        public static Expression SineIntegral(Expression x)
        {
            return new FunctionExpression("Si", x);
        }

        /// <summary>
        /// Cosine integral: Ci(x) = -∫ₓ^∞ cos(t)/t dt
        /// </summary>
        public static Expression CosineIntegral(Expression x)
        {
            return new FunctionExpression("Ci", x);
        }

        /// <summary>
        /// Exponential integral: Ei(x) = -∫₋ₓ^∞ e^(-t)/t dt
        /// </summary>
        public static Expression ExponentialIntegral(Expression x)
        {
            return new FunctionExpression("Ei", x);
        }

        /// <summary>
        /// Logarithmic integral: li(x) = ∫₀ˣ dt/ln(t)
        /// </summary>
        public static Expression LogarithmicIntegral(Expression x)
        {
            return new FunctionExpression(KnownFunctions.Li, x);
        }

        /// <summary>
        /// Fresnel sine integral: S(x) = ∫₀ˣ sin(πt²/2) dt
        /// </summary>
        public static Expression FresnelS(Expression x)
        {
            return new FunctionExpression("FresnelS", x);
        }

        /// <summary>
        /// Fresnel cosine integral: C(x) = ∫₀ˣ cos(πt²/2) dt
        /// </summary>
        public static Expression FresnelC(Expression x)
        {
            return new FunctionExpression("FresnelC", x);
        }

        /// <summary>
        /// Dilogarithm function: Li₂(x) = -∫₀ˣ ln(1-t)/t dt
        /// </summary>
        public static Expression Dilogarithm(Expression x)
        {
            return Expression.PolyLog(2, x);
        }

        /// <summary>
        /// Polylogarithm function: Li_n(x) = ∑_{k=1}^∞ x^k/k^n
        /// </summary>
        public static Expression Polylogarithm(Expression n, Expression x)
        {
            return n is ConstantExpression { Value: var s } && s.IsInteger && s >= -100 && s <= 1000
                ? Expression.PolyLog((int)s.Numerator, x)
                : new MultiArgFunctionExpression("polylog", [n, x]);
        }

        /// <summary>
        /// Riemann Zeta function related integral
        /// </summary>
        public static Expression ZetaIntegral(Expression s)
        {
            return new FunctionExpression("ζ", s);
        }

        /// <summary>
        /// Beta function: B(p,q) = ∫₀¹ t^(p-1) * (1-t)^(q-1) dt
        /// </summary>
        public static Expression BetaFunction(Expression p, Expression q)
        {
            return new MultiArgFunctionExpression("beta", [p, q]);
        }

        /// <summary>
        /// Incomplete Gamma function: γ(a,x) = ∫₀ˣ t^(a-1) * e^(-t) dt
        /// </summary>
        public static Expression IncompleteGamma(Expression a, Expression x)
        {
            return new MultiArgFunctionExpression("lowergamma", [a, x]);
        }

        /// <summary>
        /// Upper incomplete Gamma function: Γ(a,x) = ∫ₓ^∞ t^(a-1) * e^(-t) dt
        /// </summary>
        public static Expression UpperIncompleteGamma(Expression a, Expression x)
        {
            return new MultiArgFunctionExpression("uppergamma", [a, x]);
        }

        /// <summary>
        /// Bessel function integrals of first kind
        /// </summary>
        public static Expression BesselIntegral(Expression n, Expression x)
        {
            return new MultiArgFunctionExpression("besselj", [n, x]);
        }

        /// <summary>
        /// Modified Bessel function integrals
        /// </summary>
        public static Expression ModifiedBesselIntegral(Expression n, Expression x)
        {
            return new MultiArgFunctionExpression("besseli", [n, x]);
        }

        /// <summary>
        /// Elliptic integral of first kind: F(φ,k) = ∫₀^φ dθ/√(1-k²sin²θ)
        /// </summary>
        public static Expression EllipticIntegralFirstKind(Expression phi, Expression k)
        {
            return new MultiArgFunctionExpression("EllipticF", [phi, k]);
        }

        /// <summary>
        /// Elliptic integral of second kind: E(φ,k) = ∫₀^φ √(1-k²sin²θ) dθ  
        /// </summary>
        public static Expression EllipticIntegralSecondKind(Expression phi, Expression k)
        {
            return new MultiArgFunctionExpression("EllipticE", [phi, k]);
        }

        /// <summary>
        /// Complete elliptic integral of first kind: K(k) = F(π/2,k)
        /// </summary>
        public static Expression CompleteEllipticIntegralFirstKind(Expression k)
        {
            return new FunctionExpression(KnownFunctions.EllipticK, k);
        }

        /// <summary>
        /// Jacobi elliptic functions integrals
        /// </summary>
        public static Expression JacobiEllipticIntegral(JacobiFunction function, Expression u, Expression k)
        {
            return new MultiArgFunctionExpression($"Jacobi{function.ToString().ToLowerInvariant()}", [u, k]);
        }

        /// <summary>
        /// Hypergeometric function: ₂F₁(a,b;c;x) = ∑_{n=0}^∞ (a)_n(b)_n/(c)_n * x^n/n!
        /// </summary>
        public static Expression Hypergeometric2F1(Expression a, Expression b, Expression c, Expression x)
        {
            return new MultiArgFunctionExpression("Hypergeometric2F1", [a, b, c, x]);
        }

        /// <summary>
        /// Confluent hypergeometric function: ₁F₁(a;c;x)
        /// </summary>
        public static Expression Hypergeometric1F1(Expression a, Expression c, Expression x)
        {
            return new MultiArgFunctionExpression("Hypergeometric1F1", [a, c, x]);
        }

        /// <summary>
        /// Airy function Ai(x) integral representation
        /// </summary>
        public static Expression AiryAi(Expression x)
        {
            return new FunctionExpression("AiryAi", x);
        }

        /// <summary>
        /// Airy function Bi(x) integral representation
        /// </summary>
        public static Expression AiryBi(Expression x)
        {
            return new FunctionExpression("AiryBi", x);
        }
    }
}
