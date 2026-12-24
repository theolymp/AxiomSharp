using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Simplification;

namespace AxiomSharp.Sets;

/// <summary>
/// Set theory simplification rules based on fundamental set laws
/// References: standard set theory axioms
/// </summary>
public static class SetSimplificationRules
{
    /// <summary>
    /// Gets all set theory simplification rules
    /// </summary>
    public static IEnumerable<ISimplificationRule> GetAllRules()
    {
        return new ISimplificationRule[]
        {
            // Identity Laws (highest priority)
            new SetIdentityWithEmptyRule(),
            new SetIdentityWithUniversalRule(),
            
            // Domination Laws  
            new SetDominationWithUniversalRule(),
            new SetDominationWithEmptyRule(),
            
            // Idempotent Laws
            new SetIdempotentUnionRule(),
            new SetIdempotentIntersectionRule(),
            
            // Complement Laws
            new SetComplementUnionRule(),
            new SetComplementIntersectionRule(),
            new SetDoubleComplementRule(),
            
            // Difference Laws
            new SetDifferenceIdentityRule(),
            new SetDifferenceEmptyRule(),
            
            // Commutative Laws
            new SetCommutativeUnionRule(),
            new SetCommutativeIntersectionRule(),
            
            // Associative Laws
            new SetAssociativeUnionRule(),
            new SetAssociativeIntersectionRule(),
            
            // Distributive Laws
            new SetDistributiveUnionOverIntersectionRule(),
            new SetDistributiveIntersectionOverUnionRule(),
            
            // De Morgan's Laws
            new SetDeMorganUnionRule(),
            new SetDeMorganIntersectionRule(),
            
            // Absorption Laws
            new SetAbsorptionUnionRule(),
            new SetAbsorptionIntersectionRule(),
            
            // Subset Laws
            new SetReflexiveSubsetRule(),
            new SetEmptySubsetRule(),
            
            // Power Set Laws
            new SetPowerSetEmptyRule(),
            new SetPowerSetSingletonRule(),
            
            // Cartesian Product Laws
            new SetCartesianProductEmptyRule(),
            new SetCartesianProductDistributiveRule()
        };
    }
}

#region Identity Laws

/// <summary>
/// A ∪ ∅ = A
/// </summary>
internal class SetIdentityWithEmptyRule : ISimplificationRule
{
    public string Name => "Set Union Identity with Empty Set";
    public int Priority => 100;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetUnionExpression union)
        {
            if (union.Left is EmptySetExpression)
            {
                return union.Right;
            }

            if (union.Right is EmptySetExpression)
            {
                return union.Left;
            }
        }
        return null;
    }
}

/// <summary>
/// A ∩ U = A (where U is universal set)
/// </summary>
internal class SetIdentityWithUniversalRule : ISimplificationRule
{
    public string Name => "Set Intersection Identity with Universal Set";
    public int Priority => 100;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetIntersectionExpression intersection)
        {
            if (intersection.Left is UniversalSetExpression)
            {
                return intersection.Right;
            }

            if (intersection.Right is UniversalSetExpression)
            {
                return intersection.Left;
            }
        }
        return null;
    }
}

#endregion

#region Domination Laws

/// <summary>
/// A ∪ U = U (where U is universal set)
/// </summary>
internal class SetDominationWithUniversalRule : ISimplificationRule
{
    public string Name => "Set Union Domination with Universal Set";
    public int Priority => 95;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetUnionExpression union)
        {
            if (union.Left is UniversalSetExpression universal)
            {
                return universal;
            }

            if (union.Right is UniversalSetExpression universal2)
            {
                return universal2;
            }
        }
        return null;
    }
}

/// <summary>
/// A ∩ ∅ = ∅
/// </summary>
internal class SetDominationWithEmptyRule : ISimplificationRule
{
    public string Name => "Set Intersection Domination with Empty Set";
    public int Priority => 95;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetIntersectionExpression intersection)
        {
            if (intersection.Left is EmptySetExpression empty)
            {
                return empty;
            }

            if (intersection.Right is EmptySetExpression empty2)
            {
                return empty2;
            }
        }
        return null;
    }
}

#endregion

#region Idempotent Laws

/// <summary>
/// A ∪ A = A
/// </summary>
internal class SetIdempotentUnionRule : ISimplificationRule
{
    public string Name => "Set Union Idempotent";
    public int Priority => 90;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetUnionExpression union && union.Left.Equals(union.Right))
        {
            return union.Left;
        }

        return null;
    }
}

/// <summary>
/// A ∩ A = A
/// </summary>
internal class SetIdempotentIntersectionRule : ISimplificationRule
{
    public string Name => "Set Intersection Idempotent";
    public int Priority => 90;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetIntersectionExpression intersection && intersection.Left.Equals(intersection.Right))
        {
            return intersection.Left;
        }

        return null;
    }
}

#endregion

#region Commutative Laws

/// <summary>
/// A ∪ B = B ∪ A
/// </summary>
internal class SetCommutativeUnionRule : ISimplificationRule
{
    public string Name => "Set Union Commutative";
    public int Priority => 70;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetUnionExpression union && ShouldCommute(union.Left, union.Right))
        {
            return new SetUnionExpression(union.Right, union.Left);
        }

        return null;
    }

    private static bool ShouldCommute(SetExpression left, SetExpression right)
    {
        return SetRuleHelpers.GetComplexity(right) < SetRuleHelpers.GetComplexity(left);
    }
}

/// <summary>
/// A ∩ B = B ∩ A
/// </summary>
internal class SetCommutativeIntersectionRule : ISimplificationRule
{
    public string Name => "Set Intersection Commutative";
    public int Priority => 70;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetIntersectionExpression intersection && ShouldCommute(intersection.Left, intersection.Right))
        {
            return new SetIntersectionExpression(intersection.Right, intersection.Left);
        }

        return null;
    }

    private static bool ShouldCommute(SetExpression left, SetExpression right)
    {
        return SetRuleHelpers.GetComplexity(right) < SetRuleHelpers.GetComplexity(left);
    }
}

#endregion

#region Associative Laws

/// <summary>
/// (A ∪ B) ∪ C = A ∪ (B ∪ C)
/// </summary>
internal class SetAssociativeUnionRule : ISimplificationRule
{
    public string Name => "Set Union Associative";
    public int Priority => 60;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetUnionExpression outer && outer.Left is SetUnionExpression inner)
        {
            return new SetUnionExpression(inner.Left, new SetUnionExpression(inner.Right, outer.Right));
        }
        return null;
    }
}

/// <summary>
/// (A ∩ B) ∩ C = A ∩ (B ∩ C)
/// </summary>
internal class SetAssociativeIntersectionRule : ISimplificationRule
{
    public string Name => "Set Intersection Associative";
    public int Priority => 60;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetIntersectionExpression outer && outer.Left is SetIntersectionExpression inner)
        {
            return new SetIntersectionExpression(inner.Left, new SetIntersectionExpression(inner.Right, outer.Right));
        }
        return null;
    }
}

#endregion

#region Distributive Laws

/// <summary>
/// A ∪ (B ∩ C) = (A ∪ B) ∩ (A ∪ C)
/// </summary>
internal class SetDistributiveUnionOverIntersectionRule : ISimplificationRule
{
    public string Name => "Set Union Distributive over Intersection";
    public int Priority => 50;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetUnionExpression union && union.Right is SetIntersectionExpression intersection)
        {
            var leftUnion = new SetUnionExpression(union.Left, intersection.Left);
            var rightUnion = new SetUnionExpression(union.Left, intersection.Right);
            return new SetIntersectionExpression(leftUnion, rightUnion);
        }
        return null;
    }
}

/// <summary>
/// A ∩ (B ∪ C) = (A ∩ B) ∪ (A ∩ C)
/// </summary>
internal class SetDistributiveIntersectionOverUnionRule : ISimplificationRule
{
    public string Name => "Set Intersection Distributive over Union";
    public int Priority => 50;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetIntersectionExpression intersection && intersection.Right is SetUnionExpression union)
        {
            var leftIntersection = new SetIntersectionExpression(intersection.Left, union.Left);
            var rightIntersection = new SetIntersectionExpression(intersection.Left, union.Right);
            return new SetUnionExpression(leftIntersection, rightIntersection);
        }
        return null;
    }
}

#endregion

#region De Morgan's Laws

/// <summary>
/// ¬(A ∪ B) = ¬A ∩ ¬B
/// </summary>
internal class SetDeMorganUnionRule : ISimplificationRule
{
    public string Name => "De Morgan's Law for Union";
    public int Priority => 75;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetComplementExpression complement && complement.Set is SetUnionExpression union)
        {
            var leftComplement = new SetComplementExpression(union.Left, complement.UniversalSet);
            var rightComplement = new SetComplementExpression(union.Right, complement.UniversalSet);
            return new SetIntersectionExpression(leftComplement, rightComplement);
        }
        return null;
    }
}

/// <summary>
/// ¬(A ∩ B) = ¬A ∪ ¬B
/// </summary>
internal class SetDeMorganIntersectionRule : ISimplificationRule
{
    public string Name => "De Morgan's Law for Intersection";
    public int Priority => 75;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetComplementExpression complement && complement.Set is SetIntersectionExpression intersection)
        {
            var leftComplement = new SetComplementExpression(intersection.Left, complement.UniversalSet);
            var rightComplement = new SetComplementExpression(intersection.Right, complement.UniversalSet);
            return new SetUnionExpression(leftComplement, rightComplement);
        }
        return null;
    }
}

#endregion

#region Absorption Laws

/// <summary>
/// A ∪ (A ∩ B) = A
/// </summary>
internal class SetAbsorptionUnionRule : ISimplificationRule
{
    public string Name => "Set Absorption Union";
    public int Priority => 85;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetUnionExpression union &&
            union.Right is SetIntersectionExpression intersection &&
            union.Left.Equals(intersection.Left))
        {
            return union.Left;
        }

        return null;
    }
}

/// <summary>
/// A ∩ (A ∪ B) = A
/// </summary>
internal class SetAbsorptionIntersectionRule : ISimplificationRule
{
    public string Name => "Set Absorption Intersection";
    public int Priority => 85;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetIntersectionExpression intersection &&
            intersection.Right is SetUnionExpression union &&
            intersection.Left.Equals(union.Left))
        {
            return intersection.Left;
        }

        return null;
    }
}

#endregion

#region Complement Laws

/// <summary>
/// A ∪ ¬A = U (where U is universal set)
/// </summary>
internal class SetComplementUnionRule : ISimplificationRule
{
    public string Name => "Set Complement Union";
    public int Priority => 80;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetUnionExpression union)
        {
            if (union.Right is SetComplementExpression complement && union.Left.Equals(complement.Set))
            {
                return complement.UniversalSet;
            }

            if (union.Left is SetComplementExpression complement2 && union.Right.Equals(complement2.Set))
            {
                return complement2.UniversalSet;
            }
        }
        return null;
    }
}

/// <summary>
/// A ∩ ¬A = ∅
/// </summary>
internal class SetComplementIntersectionRule : ISimplificationRule
{
    public string Name => "Set Complement Intersection";
    public int Priority => 80;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetIntersectionExpression intersection)
        {
            if ((intersection.Right is SetComplementExpression complement && intersection.Left.Equals(complement.Set)) ||
                (intersection.Left is SetComplementExpression complement2 && intersection.Right.Equals(complement2.Set)))
            {
                return EmptySetExpression.Instance;
            }
        }
        return null;
    }
}

/// <summary>
/// ¬¬A = A
/// </summary>
internal class SetDoubleComplementRule : ISimplificationRule
{
    public string Name => "Set Double Complement";
    public int Priority => 85;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetComplementExpression complement && complement.Set is SetComplementExpression inner
            && inner.UniversalSet.Equals(complement.UniversalSet))
        {
            return inner.Set;
        }

        return null;
    }
}

#endregion

#region Difference Laws

/// <summary>
/// A \ A = ∅
/// </summary>
internal class SetDifferenceIdentityRule : ISimplificationRule
{
    public string Name => "Set Difference Identity";
    public int Priority => 90;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetDifferenceExpression diff && diff.Left.Equals(diff.Right))
        {
            return EmptySetExpression.Instance;
        }

        return null;
    }
}

/// <summary>
/// A \ ∅ = A
/// </summary>
internal class SetDifferenceEmptyRule : ISimplificationRule
{
    public string Name => "Set Difference with Empty";
    public int Priority => 95;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetDifferenceExpression diff && diff.Right is EmptySetExpression)
        {
            return diff.Left;
        }

        return null;
    }
}

#endregion

#region Subset Laws

/// <summary>
/// A ⊆ A is always true
/// </summary>
internal class SetReflexiveSubsetRule : ISimplificationRule
{
    public string Name => "Set Reflexive Subset";
    public int Priority => 100;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetSubsetExpression subset && subset.Left.Equals(subset.Right))
        {
            return Expression.Constant(1); // True
        }

        return null;
    }
}

/// <summary>
/// ∅ ⊆ A is always true
/// </summary>
internal class SetEmptySubsetRule : ISimplificationRule
{
    public string Name => "Empty Set Subset";
    public int Priority => 100;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is SetSubsetExpression subset && subset.Left is EmptySetExpression)
        {
            return Expression.Constant(1); // True
        }

        return null;
    }
}

#endregion

#region Power Set Laws

/// <summary>
/// P(∅) = {∅}
/// </summary>
internal class SetPowerSetEmptyRule : ISimplificationRule
{
    public string Name => "Power Set of Empty";
    public int Priority => 90;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is PowerSetExpression powerSet && powerSet.Set is EmptySetExpression)
        {
            return SetExpression.FiniteSet(EmptySetExpression.Instance);
        }

        return null;
    }
}

/// <summary>
/// P({a}) = {∅, {a}}
/// </summary>
internal class SetPowerSetSingletonRule : ISimplificationRule
{
    public string Name => "Power Set of Singleton";
    public int Priority => 85;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is PowerSetExpression powerSet &&
            powerSet.Set is FiniteSetExpression finite && finite.Elements.Count == 1)
        {
            var element = finite.Elements.First();
            return SetExpression.FiniteSet(
                EmptySetExpression.Instance,
                SetExpression.FiniteSet(element)
            );
        }
        return null;
    }
}

#endregion

#region Cartesian Product Laws

/// <summary>
/// A × ∅ = ∅ and ∅ × A = ∅
/// </summary>
internal class SetCartesianProductEmptyRule : ISimplificationRule
{
    public string Name => "Cartesian Product with Empty";
    public int Priority => 95;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is CartesianProductExpression product &&
            (product.Left is EmptySetExpression || product.Right is EmptySetExpression))
        {
            return EmptySetExpression.Instance;
        }

        return null;
    }
}

/// <summary>
/// A × (B ∪ C) = (A × B) ∪ (A × C)
/// </summary>
internal class SetCartesianProductDistributiveRule : ISimplificationRule
{
    public string Name => "Cartesian Product Distributive";
    public int Priority => 55;

    public Expression? TryApply(Expression expression, SimplificationContext context)
    {
        if (expression is CartesianProductExpression product && product.Right is SetUnionExpression union)
        {
            var leftProduct = new CartesianProductExpression(product.Left, union.Left);
            var rightProduct = new CartesianProductExpression(product.Left, union.Right);
            return new SetUnionExpression(leftProduct, rightProduct);
        }
        return null;
    }
}

#endregion

/// <summary>
/// Helper methods for set simplification rules
/// </summary>
internal static class SetRuleHelpers
{
    /// <summary>
    /// Gets the complexity score for set expressions to help with ordering
    /// </summary>
    public static int GetComplexity(Expression expr)
    {
        return expr switch
        {
            EmptySetExpression => 0,
            UniversalSetExpression => 1,
            FiniteSetExpression finite => finite.Elements.Count + 2,
            SymbolicSetExpression => 10,
            SetUnionExpression union => GetComplexity(union.Left) + GetComplexity(union.Right) + 1,
            SetIntersectionExpression intersection => GetComplexity(intersection.Left) + GetComplexity(intersection.Right) + 1,
            SetDifferenceExpression difference => GetComplexity(difference.Left) + GetComplexity(difference.Right) + 2,
            SetComplementExpression complement => GetComplexity(complement.Set) + 2,
            PowerSetExpression powerSet => GetComplexity(powerSet.Set) * 2,
            CartesianProductExpression product => GetComplexity(product.Left) + GetComplexity(product.Right) + 3,
            _ => 5
        };
    }
}
