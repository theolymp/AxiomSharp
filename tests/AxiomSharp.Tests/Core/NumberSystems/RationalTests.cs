#nullable enable

using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Tests.Core.NumberSystems;

public class RationalTests
{
    [Fact]
    public void Constructor_WithValidValues_CreatesReducedFraction()
    {
        // Arrange & Act
        var r = new Rational(6, 8);

        // Assert
        r.Numerator.Should().Be(3);
        r.Denominator.Should().Be(4);
    }

    [Fact]
    public void Constructor_WithNegativeDenominator_MovesSignToNumerator()
    {
        // Arrange & Act
        var r = new Rational(5, -3);

        // Assert
        r.Numerator.Should().Be(-5);
        r.Denominator.Should().Be(3);
    }

    [Fact]
    public void Constructor_WithZeroDenominator_ThrowsException()
    {
        // Act & Assert
        var action = () => new Rational(1, 0);
        action.Should().Throw<DivideByZeroException>()
            .WithMessage("Denominator cannot be zero.");
    }

    [Fact]
    public void Constructor_FromInteger_CreatesCorrectRational()
    {
        // Arrange & Act
        var r = new Rational(42);

        // Assert
        r.Numerator.Should().Be(42);
        r.Denominator.Should().Be(1);
    }

    [Theory]
    [InlineData(0.5, 1, 2)]
    [InlineData(0.25, 1, 4)]
    [InlineData(0.333333333333333, 1, 3)] // Should approximate to 1/3
    [InlineData(1.5, 3, 2)]
    [InlineData(-0.75, -3, 4)]
    public void FromDouble_CreatesCorrectRational(double value, int expectedNum, int expectedDen)
    {
        // Act
        var r = Rational.FromDouble(value);

        // Assert
        r.Numerator.Should().Be(expectedNum);
        r.Denominator.Should().Be(expectedDen);
    }

    [Theory]
    [InlineData(0.5, 1, 2)]
    [InlineData(0.25, 1, 4)]
    [InlineData(1.5, 3, 2)]
    [InlineData(-0.75, -3, 4)]
    [InlineData(0.125, 1, 8)]
    public void FromDecimal_CreatesExactRational(decimal value, int expectedNum, int expectedDen)
    {
        // Act
        var r = Rational.FromDecimal(value);

        // Assert
        r.Numerator.Should().Be(expectedNum);
        r.Denominator.Should().Be(expectedDen);
    }

    [Theory]
    [InlineData("42", 42, 1)]
    [InlineData("3/4", 3, 4)]
    [InlineData("-5/7", -5, 7)]
    [InlineData("100/50", 2, 1)] // Should reduce
    public void Parse_ValidStrings_CreatesCorrectRational(string input, int expectedNum, int expectedDen)
    {
        // Act
        var r = Rational.Parse(input);

        // Assert
        r.Numerator.Should().Be(expectedNum);
        r.Denominator.Should().Be(expectedDen);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1/2/3")]
    [InlineData("/5")]
    public void Parse_InvalidStrings_ThrowsException(string input)
    {
        // Act & Assert
        var action = () => Rational.Parse(input);
        action.Should().Throw<Exception>();
    }

    [Theory]
    [InlineData("42", true)]
    [InlineData("3/4", true)]
    [InlineData("abc", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void TryParse_ReturnsCorrectResult(string? input, bool expectedSuccess)
    {
        // Act
        var success = Rational.TryParse(input, out var result);

        // Assert
        success.Should().Be(expectedSuccess);
        if (expectedSuccess)
        {
            result.Should().NotBe(Rational.Zero);
        }
    }

    [Fact]
    public void Addition_ProducesCorrectResult()
    {
        // Arrange
        var r1 = new Rational(1, 2);
        var r2 = new Rational(1, 3);

        // Act
        var result = r1 + r2;

        // Assert
        result.Numerator.Should().Be(5);
        result.Denominator.Should().Be(6);
    }

    [Fact]
    public void Subtraction_ProducesCorrectResult()
    {
        // Arrange
        var r1 = new Rational(3, 4);
        var r2 = new Rational(1, 2);

        // Act
        var result = r1 - r2;

        // Assert
        result.Numerator.Should().Be(1);
        result.Denominator.Should().Be(4);
    }

    [Fact]
    public void Multiplication_ProducesCorrectResult()
    {
        // Arrange
        var r1 = new Rational(2, 3);
        var r2 = new Rational(3, 4);

        // Act
        var result = r1 * r2;

        // Assert
        result.Numerator.Should().Be(1);
        result.Denominator.Should().Be(2);
    }

    [Fact]
    public void Division_ProducesCorrectResult()
    {
        // Arrange
        var r1 = new Rational(2, 3);
        var r2 = new Rational(4, 5);

        // Act
        var result = r1 / r2;

        // Assert
        result.Numerator.Should().Be(5);
        result.Denominator.Should().Be(6);
    }

    [Fact]
    public void Division_ByZero_ThrowsException()
    {
        // Arrange
        var r1 = new Rational(1, 2);
        var r2 = Rational.Zero;

        // Act & Assert
        var action = () => r1 / r2;
        action.Should().Throw<DivideByZeroException>();
    }

    [Fact]
    public void Negation_ProducesCorrectResult()
    {
        // Arrange
        var r = new Rational(3, 4);

        // Act
        var result = -r;

        // Assert
        result.Numerator.Should().Be(-3);
        result.Denominator.Should().Be(4);
    }

    [Fact]
    public void Abs_WithPositive_ReturnsSame()
    {
        // Arrange
        var r = new Rational(3, 4);

        // Act
        var result = Rational.Abs(r);

        // Assert
        result.Should().Be(r);
    }

    [Fact]
    public void Abs_WithNegative_ReturnsPositive()
    {
        // Arrange
        var r = new Rational(-3, 4);

        // Act
        var result = Rational.Abs(r);

        // Assert
        result.Numerator.Should().Be(3);
        result.Denominator.Should().Be(4);
    }

    [Theory]
    [InlineData(2, 3, 2, 4, 9)]
    [InlineData(3, 2, 3, 27, 8)]
    [InlineData(1, 2, -1, 2)]
    [InlineData(1, 2, -2, 4)]
    public void Pow_ProducesCorrectResult(int num, int den, int exponent, int expectedNum, int expectedDen = 1)
    {
        // Arrange
        var r = new Rational(num, den);

        // Act
        var result = Rational.Pow(r, exponent);

        // Assert
        result.Numerator.Should().Be(expectedNum);
        result.Denominator.Should().Be(expectedDen);
    }

    [Fact]
    public void Pow_ZeroToNegativePower_ThrowsException()
    {
        // Arrange
        var r = Rational.Zero;

        // Act & Assert
        var action = () => Rational.Pow(r, -1);
        action.Should().Throw<DivideByZeroException>();
    }

    [Fact]
    public void Reciprocal_ProducesCorrectResult()
    {
        // Arrange
        var r = new Rational(3, 4);

        // Act
        var result = r.Reciprocal();

        // Assert
        result.Numerator.Should().Be(4);
        result.Denominator.Should().Be(3);
    }

    [Fact]
    public void Reciprocal_OfZero_ThrowsException()
    {
        // Arrange
        var r = Rational.Zero;

        // Act & Assert
        var action = () => r.Reciprocal();
        action.Should().Throw<DivideByZeroException>();
    }

    [Theory]
    [InlineData(1, 2, 1, 3, false)]
    [InlineData(1, 2, 2, 3, true)]
    [InlineData(1, 2, 1, 2, false)]
    public void LessThan_ProducesCorrectResult(int n1, int d1, int n2, int d2, bool expected)
    {
        // Arrange
        var r1 = new Rational(n1, d1);
        var r2 = new Rational(n2, d2);

        // Act & Assert
        (r1 < r2).Should().Be(expected);
    }

    [Theory]
    [InlineData(1, 2, 1, 3, false)]
    [InlineData(1, 2, 2, 3, true)]
    [InlineData(1, 2, 1, 2, true)]
    public void LessThanOrEqual_ProducesCorrectResult(int n1, int d1, int n2, int d2, bool expected)
    {
        // Arrange
        var r1 = new Rational(n1, d1);
        var r2 = new Rational(n2, d2);

        // Act & Assert
        (r1 <= r2).Should().Be(expected);
    }

    [Theory]
    [InlineData(2, 3, 1, 2, true)]
    [InlineData(1, 2, 2, 3, false)]
    [InlineData(1, 2, 1, 2, false)]
    public void GreaterThan_ProducesCorrectResult(int n1, int d1, int n2, int d2, bool expected)
    {
        // Arrange
        var r1 = new Rational(n1, d1);
        var r2 = new Rational(n2, d2);

        // Act & Assert
        (r1 > r2).Should().Be(expected);
    }

    [Theory]
    [InlineData(2, 3, 1, 2, true)]
    [InlineData(1, 2, 2, 3, false)]
    [InlineData(1, 2, 1, 2, true)]
    public void GreaterThanOrEqual_ProducesCorrectResult(int n1, int d1, int n2, int d2, bool expected)
    {
        // Arrange
        var r1 = new Rational(n1, d1);
        var r2 = new Rational(n2, d2);

        // Act & Assert
        (r1 >= r2).Should().Be(expected);
    }

    [Fact]
    public void ToDecimal_ProducesCorrectResult()
    {
        // Arrange
        var r = new Rational(3, 4);

        // Act
        var result = r.ToDecimal();

        // Assert
        result.Should().Be(0.75m);
    }

    [Fact]
    public void ToDouble_ProducesCorrectResult()
    {
        // Arrange
        var r = new Rational(1, 3);

        // Act
        var result = r.ToDouble();

        // Assert
        result.Should().BeApproximately(0.333333333, 0.000001);
    }

    [Fact]
    public void WholePart_ReturnsCorrectValue()
    {
        // Arrange
        var r = new Rational(7, 3);

        // Act
        var result = r.WholePart;

        // Assert
        result.Should().Be(2);
    }

    [Fact]
    public void FractionalPart_ReturnsCorrectValue()
    {
        // Arrange
        var r = new Rational(7, 3);

        // Act
        var result = r.FractionalPart;

        // Assert
        result.Numerator.Should().Be(1);
        result.Denominator.Should().Be(3);
    }

    [Theory]
    [InlineData(5, 1, true)]
    [InlineData(5, 2, false)]
    public void IsInteger_ReturnsCorrectValue(int num, int den, bool expected)
    {
        // Arrange
        var r = new Rational(num, den);

        // Act & Assert
        r.IsInteger.Should().Be(expected);
    }

    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(1, 2, false)]
    public void IsZero_ReturnsCorrectValue(int num, int den, bool expected)
    {
        // Arrange
        var r = new Rational(num, den);

        // Act & Assert
        r.IsZero.Should().Be(expected);
    }

    [Theory]
    [InlineData(1, 2, true)]
    [InlineData(-1, 2, false)]
    [InlineData(0, 1, false)]
    public void IsPositive_ReturnsCorrectValue(int num, int den, bool expected)
    {
        // Arrange
        var r = new Rational(num, den);

        // Act & Assert
        r.IsPositive.Should().Be(expected);
    }

    [Theory]
    [InlineData(-1, 2, true)]
    [InlineData(1, 2, false)]
    [InlineData(0, 1, false)]
    public void IsNegative_ReturnsCorrectValue(int num, int den, bool expected)
    {
        // Arrange
        var r = new Rational(num, den);

        // Act & Assert
        r.IsNegative.Should().Be(expected);
    }

    [Fact]
    public void Constants_HaveCorrectValues()
    {
        // Assert
        Rational.Zero.Numerator.Should().Be(0);
        Rational.Zero.Denominator.Should().Be(1);

        Rational.One.Numerator.Should().Be(1);
        Rational.One.Denominator.Should().Be(1);

        Rational.NegativeOne.Numerator.Should().Be(-1);
        Rational.NegativeOne.Denominator.Should().Be(1);

        Rational.Half.Numerator.Should().Be(1);
        Rational.Half.Denominator.Should().Be(2);

        Rational.Third.Numerator.Should().Be(1);
        Rational.Third.Denominator.Should().Be(3);

        Rational.Quarter.Numerator.Should().Be(1);
        Rational.Quarter.Denominator.Should().Be(4);
    }

    [Theory]
    [InlineData("F", "3/4")]
    [InlineData("D", "0.75")]
    public void ToString_WithFormat_ProducesCorrectResult(string format, string expected)
    {
        // Arrange
        var r = new Rational(3, 4);

        // Act
        var result = r.ToString(format);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void Equality_WithSameValues_ReturnsTrue()
    {
        // Arrange
        var r1 = new Rational(2, 3);
        var r2 = new Rational(4, 6); // Should reduce to 2/3

        // Act & Assert
        r1.Should().Be(r2);
        (r1 == r2).Should().BeTrue();
        (r1 != r2).Should().BeFalse();
    }

    [Fact]
    public void Equality_WithDifferentValues_ReturnsFalse()
    {
        // Arrange
        var r1 = new Rational(2, 3);
        var r2 = new Rational(3, 4);

        // Act & Assert
        r1.Should().NotBe(r2);
        (r1 == r2).Should().BeFalse();
        (r1 != r2).Should().BeTrue();
    }

    // decimals whose 96-bit mantissa has the top bit of a 32-bit word set
    [Theory]
    [InlineData("0.123456789012345", "24691357802469/200000000000000")]
    [InlineData("-2147483648", "-2147483648")]
    [InlineData("4294967295.5", "8589934591/2")]
    [InlineData("79228162514264337593543950335", "79228162514264337593543950335")]
    [InlineData("-7.9228162514264337593543950335", "-15845632502852867518708790067/2000000000000000000000000000")]
    public void FromDecimal_ReadsMantissaWordsAsUnsigned(string text, string expected)
    {
        var value = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        var r = Rational.FromDecimal(value);

        r.Should().Be(Rational.Parse(expected));
    }
}
