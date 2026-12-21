#nullable enable

using AxiomSharp.Core.Expressions;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Logic;

/// <summary>
/// Logic directly on <see cref="Expression"/>: <c>Expression.Proposition("p")</c>, <c>Expression.ForAll(x, p)</c>. The factories of
/// <see cref="BooleanExpression"/> and <see cref="PredicateExpression"/> do the same.
/// </summary>
public static class ExpressionLogic
{
    extension(Expression)
    {
        /// <summary>The truth value true.</summary>
        public static BooleanExpression True => BooleanExpression.True;

        /// <summary>The truth value false.</summary>
        public static BooleanExpression False => BooleanExpression.False;

        /// <summary>A propositional variable.</summary>
        public static BooleanExpression Proposition(string name) => BooleanExpression.Variable(name);

        /// <summary>Reads a formula such as <c>"p &amp; (q | !r)"</c>.</summary>
        public static BooleanExpression ParseLogic(string text) => BooleanExpression.Parse(text);

        /// <summary>$\forall x\; P(x)$.</summary>
        public static PredicateExpression ForAll(Expression variable, BooleanExpression predicate) => PredicateExpression.ForAll(variable, predicate);

        /// <summary>$\forall x \in D\; P(x)$.</summary>
        public static PredicateExpression ForAll(Expression variable, Expression domain, BooleanExpression predicate) => PredicateExpression.ForAllIn(variable, domain, predicate);

        /// <summary>$\exists x\; P(x)$.</summary>
        public static PredicateExpression Exists(Expression variable, BooleanExpression predicate) => PredicateExpression.Exists(variable, predicate);

        /// <summary>$\exists x \in D\; P(x)$.</summary>
        public static PredicateExpression Exists(Expression variable, Expression domain, BooleanExpression predicate) => PredicateExpression.ExistsIn(variable, domain, predicate);
    }
}
