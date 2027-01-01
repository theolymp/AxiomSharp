#nullable enable

using System.Collections.Concurrent;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Optimization;

/// <summary>
/// Advanced optimization techniques for mathematical expressions including 
/// common subexpression elimination, constant propagation, and algebraic optimizations.
/// Enhanced with caching and domain-aware optimization strategies.
/// </summary>
public static class ExpressionOptimizer
{
    private static readonly ConcurrentDictionary<Expression, Expression> _optimizationCache = new();
    private static readonly ConcurrentDictionary<string, Expression> _patternCache = new();

    /// <summary>
    /// Performs comprehensive optimization of an expression tree with caching
    /// </summary>
    public static Expression OptimizeComprehensively(Expression expression)
    {
        return _optimizationCache.GetOrAdd(expression, expr =>
        {
            var optimized = expr;
            var previousHash = 0;
            var iterations = 0;
            const int maxIterations = 10;

            // Keep optimizing until no further changes occur or max iterations reached
            while (iterations < maxIterations)
            {
                optimized = OptimizePass(optimized);
                var currentHash = optimized.GetHashCode();

                if (currentHash == previousHash)
                {
                    break; // No further optimizations possible
                }

                previousHash = currentHash;
                iterations++;
            }

            return optimized;
        });
    }

    /// <summary>
    /// Fast optimization for evaluation contexts with minimal overhead
    /// </summary>
    public static Expression OptimizeForEvaluation(Expression expression)
    {
        return expression switch
        {
            ConstantExpression => expression, // Already optimal
            VariableExpression => expression, // Cannot optimize further

            // Binary operation optimizations
            AddExpression add => OptimizeAddition(add),
            SubtractExpression sub => OptimizeSubtraction(sub),
            MultiplyExpression mul => OptimizeMultiplication(mul),
            DivideExpression div => OptimizeDivision(div),
            PowerExpression pow => OptimizePower(pow),

            // Function optimizations
            FunctionExpression func => OptimizeFunction(func),
            NegateExpression neg => OptimizeNegate(neg),

            _ => expression.Simplify()
        };
    }

    /// <summary>
    /// Performs a single optimization pass with multiple techniques
    /// </summary>
    private static Expression OptimizePass(Expression expression)
    {
        // Step 1: Eliminate common subexpressions
        expression = EliminateCommonSubexpressions(expression);

        // Step 2: Perform constant propagation
        expression = PropagateConstants(expression);

        // Step 3: Apply algebraic simplifications
        expression = ApplyAlgebraicSimplifications(expression);

        // Step 4: Optimize powers and exponentials
        expression = OptimizePowersAndExponentials(expression);

        // Step 5: Factor common terms
        expression = FactorCommonTerms(expression);

        // Step 6: Apply domain-specific optimizations
        expression = ApplyDomainOptimizations(expression);

        return expression;
    }

    /// <summary>
    /// Optimizes addition operations with constant folding and associativity
    /// </summary>
    private static Expression OptimizeAddition(AddExpression add)
    {
        var left = OptimizeForEvaluation(add.Left);
        var right = OptimizeForEvaluation(add.Right);

        return (left, right) switch
        {
            // Constant folding: 2 + 3 = 5
            (ConstantExpression c1, ConstantExpression c2) => Expression.Constant(c1.Value + c2.Value),

            // Identity: x + 0 = x
            (var x, ConstantExpression c) when c.Value == Rational.Zero => x,
            (ConstantExpression c, var x) when c.Value == Rational.Zero => x,

            // Associativity: (x + a) + b = x + (a + b) where a, b are constants
            (AddExpression { Left: var x, Right: ConstantExpression c1 }, ConstantExpression c2) =>
                new AddExpression(x, Expression.Constant(c1.Value + c2.Value)),

            // Combine like terms: x + x = 2*x
            (var x, var y) when x.Equals(y) => new MultiplyExpression(Expression.Constant(new Rational(2)), x),

            _ => left == add.Left && right == add.Right ? add : new AddExpression(left, right)
        };
    }

    /// <summary>
    /// Optimizes subtraction operations
    /// </summary>
    private static Expression OptimizeSubtraction(SubtractExpression sub)
    {
        var left = OptimizeForEvaluation(sub.Left);
        var right = OptimizeForEvaluation(sub.Right);

        return (left, right) switch
        {
            // Constant folding: 5 - 2 = 3
            (ConstantExpression c1, ConstantExpression c2) => Expression.Constant(c1.Value - c2.Value),

            // Identity: x - 0 = x
            (var x, ConstantExpression c) when c.Value == Rational.Zero => x,

            // Self subtraction: x - x = 0
            (var x, var y) when x.Equals(y) => Expression.Constant(Rational.Zero),

            // Negation: 0 - x = -x
            (ConstantExpression c, var x) when c.Value == Rational.Zero => new NegateExpression(x),

            _ => left == sub.Left && right == sub.Right ? sub : new SubtractExpression(left, right)
        };
    }

    /// <summary>
    /// Optimizes multiplication operations with advanced patterns
    /// </summary>
    private static Expression OptimizeMultiplication(MultiplyExpression mul)
    {
        var left = OptimizeForEvaluation(mul.Left);
        var right = OptimizeForEvaluation(mul.Right);

        return (left, right) switch
        {
            // Constant folding: 2 * 3 = 6
            (ConstantExpression c1, ConstantExpression c2) => Expression.Constant(c1.Value * c2.Value),

            // Zero multiplication: x * 0 = 0
            (_, ConstantExpression c) when c.Value == Rational.Zero => Expression.Constant(Rational.Zero),
            (ConstantExpression c, _) when c.Value == Rational.Zero => Expression.Constant(Rational.Zero),

            // Identity: x * 1 = x
            (var x, ConstantExpression c) when c.Value == Rational.One => x,
            (ConstantExpression c, var x) when c.Value == Rational.One => x,

            // Power pattern: x * x = x^2
            (var x, var y) when x.Equals(y) => new PowerExpression(x, Expression.Constant(new Rational(2))),

            // Distribute constants: a * (b * x) = (a * b) * x
            (ConstantExpression c1, MultiplyExpression { Left: ConstantExpression c2, Right: var x }) =>
                new MultiplyExpression(Expression.Constant(c1.Value * c2.Value), x),

            _ => left == mul.Left && right == mul.Right ? mul : new MultiplyExpression(left, right)
        };
    }

    /// <summary>
    /// Optimizes division operations with safety checks
    /// </summary>
    private static Expression OptimizeDivision(DivideExpression div)
    {
        var left = OptimizeForEvaluation(div.Left);
        var right = OptimizeForEvaluation(div.Right);

        return (left, right) switch
        {
            // Division by zero check
            (_, ConstantExpression c) when c.Value == Rational.Zero =>
                throw new DivideByZeroException("Division by zero in expression optimization"),

            // Constant folding: 6 / 2 = 3
            (ConstantExpression c1, ConstantExpression c2) => Expression.Constant(c1.Value / c2.Value),

            // Identity: x / 1 = x
            (var x, ConstantExpression c) when c.Value == Rational.One => x,

            // Zero dividend: 0 / x = 0
            (ConstantExpression c, _) when c.Value == Rational.Zero => Expression.Constant(Rational.Zero),

            // Self division: x / x = 1
            (var x, var y) when x.Equals(y) => Expression.Constant(Rational.One),

            _ => left == div.Left && right == div.Right ? div : new DivideExpression(left, right)
        };
    }

    /// <summary>
    /// Optimizes power operations with special cases
    /// </summary>
    private static Expression OptimizePower(PowerExpression pow)
    {
        var baseExpr = OptimizeForEvaluation(pow.Base);
        var exponent = OptimizeForEvaluation(pow.Exponent);

        return (baseExpr, exponent) switch
        {
            // Constant folding: 2^3 = 8
            (ConstantExpression c1, ConstantExpression c2) when c2.Value.Denominator.IsOne =>
                Expression.Constant(RationalPower(c1.Value, (int)c2.Value.Numerator)),

            // x^0 = 1
            (_, ConstantExpression c) when c.Value == Rational.Zero => Expression.Constant(Rational.One),

            // x^1 = x
            (var x, ConstantExpression c) when c.Value == Rational.One => x,

            // 0^x = 0 for x > 0 only: 0^0 = 1, and a negative exponent divides by zero
            (ConstantExpression c, ConstantExpression e) when c.Value == Rational.Zero && e.Value.IsPositive =>
                Expression.Constant(Rational.Zero),

            // 1^x = 1
            (ConstantExpression c, _) when c.Value == Rational.One => Expression.Constant(Rational.One),

            // (x^a)^n = x^(a*n) for an integer n and a root of odd degree; (x^2)^(1/2) is |x|, not x
            (PowerExpression { Base: var x, Exponent: ConstantExpression a }, ConstantExpression b)
                when b.Value.IsInteger && !a.Value.Denominator.IsEven =>
                OptimizePower(new PowerExpression(x, Expression.Constant(a.Value * b.Value))),

            _ => baseExpr == pow.Base && exponent == pow.Exponent ? pow : new PowerExpression(baseExpr, exponent)
        };
    }

    /// <summary>
    /// Optimizes function expressions with domain-specific rules
    /// </summary>
    private static Expression OptimizeFunction(FunctionExpression func)
    {
        var optimizedArg = OptimizeForEvaluation(func.Argument);

        return (func.FunctionName, optimizedArg) switch
        {
            // log(1) = 0
            ("log" or "ln", ConstantExpression c) when c.Value == Rational.One => Expression.Constant(Rational.Zero),

            // exp(0) = 1
            ("exp", ConstantExpression c) when c.Value == Rational.Zero => Expression.Constant(Rational.One),

            // sin(0) = 0
            ("sin", ConstantExpression c) when c.Value == Rational.Zero => Expression.Constant(Rational.Zero),

            // cos(0) = 1
            ("cos", ConstantExpression c) when c.Value == Rational.Zero => Expression.Constant(Rational.One),

            // sqrt(0) = 0
            ("sqrt", ConstantExpression c) when c.Value == Rational.Zero => Expression.Constant(Rational.Zero),

            // sqrt(1) = 1
            ("sqrt", ConstantExpression c) when c.Value == Rational.One => Expression.Constant(Rational.One),

            // Function composition optimizations
            ("exp", FunctionExpression { FunctionName: "log" or KnownFunctions.Ln, Argument: var x }) when IsPositive(x) => x, // exp(log(x)) = x
            ("log" or "ln", FunctionExpression { FunctionName: KnownFunctions.Exp, Argument: var x }) => x, // log(exp(x)) = x

            _ => optimizedArg == func.Argument || func.GetType() != typeof(FunctionExpression) ? func : new FunctionExpression(func.FunctionName, optimizedArg)
        };
    }

    /// <summary>
    /// Optimizes negation expressions
    /// </summary>
    private static Expression OptimizeNegate(NegateExpression neg)
    {
        var operand = OptimizeForEvaluation(neg.Operand);

        return operand switch
        {
            // -(-x) = x
            NegateExpression { Operand: var x } => x,

            // -(constant) = -constant
            ConstantExpression c => Expression.Constant(-c.Value),

            // -(a - b) = b - a
            SubtractExpression { Left: var a, Right: var b } => new SubtractExpression(b, a),

            _ => operand == neg.Operand ? neg : new NegateExpression(operand)
        };
    }

    /// <summary>
    /// Eliminates common subexpressions by identifying repeated patterns
    /// </summary>
    public static Expression EliminateCommonSubexpressions(Expression expression)
    {
        var subexpressionCount = new Dictionary<Expression, int>();
        var subexpressionMap = new Dictionary<Expression, Expression>();

        // First pass: Count occurrences of each subexpression
        CountSubexpressions(expression, subexpressionCount);

        // Second pass: Replace common subexpressions with optimized versions
        var result = expression;
        foreach (var (subexpr, count) in subexpressionCount.Where(kvp => kvp.Value > 1))
        {
            if (IsWorthOptimizing(subexpr))
            {
                var optimized = OptimizeForEvaluation(subexpr);
                result = ReplaceSubexpression(result, subexpr, optimized);
            }
        }

        return result;
    }

    /// <summary>
    /// Propagates constant values through the expression tree
    /// </summary>
    public static Expression PropagateConstants(Expression expression)
    {
        return expression switch
        {
            AddExpression add => PropagateConstantsInBinary(add, (l, r) => l + r),
            SubtractExpression sub => PropagateConstantsInBinary(sub, (l, r) => l - r),
            MultiplyExpression mul => PropagateConstantsInBinary(mul, (l, r) => l * r),
            DivideExpression div => PropagateConstantsInBinary(div, (l, r) => l / r),
            PowerExpression pow => PropagateConstantsInPower(pow),
            NegateExpression neg => PropagateConstantsInNegate(neg),
            FunctionExpression func => PropagateConstantsInFunction(func),
            _ => expression
        };
    }

    /// <summary>
    /// Applies algebraic simplification rules
    /// </summary>
    private static Expression ApplyAlgebraicSimplifications(Expression expression)
    {
        return expression switch
        {
            // Distributive law: a(b + c) = ab + ac
            MultiplyExpression { Left: var a, Right: AddExpression { Left: var b, Right: var c } } =>
                new AddExpression(new MultiplyExpression(a, b), new MultiplyExpression(a, c)),

            // Factoring: ab + ac = a(b + c)
            AddExpression { Left: MultiplyExpression mul1, Right: MultiplyExpression mul2 }
                when HasCommonFactor(mul1, mul2, out var commonFactor, out var remaining1, out var remaining2) =>
                new MultiplyExpression(commonFactor, new AddExpression(remaining1, remaining2)),

            _ => expression
        };
    }

    /// <summary>
    /// Optimizes powers and exponential expressions with advanced rules
    /// </summary>
    public static Expression OptimizePowersAndExponentials(Expression expression)
    {
        return expression switch
        {
            PowerExpression power => OptimizePowerExpression(power),
            FunctionExpression { FunctionName: KnownFunctions.Exp } exp => OptimizeExponentialFunction(exp),
            FunctionExpression { FunctionName: "log" or KnownFunctions.Ln } log => OptimizeLogarithmFunction(log),
            BinaryExpression binary => OptimizeBinaryExpression(binary),
            NegateExpression negate => new NegateExpression(OptimizePowersAndExponentials(negate.Operand)),
            FunctionExpression func when func.GetType() != typeof(FunctionExpression) => func,
            FunctionExpression func => new FunctionExpression(func.FunctionName, OptimizePowersAndExponentials(func.Argument)),
            _ => expression
        };
    }

    /// <summary>
    /// Factors common terms from expressions
    /// </summary>
    public static Expression FactorCommonTerms(Expression expression)
    {
        if (Approximation.In(expression))
        {
            return Approximation.Through(expression, FactorCommonTerms);
        }

        return expression switch
        {
            AddExpression add => FactorFromAddition(add),
            MultiplyExpression mul => FactorFromMultiplication(mul),
            _ => expression
        };
    }

    /// <summary>
    /// Applies domain-specific optimizations based on mathematical properties
    /// </summary>
    private static Expression ApplyDomainOptimizations(Expression expression)
    {
        return expression switch
        {
            // Trigonometric identities: sin²(x) + cos²(x) = 1
            AddExpression
            {
                Left: PowerExpression { Base: FunctionExpression { FunctionName: KnownFunctions.Sin, Argument: var x1 }, Exponent: ConstantExpression c1 },
                Right: PowerExpression { Base: FunctionExpression { FunctionName: KnownFunctions.Cos, Argument: var x2 }, Exponent: ConstantExpression c2 }
            } when x1.Equals(x2) && c1.Value == new Rational(2) && c2.Value == new Rational(2) =>
                Expression.Constant(Rational.One),

            // Logarithm properties: log(a) + log(b) = log(ab)
            AddExpression
            {
                Left: FunctionExpression { FunctionName: "log" or KnownFunctions.Ln, Argument: var a },
                Right: FunctionExpression { FunctionName: "log" or KnownFunctions.Ln, Argument: var b }
            } when IsPositive(a) && IsPositive(b) => new FunctionExpression(KnownFunctions.Ln, new MultiplyExpression(a, b)),

            _ => expression
        };
    }

    // Helper methods

    private static void CountSubexpressions(Expression expression, Dictionary<Expression, int> counts)
    {
        if (counts.ContainsKey(expression))
        {
            counts[expression]++;
        }
        else
        {
            counts[expression] = 1;
        }

        switch (expression)
        {
            case BinaryExpression binary:
                CountSubexpressions(binary.Left, counts);
                CountSubexpressions(binary.Right, counts);
                break;
            case NegateExpression negate:
                CountSubexpressions(negate.Operand, counts);
                break;
            case FunctionExpression function:
                CountSubexpressions(function.Argument, counts);
                break;
        }
    }

    // Positive for every value of the variables, as far as the form shows it.
    private static bool IsPositive(Expression expression)
        => expression is ConstantExpression { Value.IsPositive: true } or FunctionExpression { FunctionName: KnownFunctions.Exp };

    private static bool IsWorthOptimizing(Expression expression)
    {
        return expression switch
        {
            ConstantExpression => false,
            VariableExpression => false,
            FunctionExpression => true,
            PowerExpression => true,
            BinaryExpression => GetComplexity(expression) > 3,
            _ => false
        };
    }

    private static int GetComplexity(Expression expression)
    {
        return expression switch
        {
            ConstantExpression or VariableExpression => 1,
            NegateExpression neg => 1 + GetComplexity(neg.Operand),
            PowerExpression pow => 3 + GetComplexity(pow.Base) + GetComplexity(pow.Exponent),
            BinaryExpression binary => 1 + GetComplexity(binary.Left) + GetComplexity(binary.Right),
            FunctionExpression func => 2 + GetComplexity(func.Argument),
            _ => 1
        };
    }

    private static Expression ReplaceSubexpression(Expression expression, Expression target, Expression replacement)
    {
        if (expression.Equals(target))
        {
            return replacement;
        }

        return expression switch
        {
            AddExpression add => new AddExpression(
                ReplaceSubexpression(add.Left, target, replacement),
                ReplaceSubexpression(add.Right, target, replacement)),
            SubtractExpression sub => new SubtractExpression(
                ReplaceSubexpression(sub.Left, target, replacement),
                ReplaceSubexpression(sub.Right, target, replacement)),
            MultiplyExpression mul => new MultiplyExpression(
                ReplaceSubexpression(mul.Left, target, replacement),
                ReplaceSubexpression(mul.Right, target, replacement)),
            DivideExpression div => new DivideExpression(
                ReplaceSubexpression(div.Left, target, replacement),
                ReplaceSubexpression(div.Right, target, replacement)),
            PowerExpression pow => new PowerExpression(
                ReplaceSubexpression(pow.Base, target, replacement),
                ReplaceSubexpression(pow.Exponent, target, replacement)),
            NegateExpression neg => new NegateExpression(
                ReplaceSubexpression(neg.Operand, target, replacement)),
            FunctionExpression func => new FunctionExpression(
                func.FunctionName,
                ReplaceSubexpression(func.Argument, target, replacement)),
            _ => expression
        };
    }

    private static Expression PropagateConstantsInBinary<T>(T binary, Func<Expression, Expression, Expression> constructor)
        where T : BinaryExpression
    {
        var left = PropagateConstants(binary.Left);
        var right = PropagateConstants(binary.Right);

        if (left is ConstantExpression && right is ConstantExpression)
        {
            try
            {
                return OptimizeForEvaluation(constructor(left, right));
            }
            catch
            {
                return constructor(left, right);
            }
        }

        return constructor(left, right);
    }

    private static Expression PropagateConstantsInPower(PowerExpression power)
    {
        var baseOpt = PropagateConstants(power.Base);
        var expOpt = PropagateConstants(power.Exponent);

        if (baseOpt is ConstantExpression && expOpt is ConstantExpression)
        {
            try
            {
                return OptimizePower(new PowerExpression(baseOpt, expOpt));
            }
            catch
            {
                return new PowerExpression(baseOpt, expOpt);
            }
        }

        return new PowerExpression(baseOpt, expOpt);
    }

    private static Expression PropagateConstantsInNegate(NegateExpression negate)
    {
        var operand = PropagateConstants(negate.Operand);

        if (operand is ConstantExpression constant)
        {
            return Expression.Constant(-constant.Value);
        }

        return new NegateExpression(operand);
    }

    private static Expression PropagateConstantsInFunction(FunctionExpression function)
    {
        if (function.GetType() != typeof(FunctionExpression))
        {
            return function;
        }

        var argument = PropagateConstants(function.Argument);

        if (argument is ConstantExpression)
        {
            try
            {
                return OptimizeFunction(new FunctionExpression(function.FunctionName, argument));
            }
            catch
            {
                return new FunctionExpression(function.FunctionName, argument);
            }
        }

        return new FunctionExpression(function.FunctionName, argument);
    }

    private static Expression OptimizePowerExpression(PowerExpression power)
    {
        var baseOpt = OptimizePowersAndExponentials(power.Base);
        var expOpt = OptimizePowersAndExponentials(power.Exponent);

        return OptimizePower(new PowerExpression(baseOpt, expOpt));
    }

    private static Expression OptimizeExponentialFunction(FunctionExpression exp)
    {
        var argument = OptimizePowersAndExponentials(exp.Argument);

        // exp(ln(x)) = x where ln(x) is real; for other x the left side is undefined and x is not
        if (argument is FunctionExpression { FunctionName: "log" or KnownFunctions.Ln } log && IsPositive(log.Argument))
        {
            return log.Argument;
        }

        return OptimizeFunction(new FunctionExpression(KnownFunctions.Exp, argument));
    }

    private static Expression OptimizeLogarithmFunction(FunctionExpression log)
    {
        var argument = OptimizePowersAndExponentials(log.Argument);

        // log(exp(x)) = x
        if (argument is FunctionExpression { FunctionName: KnownFunctions.Exp } exp)
        {
            return exp.Argument;
        }

        return OptimizeFunction(new FunctionExpression(KnownFunctions.Ln, argument));
    }

    private static Expression OptimizeBinaryExpression(BinaryExpression binary)
    {
        var left = OptimizePowersAndExponentials(binary.Left);
        var right = OptimizePowersAndExponentials(binary.Right);

        return binary switch
        {
            AddExpression => OptimizeAddition(new AddExpression(left, right)),
            SubtractExpression => OptimizeSubtraction(new SubtractExpression(left, right)),
            MultiplyExpression => OptimizeMultiplication(new MultiplyExpression(left, right)),
            DivideExpression => OptimizeDivision(new DivideExpression(left, right)),
            PowerExpression => OptimizePower(new PowerExpression(left, right)),
            _ => binary
        };
    }

    private static Expression FactorFromAddition(AddExpression addition)
    {
        // Factor common multiplicative terms: ax + bx = (a + b)x
        if (addition.Left is MultiplyExpression leftMul && addition.Right is MultiplyExpression rightMul)
        {
            if (leftMul.Right.Equals(rightMul.Right))
            {
                var commonFactor = leftMul.Right;
                var factorSum = new AddExpression(leftMul.Left, rightMul.Left);
                return OptimizeForEvaluation(new MultiplyExpression(factorSum, commonFactor));
            }
            if (leftMul.Left.Equals(rightMul.Left))
            {
                var commonFactor = leftMul.Left;
                var factorSum = new AddExpression(leftMul.Right, rightMul.Right);
                return OptimizeForEvaluation(new MultiplyExpression(commonFactor, factorSum));
            }
        }

        return addition;
    }

    private static Expression FactorFromMultiplication(MultiplyExpression multiplication)
    {
        // More complex factoring would be implemented here
        return multiplication;
    }

    private static bool HasCommonFactor(MultiplyExpression mul1, MultiplyExpression mul2,
        out Expression commonFactor, out Expression remaining1, out Expression remaining2)
    {
        if (mul1.Left.Equals(mul2.Left))
        {
            commonFactor = mul1.Left;
            remaining1 = mul1.Right;
            remaining2 = mul2.Right;
            return true;
        }

        if (mul1.Right.Equals(mul2.Right))
        {
            commonFactor = mul1.Right;
            remaining1 = mul1.Left;
            remaining2 = mul2.Left;
            return true;
        }

        commonFactor = Expression.Constant(Rational.Zero);
        remaining1 = Expression.Constant(Rational.Zero);
        remaining2 = Expression.Constant(Rational.Zero);
        return false;
    }

    private static Rational RationalPower(Rational baseValue, int exponent)
    {
        if (exponent == 0)
        {
            return Rational.One;
        }

        if (exponent == 1)
        {
            return baseValue;
        }

        if (exponent < 0)
        {
            return new Rational(1) / RationalPower(baseValue, -exponent);
        }

        var result = Rational.One;
        var currentBase = baseValue;
        var currentExponent = exponent;

        while (currentExponent > 0)
        {
            if ((currentExponent & 1) == 1)
            {
                result *= currentBase;
            }

            currentBase *= currentBase;
            currentExponent >>= 1;
        }

        return result;
    }

    /// <summary>
    /// Gets optimization statistics for monitoring performance improvements
    /// </summary>
    public static (int OriginalComplexity, int OptimizedComplexity, double ReductionRatio) AnalyzeOptimization(Expression original, Expression optimized)
    {
        var originalComplexity = GetComplexity(original);
        var optimizedComplexity = GetComplexity(optimized);
        var reductionRatio = originalComplexity > 0 ? (double)(originalComplexity - optimizedComplexity) / originalComplexity : 0;

        return (originalComplexity, optimizedComplexity, reductionRatio);
    }

    /// <summary>
    /// Clears optimization caches - useful for memory management
    /// </summary>
    public static void ClearCache()
    {
        _optimizationCache.Clear();
        _patternCache.Clear();
    }
}

/// <summary>
/// Performance monitoring for expression optimization
/// </summary>
public static class OptimizationMetrics
{
    private static readonly ConcurrentDictionary<string, long> _operationCounts = new();
    private static readonly ConcurrentDictionary<string, long> _optimizationTimes = new();

    /// <summary>
    /// Records one optimisation run of the given kind and its duration in milliseconds.
    /// </summary>
    public static void RecordOptimization(string operationType, long durationMs)
    {
        _operationCounts.AddOrUpdate(operationType, 1, (key, value) => value + 1);
        _optimizationTimes.AddOrUpdate(operationType, durationMs, (key, value) => value + durationMs);
    }

    /// <summary>
    /// Returns the number of runs and the average duration in milliseconds recorded for an operation type.
    /// </summary>
    public static (long Count, double AverageTimeMs) GetStatistics(string operationType)
    {
        var count = _operationCounts.GetValueOrDefault(operationType, 0);
        var totalTime = _optimizationTimes.GetValueOrDefault(operationType, 0);
        var averageTime = count > 0 ? (double)totalTime / count : 0;

        return (count, averageTime);
    }

    /// <summary>
    /// Clears all recorded optimisation statistics.
    /// </summary>
    public static void ResetStatistics()
    {
        _operationCounts.Clear();
        _optimizationTimes.Clear();
    }
}
