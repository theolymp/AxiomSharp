#nullable enable

using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Sets;

/// <summary>
/// Sets directly on <see cref="Expression"/>: <c>Expression.FiniteSet(1, 2, 3)</c>, <c>Expression.EmptySet</c>. The factories of
/// <see cref="SetExpression"/> do the same.
/// </summary>
public static class ExpressionSets
{
    extension(Expression)
    {
        /// <summary>The finite set $\{a_1, \dots, a_n\}$.</summary>
        public static SetExpression FiniteSet(params Expression[] elements) => SetExpression.FiniteSet(elements);

        /// <summary>The finite set of the given elements.</summary>
        public static SetExpression FiniteSet(IEnumerable<Expression> elements) => SetExpression.FiniteSet(elements);

        /// <summary>The empty set $\emptyset$.</summary>
        public static SetExpression EmptySet => SetExpression.Empty;

        /// <summary>The universal set of a domain.</summary>
        public static SetExpression UniversalSet(Expression domain) => SetExpression.Universal(domain);

        /// <summary>The set $\{x : P(x)\}$.</summary>
        public static SetExpression SetWhere(Expression variable, Expression predicate) => SetExpression.Where(variable, predicate);
    }
}
