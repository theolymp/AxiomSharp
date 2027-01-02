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

    /// <summary>Collects the like terms of a sum or product with the leaf's arithmetic; null if the expression contains a
    /// constant of another domain or a fraction.</summary>
    Expression? CollectTerms(Expression expression);
}

/// <summary>
/// A constant of a coefficient domain $R$ (for example $\mathrm{GF}(7)$ or $\mathbb{Z}[i]$) inside an expression tree; the
/// leaf of <see cref="Expression{R}"/>. Rational constants stay <see cref="ConstantExpression"/>. <see cref="Expression.Simplify"/> folds
/// these constants and collects like terms with the arithmetic of $R$ ($2x + 3x$ is $5x$, and $0$ for $2x + 5x$ in $\mathrm{GF}(7)$).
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

    // the signed summands from left to right, each split into a coefficient in R and a list of (base, exponent)
    Expression? IScalarLeaf.CollectTerms(Expression expression)
    {
        var terms = new List<(R Coefficient, List<(Expression Base, Rational Exponent)> Factors)>();
        var index = new Dictionary<Expression, int>();
        var summands = new Stack<(Expression Node, bool Negated)>();
        summands.Push((expression, false));
        while (summands.TryPop(out var item))
        {
            var (e, negated) = item;
            switch (e)
            {
                case AddExpression a:
                    summands.Push((a.Right, negated));
                    summands.Push((a.Left, negated));
                    continue;
                case SubtractExpression s:
                    summands.Push((s.Right, !negated));
                    summands.Push((s.Left, negated));
                    continue;
                case NegateExpression n:
                    summands.Push((n.Operand, !negated));
                    continue;
            }

            var coefficient = negated ? Domain.Negate(Domain.One) : Domain.One;
            var factors = new List<(Expression Base, Rational Exponent)>();
            if (!CollectFactors(e, ref coefficient, factors))
            {
                return null;
            }

            factors.RemoveAll(f => f.Exponent.IsZero);
            factors.Sort(static (a, b) => string.CompareOrdinal(ExpressionText.PlainKey(a.Base), ExpressionText.PlainKey(b.Base)));
            Expression monomial = new ConstantExpression(Rational.One);
            foreach (var (b, exponent) in factors)
            {
                var factor = exponent.IsOne ? b : new PowerExpression(b, new ConstantExpression(exponent));
                monomial = monomial is ConstantExpression { Value.IsOne: true } ? factor : new MultiplyExpression(monomial, factor);
            }

            if (index.TryGetValue(monomial, out int i))
            {
                terms[i] = (Domain.Add(terms[i].Coefficient, coefficient), terms[i].Factors);
            }
            else
            {
                index.Add(monomial, terms.Count);
                terms.Add((coefficient, factors));
            }
        }

        var monomials = index.OrderBy(p => p.Value).Select(p => p.Key).ToArray();
        Expression? result = null;
        Expression? constant = null;
        for (int i = 0; i < terms.Count; i++)
        {
            var c = terms[i].Coefficient;
            if (Domain.IsZero(c))
            {
                continue;
            }

            if (terms[i].Factors.Count == 0)
            {
                constant = new ScalarExpression<R>(c, Domain);
                continue;
            }

            bool negative = (Domain as ICoefficientFormatter<R>)?.IsNegative(c) ?? Polynomial<R>.IsNegative(c);
            var magnitude = negative ? Domain.Negate(c) : c;
            Expression term = Domain.AreEqual(magnitude, Domain.One)
                ? monomials[i]
                : new MultiplyExpression(new ScalarExpression<R>(magnitude, Domain), monomials[i]);
            result = result is null ? (negative ? new NegateExpression(term) : term)
                : negative ? new SubtractExpression(result, term)
                : new AddExpression(result, term);
        }

        if (constant is not null)
        {
            result = result is null ? constant : new AddExpression(result, constant);
        }

        return result ?? new ScalarExpression<R>(Domain.Zero, Domain);
    }

    // multiplies the constants of R into the coefficient and merges equal bases; false for a constant of another domain
    private bool CollectFactors(Expression root, ref R coefficient, List<(Expression Base, Rational Exponent)> factors)
    {
        var pending = new Stack<(Expression Node, Rational Power)>();
        pending.Push((root, Rational.One));
        while (pending.TryPop(out var item))
        {
            var (e, power) = item;
            bool natural = power.IsInteger && power.Numerator >= 0 && power.Numerator <= 10_000;
            switch (e)
            {
                case IScalarLeaf when e is not ScalarExpression<R> s || !Polynomial<R>.SameDomain(s.Domain, Domain):
                    return false;
                case ScalarExpression<R> s when natural:
                    Multiply(ref coefficient, s.Value, (int)power.Numerator);
                    continue;
                case ConstantExpression { Value.IsInteger: false }:
                    return false;                              // a fraction is not lifted into R
                case ConstantExpression q when natural:
                    Multiply(ref coefficient, Expression<R>.Embed(Domain, q.Value.Numerator), (int)power.Numerator);
                    continue;
                case NegateExpression n when power.IsOne:
                    coefficient = Domain.Negate(coefficient);
                    pending.Push((n.Operand, power));
                    continue;
                case MultiplyExpression m when power.IsInteger:
                    pending.Push((m.Right, power));
                    pending.Push((m.Left, power));
                    continue;
                case DivideExpression q when power.IsOne && TryValue(q.Right, out var divisor) && Domain.TryInverse(divisor, out var inverse):
                    coefficient = Domain.Multiply(coefficient, inverse);
                    pending.Push((q.Left, power));
                    continue;
                case PowerExpression { Exponent: ConstantExpression k } p when power.IsInteger && p.Base is not ConstantExpression:
                    pending.Push((p.Base, power * k.Value));
                    continue;
            }

            int i = factors.FindIndex(f => f.Base.Equals(e));
            if (i >= 0)
            {
                factors[i] = (e, factors[i].Exponent + power);
            }
            else
            {
                factors.Add((e, power));
            }
        }
        return true;
    }

    private void Multiply(ref R coefficient, R value, int times)
    {
        for (int i = 0; i < times; i++)
        {
            coefficient = Domain.Multiply(coefficient, value);
        }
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

    internal override Ball EvaluateBall(in BallState state) => Ball.Exact(Evaluate(state.Variables));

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
