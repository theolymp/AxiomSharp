#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.PatternMatching;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.Simplification;

/// <summary>
/// Represents a simplification rule that can transform expressions.
/// </summary>
public interface ISimplificationRule
{
    /// <summary>
    /// Gets the name of this rule for debugging and diagnostics.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the priority of this rule. Higher priority rules are applied first.
    /// </summary>
    int Priority { get; }

    /// <summary>
    /// Attempts to apply this rule to the given expression.
    /// </summary>
    /// <param name="expression">The expression to simplify</param>
    /// <param name="context">The simplification context</param>
    /// <returns>The simplified expression, or null if the rule doesn't apply</returns>
    Expression? TryApply(Expression expression, SimplificationContext context);
}

/// <summary>
/// Context for simplification operations.
/// </summary>
public sealed class SimplificationContext
{
    private readonly Dictionary<string, object> _properties = new();

    /// <summary>
    /// Gets or sets the maximum number of simplification steps to prevent infinite loops.
    /// </summary>
    public int MaxSteps { get; set; } = 1000;

    /// <summary>
    /// Gets the current step count.
    /// </summary>
    public int CurrentStep { get; internal set; }

    /// <summary>
    /// Gets or sets whether to apply recursive simplification.
    /// </summary>
    public bool RecursiveSimplification { get; set; } = true;

    /// <summary>
    /// Gets or sets whether to enable debug tracing.
    /// </summary>
    public bool EnableTracing { get; set; } = false;

    /// <summary>
    /// Gets the trace log if tracing is enabled.
    /// </summary>
    public List<string> TraceLog { get; } = new();

    /// <summary>
    /// Sets a context property.
    /// </summary>
    public void SetProperty<T>(string key, T value) where T : notnull
    {
        _properties[key] = value;
    }

    /// <summary>
    /// Gets a context property.
    /// </summary>
    public T? GetProperty<T>(string key) where T : class
    {
        return _properties.TryGetValue(key, out var value) ? value as T : null;
    }

    /// <summary>
    /// Gets a context property with a default value.
    /// </summary>
    public T GetProperty<T>(string key, T defaultValue) where T : notnull
    {
        return _properties.TryGetValue(key, out var value) && value is T typed ? typed : defaultValue;
    }

    /// <summary>
    /// Adds a trace entry if tracing is enabled.
    /// </summary>
    public void Trace(string message)
    {
        if (EnableTracing)
        {
            TraceLog.Add($"Step {CurrentStep}: {message}");
        }
    }
}

/// <summary>
/// Base class for pattern-based simplification rules.
/// </summary>
public abstract class PatternRule : ISimplificationRule
{
    /// <summary>
    /// Name of the rule, used in traces.
    /// </summary>
    public abstract string Name { get; }
    /// <summary>
    /// Rule priority; higher values are tried first. Default 0.
    /// </summary>
    public virtual int Priority => 0;

    /// <summary>
    /// The pattern an expression has to match for this rule to fire.
    /// </summary>
    protected abstract IPattern Pattern { get; }

    /// <summary>
    /// Matches the pattern and, on success, applies the transformation; returns <c>null</c> if the rule does not apply.
    /// </summary>
    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        var result = Pattern.Match(expression);
        if (!result.IsSuccess)
        {
            return null;
        }

        context.Trace($"Rule '{Name}' matched: {expression}");

        var simplified = ApplyTransformation(expression, result.Context, context);

        if (simplified != null && !ReferenceEquals(simplified, expression))
        {
            context.Trace($"Rule '{Name}' transformed: {expression} -> {simplified}");
        }

        return simplified;
    }

    /// <summary>
    /// Applies the transformation using the matched pattern bindings.
    /// </summary>
    /// <param name="expression">The original expression</param>
    /// <param name="bindings">The pattern match bindings</param>
    /// <param name="context">The simplification context</param>
    /// <returns>The transformed expression, or null if no transformation should be applied</returns>
    protected abstract Expression? ApplyTransformation(Expression expression, MatchContext bindings, SimplificationContext context);
}

/// <summary>
/// A simplification rule based on a pattern and replacement expression.
/// </summary>
public sealed class ReplacementRule : PatternRule
{
    private readonly IPattern _pattern;
    private readonly Func<MatchContext, Expression> _replacement;

    /// <inheritdoc/>
    public override string Name { get; }
    /// <inheritdoc/>
    public override int Priority { get; }
    /// <inheritdoc/>
    protected override IPattern Pattern => _pattern;

    /// <summary>
    /// Creates a rule that replaces matches of <paramref name="pattern"/> by <paramref name="replacement"/>(bindings).
    /// </summary>
    public ReplacementRule(string name, IPattern pattern, Func<MatchContext, Expression> replacement, int priority = 0)
    {
        Name = name;
        _pattern = pattern ?? throw new ArgumentNullException(nameof(pattern));
        _replacement = replacement ?? throw new ArgumentNullException(nameof(replacement));
        Priority = priority;
    }

    /// <inheritdoc/>
    protected override Expression? ApplyTransformation(Expression expression, MatchContext bindings, SimplificationContext context)
    {
        try
        {
            return _replacement(bindings);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not Solving.SearchLimitException)
        {
            context.Trace($"Rule '{Name}' failed: {ex.Message}");
            return null;
        }
    }
}

/// <summary>
/// A conditional simplification rule that applies only when a condition is met.
/// </summary>
public sealed class ConditionalRule : ISimplificationRule
{
    private readonly ISimplificationRule _innerRule;
    private readonly Func<Expression, SimplificationContext, bool> _condition;

    /// <summary>
    /// Name of the wrapped rule.
    /// </summary>
    public string Name => $"Conditional({_innerRule.Name})";
    /// <summary>
    /// Priority of the wrapped rule.
    /// </summary>
    public int Priority => _innerRule.Priority;

    /// <summary>
    /// Wraps <paramref name="innerRule"/> so that it only fires when <paramref name="condition"/> holds.
    /// </summary>
    public ConditionalRule(ISimplificationRule innerRule, Func<Expression, SimplificationContext, bool> condition)
    {
        _innerRule = innerRule ?? throw new ArgumentNullException(nameof(innerRule));
        _condition = condition ?? throw new ArgumentNullException(nameof(condition));
    }

    /// <summary>
    /// Matches the pattern and, on success, applies the transformation; returns <c>null</c> if the rule does not apply.
    /// </summary>
    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (!_condition(expression, context))
        {
            return null;
        }

        return _innerRule.TryApply(expression, context);
    }
}
