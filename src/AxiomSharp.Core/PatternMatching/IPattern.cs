#nullable enable

using AxiomSharp.Core.Expressions;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.PatternMatching;

/// <summary>
/// Represents a pattern that can match against expressions.
/// Patterns support variables that capture matched sub-expressions.
/// </summary>
public interface IPattern
{
    /// <summary>
    /// Attempts to match this pattern against the given expression.
    /// </summary>
    /// <param name="expression">The expression to match against</param>
    /// <param name="context">The matching context containing variable bindings</param>
    /// <returns>True if the pattern matches, false otherwise</returns>
    bool TryMatch(Expression expression, MatchContext context);
}

/// <summary>
/// Contains the result of a pattern matching operation.
/// </summary>
public sealed class MatchContext
{
    private readonly Dictionary<string, Expression> _bindings = new();

    /// <summary>
    /// Gets all variable bindings from the match.
    /// </summary>
    public IReadOnlyDictionary<string, Expression> Bindings => _bindings;

    /// <summary>
    /// Tries to bind a pattern variable to an expression.
    /// </summary>
    /// <param name="variableName">The pattern variable name</param>
    /// <param name="expression">The expression to bind</param>
    /// <returns>True if binding succeeded, false if conflicted with existing binding</returns>
    public bool TryBind(string variableName, Expression expression)
    {
        if (_bindings.TryGetValue(variableName, out var existing))
        {
            return existing.Equals(expression);
        }

        _bindings[variableName] = expression;
        return true;
    }

    /// <summary>
    /// Gets the binding for a pattern variable.
    /// </summary>
    /// <param name="variableName">The pattern variable name</param>
    /// <returns>The bound expression, or null if not bound</returns>
    public Expression? GetBinding(string variableName)
    {
        return _bindings.TryGetValue(variableName, out var binding) ? binding : null;
    }

    /// <summary>
    /// Creates a copy of this context.
    /// </summary>
    public MatchContext Clone()
    {
        var clone = new MatchContext();
        foreach (var (key, value) in _bindings)
        {
            clone._bindings[key] = value;
        }
        return clone;
    }

    /// <summary>
    /// Clears all bindings.
    /// </summary>
    public void Clear() => _bindings.Clear();
}

/// <summary>
/// Represents the result of a pattern matching operation.
/// </summary>
/// <param name="IsSuccess">Whether the match was successful</param>
/// <param name="Context">The match context with variable bindings</param>
public readonly record struct MatchResult(bool IsSuccess, MatchContext Context)
{
    /// <summary>
    /// Creates a successful match result.
    /// </summary>
    public static MatchResult Success(MatchContext context) => new(true, context);

    /// <summary>
    /// Creates a failed match result.
    /// </summary>
    public static MatchResult Failure() => new(false, new MatchContext());
}
