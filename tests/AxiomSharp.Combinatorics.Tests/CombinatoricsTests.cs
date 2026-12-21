using System.Numerics;
using AxiomSharp.Combinatorics;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

/// <summary>
/// Tests for Combinatorics
/// </summary>
public class CombinatoricsTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 6)]
    [InlineData(4, 24)]
    [InlineData(5, 120)]
    [InlineData(10, 3628800)]
    public void Factorial_KnownValues_ShouldReturnCorrectResults(int n, long expected)
    {
        // Act
        var result = Combinatorics.Factorial(n);

        // Assert
        result.Should().Be(new BigInteger(expected));
    }

    [Fact]
    public void Factorial_NegativeNumber_ShouldThrowException()
    {
        // Act & Assert
        Action act = () => Combinatorics.Factorial(-1);
        act.Should().Throw<ArgumentException>()
           .WithMessage("Factorial is not defined for negative numbers*");
    }

    [Fact]
    public void Factorial_LargeNumber_ShouldUseExactArithmetic()
    {
        // Arrange - Test with 20! which exceeds long range
        int n = 20;

        // Act
        var result = Combinatorics.Factorial(n);

        // Assert - 20! = 2432902008176640000
        result.Should().Be(BigInteger.Parse("2432902008176640000"));
    }

    [Theory]
    [InlineData(4, 0, 1)]    // (4 choose 0) = 1
    [InlineData(4, 1, 4)]    // (4 choose 1) = 4
    [InlineData(4, 2, 6)]    // (4 choose 2) = 6
    [InlineData(4, 3, 4)]    // (4 choose 3) = 4
    [InlineData(4, 4, 1)]    // (4 choose 4) = 1
    [InlineData(10, 3, 120)] // (10 choose 3) = 120
    [InlineData(10, 5, 252)] // (10 choose 5) = 252
    public void BinomialCoefficient_KnownValues_ShouldReturnCorrectResults(int n, int k, long expected)
    {
        // Act - Binomial coefficient.1.5
        var result = Combinatorics.BinomialCoefficient(n, k);

        // Assert
        result.Should().Be(new BigInteger(expected));
    }

    [Fact]
    public void BinomialCoefficient_Symmetry_ShouldHold()
    {
        // Arrange - Test symmetry property: C(n,k) = C(n,n-k)
        int n = 10;
        int k = 3;

        // Act
        var leftSide = Combinatorics.BinomialCoefficient(n, k);
        var rightSide = Combinatorics.BinomialCoefficient(n, n - k);

        // Assert
        leftSide.Should().Be(rightSide);
    }

    [Theory]
    [InlineData(-1, 5, 0)]  // k > n
    [InlineData(5, -1, 0)]  // k < 0
    [InlineData(5, 6, 0)]   // k > n
    public void BinomialCoefficient_InvalidInputs_ShouldReturnZero(int n, int k, int expected)
    {
        // Act
        var result = Combinatorics.BinomialCoefficient(n, k);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void MultinomialCoefficient_ShouldCalculateCorrectly()
    {
        // Arrange - Example: 7!/(2!3!2!) = 210
        int n = 7;
        int[] k = { 2, 3, 2 };

        // Act
        var result = Combinatorics.MultinomialCoefficient(n, k);

        // Assert
        result.Should().Be(210);
    }

    [Fact]
    public void MultinomialCoefficient_InvalidSum_ShouldThrowException()
    {
        // Arrange
        int n = 7;
        int[] k = { 2, 3, 3 }; // Sum = 8, not 7

        // Act & Assert
        Action act = () => Combinatorics.MultinomialCoefficient(n, k);
        act.Should().Throw<ArgumentException>()
           .WithMessage("Sum of k values must equal n");
    }

    [Theory]
    [InlineData(3, 3)] // Permutations without repetition: P(3) = 3! = 6
    [InlineData(4, 4)] // P(4) = 4! = 24
    [InlineData(5, 5)] // P(5) = 5! = 120
    public void Permutations_WithoutRepetition_ShouldReturnFactorial(int n, int expectedFactorialArg)
    {
        // Act
        var result = Permutations.WithoutRepetition(n);
        var expected = Combinatorics.Factorial(expectedFactorialArg);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void Permutations_WithRepetition_ShouldCalculateCorrectly()
    {
        // Arrange - Example
        // S-2, T-3, A-1, I-2, C-1, letters
        // P = 10!/(2!*3!*1!*2!*1!*1!) = 151200
        int[] repetitions = { 2, 3, 1, 2, 1, 1 };

        // Act
        var result = Permutations.WithRepetition(repetitions);

        // Assert
        result.Should().Be(151200);
    }

    [Fact]
    public void Permutations_Generate_ShouldProduceCorrectCount()
    {
        // Arrange
        var items = new[] { 1, 2, 3 };

        // Act
        var permutations = Permutations.Generate(items).ToList();

        // Assert - Should have 3! = 6 permutations
        permutations.Should().HaveCount(6);

        // Verify specific permutations exist
        permutations.Should().Contain(perm => perm.SequenceEqual(new[] { 1, 2, 3 }));
        permutations.Should().Contain(perm => perm.SequenceEqual(new[] { 3, 2, 1 }));
    }

    [Theory]
    [InlineData(5, 2, 20)]  // V(5,2) = 5!/(5-2)! = 5!/3! = 20
    [InlineData(4, 3, 24)]  // V(4,3) = 4!/1! = 24
    [InlineData(6, 1, 6)]   // V(6,1) = 6
    public void Variations_WithoutRepetition_ShouldCalculateCorrectly(int n, int k, long expected)
    {
        // Act - Variations.3.2
        var result = Variations.WithoutRepetition(n, k);

        // Assert
        result.Should().Be(new BigInteger(expected));
    }

    [Theory]
    [InlineData(3, 2, 9)]   // V(3,2) with repetition = 3² = 9
    [InlineData(2, 3, 8)]   // V(2,3) with repetition = 2³ = 8
    [InlineData(5, 1, 5)]   // V(5,1) with repetition = 5¹ = 5
    public void Variations_WithRepetition_ShouldCalculateCorrectly(int n, int k, long expected)
    {
        // Act - Variations with repetition: V(n,k) = n^k
        var result = Variations.WithRepetition(n, k);

        // Assert
        result.Should().Be(new BigInteger(expected));
    }

    [Fact]
    public void Variations_GenerateWithoutRepetition_ShouldProduceCorrectCount()
    {
        // Arrange
        var items = new[] { 1, 2, 3, 4 };
        int k = 2;

        // Act
        var variations = Variations.GenerateWithoutRepetition(items, k).ToList();

        // Assert - Should have V(4,2) = 12 variations
        variations.Should().HaveCount(12);

        // All variations should have exactly k elements
        variations.Should().AllSatisfy(v => v.Should().HaveCount(k));

        // No variation should have repeated elements
        variations.Should().AllSatisfy(v => v.Distinct().Should().HaveCount(v.Count));
    }

    [Fact]
    public void Variations_GenerateWithRepetition_ShouldProduceCorrectCount()
    {
        // Arrange
        var items = new[] { 1, 2 };
        int k = 3;

        // Act
        var variations = Variations.GenerateWithRepetition(items, k).ToList();

        // Assert - Should have V(2,3) = 2³ = 8 variations
        variations.Should().HaveCount(8);

        // Verify specific variations exist
        variations.Should().Contain(v => v.SequenceEqual(new[] { 1, 1, 1 }));
        variations.Should().Contain(v => v.SequenceEqual(new[] { 2, 2, 2 }));
        variations.Should().Contain(v => v.SequenceEqual(new[] { 1, 2, 1 }));
    }

    [Theory]
    [InlineData(5, 2, 10)]  // C(5,2) = 10
    [InlineData(6, 3, 20)]  // C(6,3) = 20
    [InlineData(4, 4, 1)]   // C(4,4) = 1
    [InlineData(4, 0, 1)]   // C(4,0) = 1
    public void Combinations_WithoutRepetition_ShouldMatchBinomialCoefficient(int n, int k, long expected)
    {
        // Act - Combinations should equal binomial coefficient
        var result = Combinations.WithoutRepetition(n, k);
        var binomial = Combinatorics.BinomialCoefficient(n, k);

        // Assert
        result.Should().Be(new BigInteger(expected));
        result.Should().Be(binomial);
    }

    [Theory]
    [InlineData(3, 2, 6)]   // C(3,2) with repetition = C(3+2-1,2) = C(4,2) = 6
    [InlineData(2, 3, 4)]   // C(2,3) with repetition = C(2+3-1,3) = C(4,3) = 4
    public void Combinations_WithRepetition_ShouldCalculateCorrectly(int n, int k, long expected)
    {
        // Act - Combinations with repetition: C(n,k) = C(n+k-1,k)
        var result = Combinations.WithRepetition(n, k);

        // Assert
        result.Should().Be(new BigInteger(expected));
    }

    [Fact]
    public void Combinations_GenerateWithoutRepetition_ShouldProduceCorrectCount()
    {
        // Arrange
        var items = new[] { 1, 2, 3, 4 };
        int k = 2;

        // Act
        var combinations = Combinations.GenerateWithoutRepetition(items, k).ToList();

        // Assert - Should have C(4,2) = 6 combinations
        combinations.Should().HaveCount(6);

        // All combinations should have exactly k elements
        combinations.Should().AllSatisfy(c => c.Should().HaveCount(k));

        // No combination should have repeated elements
        combinations.Should().AllSatisfy(c => c.Distinct().Should().HaveCount(c.Count));

        // Verify specific combinations exist
        combinations.Should().Contain(c => c.SequenceEqual(new[] { 1, 2 }));
        combinations.Should().Contain(c => c.SequenceEqual(new[] { 3, 4 }));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 5)]
    [InlineData(4, 14)]
    [InlineData(5, 42)]
    public void CatalanNumber_KnownValues_ShouldReturnCorrectResults(int n, long expected)
    {
        // Act - Catalan numbers: Cₙ = (1/(n+1)) * (2n choose n)
        var result = Combinatorics.CatalanNumber(n);

        // Assert
        result.Should().Be(new BigInteger(expected));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 3)]
    [InlineData(5, 5)]
    [InlineData(6, 8)]
    [InlineData(10, 55)]
    public void FibonacciNumber_KnownValues_ShouldReturnCorrectResults(int n, long expected)
    {
        // Act
        var result = Combinatorics.FibonacciNumber(n);

        // Assert
        result.Should().Be(new BigInteger(expected));
    }

    [Theory]
    [InlineData(3, 1, 1)]
    [InlineData(3, 2, 3)]
    [InlineData(3, 3, 1)]
    [InlineData(4, 2, 7)]
    [InlineData(5, 3, 25)]
    public void StirlingSecondKind_KnownValues_ShouldReturnCorrectResults(int n, int k, long expected)
    {
        // Act - Stirling numbers of the second kind
        var result = Combinatorics.StirlingSecondKind(n, k);

        // Assert
        result.Should().Be(new BigInteger(expected));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 5)]
    [InlineData(4, 15)]
    public void BellNumber_KnownValues_ShouldReturnCorrectResults(int n, long expected)
    {
        // Act - Bell numbers: B(n) = Σₖ₌₀ⁿ S(n,k)
        var result = Combinatorics.BellNumber(n);

        // Assert
        result.Should().Be(new BigInteger(expected));
    }

    [Fact]
    public void PascalsTriangle_ShouldGenerateCorrectCoefficients()
    {
        // Arrange
        var pascal = new PascalsTriangle();

        // Act & Assert - Test known rows of Pascal's triangle

        // Row 0: [1]
        var row0 = pascal.GetRow(0);
        row0.Should().Equal(new BigInteger[] { 1 });

        // Row 1: [1, 1]
        var row1 = pascal.GetRow(1);
        row1.Should().Equal(new BigInteger[] { 1, 1 });

        // Row 2: [1, 2, 1]
        var row2 = pascal.GetRow(2);
        row2.Should().Equal(new BigInteger[] { 1, 2, 1 });

        // Row 3: [1, 3, 3, 1]
        var row3 = pascal.GetRow(3);
        row3.Should().Equal(new BigInteger[] { 1, 3, 3, 1 });

        // Row 4: [1, 4, 6, 4, 1]
        var row4 = pascal.GetRow(4);
        row4.Should().Equal(new BigInteger[] { 1, 4, 6, 4, 1 });
    }

    [Fact]
    public void PascalsTriangle_BinomialExpansionCoefficients_ShouldMatchRow()
    {
        // Arrange
        var pascal = new PascalsTriangle();
        int n = 5;

        // Act
        var coefficients = pascal.BinomialExpansionCoefficients(n);
        var row = pascal.GetRow(n);

        // Assert - Coefficients should match the row
        coefficients.Should().Equal(row);
        coefficients.Should().Equal(new BigInteger[] { 1, 5, 10, 10, 5, 1 });
    }

    [Fact]
    public void PascalsTriangle_ShouldExpandDynamically()
    {
        // Arrange - Start with small triangle
        var pascal = new PascalsTriangle(5);

        // Act - Request row beyond initial size
        var row10 = pascal.GetRow(10);

        // Assert - Should expand automatically and return correct values
        row10.Should().HaveCount(11);
        row10[0].Should().Be(1);
        row10[5].Should().Be(252); // C(10,5) = 252
        row10[10].Should().Be(1);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    [InlineData(4, 8)]
    public void DoubleFactorial_KnownValues_ShouldReturnCorrectResults(int n, long expected)
    {
        // Act - Double factorial: n!! = n · (n-2) · (n-4) · ...
        var result = Combinatorics.DoubleFactorial(n);

        // Assert
        result.Should().Be(new BigInteger(expected));
    }

    [Fact]
    public void DoubleFactorial_InvalidInput_ShouldThrowException()
    {
        // Act & Assert
        Action act = () => Combinatorics.DoubleFactorial(-2);
        act.Should().Throw<ArgumentException>()
           .WithMessage("Double factorial not defined for n < -1*");
    }
}
