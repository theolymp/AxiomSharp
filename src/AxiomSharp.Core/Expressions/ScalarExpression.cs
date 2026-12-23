using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Notation;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

/// <summary>A constant leaf whose value lies in a coefficient domain other than $\mathbb{Q}$ (see <see cref="ScalarExpression{R}"/>).</summary>
public interface IScalarExpression
{
    /// <summary>The value, boxed.</summary>
    object? BoxedValue { get; }

    /// <summary>The value as LaTeX (the whole node prints through <see cref="Expression.ToLatex()"/>).</summary>
    string ValueLatex();
}

/// <summary>Non-generic view of a scalar leaf for the shared simplifier (constant folding without a generic parameter).</summary>
internal interface IScalarLeaf
{
    /// <summary>Folds <c>left op right</c> (op is <c>+</c>, <c>-</c> or <c>*</c>) in the leaf's domain when both operands are
    /// constants of that domain or integers; otherwise null.</summary>
    Expression? TryFold(char op, Expression left, Expression right);
}

/// <summary>
/// A constant of a coefficient domain $R$ (for example $\mathrm{GF}(7)$ or $\mathbb{Z}[i]$) inside an expression tree; the
/// leaf of <see cref="Expression{R}"/>. Rational constants stay <see cref="ConstantExpression"/>.
/// </summary>
/// <typeparam name="R">The coefficient type.</typeparam>
/// <param name="Value">The constant.</param>
/// <param name="Domain">Its coefficient domain.</param>
public sealed record ScalarExpression<R>(R Value, ICoefficientRing<R> Domain) : Expression, IScalarExpression, IScalarLeaf
{
    /// <summary>True for the zero of the domain.</summary>
    public override bool IsZero => Domain.IsZero(Value);

    /// <summary>True for the one of the domain.</summary>
    public override bool IsOne => Domain.AreEqual(Value, Domain.One);

    Expression? IScalarLeaf.TryFold(char op, Expression left, Expression right)
    {
        if (!TryValue(left, out var a) || !TryValue(right, out var b))
        {
            return null;
        }

        var v = op switch
        {
            '+' => Domain.Add(a, b),
            '-' => Domain.Subtract(a, b),
            _ => Domain.Multiply(a, b),
        };
        return new ScalarExpression<R>(v, Domain);
    }

    private bool TryValue(Expression e, out R value)
    {
        switch (e)
        {
            case ScalarExpression<R> s when Polynomial<R>.SameDomain(s.Domain, Domain):
                value = s.Value;
                return true;
            case ConstantExpression { Value: { IsInteger: true } n }:
                value = Expression<R>.Embed(Domain, n.Numerator);
                return true;
        }
        value = default!;
        return false;
    }

    /// <inheritdoc/>
    public object? BoxedValue => Value;

    /// <summary>Prints the value (replaces the compiler-generated record output).</summary>
    public override string ToString() => ToString("G", null);

    /// <summary>The rational value when the constant is rational, otherwise <see cref="InvalidOperationException"/>.</summary>
    public override Rational Evaluate(IReadOnlyDictionary<string, Rational> variables) =>
        Value is Rational r ? r : throw new InvalidOperationException($"The constant {this} of {Domain} has no rational value.");

    /// <inheritdoc/>
    public override ImmutableHashSet<string> GetVariables() => ImmutableHashSet<string>.Empty;

    /// <inheritdoc/>
    protected override Expression SimplifyInternal() => this;

    /// <summary>Calls <see cref="IExpressionVisitor{T}.VisitScalar"/>.</summary>
    public override T Accept<T>(IExpressionVisitor<T> visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        return visitor.VisitScalar(this);
    }

    /// <inheritdoc/>
    public override string ToString(string? format, IFormatProvider? formatProvider) => Format(latex: false);

    /// <inheritdoc/>
    public string ValueLatex() => Format(latex: true);

    private string Format(bool latex)
    {
        var formatter = Domain as ICoefficientFormatter<R>;
        bool negative = formatter?.IsNegative(Value) ?? Polynomial<R>.IsNegative(Value);
        var magnitude = negative ? Domain.Negate(Value) : Value;
        string text = formatter is not null ? formatter.Format(magnitude, latex, out _) : Polynomial<R>.FormatCoefficient(magnitude, latex, out _);
        return negative ? "-" + text : text;
    }

    /// <inheritdoc/>
    public bool Equals(ScalarExpression<R>? other) =>
        other is not null && Polynomial<R>.SameDomain(Domain, other.Domain) && Domain.AreEqual(Value, other.Value);

    /// <inheritdoc/>
    public override int GetHashCode() => Value?.GetHashCode() ?? 0;
}
