using AxiomSharp.NumberSystems.Conversion;
using FsCheck;
using FsCheck.Xunit;
using Xunit;

namespace AxiomSharp.Tests.NumberSystems;

/// <summary>
/// Tests for PolyadicNumber.4.1 examples and mathematical properties.
/// Includes property-based testing for roundtrip conversions and mathematical invariants.
/// </summary>
public class PolyadicNumberTests
{
    [Fact]
    public void PolyadicNumber_FromDecimal_Binary_ConvertsCorrectly()
    {
        var testCases = new[]
        {
            (decimalValue: 0L, binary: "0"),
            (decimalValue: 1L, binary: "1"),
            (decimalValue: 2L, binary: "10"),
            (decimalValue: 3L, binary: "11"),
            (decimalValue: 8L, binary: "1000"),
            (decimalValue: 15L, binary: "1111"),
            (decimalValue: 255L, binary: "11111111") // 8-bit max
        };

        foreach (var (decimalValue, expectedBinary) in testCases)
        {
            var binary = PolyadicNumber.Binary(decimalValue);
            var actualBinary = ExtractDigits(binary);

            Assert.Equal(expectedBinary, actualBinary);
            Assert.Equal(2, binary.Base);
            Assert.Equal(decimalValue, (long)binary.ToDecimal());
        }
    }

    [Fact]
    public void PolyadicNumber_FromDecimal_Octal_ConvertsCorrectly()
    {
        var testCases = new[]
        {
            (decimalValue: 0L, octal: "0"),
            (decimalValue: 7L, octal: "7"),
            (decimalValue: 8L, octal: "10"),
            (decimalValue: 64L, octal: "100"),
            (decimalValue: 511L, octal: "777") // 3 octal digits max
        };

        foreach (var (decimalValue, expectedOctal) in testCases)
        {
            var octal = PolyadicNumber.Octal(decimalValue);
            var actualOctal = ExtractDigits(octal);

            Assert.Equal(expectedOctal, actualOctal);
            Assert.Equal(8, octal.Base);
            Assert.Equal(decimalValue, (long)octal.ToDecimal());
        }
    }

    [Fact]
    public void PolyadicNumber_FromDecimal_Hexadecimal_ConvertsCorrectly()
    {
        var testCases = new[]
        {
            (decimalValue: 0L, hex: "0"),
            (decimalValue: 15L, hex: "F"),
            (decimalValue: 16L, hex: "10"),
            (decimalValue: 255L, hex: "FF"),
            (decimalValue: 4095L, hex: "FFF") // 3 hex digits max
        };

        foreach (var (decimalValue, expectedHex) in testCases)
        {
            var hex = PolyadicNumber.Hexadecimal(decimalValue);
            var actualHex = ExtractDigits(hex);

            Assert.Equal(expectedHex, actualHex);
            Assert.Equal(16, hex.Base);
            Assert.Equal(decimalValue, (long)hex.ToDecimal());
        }
    }

    private string ExtractDigits(PolyadicNumber number)
    {
        // Extract digits representation for comparison
        return System.Text.RegularExpressions.Regex.Replace(number.ToString(), @"^\[\d+\]", "");
    }

    [Property]
    public void RoundTripConversion_Binary_ShouldPreserveValue(PositiveInt value)
    {
        var originalValue = (long)value.Item;
        var binary = PolyadicNumber.Binary(originalValue);
        var convertedBack = (long)binary.ToDecimal();

        Assert.Equal(originalValue, convertedBack);
    }

    [Property]
    public void RoundTripConversion_Octal_ShouldPreserveValue(PositiveInt value)
    {
        var originalValue = (long)value.Item;
        var octal = PolyadicNumber.Octal(originalValue);
        var convertedBack = (long)octal.ToDecimal();

        Assert.Equal(originalValue, convertedBack);
    }

    [Property]
    public void RoundTripConversion_Hexadecimal_ShouldPreserveValue(PositiveInt value)
    {
        var originalValue = (long)value.Item;
        var hex = PolyadicNumber.Hexadecimal(originalValue);
        var convertedBack = (long)hex.ToDecimal();

        Assert.Equal(originalValue, convertedBack);
    }

    [Theory]
    [InlineData(2, 1023)] // Binary up to 10 bits
    [InlineData(8, 511)]  // Octal up to 3 digits
    [InlineData(16, 4095)] // Hex up to 3 digits
    public void PolyadicNumber_BaseValidation_ShouldWork(int baseValue, long maxValue)
    {
        for (long i = 0; i <= Math.Min(maxValue, 100); i++)
        {
            var number = PolyadicNumber.FromDecimal(i, baseValue);
            Assert.Equal(baseValue, number.Base);
            Assert.Equal(i, (long)number.ToDecimal());
        }
    }
}
