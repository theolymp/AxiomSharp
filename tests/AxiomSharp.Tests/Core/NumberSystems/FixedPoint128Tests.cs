#nullable enable

using AxiomSharp.Core.NumberSystems;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Tests.Core.NumberSystems;

public class FixedPoint128Tests
{
    private const byte DecimalPlaces = 8;

    [Fact]
    public void Constructor_WithValidValues_CreatesCorrectInstance()
    {
        // Arrange & Act
        var fp = new FixedPoint128(0, 12345678901234567, DecimalPlaces);

        // Assert
        fp.HighBits.Should().Be(0);
        fp.LowBits.Should().Be(12345678901234567);
        fp.DecimalPlaces.Should().Be(DecimalPlaces);
    }

    [Fact]
    public void Constructor_WithInvalidDecimalPlaces_ThrowsException()
    {
        // Act & Assert
        var action = () => new FixedPoint128(100, 100, 39);
        action.Should().Throw<ArgumentException>()
            .WithMessage("*Decimal places must be between 0 and 38*");
    }

    [Theory]
    [InlineData("123.45678901", 8, 12345678901)]
    [InlineData("-123.45678901", 8, -12345678901)]
    [InlineData("0.00000001", 8, 1)]
    [InlineData("0", 8, 0)]
    public void FromDecimal_WithValidValues_CreatesCorrectInstance(string valueText, byte decimalPlaces, long expectedLow)
    {
        // decimal literals cannot appear in attributes; parse from text so the test does not depend on
        // double->decimal conversion (exact since .NET 11, rounded to 15 digits before).
        var value = decimal.Parse(valueText, System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var fp = FixedPoint128.FromDecimal(value, decimalPlaces);

        // Assert
        fp.LowBits.Should().Be((ulong)expectedLow);
        fp.DecimalPlaces.Should().Be(decimalPlaces);
    }

    [Theory]
    [InlineData(123.45678901, 8, 12345678901)]
    [InlineData(-123.45678901, 8, -12345678901)]
    [InlineData(0.00000001, 8, 1)]
    [InlineData(0, 8, 0)]
    public void FromDouble_WithValidValues_CreatesCorrectInstance(double value, byte decimalPlaces, long expectedLow)
    {
        // Act
        var fp = FixedPoint128.FromDouble(value, decimalPlaces);

        // Assert
        fp.LowBits.Should().Be((ulong)expectedLow);
        fp.DecimalPlaces.Should().Be(decimalPlaces);
    }

    [Fact]
    public void ToDecimal_ReturnsCorrectValue()
    {
        // Arrange
        var fp = FixedPoint128.FromDecimal(123.45678901m, 8);

        // Act
        var result = fp.ToDecimal();

        // Assert
        result.Should().BeApproximately(123.45678901m, 0.00000001m);
    }

    [Fact]
    public void ToDouble_ReturnsCorrectValue()
    {
        // Arrange
        var fp = FixedPoint128.FromDouble(123.45678901, 8);

        // Act
        var result = fp.ToDouble();

        // Assert
        result.Should().BeApproximately(123.45678901, 0.00000001);
    }

    [Fact]
    public void Addition_WithSameDecimalPlaces_ReturnsCorrectResult()
    {
        // Arrange
        var fp1 = FixedPoint128.FromDecimal(123.456m, 8);
        var fp2 = FixedPoint128.FromDecimal(67.890m, 8);

        // Act
        var result = fp1 + fp2;

        // Assert
        result.ToDecimal().Should().BeApproximately(191.346m, 0.00000001m);
    }

    [Fact]
    public void Addition_WithDifferentDecimalPlaces_ThrowsException()
    {
        // Arrange
        var fp1 = FixedPoint128.FromDecimal(123.456m, 8);
        var fp2 = FixedPoint128.FromDecimal(67.89m, 6);

        // Act & Assert
        var action = () => fp1 + fp2;
        action.Should().Throw<InvalidOperationException>()
            .WithMessage("*Cannot add FixedPoint128 values with different decimal places*");
    }

    [Fact]
    public void Subtraction_WithSameDecimalPlaces_ReturnsCorrectResult()
    {
        // Arrange
        var fp1 = FixedPoint128.FromDecimal(123.456m, 8);
        var fp2 = FixedPoint128.FromDecimal(67.890m, 8);

        // Act
        var result = fp1 - fp2;

        // Assert
        result.ToDecimal().Should().BeApproximately(55.566m, 0.00000001m);
    }

    [Fact]
    public void Multiplication_WithSameDecimalPlaces_ReturnsCorrectResult()
    {
        // Arrange
        var fp1 = FixedPoint128.FromDecimal(12.5m, 8);
        var fp2 = FixedPoint128.FromDecimal(2.5m, 8);

        // Act
        var result = fp1 * fp2;

        // Assert
        result.ToDecimal().Should().BeApproximately(31.25m, 0.00000001m);
    }

    [Fact]
    public void Division_WithSameDecimalPlaces_ReturnsCorrectResult()
    {
        // Arrange
        var fp1 = FixedPoint128.FromDecimal(100m, 8);
        var fp2 = FixedPoint128.FromDecimal(4m, 8);

        // Act
        var result = fp1 / fp2;

        // Assert
        result.ToDecimal().Should().BeApproximately(25m, 0.00000001m);
    }

    [Fact]
    public void Division_ByZero_ThrowsException()
    {
        // Arrange
        var fp1 = FixedPoint128.FromDecimal(100m, 8);
        var fp2 = FixedPoint128.Zero(8);

        // Act & Assert
        var action = () => fp1 / fp2;
        action.Should().Throw<DivideByZeroException>();
    }

    [Fact]
    public void Negation_ReturnsCorrectResult()
    {
        // Arrange
        var fp = FixedPoint128.FromDecimal(123.456m, 8);

        // Act
        var result = -fp;

        // Assert
        result.ToDecimal().Should().BeApproximately(-123.456m, 0.00000001m);
    }

    [Fact]
    public void Abs_WithPositiveValue_ReturnsSameValue()
    {
        // Arrange
        var fp = FixedPoint128.FromDecimal(123.456m, 8);

        // Act
        var result = FixedPoint128.Abs(fp);

        // Assert
        result.ToDecimal().Should().BeApproximately(123.456m, 0.00000001m);
    }

    [Fact]
    public void Abs_WithNegativeValue_ReturnsPositiveValue()
    {
        // Arrange
        var fp = FixedPoint128.FromDecimal(-123.456m, 8);

        // Act
        var result = FixedPoint128.Abs(fp);

        // Assert
        result.ToDecimal().Should().BeApproximately(123.456m, 0.00000001m);
    }

    [Theory]
    [InlineData(10.5, 15.5, true)]
    [InlineData(15.5, 10.5, false)]
    [InlineData(10.5, 10.5, false)]
    public void LessThan_Comparison_ReturnsCorrectResult(decimal left, decimal right, bool expected)
    {
        // Arrange
        var fp1 = FixedPoint128.FromDecimal(left, 8);
        var fp2 = FixedPoint128.FromDecimal(right, 8);

        // Act
        var result = fp1 < fp2;

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(10.5, 15.5, true)]
    [InlineData(15.5, 10.5, false)]
    [InlineData(10.5, 10.5, true)]
    public void LessThanOrEqual_Comparison_ReturnsCorrectResult(decimal left, decimal right, bool expected)
    {
        // Arrange
        var fp1 = FixedPoint128.FromDecimal(left, 8);
        var fp2 = FixedPoint128.FromDecimal(right, 8);

        // Act
        var result = fp1 <= fp2;

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(15.5, 10.5, true)]
    [InlineData(10.5, 15.5, false)]
    [InlineData(10.5, 10.5, false)]
    public void GreaterThan_Comparison_ReturnsCorrectResult(decimal left, decimal right, bool expected)
    {
        // Arrange
        var fp1 = FixedPoint128.FromDecimal(left, 8);
        var fp2 = FixedPoint128.FromDecimal(right, 8);

        // Act
        var result = fp1 > fp2;

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(15.5, 10.5, true)]
    [InlineData(10.5, 15.5, false)]
    [InlineData(10.5, 10.5, true)]
    public void GreaterThanOrEqual_Comparison_ReturnsCorrectResult(decimal left, decimal right, bool expected)
    {
        // Arrange
        var fp1 = FixedPoint128.FromDecimal(left, 8);
        var fp2 = FixedPoint128.FromDecimal(right, 8);

        // Act
        var result = fp1 >= fp2;

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void Zero_ReturnsZeroValue()
    {
        // Act
        var fp = FixedPoint128.Zero(8);

        // Assert
        fp.LowBits.Should().Be(0);
        fp.HighBits.Should().Be(0);
        fp.ToDecimal().Should().Be(0m);
    }

    [Fact]
    public void One_ReturnsOneValue()
    {
        // Act
        var fp = FixedPoint128.One(8);

        // Assert
        fp.LowBits.Should().Be(100000000);
        fp.ToDecimal().Should().Be(1m);
    }

    [Fact]
    public void ToString_WithDefaultFormat_ReturnsCorrectString()
    {
        // Arrange
        var fp = FixedPoint128.FromDecimal(123.46m, 2);

        // Act
        var result = fp.ToString();

        // Assert
        result.Should().Be("123.46");
    }

    [Fact]
    public void Equality_WithSameValues_ReturnsTrue()
    {
        // Arrange
        var fp1 = FixedPoint128.FromDecimal(123.456m, 8);
        var fp2 = FixedPoint128.FromDecimal(123.456m, 8);

        // Act & Assert
        fp1.Should().Be(fp2);
        (fp1 == fp2).Should().BeTrue();
        (fp1 != fp2).Should().BeFalse();
    }

    [Fact]
    public void Equality_WithDifferentValues_ReturnsFalse()
    {
        // Arrange
        var fp1 = FixedPoint128.FromDecimal(123.456m, 8);
        var fp2 = FixedPoint128.FromDecimal(123.457m, 8);

        // Act & Assert
        fp1.Should().NotBe(fp2);
        (fp1 == fp2).Should().BeFalse();
        (fp1 != fp2).Should().BeTrue();
    }

    [Fact]
    public void LargeNumber_HandledCorrectly()
    {
        // Arrange
        var largeValue = 123456789012345.123456789m;

        // Act
        var fp = FixedPoint128.FromDecimal(largeValue, 9);
        var result = fp.ToDecimal();

        // Assert
        result.Should().BeApproximately(largeValue, 0.000000001m);
    }
}
