using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Sets;

/// <summary>
/// Visitor interface for Set expressions, extending the core Expression visitor pattern.
/// Enables transformation and analysis of set operations.
/// </summary>
public interface ISetExpressionVisitor<T> : IExpressionVisitor<T>
{
    /// <summary>Visits a <see cref="FiniteSetExpression"/> node.</summary>
    /// <param name="finiteSet">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitFiniteSet(FiniteSetExpression finiteSet);
    /// <summary>Visits a <see cref="EmptySetExpression"/> node.</summary>
    /// <param name="emptySet">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitEmptySet(EmptySetExpression emptySet);
    /// <summary>Visits a <see cref="UniversalSetExpression"/> node.</summary>
    /// <param name="universalSet">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitUniversalSet(UniversalSetExpression universalSet);
    /// <summary>Visits a <see cref="SymbolicSetExpression"/> node.</summary>
    /// <param name="symbolicSet">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitSymbolicSet(SymbolicSetExpression symbolicSet);
    /// <summary>Visits a <see cref="SetUnionExpression"/> node.</summary>
    /// <param name="setUnion">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitSetUnion(SetUnionExpression setUnion);
    /// <summary>Visits a <see cref="SetIntersectionExpression"/> node.</summary>
    /// <param name="setIntersection">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitSetIntersection(SetIntersectionExpression setIntersection);
    /// <summary>Visits a <see cref="SetDifferenceExpression"/> node.</summary>
    /// <param name="setDifference">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitSetDifference(SetDifferenceExpression setDifference);
    /// <summary>Visits a <see cref="SetComplementExpression"/> node.</summary>
    /// <param name="setComplement">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitSetComplement(SetComplementExpression setComplement);
    /// <summary>Visits a <see cref="SetSubsetExpression"/> node.</summary>
    /// <param name="setSubset">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitSetSubset(SetSubsetExpression setSubset);
    /// <summary>Visits a <see cref="SetMembershipExpression"/> node.</summary>
    /// <param name="setMembership">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitSetMembership(SetMembershipExpression setMembership);
    /// <summary>Visits a <see cref="SetCardinalityExpression"/> node.</summary>
    /// <param name="setCardinality">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitSetCardinality(SetCardinalityExpression setCardinality);
    /// <summary>Visits a <see cref="PowerSetExpression"/> node.</summary>
    /// <param name="powerSet">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitPowerSet(PowerSetExpression powerSet);
    /// <summary>Visits a <see cref="CartesianProductExpression"/> node.</summary>
    /// <param name="cartesianProduct">The node to visit.</param>
    /// <returns>The result computed for the node.</returns>
    T VisitCartesianProduct(CartesianProductExpression cartesianProduct);
}

/// <summary>
/// Base implementation for Set expression rewriting with reference equality optimization.
/// </summary>
public abstract class SetExpressionRewriter : ExpressionRewriter, ISetExpressionVisitor<Expression>
{
    /// <summary>Rewrites a <see cref="FiniteSetExpression"/>: visits the operands and rebuilds the node if one of them changed.</summary>
    /// <param name="finiteSet">The node to rewrite.</param>
    /// <returns>The rewritten expression.</returns>
    public virtual Expression VisitFiniteSet(FiniteSetExpression finiteSet)
    {
        var newElements = finiteSet.Elements.Select(e => e.Accept(this)).ToImmutableHashSet();
        return ReferenceEquals(newElements, finiteSet.Elements) ? finiteSet : new FiniteSetExpression(newElements);
    }

    /// <summary>Rewrites a <see cref="EmptySetExpression"/>: visits the operands and rebuilds the node if one of them changed.</summary>
    /// <param name="emptySet">The node to rewrite.</param>
    /// <returns>The rewritten expression.</returns>
    public virtual Expression VisitEmptySet(EmptySetExpression emptySet) => emptySet;

    /// <summary>Rewrites a <see cref="UniversalSetExpression"/>: visits the operands and rebuilds the node if one of them changed.</summary>
    /// <param name="universalSet">The node to rewrite.</param>
    /// <returns>The rewritten expression.</returns>
    public virtual Expression VisitUniversalSet(UniversalSetExpression universalSet)
    {
        var newDomain = universalSet.Domain.Accept(this);
        return ReferenceEquals(newDomain, universalSet.Domain) ? universalSet : new UniversalSetExpression(newDomain);
    }

    /// <summary>Rewrites a <see cref="SymbolicSetExpression"/>: visits the operands and rebuilds the node if one of them changed.</summary>
    /// <param name="symbolicSet">The node to rewrite.</param>
    /// <returns>The rewritten expression.</returns>
    public virtual Expression VisitSymbolicSet(SymbolicSetExpression symbolicSet)
    {
        var newVariable = symbolicSet.VariableExpr.Accept(this);
        var newPredicate = symbolicSet.Predicate.Accept(this);
        return ReferenceEquals(newVariable, symbolicSet.VariableExpr) && ReferenceEquals(newPredicate, symbolicSet.Predicate)
            ? symbolicSet
            : new SymbolicSetExpression(newVariable, newPredicate);
    }

    /// <summary>Rewrites a <see cref="SetUnionExpression"/>: visits the operands and rebuilds the node if one of them changed.</summary>
    /// <param name="setUnion">The node to rewrite.</param>
    /// <returns>The rewritten expression.</returns>
    public virtual Expression VisitSetUnion(SetUnionExpression setUnion)
    {
        var newLeft = (SetExpression)setUnion.Left.Accept(this);
        var newRight = (SetExpression)setUnion.Right.Accept(this);
        return ReferenceEquals(newLeft, setUnion.Left) && ReferenceEquals(newRight, setUnion.Right)
            ? setUnion
            : new SetUnionExpression(newLeft, newRight);
    }

    /// <summary>Rewrites a <see cref="SetIntersectionExpression"/>: visits the operands and rebuilds the node if one of them changed.</summary>
    /// <param name="setIntersection">The node to rewrite.</param>
    /// <returns>The rewritten expression.</returns>
    public virtual Expression VisitSetIntersection(SetIntersectionExpression setIntersection)
    {
        var newLeft = (SetExpression)setIntersection.Left.Accept(this);
        var newRight = (SetExpression)setIntersection.Right.Accept(this);
        return ReferenceEquals(newLeft, setIntersection.Left) && ReferenceEquals(newRight, setIntersection.Right)
            ? setIntersection
            : new SetIntersectionExpression(newLeft, newRight);
    }

    /// <summary>Rewrites a <see cref="SetDifferenceExpression"/>: visits the operands and rebuilds the node if one of them changed.</summary>
    /// <param name="setDifference">The node to rewrite.</param>
    /// <returns>The rewritten expression.</returns>
    public virtual Expression VisitSetDifference(SetDifferenceExpression setDifference)
    {
        var newLeft = (SetExpression)setDifference.Left.Accept(this);
        var newRight = (SetExpression)setDifference.Right.Accept(this);
        return ReferenceEquals(newLeft, setDifference.Left) && ReferenceEquals(newRight, setDifference.Right)
            ? setDifference
            : new SetDifferenceExpression(newLeft, newRight);
    }

    /// <summary>Rewrites a <see cref="SetComplementExpression"/>: visits the operands and rebuilds the node if one of them changed.</summary>
    /// <param name="setComplement">The node to rewrite.</param>
    /// <returns>The rewritten expression.</returns>
    public virtual Expression VisitSetComplement(SetComplementExpression setComplement)
    {
        var newSet = (SetExpression)setComplement.Set.Accept(this);
        var newUniversal = (SetExpression)setComplement.UniversalSet.Accept(this);
        return ReferenceEquals(newSet, setComplement.Set) && ReferenceEquals(newUniversal, setComplement.UniversalSet)
            ? setComplement
            : new SetComplementExpression(newSet, newUniversal);
    }

    /// <summary>Rewrites a <see cref="SetSubsetExpression"/>: visits the operands and rebuilds the node if one of them changed.</summary>
    /// <param name="setSubset">The node to rewrite.</param>
    /// <returns>The rewritten expression.</returns>
    public virtual Expression VisitSetSubset(SetSubsetExpression setSubset)
    {
        var newLeft = (SetExpression)setSubset.Left.Accept(this);
        var newRight = (SetExpression)setSubset.Right.Accept(this);
        return ReferenceEquals(newLeft, setSubset.Left) && ReferenceEquals(newRight, setSubset.Right)
            ? setSubset
            : new SetSubsetExpression(newLeft, newRight);
    }

    /// <summary>Rewrites a <see cref="SetMembershipExpression"/>: visits the operands and rebuilds the node if one of them changed.</summary>
    /// <param name="setMembership">The node to rewrite.</param>
    /// <returns>The rewritten expression.</returns>
    public virtual Expression VisitSetMembership(SetMembershipExpression setMembership)
    {
        var newElement = setMembership.Element.Accept(this);
        var newSet = (SetExpression)setMembership.Set.Accept(this);
        return ReferenceEquals(newElement, setMembership.Element) && ReferenceEquals(newSet, setMembership.Set)
            ? setMembership
            : new SetMembershipExpression(newElement, newSet);
    }

    /// <summary>Rewrites a <see cref="SetCardinalityExpression"/>: visits the operands and rebuilds the node if one of them changed.</summary>
    /// <param name="setCardinality">The node to rewrite.</param>
    /// <returns>The rewritten expression.</returns>
    public virtual Expression VisitSetCardinality(SetCardinalityExpression setCardinality)
    {
        var newSet = (SetExpression)setCardinality.Set.Accept(this);
        return ReferenceEquals(newSet, setCardinality.Set)
            ? setCardinality
            : new SetCardinalityExpression(newSet);
    }

    /// <summary>Rewrites a <see cref="PowerSetExpression"/>: visits the operands and rebuilds the node if one of them changed.</summary>
    /// <param name="powerSet">The node to rewrite.</param>
    /// <returns>The rewritten expression.</returns>
    public virtual Expression VisitPowerSet(PowerSetExpression powerSet)
    {
        var newSet = (SetExpression)powerSet.Set.Accept(this);
        return ReferenceEquals(newSet, powerSet.Set)
            ? powerSet
            : new PowerSetExpression(newSet);
    }

    /// <summary>Rewrites a <see cref="CartesianProductExpression"/>: visits the operands and rebuilds the node if one of them changed.</summary>
    /// <param name="cartesianProduct">The node to rewrite.</param>
    /// <returns>The rewritten expression.</returns>
    public virtual Expression VisitCartesianProduct(CartesianProductExpression cartesianProduct)
    {
        var newLeft = (SetExpression)cartesianProduct.Left.Accept(this);
        var newRight = (SetExpression)cartesianProduct.Right.Accept(this);
        return ReferenceEquals(newLeft, cartesianProduct.Left) && ReferenceEquals(newRight, cartesianProduct.Right)
            ? cartesianProduct
            : new CartesianProductExpression(newLeft, newRight);
    }
}
