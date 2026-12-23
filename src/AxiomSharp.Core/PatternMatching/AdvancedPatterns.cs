#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using ConstantExpression = AxiomSharp.Core.Expressions.ConstantExpression;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.PatternMatching;

/// <summary>
/// Pattern that matches any of multiple alternative patterns.
/// </summary>
public sealed class OrPattern : IPattern
{
    /// <summary>
    /// The alternatives, tried in order; the first one that matches wins.
    /// </summary>
    public IReadOnlyList<IPattern> Alternatives { get; }

    /// <summary>
    /// Creates a pattern that matches if any of the given alternatives matches.
    /// </summary>
    public OrPattern(params IPattern[] alternatives)
    {
        if (alternatives.Length == 0)
        {
            throw new ArgumentException("At least one alternative pattern is required", nameof(alternatives));
        }

        Alternatives = alternatives.ToList();
    }

    /// <summary>
    /// Creates a pattern that matches if any of the given alternatives matches.
    /// </summary>
    public OrPattern(IEnumerable<IPattern> alternatives)
    {
        var alternativesList = alternatives.ToList();
        if (alternativesList.Count == 0)
        {
            throw new ArgumentException("At least one alternative pattern is required", nameof(alternatives));
        }

        Alternatives = alternativesList;
    }

    /// <summary>
    /// Tries to match <paramref name="expression"/>, recording variable bindings in <paramref name="context"/>.
    /// </summary>
    public bool TryMatch(Expression expression, MatchContext context)
    {
        foreach (var alternative in Alternatives)
        {
            var alternativeContext = context.Clone();
            if (alternative.TryMatch(expression, alternativeContext))
            {
                // Copy successful bindings back to main context
                foreach (var (key, value) in alternativeContext.Bindings)
                {
                    if (!context.TryBind(key, value))
                    {
                        return false;
                    }
                }
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public override string ToString() => $"({string.Join(" | ", Alternatives)})";
}

/// <summary>
/// Pattern that matches expressions satisfying a predicate.
/// </summary>
public sealed class PredicatePattern : IPattern
{
    /// <summary>
    /// The predicate an expression has to satisfy.
    /// </summary>
    public Func<Expression, bool> Predicate { get; }
    /// <summary>
    /// Optional human-readable description used in diagnostics.
    /// </summary>
    public string? Description { get; }

    /// <summary>
    /// Creates a pattern that matches every expression satisfying <paramref name="predicate"/>.
    /// </summary>
    public PredicatePattern(Func<Expression, bool> predicate, string? description = null)
    {
        Predicate = predicate ?? throw new ArgumentNullException(nameof(predicate));
        Description = description;
    }

    /// <summary>
    /// Tries to match <paramref name="expression"/>, recording variable bindings in <paramref name="context"/>.
    /// </summary>
    public bool TryMatch(Expression expression, MatchContext context)
    {
        return Predicate(expression);
    }

    /// <inheritdoc/>
    public override string ToString() => Description ?? "?";
}

/// <summary>
/// Pattern that matches expressions and captures them with an additional condition.
/// </summary>
public sealed class ConditionalPattern : IPattern
{
    /// <summary>
    /// The wrapped pattern that has to match first.
    /// </summary>
    public IPattern InnerPattern { get; }
    /// <summary>
    /// Condition evaluated on the bindings after the inner pattern matched.
    /// </summary>
    public Func<MatchContext, bool> Condition { get; }
    /// <summary>
    /// Optional human-readable description used in diagnostics.
    /// </summary>
    public string? Description { get; }

    /// <summary>
    /// Creates a pattern that matches <paramref name="innerPattern"/> and then requires <paramref name="condition"/> on the bindings.
    /// </summary>
    public ConditionalPattern(IPattern innerPattern, Func<MatchContext, bool> condition, string? description = null)
    {
        InnerPattern = innerPattern ?? throw new ArgumentNullException(nameof(innerPattern));
        Condition = condition ?? throw new ArgumentNullException(nameof(condition));
        Description = description;
    }

    /// <summary>
    /// Tries to match <paramref name="expression"/>, recording variable bindings in <paramref name="context"/>.
    /// </summary>
    public bool TryMatch(Expression expression, MatchContext context)
    {
        var tempContext = context.Clone();
        if (!InnerPattern.TryMatch(expression, tempContext))
        {
            return false;
        }

        if (!Condition(tempContext))
        {
            return false;
        }

        // Copy successful bindings back to main context
        foreach (var (key, value) in tempContext.Bindings)
        {
            if (!context.TryBind(key, value))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override string ToString() => Description ?? $"{InnerPattern} where ?";
}

/// <summary>
/// Pattern that matches commutative operations (a op b) or (b op a).
/// </summary>
public sealed class CommutativePattern : IPattern
{
    /// <summary>
    /// The pattern for the left operand.
    /// </summary>
    public IPattern Left { get; }
    /// <summary>
    /// The pattern for the right operand.
    /// </summary>
    public IPattern Right { get; }
    /// <summary>
    /// Constructs the pattern for the operation with swapped operands.
    /// </summary>
    public Func<IPattern, IPattern, IPattern> OperationConstructor { get; }
    /// <summary>
    /// Symbol of the commutative operation, used in diagnostics.
    /// </summary>
    public string OperationSymbol { get; }

    /// <summary>
    /// Creates a pattern for a commutative binary operation: it matches the operands in either order.
    /// </summary>
    public CommutativePattern(IPattern left, IPattern right,
        Func<IPattern, IPattern, IPattern> operationConstructor, string operationSymbol)
    {
        Left = left ?? throw new ArgumentNullException(nameof(left));
        Right = right ?? throw new ArgumentNullException(nameof(right));
        OperationConstructor = operationConstructor ?? throw new ArgumentNullException(nameof(operationConstructor));
        OperationSymbol = operationSymbol ?? throw new ArgumentNullException(nameof(operationSymbol));
    }

    /// <summary>
    /// Tries to match <paramref name="expression"/>, recording variable bindings in <paramref name="context"/>.
    /// </summary>
    public bool TryMatch(Expression expression, MatchContext context)
    {
        // Try normal order: left op right
        var normalPattern = OperationConstructor(Left, Right);
        var normalContext = context.Clone();
        if (normalPattern.TryMatch(expression, normalContext))
        {
            // Copy successful bindings back to main context
            foreach (var (key, value) in normalContext.Bindings)
            {
                if (!context.TryBind(key, value))
                {
                    return false;
                }
            }
            return true;
        }

        // Try commuted order: right op left
        var commutedPattern = OperationConstructor(Right, Left);
        var commutedContext = context.Clone();
        if (commutedPattern.TryMatch(expression, commutedContext))
        {
            // Copy successful bindings back to main context
            foreach (var (key, value) in commutedContext.Bindings)
            {
                if (!context.TryBind(key, value))
                {
                    return false;
                }
            }
            return true;
        }

        return false;
    }

    /// <inheritdoc/>
    public override string ToString() => $"Commutative({Left} {OperationSymbol} {Right})";
}

/// <summary>
/// Pattern that matches repeated applications of an associative operation.
/// </summary>
public sealed class RepeatedPattern : IPattern
{
    /// <summary>
    /// The pattern each repeated element has to match.
    /// </summary>
    public IPattern ElementPattern { get; }
    /// <summary>
    /// Minimum number of repetitions.
    /// </summary>
    public int MinCount { get; }
    /// <summary>
    /// Maximum number of repetitions, or <c>null</c> for no limit.
    /// </summary>
    public int? MaxCount { get; }
    /// <summary>
    /// Name under which the match is bound in the <see cref="MatchContext"/>.
    /// </summary>
    public string VariableName { get; }

    /// <summary>
    /// Creates a pattern that matches between <paramref name="minCount"/> and <paramref name="maxCount"/> repetitions of <paramref name="elementPattern"/>.
    /// </summary>
    public RepeatedPattern(IPattern elementPattern, int minCount = 0, int? maxCount = null, string variableName = "items")
    {
        if (minCount < 0)
        {
            throw new ArgumentException("Minimum count cannot be negative", nameof(minCount));
        }

        if (maxCount.HasValue && maxCount < minCount)
        {
            throw new ArgumentException("Maximum count cannot be less than minimum count", nameof(maxCount));
        }

        ElementPattern = elementPattern ?? throw new ArgumentNullException(nameof(elementPattern));
        MinCount = minCount;
        MaxCount = maxCount;
        VariableName = variableName;
    }

    /// <summary>
    /// Tries to match <paramref name="expression"/>, recording variable bindings in <paramref name="context"/>.
    /// </summary>
    public bool TryMatch(Expression expression, MatchContext context)
    {
        // This is a simplified implementation - a full implementation would handle
        // flattening of associative operations like (a + b) + c -> [a, b, c]

        // For now, just try to match the element pattern directly
        if (MinCount <= 1 && (MaxCount == null || MaxCount >= 1))
        {
            var elementContext = context.Clone();
            if (ElementPattern.TryMatch(expression, elementContext))
            {
                // Create a list with the single matched element
                var items = new List<Expression> { expression };

                // Bind the collection
                if (!context.TryBind(VariableName, new CollectionExpression(items)))
                {
                    return false;
                }

                // Copy element bindings
                foreach (var (key, value) in elementContext.Bindings)
                {
                    if (!context.TryBind(key, value))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        return MinCount == 0; // Empty match if minimum is 0
    }

    /// <inheritdoc/>
    public override string ToString() => $"{ElementPattern}[{MinCount}..{MaxCount?.ToString() ?? "*"}]";
}

/// <summary>
/// Temporary expression type to represent collections in pattern matching.
/// </summary>
internal sealed record CollectionExpression(IReadOnlyList<Expression> Items) : Expression
{
    /// <inheritdoc/>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables)
        => throw new NotSupportedException("Collection expressions cannot be evaluated");

    /// <inheritdoc/>
    public override System.Collections.Immutable.ImmutableHashSet<string> GetVariables()
        => Items.SelectMany(i => i.GetVariables()).ToImmutableHashSet();

    /// <inheritdoc/>
    protected override Expression SimplifyInternal()
        => new CollectionExpression(Items.Select(i => i.Simplify()).ToList());

    /// <inheritdoc/>
    public override Expression Simplify() => this;

    /// <inheritdoc/>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
        => throw new NotSupportedException("Collection expressions do not support visitors");

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider)
        => $"[{string.Join(", ", Items)}]";
}

/// <summary>
/// Helper methods for creating advanced patterns.
/// </summary>
public static class AdvancedPattern
{
    /// <summary>
    /// Creates an OR pattern that matches any of the given alternatives.
    /// </summary>
    public static OrPattern Or(params IPattern[] alternatives) => new(alternatives);

    /// <summary>
    /// Creates a pattern that matches expressions satisfying a predicate.
    /// </summary>
    public static PredicatePattern Where(Func<Expression, bool> predicate, string? description = null)
        => new(predicate, description);

    /// <summary>
    /// Creates a conditional pattern with an additional constraint.
    /// </summary>
    public static ConditionalPattern If(IPattern pattern, Func<MatchContext, bool> condition, string? description = null)
        => new(pattern, condition, description);

    /// <summary>
    /// Creates a commutative addition pattern.
    /// </summary>
    public static CommutativePattern CommutativeAdd(IPattern left, IPattern right)
        => new(left, right, (l, r) => new AddPattern(l, r), "+");

    /// <summary>
    /// Creates a commutative multiplication pattern.
    /// </summary>
    public static CommutativePattern CommutativeMultiply(IPattern left, IPattern right)
        => new(left, right, (l, r) => new MultiplyPattern(l, r), "*");

    /// <summary>
    /// Creates a pattern that matches constants within a range.
    /// </summary>
    public static PredicatePattern ConstantInRange(Rational min, Rational max)
        => new(expr => expr is ConstantExpression c && c.Value >= min && c.Value <= max,
               $"Const[{min}..{max}]");

    /// <summary>
    /// Creates a pattern that matches positive constants.
    /// </summary>
    public static PredicatePattern PositiveConstant
        => new(expr => expr is ConstantExpression c && c.Value.IsPositive, "Positive");

    /// <summary>
    /// Creates a pattern that matches negative constants.
    /// </summary>
    public static PredicatePattern NegativeConstant
        => new(expr => expr is ConstantExpression c && c.Value.IsNegative, "Negative");

    /// <summary>
    /// Creates a pattern that matches integer constants.
    /// </summary>
    public static PredicatePattern IntegerConstant
        => new(expr => expr is ConstantExpression c && c.Value.IsInteger, "Integer");
}
