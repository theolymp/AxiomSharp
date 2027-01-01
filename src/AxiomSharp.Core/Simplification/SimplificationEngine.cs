#nullable enable

using AxiomSharp.Core.Expressions;
using BinaryExpression = AxiomSharp.Core.Expressions.BinaryExpression;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.Simplification;

/// <summary>
/// Main engine for applying simplification rules to expressions.
/// </summary>
public sealed class SimplificationEngine
{
    private readonly List<ISimplificationRule> _rules = new();

    /// <summary>
    /// Gets the currently registered rules, ordered by priority (highest first).
    /// </summary>
    public IReadOnlyList<ISimplificationRule> Rules => Ordered();

    // Priority-sorted snapshot, rebuilt only after the rule list changed (stable sort: equal priorities keep their order).
    private ISimplificationRule[]? _ordered;

    private ISimplificationRule[] Ordered()
        => _ordered ??= _rules.OrderByDescending(static r => r.Priority).ToArray();

    /// <summary>
    /// Creates a new simplification engine with default algebraic rules.
    /// </summary>
    public static SimplificationEngine CreateDefault()
    {
        var engine = new SimplificationEngine();
        foreach (var rule in AlgebraicRules.All)
        {
            engine.AddRule(rule);
        }
        return engine;
    }

    /// <summary>
    /// Creates a new simplification engine with only arithmetic rules.
    /// </summary>
    public static SimplificationEngine CreateArithmetic()
    {
        var engine = new SimplificationEngine();
        foreach (var rule in AlgebraicRules.ArithmeticRules)
        {
            engine.AddRule(rule);
        }
        return engine;
    }

    /// <summary>
    /// Adds a simplification rule to the engine.
    /// </summary>
    public void AddRule(ISimplificationRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        _rules.Add(rule);
        _ordered = null;
    }

    /// <summary>
    /// Removes all rules with the specified name.
    /// </summary>
    public void RemoveRule(string name)
    {
        _rules.RemoveAll(r => r.Name == name);
        _ordered = null;
    }

    /// <summary>
    /// Clears all rules from the engine.
    /// </summary>
    public void ClearRules()
    {
        _rules.Clear();
        _ordered = null;
    }

    /// <summary>
    /// Simplifies an expression using the registered rules.
    /// </summary>
    /// <param name="expression">The expression to simplify</param>
    /// <param name="context">Optional simplification context</param>
    /// <returns>The simplified expression</returns>
    public Expression Simplify(Expression expression, SimplificationContext? context = null)
    {
        context ??= new SimplificationContext();
        context.CurrentStep = 0;

        return Approximation.In(expression)
            ? Approximation.Through(expression, e => SimplifyRecursive(e, context))
            : SimplifyRecursive(expression, context);
    }

    private Expression SimplifyRecursive(Expression expression, SimplificationContext context)
    {
        if (context.CurrentStep >= context.MaxSteps)
        {
            context.Trace($"Maximum steps ({context.MaxSteps}) reached, stopping simplification");
            return expression;
        }

        // First, recursively simplify sub-expressions if enabled
        Expression current = expression;
        if (context.RecursiveSimplification)
        {
            current = SimplifySubExpressions(current, context);
        }

        // Apply rules in priority order until no more changes
        var orderedRules = Ordered();
        bool changed;
        do
        {
            changed = false;

            foreach (var rule in orderedRules)
            {
                if (context.CurrentStep >= context.MaxSteps)
                {
                    break;
                }

                var simplified = rule.TryApply(current, context);
                if (simplified != null && !ReferenceEquals(simplified, current))
                {
                    context.CurrentStep++;
                    current = simplified;
                    changed = true;

                    // Recursively simplify the result if it changed
                    if (context.RecursiveSimplification)
                    {
                        current = SimplifySubExpressions(current, context);
                    }

                    // Break to restart from highest priority rules
                    break;
                }
            }
        } while (changed && context.CurrentStep < context.MaxSteps);

        return current;
    }

    private Expression SimplifySubExpressions(Expression expression, SimplificationContext context)
    {
        return expression switch
        {
            AddExpression add => SimplifyBinary(add, static (l, r) => l + r, context),
            SubtractExpression sub => SimplifyBinary(sub, static (l, r) => l - r, context),
            MultiplyExpression mul => SimplifyBinary(mul, static (l, r) => l * r, context),
            DivideExpression div => SimplifyBinary(div, static (l, r) => l / r, context),
            PowerExpression pow => SimplifyBinary(pow, static (b, e) => Expression.Pow(b, e), context),
            NegateExpression neg => SimplifyUnary(neg, static operand => -operand, context),
            FunctionExpression func => SimplifyFunction(func, context),
            _ => expression
        };
    }

    private Expression SimplifyBinary<T>(T binaryExpr, Func<Expression, Expression, Expression> constructor, SimplificationContext context)
        where T : BinaryExpression
    {
        var leftSimplified = SimplifyRecursive(binaryExpr.Left, context);
        var rightSimplified = SimplifyRecursive(binaryExpr.Right, context);

        if (ReferenceEquals(leftSimplified, binaryExpr.Left) &&
            ReferenceEquals(rightSimplified, binaryExpr.Right))
        {
            return binaryExpr;
        }

        return constructor(leftSimplified, rightSimplified);
    }

    private Expression SimplifyUnary<T>(T unaryExpr, Func<Expression, Expression> constructor, SimplificationContext context)
        where T : Expression
    {
        var operand = unaryExpr switch
        {
            NegateExpression neg => neg.Operand,
            _ => throw new ArgumentException($"Unsupported unary expression type: {typeof(T)}")
        };

        var operandSimplified = SimplifyRecursive(operand, context);

        if (ReferenceEquals(operandSimplified, operand))
        {
            return unaryExpr;
        }

        return constructor(operandSimplified);
    }

    private Expression SimplifyFunction(FunctionExpression funcExpr, SimplificationContext context)
    {
        var argumentSimplified = SimplifyRecursive(funcExpr.Argument, context);

        if (ReferenceEquals(argumentSimplified, funcExpr.Argument))
        {
            return funcExpr;
        }

        return new FunctionExpression(funcExpr.FunctionName, argumentSimplified);
    }

    /// <summary>
    /// Simplifies an expression and returns detailed information about the process.
    /// </summary>
    public SimplificationResult SimplifyWithDetails(Expression expression, SimplificationContext? context = null)
    {
        context ??= new SimplificationContext { EnableTracing = true };
        context.EnableTracing = true;

        var originalExpression = expression;
        var simplifiedExpression = Simplify(expression, context);

        return new SimplificationResult(
            originalExpression,
            simplifiedExpression,
            context.CurrentStep,
            context.TraceLog.ToList()
        );
    }
}

/// <summary>
/// Result of a simplification operation with detailed information.
/// </summary>
/// <param name="OriginalExpression">The original expression before simplification</param>
/// <param name="SimplifiedExpression">The expression after simplification</param>
/// <param name="StepsApplied">The number of simplification steps applied</param>
/// <param name="TraceLog">Detailed log of the simplification process</param>
public sealed partial record SimplificationResult(
    Expression OriginalExpression,
    Expression SimplifiedExpression,
    int StepsApplied,
    IReadOnlyList<string> TraceLog)
{
    /// <summary>
    /// Gets whether the expression was actually simplified (changed).
    /// </summary>
    public bool WasSimplified => !ReferenceEquals(OriginalExpression, SimplifiedExpression);

    /// <summary>
    /// Gets a summary of the simplification process.
    /// </summary>
    public string GetSummary()
    {
        if (!WasSimplified)
        {
            return "No simplification applied";
        }

        return $"Simplified in {StepsApplied} steps: {OriginalExpression} -> {SimplifiedExpression}";
    }
}

/// <summary>
/// Extension methods for convenient simplification.
/// </summary>
public static class SimplificationExtensions
{
    private static readonly SimplificationEngine DefaultEngine = SimplificationEngine.CreateDefault();

    /// <summary>
    /// Simplifies this expression using the default simplification engine. A sum or difference whose normal form
    /// (<see cref="Expression.Simplify"/>) is zero, such as $m n - n m$, gives $0$.
    /// </summary>
    public static Expression SimplifyFully(this Expression expression)
    {
        var result = DefaultEngine.Simplify(expression);
        return result is AddExpression or SubtractExpression && result.Simplify() is ConstantExpression { Value.IsZero: true } zero
            ? zero
            : result;
    }

    /// <summary>
    /// Simplifies this expression with detailed tracing.
    /// </summary>
    public static SimplificationResult SimplifyWithTrace(this Expression expression)
    {
        return DefaultEngine.SimplifyWithDetails(expression);
    }

    /// <summary>
    /// Simplifies this expression using only arithmetic rules.
    /// </summary>
    public static Expression SimplifyArithmetic(this Expression expression)
    {
        var engine = SimplificationEngine.CreateArithmetic();
        return engine.Simplify(expression);
    }
}
