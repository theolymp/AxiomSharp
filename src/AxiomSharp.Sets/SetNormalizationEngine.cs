using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Simplification;

namespace AxiomSharp.Sets;

/// <summary>
/// Advanced normalization engine for set expressions
/// Implements comprehensive pattern-based transformations and canonical forms
/// </summary>
public static class SetNormalizationEngine
{
    /// <summary>
    /// Normalizes a set expression to its canonical form using comprehensive pattern matching
    /// </summary>
    public static SetExpression Normalize(SetExpression expression, NormalizationOptions? options = null)
    {
        options ??= NormalizationOptions.Default;

        var current = expression;
        var iterations = 0;
        const int maxIterations = 100; // Prevent infinite loops

        while (iterations < maxIterations)
        {
            var normalized = ApplyNormalizationPass(current, options);

            if (normalized.Equals(current))
            {
                break; // No more changes
            }

            current = normalized;
            iterations++;
        }

        return current;
    }

    private static SetExpression ApplyNormalizationPass(SetExpression expression, NormalizationOptions options)
    {
        // Phase 1: Recursive simplification of subexpressions
        var simplified = (SetExpression)expression.Simplify();

        // Phase 2: Structural transformations
        var transformed = ApplyStructuralTransformations(simplified, options);

        // Phase 3: Canonical ordering
        var ordered = ApplyCanonicalOrdering(transformed, options);

        // Phase 4: Final pattern matching
        var final = ApplyFinalPatternMatching(ordered, options);

        return final;
    }

    private static SetExpression ApplyStructuralTransformations(SetExpression expression, NormalizationOptions options)
    {
        return expression switch
        {
            SetUnionExpression union => TransformUnion(union, options),
            SetIntersectionExpression intersection => TransformIntersection(intersection, options),
            SetDifferenceExpression difference => TransformDifference(difference, options),
            SetComplementExpression complement => TransformComplement(complement, options),
            PowerSetExpression powerSet => TransformPowerSet(powerSet, options),
            CartesianProductExpression product => TransformCartesianProduct(product, options),
            FiniteSetExpression finite => TransformFiniteSet(finite, options),
            SymbolicSetExpression symbolic => TransformSymbolicSet(symbolic, options),
            _ => expression
        };
    }

    private static SetExpression TransformUnion(SetUnionExpression union, NormalizationOptions options)
    {
        var left = ApplyStructuralTransformations(union.Left, options);
        var right = ApplyStructuralTransformations(union.Right, options);

        // Flatten nested unions: (A ∪ B) ∪ C → A ∪ B ∪ C
        if (options.FlattenAssociative && left is SetUnionExpression leftUnion)
        {
            return new SetUnionExpression(leftUnion.Left, new SetUnionExpression(leftUnion.Right, right));
        }

        // Apply distributive laws if beneficial
        if (options.ApplyDistributive)
        {
            // A ∪ (B ∩ C) → (A ∪ B) ∩ (A ∪ C) if it reduces complexity
            if (right is SetIntersectionExpression intersection && ShouldDistribute(left, intersection))
            {
                var leftDist = new SetUnionExpression(left, intersection.Left);
                var rightDist = new SetUnionExpression(left, intersection.Right);
                return new SetIntersectionExpression(leftDist, rightDist);
            }
        }

        return left == union.Left && right == union.Right ? union : new SetUnionExpression(left, right);
    }

    private static SetExpression TransformIntersection(SetIntersectionExpression intersection, NormalizationOptions options)
    {
        var left = ApplyStructuralTransformations(intersection.Left, options);
        var right = ApplyStructuralTransformations(intersection.Right, options);

        // Flatten nested intersections: (A ∩ B) ∩ C → A ∩ B ∩ C
        if (options.FlattenAssociative && left is SetIntersectionExpression leftIntersection)
        {
            return new SetIntersectionExpression(leftIntersection.Left, new SetIntersectionExpression(leftIntersection.Right, right));
        }

        // Apply distributive laws if beneficial
        if (options.ApplyDistributive)
        {
            // A ∩ (B ∪ C) → (A ∩ B) ∪ (A ∩ C) if it reduces complexity
            if (right is SetUnionExpression union && ShouldDistribute(left, union))
            {
                var leftDist = new SetIntersectionExpression(left, union.Left);
                var rightDist = new SetIntersectionExpression(left, union.Right);
                return new SetUnionExpression(leftDist, rightDist);
            }
        }

        return left == intersection.Left && right == intersection.Right ? intersection : new SetIntersectionExpression(left, right);
    }

    private static SetExpression TransformDifference(SetDifferenceExpression difference, NormalizationOptions options)
    {
        var left = ApplyStructuralTransformations(difference.Left, options);
        var right = ApplyStructuralTransformations(difference.Right, options);

        // Convert difference to intersection with complement if requested
        if (options.ConvertDifferenceToComplement)
        {
            var universal = SetExpression.Universal(Expression.Variable("Universe"));
            var complement = new SetComplementExpression(right, universal);
            return new SetIntersectionExpression(left, complement);
        }

        return left == difference.Left && right == difference.Right ? difference : new SetDifferenceExpression(left, right);
    }

    private static SetExpression TransformComplement(SetComplementExpression complement, NormalizationOptions options)
    {
        var set = ApplyStructuralTransformations(complement.Set, options);
        var universal = ApplyStructuralTransformations(complement.UniversalSet, options);

        // Apply De Morgan's laws
        if (options.ApplyDeMorgan)
        {
            if (set is SetUnionExpression union)
            {
                // ¬(A ∪ B) = ¬A ∩ ¬B
                var leftComp = new SetComplementExpression(union.Left, universal);
                var rightComp = new SetComplementExpression(union.Right, universal);
                return new SetIntersectionExpression(leftComp, rightComp);
            }

            if (set is SetIntersectionExpression intersection)
            {
                // ¬(A ∩ B) = ¬A ∪ ¬B
                var leftComp = new SetComplementExpression(intersection.Left, universal);
                var rightComp = new SetComplementExpression(intersection.Right, universal);
                return new SetUnionExpression(leftComp, rightComp);
            }
        }

        return set == complement.Set && universal == complement.UniversalSet ? complement : new SetComplementExpression(set, universal);
    }

    private static SetExpression TransformPowerSet(PowerSetExpression powerSet, NormalizationOptions options)
    {
        var set = ApplyStructuralTransformations(powerSet.Set, options);
        return set == powerSet.Set ? powerSet : new PowerSetExpression(set);
    }

    private static SetExpression TransformCartesianProduct(CartesianProductExpression product, NormalizationOptions options)
    {
        var left = ApplyStructuralTransformations(product.Left, options);
        var right = ApplyStructuralTransformations(product.Right, options);

        // Distribute over unions if beneficial
        if (options.ApplyDistributive && right is SetUnionExpression union)
        {
            // A × (B ∪ C) = (A × B) ∪ (A × C)
            var leftProduct = new CartesianProductExpression(left, union.Left);
            var rightProduct = new CartesianProductExpression(left, union.Right);
            return new SetUnionExpression(leftProduct, rightProduct);
        }

        return left == product.Left && right == product.Right ? product : new CartesianProductExpression(left, right);
    }

    private static SetExpression TransformFiniteSet(FiniteSetExpression finite, NormalizationOptions options)
    {
        // Simplify and normalize elements
        var normalizedElements = finite.Elements
            .Select(e => e.Simplify())
            .Where(e => options.RemoveRedundantElements ? !IsRedundantElement(e, finite.Elements) : true)
            .OrderBy(e => GetElementComplexity(e))
            .ToImmutableHashSet();

        // Convert empty finite set to EmptySetExpression
        if (normalizedElements.Count == 0)
        {
            return EmptySetExpression.Instance;
        }

        return normalizedElements.SetEquals(finite.Elements) ? finite : new FiniteSetExpression(normalizedElements);
    }

    private static SetExpression TransformSymbolicSet(SymbolicSetExpression symbolic, NormalizationOptions options)
    {
        var simplifiedPredicate = symbolic.Predicate.Simplify();

        // Handle always true/false predicates
        if (IsAlwaysTruePredicate(simplifiedPredicate))
        {
            return SetExpression.Universal(Expression.Variable("Universe"));
        }

        if (IsAlwaysFalsePredicate(simplifiedPredicate))
        {
            return EmptySetExpression.Instance;
        }

        return simplifiedPredicate == symbolic.Predicate ? symbolic : new SymbolicSetExpression(symbolic.VariableExpr, simplifiedPredicate);
    }

    private static SetExpression ApplyCanonicalOrdering(SetExpression expression, NormalizationOptions options)
    {
        if (!options.ApplyCanonicalOrdering)
        {
            return expression;
        }

        return expression switch
        {
            SetUnionExpression union => OrderCommutativeOperation(union, (l, r) => new SetUnionExpression(l, r)),
            SetIntersectionExpression intersection => OrderCommutativeOperation(intersection, (l, r) => new SetIntersectionExpression(l, r)),
            _ => expression
        };
    }

    private static SetExpression OrderCommutativeOperation(
        Expression binaryExpr,
        Func<SetExpression, SetExpression, SetExpression> constructor)
    {
        var (left, right) = binaryExpr switch
        {
            SetUnionExpression union => (union.Left, union.Right),
            SetIntersectionExpression intersection => (intersection.Left, intersection.Right),
            _ => throw new ArgumentException("Not a binary set operation")
        };

        // Order by complexity (simpler expressions first)
        var leftComplexity = GetSetComplexity(left);
        var rightComplexity = GetSetComplexity(right);

        if (rightComplexity < leftComplexity)
        {
            return constructor(right, left);
        }

        // If same complexity, order lexicographically
        if (leftComplexity == rightComplexity)
        {
            var leftStr = ExpressionText.Key(left);
            var rightStr = ExpressionText.Key(right);
            if (string.Compare(leftStr, rightStr, StringComparison.Ordinal) > 0)
            {
                return constructor(right, left);
            }
        }

        return constructor(left, right);
    }

    private static SetExpression ApplyFinalPatternMatching(SetExpression expression, NormalizationOptions options)
    {
        var matches = SetPatternMatcher.FindMatches(expression);

        // Apply the best available transformation
        var applicableMatches = matches
            .Where(m => options.MaxPatternComplexity >= m.Complexity)
            .OrderBy(m => m.Complexity)
            .ThenBy(m => GetSetComplexity((SetExpression)m.TransformedExpression));

        var bestMatch = applicableMatches.FirstOrDefault();

        return bestMatch?.TransformedExpression as SetExpression ?? expression;
    }

    #region Helper Methods

    private static bool ShouldDistribute(SetExpression factor, SetExpression target)
    {
        // Distribute if it reduces overall complexity
        var originalComplexity = GetSetComplexity(factor) + GetSetComplexity(target);
        var distributedComplexity = EstimateDistributedComplexity(factor, target);
        return distributedComplexity < originalComplexity;
    }

    private static int EstimateDistributedComplexity(SetExpression factor, SetExpression target)
    {
        // Rough estimate - in practice, this would be more sophisticated
        return GetSetComplexity(factor) * 2 + GetSetComplexity(target);
    }

    private static int GetSetComplexity(SetExpression expression)
    {
        return expression switch
        {
            EmptySetExpression => 1,
            UniversalSetExpression => 2,
            FiniteSetExpression finite => finite.Elements.Count + 1,
            SymbolicSetExpression => 10,
            SetUnionExpression union => GetSetComplexity(union.Left) + GetSetComplexity(union.Right) + 1,
            SetIntersectionExpression intersection => GetSetComplexity(intersection.Left) + GetSetComplexity(intersection.Right) + 1,
            SetDifferenceExpression difference => GetSetComplexity(difference.Left) + GetSetComplexity(difference.Right) + 2,
            SetComplementExpression complement => GetSetComplexity(complement.Set) + GetSetComplexity(complement.UniversalSet) + 2,
            PowerSetExpression powerSet => GetSetComplexity(powerSet.Set) * 2,
            CartesianProductExpression product => GetSetComplexity(product.Left) + GetSetComplexity(product.Right) + 3,
            _ => 5
        };
    }

    private static int GetElementComplexity(Expression element)
    {
        return element switch
        {
            ConstantExpression => 1,
            VariableExpression => 2,
            _ => ExpressionText.Key(element).Length // Rough heuristic
        };
    }

    private static bool IsRedundantElement(Expression element, ImmutableHashSet<Expression> allElements)
    {
        // Check if this element is redundant (e.g., appears multiple times)
        return allElements.Count(e => e.Equals(element)) > 1;
    }

    private static bool IsAlwaysTruePredicate(Expression predicate)
    {
        return predicate is ConstantExpression constant &&
               constant.Value.Equals(Core.NumberSystems.Rational.One);
    }

    private static bool IsAlwaysFalsePredicate(Expression predicate)
    {
        return predicate is ConstantExpression constant &&
               constant.Value.Equals(Core.NumberSystems.Rational.Zero);
    }

    #endregion
}

/// <summary>
/// Configuration options for set normalization
/// </summary>
/// <param name="FlattenAssociative">Flatten nested unions/intersections.</param>
/// <param name="ApplyDistributive">Apply the distributive laws.</param>
/// <param name="ApplyDeMorgan">Apply De Morgan's laws.</param>
/// <param name="ConvertDifferenceToComplement">Rewrite $A \setminus B$ as $A \cap B^c$.</param>
/// <param name="ApplyCanonicalOrdering">Sort operands into a canonical order.</param>
/// <param name="RemoveRedundantElements">Remove duplicate and redundant operands.</param>
/// <param name="MaxPatternComplexity">Highest <see cref="PatternComplexity"/> that may be applied.</param>
public record NormalizationOptions(
    bool FlattenAssociative = true,
    bool ApplyDistributive = true,
    bool ApplyDeMorgan = true,
    bool ConvertDifferenceToComplement = false,
    bool ApplyCanonicalOrdering = true,
    bool RemoveRedundantElements = true,
    PatternComplexity MaxPatternComplexity = PatternComplexity.Medium
)
{
    /// <summary>Default options: all transformations except difference-to-complement conversion, complexity up to <see cref="PatternComplexity.Medium"/>.</summary>
    public static NormalizationOptions Default => new();

    /// <summary>Only flattening, canonical ordering and redundancy removal; patterns up to <see cref="PatternComplexity.Simple"/>.</summary>
    public static NormalizationOptions Conservative => new(
        FlattenAssociative: true,
        ApplyDistributive: false,
        ApplyDeMorgan: false,
        ConvertDifferenceToComplement: false,
        ApplyCanonicalOrdering: true,
        RemoveRedundantElements: true,
        MaxPatternComplexity: PatternComplexity.Simple
    );

    /// <summary>Every transformation enabled (including difference-to-complement) with patterns up to <see cref="PatternComplexity.Complex"/>.</summary>
    public static NormalizationOptions Aggressive => new(
        FlattenAssociative: true,
        ApplyDistributive: true,
        ApplyDeMorgan: true,
        ConvertDifferenceToComplement: true,
        ApplyCanonicalOrdering: true,
        RemoveRedundantElements: true,
        MaxPatternComplexity: PatternComplexity.Complex
    );
}

/// <summary>
/// Utility methods for working with normalized set expressions
/// </summary>
public static class SetNormalizationUtilities
{
    /// <summary>
    /// Checks if two set expressions are equivalent after normalization
    /// </summary>
    public static bool AreNormalizedEquivalent(SetExpression left, SetExpression right)
    {
        var normalizedLeft = SetNormalizationEngine.Normalize(left);
        var normalizedRight = SetNormalizationEngine.Normalize(right);
        return normalizedLeft.Equals(normalizedRight);
    }

    /// <summary>
    /// Finds the simplest equivalent form of a set expression
    /// </summary>
    public static SetExpression FindSimplestForm(SetExpression expression)
    {
        var conservative = SetNormalizationEngine.Normalize(expression, NormalizationOptions.Conservative);
        var aggressive = SetNormalizationEngine.Normalize(expression, NormalizationOptions.Aggressive);

        var analysis = SetExpressionAnalyzer.Analyze(expression);
        var conservativeAnalysis = SetExpressionAnalyzer.Analyze(conservative);
        var aggressiveAnalysis = SetExpressionAnalyzer.Analyze(aggressive);

        // Choose the form with lowest complexity
        if (aggressiveAnalysis.Complexity <= conservativeAnalysis.Complexity)
        {
            return aggressive;
        }
        else
        {
            return conservative;
        }
    }

    /// <summary>
    /// Generates a comprehensive report of all available transformations
    /// </summary>
    public static SetTransformationReport GenerateTransformationReport(SetExpression expression)
    {
        var analysis = SetExpressionAnalyzer.Analyze(expression);
        var conservative = SetNormalizationEngine.Normalize(expression, NormalizationOptions.Conservative);
        var aggressive = SetNormalizationEngine.Normalize(expression, NormalizationOptions.Aggressive);

        var patterns = SetPatternMatcher.FindMatches(expression).ToList();

        return new SetTransformationReport(
            expression,
            analysis,
            conservative,
            aggressive,
            patterns
        );
    }
}

/// <summary>
/// Comprehensive report of available transformations for a set expression
/// </summary>
/// <param name="OriginalExpression">The analysed expression.</param>
/// <param name="Analysis">Structural analysis of the expression.</param>
/// <param name="ConservativeNormalization">Result of normalizing with <see cref="NormalizationOptions.Conservative"/>.</param>
/// <param name="AggressiveNormalization">Result of normalizing with <see cref="NormalizationOptions.Aggressive"/>.</param>
/// <param name="AvailablePatterns">All patterns that match the expression.</param>
public partial record SetTransformationReport(
    SetExpression OriginalExpression,
    SetAnalysisResult Analysis,
    SetExpression ConservativeNormalization,
    SetExpression AggressiveNormalization,
    IReadOnlyList<PatternMatch> AvailablePatterns
);
