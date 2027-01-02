using System.Globalization;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.Core.NumberSystems;

/// <summary>Formats with a precision round the fraction itself, never a double or a decimal on the way.</summary>
public class RationalFormatTests
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    [Fact]
    public void LargePartsKeepEveryDigit()
    {
        // e^(pi sqrt(163)) = 262537412640768743.99999999999925007259719818568887935...
        var x = Fn.Exp(Fn.Pi * Fn.Sqrt(163)).Evaluate(60);

        Assert.Equal("262537412640768743.9999999999992500725972", x.ToString("F22", Invariant));
        Assert.Equal("262,537,412,640,768,744.00", x.ToString("N2", Invariant));
        Assert.Equal("2.6253741264076874399999999999925E+017", x.ToString("E31", Invariant));
    }

    [Fact]
    public void PrecisionBeyondDecimal()
    {
        Assert.Equal("0." + new string('3', 60), new Rational(1, 3).ToString("F60", Invariant));
        Assert.Equal("6." + new string('6', 39) + "7E-001", new Rational(2, 3).ToString("E40", Invariant));
        Assert.Equal("1" + new string('0', 400) + ".0", Rational.Pow(10, 400).ToString("F1", Invariant));
        Assert.Equal("1.00E-400", Rational.Pow(10, -400).ToString("E2", Invariant));
    }

    [Theory]
    [InlineData(1, 8, "F2", "0.13")] // halves go away from zero
    [InlineData(-1, 8, "F2", "-0.13")]
    [InlineData(1999, 2000, "E2", "1.00E+000")] // the carry moves the exponent
    [InlineData(-1, 1000, "F2", "0.00")] // no negative zero
    [InlineData(0, 1, "E3", "0.000E+000")]
    [InlineData(5, 2, "F0", "3")]
    public void Rounding(int numerator, int denominator, string format, string expected)
        => Assert.Equal(expected, new Rational(numerator, denominator).ToString(format, Invariant));

    [Fact]
    public void AgreesWithDecimalInEveryCulture()
    {
        var random = new Random(51);
        foreach (var name in new[] { "", "en-US", "de-DE", "fr-FR", "hi-IN", "sv-SE", "ar-SA", "de-CH" })
        {
            var culture = CultureInfo.GetCultureInfo(name);
            for (var i = 0; i < 400; i++)
            {
                // denominators of the form 10^k: the decimal is exact as well
                var k = random.Next(0, 7);
                var n = random.Next(-2_000_000_000, 2_000_000_000) / (int)Math.Pow(10, random.Next(0, 9));
                var exact = new Rational(n, (BigInteger)Math.Pow(10, k));
                var reference = n / (decimal)Math.Pow(10, k);
                foreach (var format in new[] { "F0", "F3", "f8", "N0", "N2", "C0", "C2", "P0", "P1", "E0", "e4", "E12" })
                {
                    Assert.Equal(reference.ToString(format, culture), exact.ToString(format, culture));
                }
            }
        }
    }

    [Fact]
    public void CustomPatternsOfLargePartsUseTheDecimalValue()
    {
        var x = Fn.Exp(Fn.Pi * Fn.Sqrt(163)).Evaluate(60);
        Assert.Equal("262537412640768744.00000000", x.ToString("0.00000000", Invariant)); // a double ends in ...736
    }
}
