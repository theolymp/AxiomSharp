#nullable enable

using AxiomSharp.Core.NumberSystems;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Tests.Core.NumberSystems;

public class FixedPoint64Tests
{
    private const byte DecimalPlaces = 6;

    [Fact]
    public void Constructor_WithValidValues_CreatesCorrectInstance()
    {
        // Arrange & Act
        var fp = new FixedPoint64(1234567, DecimalPlaces);

        // Assert
        fp.RawValue.Should().Be(1234567);
        fp.DecimalPlaces.Should().Be(DecimalPlaces);
        fp.ScaleFactor.Should().Be(1000000);
    }

    [Fact]
    public void Constructor_WithInvalidDecimalPlaces_ThrowsException()
    {
        // Act & Assert
        var action = () => new FixedPoint64(100, 19);
        action.Should().Throw<ArgumentException>()
            .WithMessage("*Decimal places must be between 0 and 18*");
    }

    [Theory]
    [InlineData("123.456789", 6, 123456789)]
    [InlineData("-123.456789", 6, -123456789)]
    [InlineData("0.000001", 6, 1)]
    [InlineData("0", 6, 0)]
    public void FromDecimal_WithValidValues_CreatesCorrectInstance(string valueText, byte decimalPlaces, long expectedRaw)
    {
        // decimal literals cannot appear in attributes; parse from text so the test does not depend on
        // double->decimal conversion (exact since .NET 11, rounded to 15 digits before).
        var value = decimal.Parse(valueText, System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var fp = FixedPoint64.FromDecimal(value, decimalPlaces);

        // Assert
        fp.RawValue.Should().Be(expectedRaw);
        fp.DecimalPlaces.Should().Be(decimalPlaces);
    }

    [Theory]
    [InlineData(123.456789, 6, 123456789)]
    [InlineData(-123.456789, 6, -123456789)]
    [InlineData(0.000001, 6, 1)]
    [InlineData(0, 6, 0)]
    public void FromDouble_WithValidValues_CreatesCorrectInstance(double value, byte decimalPlaces, long expectedRaw)
    {
        // Act
        var fp = FixedPoint64.FromDouble(value, decimalPlaces);

        // Assert
        fp.RawValue.Should().Be(expectedRaw);
        fp.DecimalPlaces.Should().Be(decimalPlaces);
    }

    [Theory]
    [InlineData(123, 6, 123000000)]
    [InlineData(-123, 6, -123000000)]
    [InlineData(0, 6, 0)]
    public void FromInt64_WithValidValues_CreatesCorrectInstance(long value, byte decimalPlaces, long expectedRaw)
    {
        // Act
        var fp = FixedPoint64.FromInt64(value, decimalPlaces);

        // Assert
        fp.RawValue.Should().Be(expectedRaw);
        fp.DecimalPlaces.Should().Be(decimalPlaces);
    }

    [Fact]
    public void ToDecimal_ReturnsCorrectValue()
    {
        // Arrange
        var fp = FixedPoint64.FromDecimal(123.456789m, 6);

        // Act
        var result = fp.ToDecimal();

        // Assert
        result.Should().BeApproximately(123.456789m, 0.000001m);
    }

    [Fact]
    public void ToDouble_ReturnsCorrectValue()
    {
        // Arrange
        var fp = FixedPoint64.FromDouble(123.456789, 6);

        // Act
        var result = fp.ToDouble();

        // Assert
        result.Should().BeApproximately(123.456789, 0.000001);
    }

    [Fact]
    public void IntegerPart_ReturnsCorrectValue()
    {
        // Arrange
        var fp = FixedPoint64.FromDecimal(123.456789m, 6);

        // Act
        var result = fp.IntegerPart;

        // Assert
        result.Should().Be(123);
    }

    [Fact]
    public void FractionalPart_ReturnsCorrectValue()
    {
        // Arrange
        var fp = FixedPoint64.FromDecimal(123.456789m, 6);

        // Act
        var result = fp.FractionalPart;

        // Assert
        result.Should().Be(456789);
    }

    [Fact]
    public void Addition_WithSameDecimalPlaces_ReturnsCorrectResult()
    {
        // Arrange
        var fp1 = FixedPoint64.FromDecimal(123.456m, 6);
        var fp2 = FixedPoint64.FromDecimal(67.890m, 6);

        // Act
        var result = fp1 + fp2;

        // Assert
        result.ToDecimal().Should().BeApproximately(191.346m, 0.000001m);
    }

    [Fact]
    public void Addition_WithDifferentDecimalPlaces_ThrowsException()
    {
        // Arrange
        var fp1 = FixedPoint64.FromDecimal(123.456m, 6);
        var fp2 = FixedPoint64.FromDecimal(67.89m, 4);

        // Act & Assert
        var action = () => fp1 + fp2;
        action.Should().Throw<InvalidOperationException>()
            .WithMessage("*Cannot add FixedPoint64 values with different decimal places*");
    }

    [Fact]
    public void Subtraction_WithSameDecimalPlaces_ReturnsCorrectResult()
    {
        // Arrange
        var fp1 = FixedPoint64.FromDecimal(123.456m, 6);
        var fp2 = FixedPoint64.FromDecimal(67.890m, 6);

        // Act
        var result = fp1 - fp2;

        // Assert
        result.ToDecimal().Should().BeApproximately(55.566m, 0.000001m);
    }

    [Fact]
    public void Multiplication_WithSameDecimalPlaces_ReturnsCorrectResult()
    {
        // Arrange
        var fp1 = FixedPoint64.FromDecimal(12.5m, 6);
        var fp2 = FixedPoint64.FromDecimal(2.5m, 6);

        // Act
        var result = fp1 * fp2;

        // Assert
        result.ToDecimal().Should().BeApproximately(31.25m, 0.000001m);
    }

    [Fact]
    public void Division_WithSameDecimalPlaces_ReturnsCorrectResult()
    {
        // Arrange
        var fp1 = FixedPoint64.FromDecimal(100m, 6);
        var fp2 = FixedPoint64.FromDecimal(4m, 6);

        // Act
        var result = fp1 / fp2;

        // Assert
        result.ToDecimal().Should().BeApproximately(25m, 0.000001m);
    }

    [Fact]
    public void Division_ByZero_ThrowsException()
    {
        // Arrange
        var fp1 = FixedPoint64.FromDecimal(100m, 6);
        var fp2 = FixedPoint64.Zero(6);

        // Act & Assert
        var action = () => fp1 / fp2;
        action.Should().Throw<DivideByZeroException>();
    }

    [Fact]
    public void Negation_ReturnsCorrectResult()
    {
        // Arrange
        var fp = FixedPoint64.FromDecimal(123.456m, 6);

        // Act
        var result = -fp;

        // Assert
        result.ToDecimal().Should().BeApproximately(-123.456m, 0.000001m);
    }

    [Fact]
    public void Abs_WithPositiveValue_ReturnsSameValue()
    {
        // Arrange
        var fp = FixedPoint64.FromDecimal(123.456m, 6);

        // Act
        var result = FixedPoint64.Abs(fp);

        // Assert
        result.ToDecimal().Should().BeApproximately(123.456m, 0.000001m);
    }

    [Fact]
    public void Abs_WithNegativeValue_ReturnsPositiveValue()
    {
        // Arrange
        var fp = FixedPoint64.FromDecimal(-123.456m, 6);

        // Act
        var result = FixedPoint64.Abs(fp);

        // Assert
        result.ToDecimal().Should().BeApproximately(123.456m, 0.000001m);
    }

    [Theory]
    [InlineData(10.5, 15.5, true)]
    [InlineData(15.5, 10.5, false)]
    [InlineData(10.5, 10.5, false)]
    public void LessThan_Comparison_ReturnsCorrectResult(decimal left, decimal right, bool expected)
    {
        // Arrange
        var fp1 = FixedPoint64.FromDecimal(left, 6);
        var fp2 = FixedPoint64.FromDecimal(right, 6);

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
        var fp1 = FixedPoint64.FromDecimal(left, 6);
        var fp2 = FixedPoint64.FromDecimal(right, 6);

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
        var fp1 = FixedPoint64.FromDecimal(left, 6);
        var fp2 = FixedPoint64.FromDecimal(right, 6);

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
        var fp1 = FixedPoint64.FromDecimal(left, 6);
        var fp2 = FixedPoint64.FromDecimal(right, 6);

        // Act
        var result = fp1 >= fp2;

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void Zero_ReturnsZeroValue()
    {
        // Act
        var fp = FixedPoint64.Zero(6);

        // Assert
        fp.RawValue.Should().Be(0);
        fp.ToDecimal().Should().Be(0m);
    }

    [Fact]
    public void One_ReturnsOneValue()
    {
        // Act
        var fp = FixedPoint64.One(6);

        // Assert
        fp.RawValue.Should().Be(1000000);
        fp.ToDecimal().Should().Be(1m);
    }

    [Fact]
    public void MaxValue_ReturnsMaximumValue()
    {
        // Act
        var fp = FixedPoint64.MaxValue(6);

        // Assert
        fp.RawValue.Should().Be(long.MaxValue);
    }

    [Fact]
    public void MinValue_ReturnsMinimumValue()
    {
        // Act
        var fp = FixedPoint64.MinValue(6);

        // Assert
        fp.RawValue.Should().Be(long.MinValue);
    }

    [Theory]
    [InlineData(123.456789, 6, 4, 123.4568)]
    [InlineData(123.456123, 6, 4, 123.4561)]
    [InlineData(123.456550, 6, 4, 123.4566)]
    public void Round_ToFewerDecimalPlaces_ReturnsCorrectResult(decimal value, byte originalPlaces, byte targetPlaces, decimal expected)
    {
        // Arrange
        var fp = FixedPoint64.FromDecimal(value, originalPlaces);

        // Act
        var result = fp.Round(targetPlaces);

        // Assert
        result.ToDecimal().Should().BeApproximately(expected, 0.0001m);
    }

    [Theory]
    [InlineData(123.456789, 6, 4, 123.4567)]
    [InlineData(123.456999, 6, 4, 123.4569)]
    [InlineData(-123.456789, 6, 4, -123.4567)]
    public void Truncate_ToFewerDecimalPlaces_ReturnsCorrectResult(decimal value, byte originalPlaces, byte targetPlaces, decimal expected)
    {
        // Arrange
        var fp = FixedPoint64.FromDecimal(value, originalPlaces);

        // Act
        var result = fp.Truncate(targetPlaces);

        // Assert
        result.ToDecimal().Should().BeApproximately(expected, 0.0001m);
    }

    [Fact]
    public void ToString_WithDefaultFormat_ReturnsCorrectString()
    {
        // Arrange
        var fp = FixedPoint64.FromDecimal(123.46m, 2);

        // Act
        var result = fp.ToString();

        // Assert
        result.Should().Be("123.46");
    }

    [Fact]
    public void Equality_WithSameValues_ReturnsTrue()
    {
        // Arrange
        var fp1 = FixedPoint64.FromDecimal(123.456m, 6);
        var fp2 = FixedPoint64.FromDecimal(123.456m, 6);

        // Act & Assert
        fp1.Should().Be(fp2);
        (fp1 == fp2).Should().BeTrue();
        (fp1 != fp2).Should().BeFalse();
    }

    [Fact]
    public void Equality_WithDifferentValues_ReturnsFalse()
    {
        // Arrange
        var fp1 = FixedPoint64.FromDecimal(123.456m, 6);
        var fp2 = FixedPoint64.FromDecimal(123.457m, 6);

        // Act & Assert
        fp1.Should().NotBe(fp2);
        (fp1 == fp2).Should().BeFalse();
        (fp1 != fp2).Should().BeTrue();
    }
}
