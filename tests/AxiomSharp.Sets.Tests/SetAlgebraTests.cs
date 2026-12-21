using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Sets;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Sets.Tests;

/// <summary>
/// Tests for Set Theory
/// </summary>
public class SetAlgebraTests
{
    [Fact]
    public void BasicSetOperations_ShouldWork()
    {
        // Arrange
        var setA = new HashSet<int> { 1, 2, 3 };
        var setB = new HashSet<int> { 3, 4, 5 };

        // Act & Assert - Basic operations.3

        // Union: A ∪ B = {x | x ∈ A ∨ x ∈ B}
        var union = setA.Union(setB);
        union.Should().BeEquivalentTo(new[] { 1, 2, 3, 4, 5 });

        // Intersection: A ∩ B = {x | x ∈ A ∧ x ∈ B}
        var intersection = setA.Intersect(setB);
        intersection.Should().BeEquivalentTo(new[] { 3 });

        // Difference: A \ B = {x | x ∈ A ∧ x ∉ B}
        var difference = setA.Except(setB);
        difference.Should().BeEquivalentTo(new[] { 1, 2 });

        // Symmetric difference: A Δ B = (A \ B) ∪ (B \ A)
        var symmetricDiff = setA.Except(setB).Union(setB.Except(setA));
        symmetricDiff.Should().BeEquivalentTo(new[] { 1, 2, 4, 5 });
    }

    [Fact]
    public void CommutativeLaws_ShouldHold()
    {
        // Arrange
        var setA = new HashSet<string> { "a", "b", "c" };
        var setB = new HashSet<string> { "c", "d", "e" };

        // Act & Assert - Commutative laws: A ∪ B = B ∪ A, A ∩ B = B ∩ A
        var isCommutative = SetAlgebra.VerifyCommutativeLaw(setA, setB);
        isCommutative.Should().BeTrue();

        // Verify manually
        var unionAB = setA.Union(setB);
        var unionBA = setB.Union(setA);
        var intersectionAB = setA.Intersect(setB);
        var intersectionBA = setB.Intersect(setA);

        unionAB.Should().BeEquivalentTo(unionBA);
        intersectionAB.Should().BeEquivalentTo(intersectionBA);
    }

    [Fact]
    public void AssociativeLaws_ShouldHold()
    {
        // Arrange
        var setA = new HashSet<int> { 1, 2 };
        var setB = new HashSet<int> { 2, 3 };
        var setC = new HashSet<int> { 3, 4 };

        // Act & Assert - Associative laws: (A ∪ B) ∪ C = A ∪ (B ∪ C)
        var isAssociative = SetAlgebra.VerifyAssociativeLaw(setA, setB, setC);
        isAssociative.Should().BeTrue();

        // Verify manually
        var leftUnion = setA.Union(setB).Union(setC);
        var rightUnion = setA.Union(setB.Union(setC));
        leftUnion.Should().BeEquivalentTo(rightUnion);
    }

    [Fact]
    public void DistributiveLaws_ShouldHold()
    {
        // Arrange
        var setA = new HashSet<char> { 'a', 'b' };
        var setB = new HashSet<char> { 'b', 'c' };
        var setC = new HashSet<char> { 'c', 'd' };

        // Act & Assert - Distributive laws: A ∩ (B ∪ C) = (A ∩ B) ∪ (A ∩ C)
        var isDistributive = SetAlgebra.VerifyDistributiveLaw(setA, setB, setC);
        isDistributive.Should().BeTrue();

        // Verify manually
        var leftSide = setA.Intersect(setB.Union(setC));
        var rightSide = setA.Intersect(setB).Union(setA.Intersect(setC));
        leftSide.Should().BeEquivalentTo(rightSide);
    }

    [Fact]
    public void DeMorganLaws_ShouldHold()
    {
        // Arrange
        var universalSet = new HashSet<int> { 1, 2, 3, 4, 5, 6 };
        var setA = new HashSet<int> { 1, 2, 3 };
        var setB = new HashSet<int> { 3, 4, 5 };

        // Act & Assert - De Morgan's laws
        var isDeMorgan = SetAlgebra.VerifyDeMorganLaw(setA, setB, universalSet);
        isDeMorgan.Should().BeTrue();

        // Verify manually: ‾(A ∩ B) = Ā ∪ B̄
        var complementA = universalSet.Except(setA);
        var complementB = universalSet.Except(setB);
        var complementIntersection = universalSet.Except(setA.Intersect(setB));
        var unionComplements = complementA.Union(complementB);

        complementIntersection.Should().BeEquivalentTo(unionComplements);
    }

    [Fact]
    public void AbsorptionLaws_ShouldHold()
    {
        // Arrange
        var setA = new HashSet<double> { 1.0, 2.0, 3.0 };
        var setB = new HashSet<double> { 2.0, 3.0, 4.0 };

        // Act & Assert - Absorption laws: A ∩ (A ∪ B) = A
        var isAbsorption = SetAlgebra.VerifyAbsorptionLaw(setA, setB);
        isAbsorption.Should().BeTrue();

        // Verify manually
        var absorption1 = setA.Intersect(setA.Union(setB));
        var absorption2 = setA.Union(setA.Intersect(setB));

        absorption1.Should().BeEquivalentTo(setA);
        absorption2.Should().BeEquivalentTo(setA);
    }

    [Fact]
    public void PowerSet_ShouldContainAllSubsets()
    {
        // Arrange
        var set = new HashSet<int> { 1, 2, 3 };

        // Act - Power set: P(A) = {X | X ⊆ A}
        var powerSet = SetAlgebra.PowerSet(set);

        // Assert - Should contain 2^|A| = 2^3 = 8 elements
        powerSet.Should().HaveCount(8);

        // Verify specific subsets
        var expectedSubsets = new List<ISet<int>>
        {
            new HashSet<int>(),           // ∅
            new HashSet<int> { 1 },       // {1}
            new HashSet<int> { 2 },       // {2}
            new HashSet<int> { 3 },       // {3}
            new HashSet<int> { 1, 2 },    // {1,2}
            new HashSet<int> { 1, 3 },    // {1,3}
            new HashSet<int> { 2, 3 },    // {2,3}
            new HashSet<int> { 1, 2, 3 }  // {1,2,3}
        };

        foreach (var expectedSubset in expectedSubsets)
        {
            powerSet.Should().Contain(subset => subset.SetEquals(expectedSubset));
        }
    }

    [Fact]
    public void CartesianProduct_ShouldGenerateAllPairs()
    {
        // Arrange
        var setA = new HashSet<char> { 'a', 'b' };
        var setB = new HashSet<int> { 1, 2, 3 };

        // Act - Cartesian product: A × B = {(x,y) | x ∈ A ∧ y ∈ B}
        var product = SetAlgebra.CartesianProduct(setA, setB);

        // Assert - Should contain |A| × |B| = 2 × 3 = 6 elements
        product.Should().HaveCount(6);

        var expectedPairs = new[]
        {
            ('a', 1), ('a', 2), ('a', 3),
            ('b', 1), ('b', 2), ('b', 3)
        };

        product.Should().BeEquivalentTo(expectedPairs);
    }

    [Fact]
    public void RelationProperties_Reflexive_ShouldBeDetected()
    {
        // Arrange
        var domain = new HashSet<int> { 1, 2, 3 };
        var reflexiveRelation = new HashSet<(int, int)>
        {
            (1, 1), (2, 2), (3, 3),  // All elements related to themselves
            (1, 2), (2, 3)           // Additional relations
        };

        // Act & Assert - Reflexive: ∀x ∈ A: (x,x) ∈ R
        var isReflexive = RelationAlgebra.IsReflexive(reflexiveRelation, domain);
        isReflexive.Should().BeTrue();

        // Test non-reflexive relation
        var nonReflexiveRelation = new HashSet<(int, int)> { (1, 1), (2, 2) }; // Missing (3,3)
        var isNotReflexive = RelationAlgebra.IsReflexive(nonReflexiveRelation, domain);
        isNotReflexive.Should().BeFalse();
    }

    [Fact]
    public void RelationProperties_Symmetric_ShouldBeDetected()
    {
        // Arrange
        var symmetricRelation = new HashSet<(int, int)>
        {
            (1, 2), (2, 1),  // Symmetric pairs
            (3, 3)           // Self-symmetric
        };

        // Act & Assert - Symmetric: ∀x,y ∈ A: (x,y) ∈ R ⇒ (y,x) ∈ R
        var isSymmetric = RelationAlgebra.IsSymmetric(symmetricRelation);
        isSymmetric.Should().BeTrue();

        // Test non-symmetric relation
        var nonSymmetricRelation = new HashSet<(int, int)> { (1, 2) }; // Missing (2,1)
        var isNotSymmetric = RelationAlgebra.IsSymmetric(nonSymmetricRelation);
        isNotSymmetric.Should().BeFalse();
    }

    [Fact]
    public void RelationProperties_Transitive_ShouldBeDetected()
    {
        // Arrange
        var transitiveRelation = new HashSet<(int, int)>
        {
            (1, 2), (2, 3), (1, 3)  // Transitive: (1,2) ∧ (2,3) ⇒ (1,3)
        };

        // Act & Assert - Transitive: ∀x,y,z ∈ A: (x,y) ∈ R ∧ (y,z) ∈ R ⇒ (x,z) ∈ R
        var isTransitive = RelationAlgebra.IsTransitive(transitiveRelation);
        isTransitive.Should().BeTrue();

        // Test non-transitive relation
        var nonTransitiveRelation = new HashSet<(int, int)> { (1, 2), (2, 3) }; // Missing (1,3)
        var isNotTransitive = RelationAlgebra.IsTransitive(nonTransitiveRelation);
        isNotTransitive.Should().BeFalse();
    }

    [Fact]
    public void RelationProperties_Antisymmetric_ShouldBeDetected()
    {
        // Arrange
        var antisymmetricRelation = new HashSet<(int, int)>
        {
            (1, 2), (2, 3),  // No reverse pairs
            (1, 1)           // Self-relation allowed
        };

        // Act & Assert - Antisymmetric: ∀x,y ∈ A: (x,y) ∈ R ∧ (y,x) ∈ R ⇒ x = y
        var isAntisymmetric = RelationAlgebra.IsAntisymmetric(antisymmetricRelation);
        isAntisymmetric.Should().BeTrue();

        // Test non-antisymmetric relation
        var nonAntisymmetricRelation = new HashSet<(int, int)> { (1, 2), (2, 1) }; // Both directions
        var isNotAntisymmetric = RelationAlgebra.IsAntisymmetric(nonAntisymmetricRelation);
        isNotAntisymmetric.Should().BeFalse();
    }

    [Fact]
    public void EquivalenceRelation_ShouldBeDetected()
    {
        // Arrange
        var domain = new HashSet<int> { 1, 2, 3, 4 };
        var equivalenceRelation = new HashSet<(int, int)>
        {
            (1, 1), (2, 2), (3, 3), (4, 4),  // Reflexive
            (1, 2), (2, 1),                  // Symmetric pairs
            (3, 4), (4, 3)                   // Symmetric pairs
        };

        // Act & Assert - Equivalence relation: Reflexive + Symmetric + Transitive
        var isEquivalence = RelationAlgebra.IsEquivalenceRelation(equivalenceRelation, domain);
        isEquivalence.Should().BeTrue();
    }

    [Fact]
    public void OrderRelation_ShouldBeDetected()
    {
        // Arrange
        var domain = new HashSet<int> { 1, 2, 3 };
        var orderRelation = new HashSet<(int, int)>
        {
            (1, 1), (2, 2), (3, 3),  // Reflexive
            (1, 2), (2, 3), (1, 3)   // Transitive, antisymmetric
        };

        // Act & Assert - Order relation: Reflexive + Antisymmetric + Transitive
        var isOrder = RelationAlgebra.IsOrderRelation(orderRelation, domain);
        isOrder.Should().BeTrue();
    }

    [Fact]
    public void Intervals_BasicOperations_ShouldWork()
    {
        // Arrange
        var interval1 = IntervalAlgebra.Interval.Closed(new Rational(1), new Rational(3)); // [1,3]
        var interval2 = IntervalAlgebra.Interval.Open(new Rational(2), new Rational(4));   // (2,4)

        // Act & Assert - Interval operations.3

        // Contains test
        interval1.Contains(new Rational(2)).Should().BeTrue();   // 2 ∈ [1,3]
        interval1.Contains(new Rational(1)).Should().BeTrue();   // 1 ∈ [1,3]
        interval1.Contains(new Rational(4)).Should().BeFalse();  // 4 ∉ [1,3]

        interval2.Contains(new Rational(2)).Should().BeFalse();  // 2 ∉ (2,4)
        interval2.Contains(new Rational(3)).Should().BeTrue();   // 3 ∈ (2,4)

        // Length
        interval1.Length.Should().Be(new Rational(2)); // |[1,3]| = 2
        interval2.Length.Should().Be(new Rational(2)); // |(2,4)| = 2
    }

    [Fact]
    public void Intervals_Intersection_ShouldWork()
    {
        // Arrange
        var interval1 = IntervalAlgebra.Interval.Closed(new Rational(1), new Rational(4)); // [1,4]
        var interval2 = IntervalAlgebra.Interval.Open(new Rational(2), new Rational(5));   // (2,5)

        // Act
        var intersection = interval1.Intersection(interval2);

        // Assert - [1,4] ∩ (2,5) = (2,4]
        intersection.Should().NotBeNull();
        intersection!.Lower.Should().Be(new Rational(2));
        intersection!.Upper.Should().Be(new Rational(4));
        intersection!.LeftClosed.Should().BeFalse();  // From (2,5)
        intersection!.RightClosed.Should().BeTrue();  // From [1,4]
    }

    [Fact]
    public void FuzzySet_BasicOperations_ShouldWork()
    {
        // Arrange - Fuzzy sets.3
        var fuzzyA = new FuzzySet<string>(new Dictionary<string, decimal>
        {
            ["x1"] = 0.8m,
            ["x2"] = 0.3m,
            ["x3"] = 0.0m
        });

        var fuzzyB = new FuzzySet<string>(new Dictionary<string, decimal>
        {
            ["x1"] = 0.6m,
            ["x2"] = 0.9m,
            ["x4"] = 0.5m
        });

        // Act & Assert

        // Membership function: m_A: X → [0,1]
        fuzzyA.MembershipDegree("x1").Should().Be(0.8m);
        fuzzyA.MembershipDegree("x4").Should().Be(0.0m); // Not in set

        // Support: supp(A) = {x | m_A(x) > 0}
        fuzzyA.Support.Should().BeEquivalentTo(new[] { "x1", "x2" });

        // Height: hgt(A) = sup_{x∈X} m_A(x)
        fuzzyA.Height.Should().Be(0.8m);

        // Cardinality: card(A) = Σ_{x∈X} m_A(x)
        fuzzyA.Cardinality.Should().Be(1.1m); // 0.8 + 0.3 + 0.0
    }

    [Fact]
    public void FuzzySet_Union_ShouldUseMaximum()
    {
        // Arrange
        var fuzzyA = new FuzzySet<string>(new Dictionary<string, decimal>
        {
            ["x1"] = 0.8m,
            ["x2"] = 0.3m
        });

        var fuzzyB = new FuzzySet<string>(new Dictionary<string, decimal>
        {
            ["x1"] = 0.6m,
            ["x2"] = 0.9m,
            ["x3"] = 0.5m
        });

        // Act - Fuzzy union: μ_{A∪B}(x) = max(μ_A(x), μ_B(x))
        var union = fuzzyA.Union(fuzzyB);

        // Assert
        union.MembershipDegree("x1").Should().Be(0.8m); // max(0.8, 0.6)
        union.MembershipDegree("x2").Should().Be(0.9m); // max(0.3, 0.9)
        union.MembershipDegree("x3").Should().Be(0.5m); // max(0.0, 0.5)
    }

    [Fact]
    public void FuzzySet_Intersection_ShouldUseMinimum()
    {
        // Arrange
        var fuzzyA = new FuzzySet<string>(new Dictionary<string, decimal>
        {
            ["x1"] = 0.8m,
            ["x2"] = 0.3m,
            ["x3"] = 0.7m
        });

        var fuzzyB = new FuzzySet<string>(new Dictionary<string, decimal>
        {
            ["x1"] = 0.6m,
            ["x2"] = 0.9m
        });

        // Act - Fuzzy intersection: μ_{A∩B}(x) = min(μ_A(x), μ_B(x))
        var intersection = fuzzyA.Intersection(fuzzyB);

        // Assert
        intersection.MembershipDegree("x1").Should().Be(0.6m); // min(0.8, 0.6)
        intersection.MembershipDegree("x2").Should().Be(0.3m); // min(0.3, 0.9)
        intersection.MembershipDegree("x3").Should().Be(0.0m); // min(0.7, 0.0)
    }

    [Fact]
    public void FuzzySet_Complement_ShouldUseOneMinusRule()
    {
        // Arrange
        var universalSet = new HashSet<string> { "x1", "x2", "x3" };
        var fuzzyA = new FuzzySet<string>(new Dictionary<string, decimal>
        {
            ["x1"] = 0.8m,
            ["x2"] = 0.3m
        });

        // Act - Fuzzy complement: μ_{Ā}(x) = 1 - μ_A(x)
        var complement = fuzzyA.Complement(universalSet);

        // Assert
        complement.MembershipDegree("x1").Should().Be(0.2m); // 1 - 0.8
        complement.MembershipDegree("x2").Should().Be(0.7m); // 1 - 0.3
        complement.MembershipDegree("x3").Should().Be(1.0m); // 1 - 0.0
    }
}
