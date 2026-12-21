#nullable enable

using AxiomSharp.Core.NumberSystems;
using FluentAssertions;
using Xunit;

namespace AxiomSharp.Tests.Core.NumberSystems;

public class FixedPoint32Tests
{
    private const byte DecimalPlaces = 4;

    [Fact]
    public void Constructor_WithValidValues_CreatesCorrectInstance()
    {
        // Arrange & Act
        var fp = new FixedPoint32(12345, DecimalPlaces);

        // Assert
        fp.RawValue.Should().Be(12345);
        fp.DecimalPlaces.Should().Be(DecimalPlaces);
        fp.ScaleFactor.Should().Be(10000);
    }

    [Fact]
    public void Constructor_WithInvalidDecimalPlaces_ThrowsException()
    {
        // Act & Assert
        var action = () => new FixedPoint32(100, 10);
        action.Should().Throw<ArgumentException>()
            .WithMessage("*Decimal places must be between 0 and 9*");
    }

    [Theory]
    [InlineData("123.45", 4, 1234500)]
    [InlineData("-123.45", 4, -1234500)]
    [InlineData("0.0001", 4, 1)]
    [InlineData("0", 4, 0)]
    public void FromDecimal_WithValidValues_CreatesCorrectInstance(string valueText, byte decimalPlaces, int expectedRaw)
    {
        // decimal literals cannot appear in attributes; parse from text so the test does not depend on
        // double->decimal conversion (exact since .NET 11, rounded to 15 digits before).
        var value = decimal.Parse(valueText, System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var fp = FixedPoint32.FromDecimal(value, decimalPlaces);

        // Assert
        fp.RawValue.Should().Be(expectedRaw);
        fp.DecimalPlaces.Should().Be(decimalPlaces);
    }

    [Theory]
    [InlineData(123.45, 4, 1234500)]
    [InlineData(-123.45, 4, -1234500)]
    [InlineData(0.0001, 4, 1)]
    [InlineData(0, 4, 0)]
    public void FromDouble_WithValidValues_CreatesCorrectInstance(double value, byte decimalPlaces, int expectedRaw)
    {
        // Act
        var fp = FixedPoint32.FromDouble(value, decimalPlaces);

        // Assert
        fp.RawValue.Should().Be(expectedRaw);
        fp.DecimalPlaces.Should().Be(decimalPlaces);
    }

    [Theory]
    [InlineData(123, 4, 1230000)]
    [InlineData(-123, 4, -1230000)]
    [InlineData(0, 4, 0)]
    public void FromInt32_WithValidValues_CreatesCorrectInstance(int value, byte decimalPlaces, int expectedRaw)
    {
        // Act
        var fp = FixedPoint32.FromInt32(value, decimalPlaces);

        // Assert
        fp.RawValue.Should().Be(expectedRaw);
        fp.DecimalPlaces.Should().Be(decimalPlaces);
    }

    [Fact]
    public void ToDecimal_ReturnsCorrectValue()
    {
        // Arrange
        var fp = FixedPoint32.FromDecimal(123.4567m, 4);

        // Act
        var result = fp.ToDecimal();

        // Assert
        result.Should().BeApproximately(123.4567m, 0.0001m);
    }

    [Fact]
    public void ToDouble_ReturnsCorrectValue()
    {
        // Arrange
        var fp = FixedPoint32.FromDouble(123.4567, 4);

        // Act
        var result = fp.ToDouble();

        // Assert
        result.Should().BeApproximately(123.4567, 0.0001);
    }

    [Fact]
    public void IntegerPart_ReturnsCorrectValue()
    {
        // Arrange
        var fp = FixedPoint32.FromDecimal(123.4567m, 4);

        // Act
        var result = fp.IntegerPart;

        // Assert
        result.Should().Be(123);
    }

    [Fact]
    public void FractionalPart_ReturnsCorrectValue()
    {
        // Arrange
        var fp = FixedPoint32.FromDecimal(123.4567m, 4);

        // Act
        var result = fp.FractionalPart;

        // Assert
        result.Should().Be(4567);
    }

    [Fact]
    public void Addition_WithSameDecimalPlaces_ReturnsCorrectResult()
    {
        // Arrange
        var fp1 = FixedPoint32.FromDecimal(123.45m, 4);
        var fp2 = FixedPoint32.FromDecimal(67.89m, 4);

        // Act
        var result = fp1 + fp2;

        // Assert
        result.ToDecimal().Should().BeApproximately(191.34m, 0.0001m);
    }

    [Fact]
    public void Addition_WithDifferentDecimalPlaces_ThrowsException()
    {
        // Arrange
        var fp1 = FixedPoint32.FromDecimal(123.45m, 4);
        var fp2 = FixedPoint32.FromDecimal(67.89m, 2);

        // Act & Assert
        var action = () => fp1 + fp2;
        action.Should().Throw<InvalidOperationException>()
            .WithMessage("*Cannot add FixedPoint32 values with different decimal places*");
    }

    [Fact]
    public void Subtraction_WithSameDecimalPlaces_ReturnsCorrectResult()
    {
        // Arrange
        var fp1 = FixedPoint32.FromDecimal(123.45m, 4);
        var fp2 = FixedPoint32.FromDecimal(67.89m, 4);

        // Act
        var result = fp1 - fp2;

        // Assert
        result.ToDecimal().Should().BeApproximately(55.56m, 0.0001m);
    }

    [Fact]
    public void Multiplication_WithSameDecimalPlaces_ReturnsCorrectResult()
    {
        // Arrange
        var fp1 = FixedPoint32.FromDecimal(12.5m, 4);
        var fp2 = FixedPoint32.FromDecimal(2.5m, 4);

        // Act
        var result = fp1 * fp2;

        // Assert
        result.ToDecimal().Should().BeApproximately(31.25m, 0.0001m);
    }

    [Fact]
    public void Division_WithSameDecimalPlaces_ReturnsCorrectResult()
    {
        // Arrange
        var fp1 = FixedPoint32.FromDecimal(100m, 4);
        var fp2 = FixedPoint32.FromDecimal(4m, 4);

        // Act
        var result = fp1 / fp2;

        // Assert
        result.ToDecimal().Should().BeApproximately(25m, 0.0001m);
    }

    [Fact]
    public void Division_ByZero_ThrowsException()
    {
        // Arrange
        var fp1 = FixedPoint32.FromDecimal(100m, 4);
        var fp2 = FixedPoint32.Zero(4);

        // Act & Assert
        var action = () => fp1 / fp2;
        action.Should().Throw<DivideByZeroException>();
    }

    [Fact]
    public void Negation_ReturnsCorrectResult()
    {
        // Arrange
        var fp = FixedPoint32.FromDecimal(123.45m, 4);

        // Act
        var result = -fp;

        // Assert
        result.ToDecimal().Should().BeApproximately(-123.45m, 0.0001m);
    }

    [Fact]
    public void Abs_WithPositiveValue_ReturnsSameValue()
    {
        // Arrange
        var fp = FixedPoint32.FromDecimal(123.45m, 4);

        // Act
        var result = FixedPoint32.Abs(fp);

        // Assert
        result.ToDecimal().Should().BeApproximately(123.45m, 0.0001m);
    }

    [Fact]
    public void Abs_WithNegativeValue_ReturnsPositiveValue()
    {
        // Arrange
        var fp = FixedPoint32.FromDecimal(-123.45m, 4);

        // Act
        var result = FixedPoint32.Abs(fp);

        // Assert
        result.ToDecimal().Should().BeApproximately(123.45m, 0.0001m);
    }

    [Theory]
    [InlineData(10.5, 15.5, true)]
    [InlineData(15.5, 10.5, false)]
    [InlineData(10.5, 10.5, false)]
    public void LessThan_Comparison_ReturnsCorrectResult(decimal left, decimal right, bool expected)
    {
        // Arrange
        var fp1 = FixedPoint32.FromDecimal(left, 4);
        var fp2 = FixedPoint32.FromDecimal(right, 4);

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
        var fp1 = FixedPoint32.FromDecimal(left, 4);
        var fp2 = FixedPoint32.FromDecimal(right, 4);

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
        var fp1 = FixedPoint32.FromDecimal(left, 4);
        var fp2 = FixedPoint32.FromDecimal(right, 4);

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
        var fp1 = FixedPoint32.FromDecimal(left, 4);
        var fp2 = FixedPoint32.FromDecimal(right, 4);

        // Act
        var result = fp1 >= fp2;

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void Zero_ReturnsZeroValue()
    {
        // Act
        var fp = FixedPoint32.Zero(4);

        // Assert
        fp.RawValue.Should().Be(0);
        fp.ToDecimal().Should().Be(0m);
    }

    [Fact]
    public void One_ReturnsOneValue()
    {
        // Act
        var fp = FixedPoint32.One(4);

        // Assert
        fp.RawValue.Should().Be(10000);
        fp.ToDecimal().Should().Be(1m);
    }

    [Fact]
    public void MaxValue_ReturnsMaximumValue()
    {
        // Act
        var fp = FixedPoint32.MaxValue(4);

        // Assert
        fp.RawValue.Should().Be(int.MaxValue);
    }

    [Fact]
    public void MinValue_ReturnsMinimumValue()
    {
        // Act
        var fp = FixedPoint32.MinValue(4);

        // Assert
        fp.RawValue.Should().Be(int.MinValue);
    }

    [Theory]
    [InlineData(123.4567, 4, 2, 123.46)]
    [InlineData(123.4512, 4, 2, 123.45)]
    [InlineData(123.4550, 4, 2, 123.46)]
    public void Round_ToFewerDecimalPlaces_ReturnsCorrectResult(decimal value, byte originalPlaces, byte targetPlaces, decimal expected)
    {
        // Arrange
        var fp = FixedPoint32.FromDecimal(value, originalPlaces);

        // Act
        var result = fp.Round(targetPlaces);

        // Assert
        result.ToDecimal().Should().BeApproximately(expected, 0.01m);
    }

    [Theory]
    [InlineData(123.4567, 4, 2, 123.45)]
    [InlineData(123.4599, 4, 2, 123.45)]
    [InlineData(-123.4567, 4, 2, -123.45)]
    public void Truncate_ToFewerDecimalPlaces_ReturnsCorrectResult(decimal value, byte originalPlaces, byte targetPlaces, decimal expected)
    {
        // Arrange
        var fp = FixedPoint32.FromDecimal(value, originalPlaces);

        // Act
        var result = fp.Truncate(targetPlaces);

        // Assert
        result.ToDecimal().Should().BeApproximately(expected, 0.01m);
    }

    [Fact]
    public void ToString_WithDefaultFormat_ReturnsCorrectString()
    {
        // Arrange
        var fp = FixedPoint32.FromDecimal(123.45m, 2);

        // Act
        var result = fp.ToString();

        // Assert
        result.Should().Be("123.45");
    }

    [Fact]
    public void Equality_WithSameValues_ReturnsTrue()
    {
        // Arrange
        var fp1 = FixedPoint32.FromDecimal(123.45m, 4);
        var fp2 = FixedPoint32.FromDecimal(123.45m, 4);

        // Act & Assert
        fp1.Should().Be(fp2);
        (fp1 == fp2).Should().BeTrue();
        (fp1 != fp2).Should().BeFalse();
    }

    [Fact]
    public void Equality_WithDifferentValues_ReturnsFalse()
    {
        // Arrange
        var fp1 = FixedPoint32.FromDecimal(123.45m, 4);
        var fp2 = FixedPoint32.FromDecimal(123.46m, 4);

        // Act & Assert
        fp1.Should().NotBe(fp2);
        (fp1 == fp2).Should().BeFalse();
        (fp1 != fp2).Should().BeTrue();
    }
}
