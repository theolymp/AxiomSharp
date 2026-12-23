#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AddExpression = AxiomSharp.Core.Expressions.AddExpression;
using ConstantExpression = AxiomSharp.Core.Expressions.ConstantExpression;
using DivideExpression = AxiomSharp.Core.Expressions.DivideExpression;
using Expression = AxiomSharp.Core.Expressions.Expression;
using FunctionExpression = AxiomSharp.Core.Expressions.FunctionExpression;
using MultiplyExpression = AxiomSharp.Core.Expressions.MultiplyExpression;
using NegateExpression = AxiomSharp.Core.Expressions.NegateExpression;
using PowerExpression = AxiomSharp.Core.Expressions.PowerExpression;
using SubtractExpression = AxiomSharp.Core.Expressions.SubtractExpression;
using VariableExpression = AxiomSharp.Core.Expressions.VariableExpression;

namespace AxiomSharp.Core.PatternMatching;

/// <summary>
/// Pattern that matches any expression and binds it to a variable.
/// </summary>
public sealed class VariablePattern : IPattern
{
    /// <summary>
    /// Name under which the match is bound in the <see cref="MatchContext"/>.
    /// </summary>
    public string VariableName { get; }

    /// <summary>
    /// Creates a pattern that matches any expression and binds it to <paramref name="variableName"/> (a repeated name must match equal expressions).
    /// </summary>
    public VariablePattern(string variableName)
    {
        ArgumentException.ThrowIfNullOrEmpty(variableName);
        VariableName = variableName;
    }

    /// <summary>
    /// Tries to match <paramref name="expression"/>, recording variable bindings in <paramref name="context"/>.
    /// </summary>
    public bool TryMatch(Expression expression, MatchContext context)
    {
        return context.TryBind(VariableName, expression);
    }

    /// <inheritdoc/>
    public override string ToString() => $"${VariableName}";
}

/// <summary>
/// Pattern that matches a specific constant value.
/// </summary>
public sealed class ConstantPattern : IPattern
{
    /// <summary>
    /// The constant value to match.
    /// </summary>
    public Rational Value { get; }

    /// <summary>
    /// Creates a pattern that matches a constant equal to <paramref name="value"/>.
    /// </summary>
    public ConstantPattern(Rational value)
    {
        Value = value;
    }

    /// <summary>
    /// Tries to match <paramref name="expression"/>, recording variable bindings in <paramref name="context"/>.
    /// </summary>
    public bool TryMatch(Expression expression, MatchContext context)
    {
        return expression is ConstantExpression constant && constant.Value.Equals(Value);
    }

    /// <inheritdoc/>
    public override string ToString() => Value.ToString();
}

/// <summary>
/// Pattern that matches a specific variable by name.
/// </summary>
public sealed class SymbolPattern : IPattern
{
    /// <summary>
    /// Name of the variable symbol to match.
    /// </summary>
    public string SymbolName { get; }

    /// <summary>
    /// Creates a pattern that matches exactly the variable named <paramref name="symbolName"/>.
    /// </summary>
    public SymbolPattern(string symbolName)
    {
        ArgumentException.ThrowIfNullOrEmpty(symbolName);
        SymbolName = symbolName;
    }

    /// <summary>
    /// Tries to match <paramref name="expression"/>, recording variable bindings in <paramref name="context"/>.
    /// </summary>
    public bool TryMatch(Expression expression, MatchContext context)
    {
        return expression is VariableExpression variable && variable.Name == SymbolName;
    }

    /// <inheritdoc/>
    public override string ToString() => SymbolName;
}

/// <summary>
/// Pattern that matches addition expressions.
/// </summary>
public sealed class AddPattern : IPattern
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
    /// Creates a pattern for $l + r$.
    /// </summary>
    public AddPattern(IPattern left, IPattern right)
    {
        Left = left ?? throw new ArgumentNullException(nameof(left));
        Right = right ?? throw new ArgumentNullException(nameof(right));
    }

    /// <summary>
    /// Tries to match <paramref name="expression"/>, recording variable bindings in <paramref name="context"/>.
    /// </summary>
    public bool TryMatch(Expression expression, MatchContext context)
    {
        if (expression is not AddExpression add)
        {
            return false;
        }

        var leftContext = context.Clone();
        if (!Left.TryMatch(add.Left, leftContext))
        {
            return false;
        }

        if (!Right.TryMatch(add.Right, leftContext))
        {
            return false;
        }

        // Copy successful bindings back to main context
        foreach (var (key, value) in leftContext.Bindings)
        {
            if (!context.TryBind(key, value))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override string ToString() => $"({Left} + {Right})";
}

/// <summary>
/// Pattern that matches subtraction expressions.
/// </summary>
public sealed class SubtractPattern : IPattern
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
    /// Creates a pattern for $l - r$.
    /// </summary>
    public SubtractPattern(IPattern left, IPattern right)
    {
        Left = left ?? throw new ArgumentNullException(nameof(left));
        Right = right ?? throw new ArgumentNullException(nameof(right));
    }

    /// <summary>
    /// Tries to match <paramref name="expression"/>, recording variable bindings in <paramref name="context"/>.
    /// </summary>
    public bool TryMatch(Expression expression, MatchContext context)
    {
        if (expression is not SubtractExpression subtract)
        {
            return false;
        }

        var leftContext = context.Clone();
        if (!Left.TryMatch(subtract.Left, leftContext))
        {
            return false;
        }

        if (!Right.TryMatch(subtract.Right, leftContext))
        {
            return false;
        }

        // Copy successful bindings back to main context
        foreach (var (key, value) in leftContext.Bindings)
        {
            if (!context.TryBind(key, value))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override string ToString() => $"({Left} - {Right})";
}

/// <summary>
/// Pattern that matches multiplication expressions.
/// </summary>
public sealed class MultiplyPattern : IPattern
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
    /// Creates a pattern for $l \cdot r$.
    /// </summary>
    public MultiplyPattern(IPattern left, IPattern right)
    {
        Left = left ?? throw new ArgumentNullException(nameof(left));
        Right = right ?? throw new ArgumentNullException(nameof(right));
    }

    /// <summary>
    /// Tries to match <paramref name="expression"/>, recording variable bindings in <paramref name="context"/>.
    /// </summary>
    public bool TryMatch(Expression expression, MatchContext context)
    {
        if (expression is not MultiplyExpression multiply)
        {
            return false;
        }

        var leftContext = context.Clone();
        if (!Left.TryMatch(multiply.Left, leftContext))
        {
            return false;
        }

        if (!Right.TryMatch(multiply.Right, leftContext))
        {
            return false;
        }

        // Copy successful bindings back to main context
        foreach (var (key, value) in leftContext.Bindings)
        {
            if (!context.TryBind(key, value))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override string ToString() => $"({Left} * {Right})";
}

/// <summary>
/// Pattern that matches division expressions.
/// </summary>
public sealed class DividePattern : IPattern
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
    /// Creates a pattern for $l / r$.
    /// </summary>
    public DividePattern(IPattern left, IPattern right)
    {
        Left = left ?? throw new ArgumentNullException(nameof(left));
        Right = right ?? throw new ArgumentNullException(nameof(right));
    }

    /// <summary>
    /// Tries to match <paramref name="expression"/>, recording variable bindings in <paramref name="context"/>.
    /// </summary>
    public bool TryMatch(Expression expression, MatchContext context)
    {
        if (expression is not DivideExpression divide)
        {
            return false;
        }

        var leftContext = context.Clone();
        if (!Left.TryMatch(divide.Left, leftContext))
        {
            return false;
        }

        if (!Right.TryMatch(divide.Right, leftContext))
        {
            return false;
        }

        // Copy successful bindings back to main context
        foreach (var (key, value) in leftContext.Bindings)
        {
            if (!context.TryBind(key, value))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override string ToString() => $"({Left} / {Right})";
}

/// <summary>
/// Pattern that matches power expressions.
/// </summary>
public sealed class PowerPattern : IPattern
{
    /// <summary>
    /// The pattern for the base.
    /// </summary>
    public IPattern Base { get; }
    /// <summary>
    /// The pattern for the exponent.
    /// </summary>
    public IPattern Exponent { get; }

    /// <summary>
    /// Creates a pattern for $b^e$.
    /// </summary>
    public PowerPattern(IPattern @base, IPattern exponent)
    {
        Base = @base ?? throw new ArgumentNullException(nameof(@base));
        Exponent = exponent ?? throw new ArgumentNullException(nameof(exponent));
    }

    /// <summary>
    /// Tries to match <paramref name="expression"/>, recording variable bindings in <paramref name="context"/>.
    /// </summary>
    public bool TryMatch(Expression expression, MatchContext context)
    {
        if (expression is not PowerExpression power)
        {
            return false;
        }

        var leftContext = context.Clone();
        if (!Base.TryMatch(power.Base, leftContext))
        {
            return false;
        }

        if (!Exponent.TryMatch(power.Exponent, leftContext))
        {
            return false;
        }

        // Copy successful bindings back to main context
        foreach (var (key, value) in leftContext.Bindings)
        {
            if (!context.TryBind(key, value))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override string ToString() => $"({Base}^{Exponent})";
}

/// <summary>
/// Pattern that matches negation expressions.
/// </summary>
public sealed class NegatePattern : IPattern
{
    /// <summary>
    /// The pattern for the operand.
    /// </summary>
    public IPattern Operand { get; }

    /// <summary>
    /// Creates a pattern for $-x$.
    /// </summary>
    public NegatePattern(IPattern operand)
    {
        Operand = operand ?? throw new ArgumentNullException(nameof(operand));
    }

    /// <summary>
    /// Tries to match <paramref name="expression"/>, recording variable bindings in <paramref name="context"/>.
    /// </summary>
    public bool TryMatch(Expression expression, MatchContext context)
    {
        if (expression is not NegateExpression negate)
        {
            return false;
        }

        return Operand.TryMatch(negate.Operand, context);
    }

    /// <inheritdoc/>
    public override string ToString() => $"(-{Operand})";
}

/// <summary>
/// Pattern that matches function expressions.
/// </summary>
public sealed class FunctionPattern : IPattern
{
    /// <summary>
    /// Name of the function to match (case-sensitive).
    /// </summary>
    public string FunctionName { get; }
    /// <summary>
    /// The pattern for the function argument.
    /// </summary>
    public IPattern Argument { get; }

    /// <summary>
    /// Creates a pattern for $f(x)$ with the given function name.
    /// </summary>
    public FunctionPattern(string functionName, IPattern argument)
    {
        ArgumentException.ThrowIfNullOrEmpty(functionName);
        FunctionName = functionName;
        Argument = argument ?? throw new ArgumentNullException(nameof(argument));
    }

    /// <summary>
    /// Tries to match <paramref name="expression"/>, recording variable bindings in <paramref name="context"/>.
    /// </summary>
    public bool TryMatch(Expression expression, MatchContext context)
    {
        if (expression is not FunctionExpression function)
        {
            return false;
        }

        if (!function.FunctionName.Equals(FunctionName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return Argument.TryMatch(function.Argument, context);
    }

    /// <inheritdoc/>
    public override string ToString() => $"{FunctionName}({Argument})";
}
