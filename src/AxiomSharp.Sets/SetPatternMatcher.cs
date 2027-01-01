using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Simplification;

namespace AxiomSharp.Sets;

/// <summary>
/// Advanced pattern matching engine for set expressions
/// Provides sophisticated pattern recognition for set theory operations
/// </summary>
public static class SetPatternMatcher
{
    /// <summary>
    /// Matches patterns in set expressions and returns transformation suggestions
    /// </summary>
    public static IEnumerable<PatternMatch> FindMatches(SetExpression expression)
    {
        return expression switch
        {
            SetUnionExpression union => AnalyzeUnion(union),
            SetIntersectionExpression intersection => AnalyzeIntersection(intersection),
            SetDifferenceExpression difference => AnalyzeDifference(difference),
            SetComplementExpression complement => AnalyzeComplement(complement),
            FiniteSetExpression finite => AnalyzeFiniteSet(finite),
            SymbolicSetExpression symbolic => AnalyzeSymbolicSet(symbolic),
            PowerSetExpression powerSet => AnalyzePowerSet(powerSet),
            CartesianProductExpression product => AnalyzeCartesianProduct(product),
            _ => Enumerable.Empty<PatternMatch>()
        };
    }

    private static IEnumerable<PatternMatch> AnalyzeUnion(SetUnionExpression union)
    {
        var matches = new List<PatternMatch>();

        // Identity with empty set: A ∪ ∅ = A
        if (union.Left is EmptySetExpression || union.Right is EmptySetExpression)
        {
            matches.Add(new PatternMatch(
                "Union with Empty Set",
                union,
                union.Left is EmptySetExpression ? union.Right : union.Left,
                PatternComplexity.Simple,
                "A ∪ ∅ = A"
            ));
        }

        // Idempotent: A ∪ A = A
        if (union.Left.Equals(union.Right))
        {
            matches.Add(new PatternMatch(
                "Idempotent Union",
                union,
                union.Left,
                PatternComplexity.Simple,
                "A ∪ A = A"
            ));
        }

        // Domination with universal set: A ∪ U = U
        if (union.Left is UniversalSetExpression || union.Right is UniversalSetExpression)
        {
            var universal = union.Left is UniversalSetExpression ? union.Left : union.Right;
            matches.Add(new PatternMatch(
                "Union with Universal Set",
                union,
                universal,
                PatternComplexity.Simple,
                "A ∪ U = U"
            ));
        }

        // Complement: A ∪ ¬A = U
        if (IsComplementPair(union.Left, union.Right))
        {
            var universalSet = GetUniversalSetFromComplement(union);
            if (universalSet != null)
            {
                matches.Add(new PatternMatch(
                    "Union with Complement",
                    union,
                    universalSet,
                    PatternComplexity.Medium,
                    "A ∪ ¬A = U"
                ));
            }
        }

        // Absorption: A ∪ (A ∩ B) = A
        if (union.Right is SetIntersectionExpression intersection &&
            (union.Left.Equals(intersection.Left) || union.Left.Equals(intersection.Right)))
        {
            matches.Add(new PatternMatch(
                "Absorption Union",
                union,
                union.Left,
                PatternComplexity.Medium,
                "A ∪ (A ∩ B) = A"
            ));
        }

        // Distributive patterns: look for factorization opportunities
        matches.AddRange(FindDistributivePatterns(union));

        return matches;
    }

    private static IEnumerable<PatternMatch> AnalyzeIntersection(SetIntersectionExpression intersection)
    {
        var matches = new List<PatternMatch>();

        // Domination with empty set: A ∩ ∅ = ∅
        if (intersection.Left is EmptySetExpression || intersection.Right is EmptySetExpression)
        {
            matches.Add(new PatternMatch(
                "Intersection with Empty Set",
                intersection,
                EmptySetExpression.Instance,
                PatternComplexity.Simple,
                "A ∩ ∅ = ∅"
            ));
        }

        // Idempotent: A ∩ A = A
        if (intersection.Left.Equals(intersection.Right))
        {
            matches.Add(new PatternMatch(
                "Idempotent Intersection",
                intersection,
                intersection.Left,
                PatternComplexity.Simple,
                "A ∩ A = A"
            ));
        }

        // Identity with universal set: A ∩ U = A
        if (intersection.Left is UniversalSetExpression || intersection.Right is UniversalSetExpression)
        {
            var nonUniversal = intersection.Left is UniversalSetExpression ? intersection.Right : intersection.Left;
            matches.Add(new PatternMatch(
                "Intersection with Universal Set",
                intersection,
                nonUniversal,
                PatternComplexity.Simple,
                "A ∩ U = A"
            ));
        }

        // Complement: A ∩ ¬A = ∅
        if (IsComplementPair(intersection.Left, intersection.Right))
        {
            matches.Add(new PatternMatch(
                "Intersection with Complement",
                intersection,
                EmptySetExpression.Instance,
                PatternComplexity.Medium,
                "A ∩ ¬A = ∅"
            ));
        }

        // Absorption: A ∩ (A ∪ B) = A
        if (intersection.Right is SetUnionExpression union &&
            (intersection.Left.Equals(union.Left) || intersection.Left.Equals(union.Right)))
        {
            matches.Add(new PatternMatch(
                "Absorption Intersection",
                intersection,
                intersection.Left,
                PatternComplexity.Medium,
                "A ∩ (A ∪ B) = A"
            ));
        }

        return matches;
    }

    private static IEnumerable<PatternMatch> AnalyzeDifference(SetDifferenceExpression difference)
    {
        var matches = new List<PatternMatch>();

        // A \ A = ∅
        if (difference.Left.Equals(difference.Right))
        {
            matches.Add(new PatternMatch(
                "Set Difference Identity",
                difference,
                EmptySetExpression.Instance,
                PatternComplexity.Simple,
                "A \\ A = ∅"
            ));
        }

        // A \ ∅ = A
        if (difference.Right is EmptySetExpression)
        {
            matches.Add(new PatternMatch(
                "Difference with Empty Set",
                difference,
                difference.Left,
                PatternComplexity.Simple,
                "A \\ ∅ = A"
            ));
        }

        // ∅ \ A = ∅
        if (difference.Left is EmptySetExpression)
        {
            matches.Add(new PatternMatch(
                "Empty Set Difference",
                difference,
                EmptySetExpression.Instance,
                PatternComplexity.Simple,
                "∅ \\ A = ∅"
            ));
        }

        return matches;
    }

    private static IEnumerable<PatternMatch> AnalyzeComplement(SetComplementExpression complement)
    {
        var matches = new List<PatternMatch>();

        // Double complement: ¬¬A = A
        if (complement.Set is SetComplementExpression innerComplement
            && innerComplement.UniversalSet.Equals(complement.UniversalSet))
        {
            matches.Add(new PatternMatch(
                "Double Complement",
                complement,
                innerComplement.Set,
                PatternComplexity.Simple,
                "¬¬A = A"
            ));
        }

        // De Morgan's Laws
        if (complement.Set is SetUnionExpression union)
        {
            var leftComplement = new SetComplementExpression(union.Left, complement.UniversalSet);
            var rightComplement = new SetComplementExpression(union.Right, complement.UniversalSet);
            var result = new SetIntersectionExpression(leftComplement, rightComplement);

            matches.Add(new PatternMatch(
                "De Morgan's Law (Union)",
                complement,
                result,
                PatternComplexity.Medium,
                "¬(A ∪ B) = ¬A ∩ ¬B"
            ));
        }

        if (complement.Set is SetIntersectionExpression intersection)
        {
            var leftComplement = new SetComplementExpression(intersection.Left, complement.UniversalSet);
            var rightComplement = new SetComplementExpression(intersection.Right, complement.UniversalSet);
            var result = new SetUnionExpression(leftComplement, rightComplement);

            matches.Add(new PatternMatch(
                "De Morgan's Law (Intersection)",
                complement,
                result,
                PatternComplexity.Medium,
                "¬(A ∩ B) = ¬A ∪ ¬B"
            ));
        }

        return matches;
    }

    private static IEnumerable<PatternMatch> AnalyzeFiniteSet(FiniteSetExpression finite)
    {
        var matches = new List<PatternMatch>();

        // Empty finite set
        if (finite.Elements.Count == 0)
        {
            matches.Add(new PatternMatch(
                "Empty Finite Set",
                finite,
                EmptySetExpression.Instance,
                PatternComplexity.Simple,
                "{} = ∅"
            ));
        }

        // Duplicate elements in finite set
        var distinctElements = finite.Elements.Distinct().ToImmutableHashSet();
        if (distinctElements.Count < finite.Elements.Count)
        {
            matches.Add(new PatternMatch(
                "Remove Duplicate Elements",
                finite,
                new FiniteSetExpression(distinctElements),
                PatternComplexity.Simple,
                "Sets contain only unique elements"
            ));
        }

        return matches;
    }

    private static IEnumerable<PatternMatch> AnalyzeSymbolicSet(SymbolicSetExpression symbolic)
    {
        var matches = new List<PatternMatch>();

        // Look for always true or always false predicates
        if (IsAlwaysTruePredicate(symbolic.Predicate))
        {
            matches.Add(new PatternMatch(
                "Universal Set from Always True Predicate",
                symbolic,
                SetExpression.Universal(Expression.Variable("Universe")),
                PatternComplexity.Medium,
                "{x | True} = U"
            ));
        }

        if (IsAlwaysFalsePredicate(symbolic.Predicate))
        {
            matches.Add(new PatternMatch(
                "Empty Set from Always False Predicate",
                symbolic,
                EmptySetExpression.Instance,
                PatternComplexity.Medium,
                "{x | False} = ∅"
            ));
        }

        return matches;
    }

    private static IEnumerable<PatternMatch> AnalyzePowerSet(PowerSetExpression powerSet)
    {
        var matches = new List<PatternMatch>();

        // P(∅) = {∅}
        if (powerSet.Set is EmptySetExpression)
        {
            matches.Add(new PatternMatch(
                "Power Set of Empty Set",
                powerSet,
                SetExpression.FiniteSet(EmptySetExpression.Instance),
                PatternComplexity.Simple,
                "P(∅) = {∅}"
            ));
        }

        // P({a}) = {∅, {a}}
        if (powerSet.Set is FiniteSetExpression finite && finite.Elements.Count == 1)
        {
            var element = finite.Elements.First();
            var result = SetExpression.FiniteSet(
                EmptySetExpression.Instance,
                SetExpression.FiniteSet(element)
            );
            matches.Add(new PatternMatch(
                "Power Set of Singleton",
                powerSet,
                result,
                PatternComplexity.Medium,
                "P({a}) = {∅, {a}}"
            ));
        }

        return matches;
    }

    private static IEnumerable<PatternMatch> AnalyzeCartesianProduct(CartesianProductExpression product)
    {
        var matches = new List<PatternMatch>();

        // A × ∅ = ∅ and ∅ × A = ∅
        if (product.Left is EmptySetExpression || product.Right is EmptySetExpression)
        {
            matches.Add(new PatternMatch(
                "Cartesian Product with Empty Set",
                product,
                EmptySetExpression.Instance,
                PatternComplexity.Simple,
                "A × ∅ = ∅"
            ));
        }

        // Distributive: A × (B ∪ C) = (A × B) ∪ (A × C)
        if (product.Right is SetUnionExpression union)
        {
            var leftProduct = new CartesianProductExpression(product.Left, union.Left);
            var rightProduct = new CartesianProductExpression(product.Left, union.Right);
            var result = new SetUnionExpression(leftProduct, rightProduct);

            matches.Add(new PatternMatch(
                "Cartesian Product Distributive",
                product,
                result,
                PatternComplexity.Medium,
                "A × (B ∪ C) = (A × B) ∪ (A × C)"
            ));
        }

        return matches;
    }

    private static IEnumerable<PatternMatch> FindDistributivePatterns(SetUnionExpression union)
    {
        var matches = new List<PatternMatch>();

        // Look for common factors in intersections: (A ∩ B) ∪ (A ∩ C) = A ∩ (B ∪ C)
        if (union.Left is SetIntersectionExpression leftIntersection &&
            union.Right is SetIntersectionExpression rightIntersection)
        {
            if (leftIntersection.Left.Equals(rightIntersection.Left))
            {
                // (A ∩ B) ∪ (A ∩ C) = A ∩ (B ∪ C)
                var commonFactor = leftIntersection.Left;
                var factorizedUnion = new SetUnionExpression(leftIntersection.Right, rightIntersection.Right);
                var result = new SetIntersectionExpression(commonFactor, factorizedUnion);

                matches.Add(new PatternMatch(
                    "Factorize Common Intersection",
                    union,
                    result,
                    PatternComplexity.Complex,
                    "(A ∩ B) ∪ (A ∩ C) = A ∩ (B ∪ C)"
                ));
            }
            else if (leftIntersection.Right.Equals(rightIntersection.Right))
            {
                // (A ∩ C) ∪ (B ∩ C) = (A ∪ B) ∩ C
                var commonFactor = leftIntersection.Right;
                var factorizedUnion = new SetUnionExpression(leftIntersection.Left, rightIntersection.Left);
                var result = new SetIntersectionExpression(factorizedUnion, commonFactor);

                matches.Add(new PatternMatch(
                    "Factorize Common Intersection",
                    union,
                    result,
                    PatternComplexity.Complex,
                    "(A ∩ C) ∪ (B ∩ C) = (A ∪ B) ∩ C"
                ));
            }
        }

        return matches;
    }

    private static bool IsComplementPair(SetExpression left, SetExpression right)
    {
        return (left is SetComplementExpression complement && complement.Set.Equals(right)) ||
               (right is SetComplementExpression complement2 && complement2.Set.Equals(left));
    }

    private static SetExpression? GetUniversalSetFromComplement(SetUnionExpression union)
    {
        if (union.Left is SetComplementExpression complement)
        {
            return complement.UniversalSet;
        }

        if (union.Right is SetComplementExpression complement2)
        {
            return complement2.UniversalSet;
        }

        return null;
    }

    private static bool IsAlwaysTruePredicate(Expression predicate)
    {
        // Simplified check - in a full implementation, this would be more sophisticated
        return predicate is ConstantExpression constant && constant.Value.Equals(Core.NumberSystems.Rational.One);
    }

    private static bool IsAlwaysFalsePredicate(Expression predicate)
    {
        // Simplified check - in a full implementation, this would be more sophisticated
        return predicate is ConstantExpression constant && constant.Value.Equals(Core.NumberSystems.Rational.Zero);
    }
}

/// <summary>
/// Represents a pattern match found in a set expression
/// </summary>
/// <param name="PatternName">Name of the matched pattern.</param>
/// <param name="OriginalExpression">The analysed expression.</param>
/// <param name="TransformedExpression">The expression after applying the pattern.</param>
/// <param name="Complexity">Complexity class of the transformation.</param>
/// <param name="Description">Human-readable description of the transformation.</param>
public record PatternMatch(
    string PatternName,
    Expression OriginalExpression,
    Expression TransformedExpression,
    PatternComplexity Complexity,
    string Description
);

/// <summary>
/// Indicates the complexity level of a pattern transformation
/// </summary>
public enum PatternComplexity
{
    /// <summary>Basic identities and trivial simplifications.</summary>
    Simple,
    /// <summary>Single-step algebraic transformations.</summary>
    Medium,
    /// <summary>Multi-step or sophisticated transformations.</summary>
    Complex
}

/// <summary>
/// Specialized set expression analyzer for advanced pattern recognition
/// </summary>
public static class SetExpressionAnalyzer
{
    /// <summary>
    /// Analyzes a set expression for structural properties and optimization opportunities
    /// </summary>
    public static SetAnalysisResult Analyze(SetExpression expression)
    {
        var complexity = CalculateComplexity(expression);
        var patterns = SetPatternMatcher.FindMatches(expression).ToList();
        var variables = expression.GetVariables();
        var isNormalized = IsInNormalForm(expression);

        return new SetAnalysisResult(
            expression,
            complexity,
            patterns,
            variables,
            isNormalized,
            CalculateDepth(expression),
            CountOperations(expression)
        );
    }

    private static int CalculateComplexity(Expression expression)
    {
        return expression switch
        {
            EmptySetExpression => 1,
            UniversalSetExpression => 1,
            FiniteSetExpression finite => finite.Elements.Count + 1,
            SymbolicSetExpression => 10,
            SetUnionExpression union => CalculateComplexity(union.Left) + CalculateComplexity(union.Right) + 1,
            SetIntersectionExpression intersection => CalculateComplexity(intersection.Left) + CalculateComplexity(intersection.Right) + 1,
            SetDifferenceExpression difference => CalculateComplexity(difference.Left) + CalculateComplexity(difference.Right) + 1,
            SetComplementExpression complement => CalculateComplexity(complement.Set) + CalculateComplexity(complement.UniversalSet) + 1,
            PowerSetExpression powerSet => CalculateComplexity(powerSet.Set) * 2,
            CartesianProductExpression product => CalculateComplexity(product.Left) + CalculateComplexity(product.Right) + 2,
            _ => 5
        };
    }

    private static bool IsInNormalForm(SetExpression expression)
    {
        // A set expression is in normal form if:
        // 1. No redundant operations (like A ∪ A)
        // 2. Operations are ordered consistently
        // 3. Constants are simplified
        // 4. No double complements

        return expression switch
        {
            SetUnionExpression union => !union.Left.Equals(union.Right) && IsInNormalForm(union.Left) && IsInNormalForm(union.Right),
            SetIntersectionExpression intersection => !intersection.Left.Equals(intersection.Right) && IsInNormalForm(intersection.Left) && IsInNormalForm(intersection.Right),
            SetComplementExpression complement => !(complement.Set is SetComplementExpression) && IsInNormalForm(complement.Set),
            _ => true
        };
    }

    private static int CalculateDepth(Expression expression)
    {
        return expression switch
        {
            EmptySetExpression or UniversalSetExpression => 0,
            FiniteSetExpression finite => finite.Elements.Select(e => CalculateDepth(e)).DefaultIfEmpty(0).Max() + 1,
            SetUnionExpression union => Math.Max(CalculateDepth(union.Left), CalculateDepth(union.Right)) + 1,
            SetIntersectionExpression intersection => Math.Max(CalculateDepth(intersection.Left), CalculateDepth(intersection.Right)) + 1,
            SetDifferenceExpression difference => Math.Max(CalculateDepth(difference.Left), CalculateDepth(difference.Right)) + 1,
            SetComplementExpression complement => Math.Max(CalculateDepth(complement.Set), CalculateDepth(complement.UniversalSet)) + 1,
            PowerSetExpression powerSet => CalculateDepth(powerSet.Set) + 1,
            CartesianProductExpression product => Math.Max(CalculateDepth(product.Left), CalculateDepth(product.Right)) + 1,
            _ => 0
        };
    }

    private static int CountOperations(Expression expression)
    {
        return expression switch
        {
            EmptySetExpression or UniversalSetExpression => 0,
            FiniteSetExpression finite => finite.Elements.Sum(e => CountOperations(e)),
            SetUnionExpression union => CountOperations(union.Left) + CountOperations(union.Right) + 1,
            SetIntersectionExpression intersection => CountOperations(intersection.Left) + CountOperations(intersection.Right) + 1,
            SetDifferenceExpression difference => CountOperations(difference.Left) + CountOperations(difference.Right) + 1,
            SetComplementExpression complement => CountOperations(complement.Set) + CountOperations(complement.UniversalSet) + 1,
            PowerSetExpression powerSet => CountOperations(powerSet.Set) + 1,
            CartesianProductExpression product => CountOperations(product.Left) + CountOperations(product.Right) + 1,
            _ => 0
        };
    }
}

/// <summary>
/// Results of analyzing a set expression
/// </summary>
/// <param name="Expression">The analysed set expression.</param>
/// <param name="Complexity">Heuristic complexity score of the expression.</param>
/// <param name="Patterns">The patterns that match.</param>
/// <param name="Variables">The variables occurring in the expression.</param>
/// <param name="IsInNormalForm">Whether the expression is already in normal form.</param>
/// <param name="Depth">Nesting depth of the expression tree.</param>
/// <param name="OperationCount">Number of set operations in the tree.</param>
public partial record SetAnalysisResult(
    SetExpression Expression,
    int Complexity,
    IReadOnlyList<PatternMatch> Patterns,
    ImmutableHashSet<string> Variables,
    bool IsInNormalForm,
    int Depth,
    int OperationCount
);
