using System.Numerics;
using AxiomSharp.NumberSystems.Conversion;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/number-systems-conversion.md.</summary>
public class NumberSystemsExamples
{
    [Fact]
    public void PositionalConversion()
    {
        #region PositionalConversion
        PolyadicNumber dual = PolyadicNumber.FromDecimal(43.375, 2);

        string text = dual.ToString();             // "[2]101011.011"  (base marker, then the digits)
        double back = dual.ToDecimal();            // 43.375

        // Integers: successive division by B gives the digits a_0, a_1, ...
        PolyadicNumber hex = PolyadicNumber.Hexadecimal(255);   // [16]FF
        IReadOnlyList<int> digits = hex.Digits;                 // 15, 15  (least significant digit first)
        #endregion

        Assert.Equal("[2]101011.011", text);
        Assert.Equal(43.375, back);
        Assert.Equal("[16]FF", hex.ToString());
        Assert.Equal([15, 15], digits.ToArray());
    }

    [Fact]
    public void ParseAndConvertBases()
    {
        #region ParseAndConvertBases
        // a = sum of a_k * B^k  with the digit string read from the left
        PolyadicNumber octal = PolyadicNumber.Parse("377", 8);
        double value = octal.ToDecimal();                       // 3*64 + 7*8 + 7 = 255

        PolyadicNumber binary = octal.ToBinary();               // [2]11111111
        PolyadicNumber hex = binary.ToHexadecimal();            // [16]FF
        #endregion

        Assert.Equal(255.0, value);
        Assert.Equal("[2]11111111", binary.ToString());
        Assert.Equal("[16]FF", hex.ToString());
    }

    [Fact]
    public void BcdEncoding()
    {
        #region BcdEncoding
        BCDNumber bcd = BCDNumber.FromDecimal(125);              // digits 1, 2, 5

        IReadOnlyList<int> bits = bcd.ToBinary().Digits;         // 0001 0010 0101 written from the least significant bit: 1,0,1,0,0,1,0,0,1,0,0,0
        BCDNumber again = BCDNumber.FromBinary(bcd.ToBinary());  // back from the bit pattern
        long decimalValue = again.ToDecimal();                   // 125

        // signed and fractional BCD: packed decimal with a sign nibble (C = +, D = -)
        BCDNumber price = BCDNumber.FromDecimal(-12.50m);         // digits 1, 2, 5, 0; two fractional digits
        string packed = price.ToPackedString();                   // 0000 0001 0010 0101 0000 1101
        Rational exactPrice = price.ToRational();                  // -25/2
        #endregion

        Assert.Equal("125", bcd.ToString());
        Assert.Equal([1, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 0], bits.ToArray());
        Assert.Equal(125L, decimalValue);
        Assert.Equal(bcd, again);
        Assert.Equal("-12.50", price.ToString());
        Assert.Equal("0000 0001 0010 0101 0000 1101", packed);
        Assert.Equal(new Rational(-25, 2), exactPrice);
        Assert.Equal(price, BCDNumber.FromPacked(packed, 2));
        Assert.Equal("-7", BCDNumber.FromDecimal(-7).ToString());
        Assert.Equal(-7L, BCDNumber.FromDecimal(-7).ToDecimal());
        Assert.Equal("0001 0010 0101 1100", bcd.ToPackedString());
        Assert.Equal(BCDNumber.FromDecimal(0.125m), BCDNumber.FromRational(new Rational(1, 8), 3));
        Assert.Throws<ArgumentException>(() => BCDNumber.FromRational(new Rational(1, 3), 5));
        Assert.Throws<InvalidOperationException>(() => price.ToDecimal());
        Assert.Throws<InvalidOperationException>(() => price.ToBinary());
        Assert.Equal("0.05", BCDNumber.FromDecimal(0.05m).ToString());
    }

    [Fact]
    public void ExactConversion()
    {
        #region ExactConversion
        // Negative numbers keep their sign, large integers stay exact.
        PolyadicNumber minusFive = PolyadicNumber.FromDecimal(-5L, 2);          // [2]-101
        PolyadicNumber big = PolyadicNumber.FromInteger(BigInteger.Pow(2, 80) + 1, 16);

        // The exact value is a Rational; fractions terminating in the target base convert exactly.
        Rational value = PolyadicNumber.Parse("0.011", 2).ToRational();         // 3/8
        PolyadicNumber decimalForm = PolyadicNumber.Parse("0.011", 2).ToBase(10);   // [10]0.375

        // A fraction that does not terminate in the target base is rounded; choose the length yourself.
        PolyadicNumber tenth = PolyadicNumber.Parse("0.1", 10).ToBase(2, 12);   // [2]0.00011001101 (1/10 rounded to 12 bits, trailing zero dropped)
        #endregion

        Assert.Equal("[2]-101", minusFive.ToString());
        Assert.Equal("[16]100000000000000000001", big.ToString());
        Assert.Equal(new Rational(3, 8), value);
        Assert.Equal("[10]0.375", decimalForm.ToString());
        Assert.Equal("[2]0.00011001101", tenth.ToString());
        Assert.True(Rational.Abs(tenth.ToRational() - new Rational(1, 10)) <= new Rational(1, 8192));
    }

    [Fact]
    public void RomanNumerals()
    {
        #region RomanNumerals
        var year = new RomanNumeral(1994);
        string text = year.ToString();                          // MCMXCIV = 1000 + (1000-100) + (100-10) + (5-1)
        RomanNumeral parsed = RomanNumeral.Parse("mmxxvi");     // 2026, case-insensitive
        bool valid = RomanNumeral.TryParse("IIII", out _);      // false: the canonical spelling of 4 is IV
        string large = new RomanNumeral(14_400).ToString();     // X̅I̅V̅CD: barred 14 thousands + 400
        int fromBar = RomanNumeral.Parse("I\u0305V\u0305").Value; // 4000
        #endregion

        Assert.Equal("MCMXCIV", text);
        Assert.Equal(2026, parsed.Value);
        Assert.False(valid);
        Assert.Equal("X\u0305I\u0305V\u0305CD", large);
        Assert.Equal(4000, fromBar);
        for (int i = 0; i <= 3999; i++)
        {
            Assert.Equal(i, RomanNumeral.Parse(new RomanNumeral(i).ToString()).Value);
        }

        for (int i = 4000; i <= RomanNumeral.MaxValue; i += 997)
        {
            Assert.Equal(i, RomanNumeral.Parse(new RomanNumeral(i).ToString()).Value);
        }

        Assert.Equal(RomanNumeral.MaxValue, RomanNumeral.Parse(new RomanNumeral(RomanNumeral.MaxValue).ToString()).Value);
        Assert.Equal("N", new RomanNumeral(0).ToString());
        Assert.Throws<ArgumentOutOfRangeException>(() => new RomanNumeral(4_000_000));
        Assert.False(RomanNumeral.TryParse("I\u0305I\u0305I\u0305", out _));   // 3000 is MMM, not barred
        Assert.False(RomanNumeral.TryParse("I\u0305V\u0305MM", out _));          // the rest must be below 1000
        Assert.False(RomanNumeral.TryParse("VX", out _));
        Assert.False(RomanNumeral.TryParse("MMMM", out _));
    }

    [Fact]
    public void MachineNumbers()
    {
        #region MachineNumbers
        // 0.1 as a 32-bit float: the nearest binary fraction, not 1/10.
        MachineNumber tenth = MachineNumber.FromDouble(0.1, FloatFormat.Single);
        string bits = tenth.ToBitString();            // "0 01111011 10011001100110011001101"
        Rational exact = tenth.ToRational();          // 13421773 / 134217728

        // Machine arithmetic: the exact result is rounded once (ties to even).
        var a = MachineNumber.FromDouble(0.1, FloatFormat.Double);
        var b = MachineNumber.FromDouble(0.2, FloatFormat.Double);
        double sum = (a + b).ToDouble();              // 0.30000000000000004 = 0.1 + 0.2 in double arithmetic

        // Range limits of the 16-bit format: overflow gives infinity, tiny values become subnormal.
        MachineNumber max = MachineNumber.MaxValue(FloatFormat.Half);                    // 65504
        MachineNumber overflow = MachineNumber.Round(70000, FloatFormat.Half);   // Infinity
        Rational epsilon = FloatFormat.Double.Epsilon;                                   // 2^-52

        // IEEE 754 special values, square root, fused multiply-add and directed rounding
        var one = MachineNumber.FromDouble(1, FloatFormat.Double);
        var zero = MachineNumber.FromDouble(0, FloatFormat.Double);
        MachineNumber inf = one / zero;                                                  // +Infinity
        MachineNumber nan = inf - inf;                                                   // NaN
        MachineNumber root2 = MachineNumber.Sqrt(MachineNumber.FromDouble(2, FloatFormat.Double));   // = Math.Sqrt(2)
        MachineNumber fma = MachineNumber.FusedMultiplyAdd(a, b, -(a + b));             // 0.1*0.2 - 0.30000000000000004, one rounding
        MachineNumber down = MachineNumber.Divide(one, MachineNumber.FromDouble(3, FloatFormat.Double), RoundingMode.TowardNegative);

        // remainder (exact: 7.5 - 2 * 4 = -0.5), round to integral in the same format, convert to an integer
        MachineNumber rem = MachineNumber.Remainder(MachineNumber.FromDouble(7.5, FloatFormat.Double), MachineNumber.FromDouble(2, FloatFormat.Double));
        MachineNumber even = MachineNumber.RoundToIntegral(MachineNumber.FromDouble(2.5, FloatFormat.Double));            // 2 (ties to even)
        BigInteger? up = MachineNumber.ConvertToInteger(MachineNumber.FromDouble(2.1, FloatFormat.Double), RoundingMode.TowardPositive); // 3
        BigInteger? invalid = MachineNumber.ConvertToInteger(nan);                                                         // null
        #endregion

        Assert.Equal("0 01111011 10011001100110011001101", bits);
        Assert.Equal(new Rational(13421773, 134217728), exact);
        Assert.Equal(0.1 + 0.2, sum);
        Assert.NotEqual(0.3, sum);
        Assert.Equal(new Rational(65504), max.ToRational());
        Assert.True(overflow.IsInfinity);
        Assert.Equal(Rational.Pow(new Rational(2), -52), epsilon);
        Assert.True(inf.IsInfinity && !inf.IsNegative);
        Assert.True(nan.IsNaN);
        Assert.Equal(Math.Sqrt(2), root2.ToDouble());
        Assert.Equal(Math.FusedMultiplyAdd(0.1, 0.2, -(0.1 + 0.2)), fma.ToDouble());
        Assert.True(down.ToRational() < new Rational(1, 3));
        Assert.Equal(1.0 / 3.0, down.ToDouble());     // 1/3 in binary64 happens to round down to nearest as well
        Assert.Equal(new Rational(-1, 2), rem.ToRational());
        Assert.Equal(Math.IEEERemainder(7.5, 2), rem.ToDouble());
        Assert.Equal(new Rational(2), even.ToRational());
        Assert.Equal(new BigInteger(3), up);
        Assert.Null(invalid);

        // Agreement with the hardware formats for many values (including subnormals and rounding carries).
        foreach (var v in new[] { 1.0, -2.5, 1e-310, 3.4e38, 1.17549435e-38, 123456.789, double.Epsilon })
        {
            Assert.Equal(v, MachineNumber.FromDouble(v, FloatFormat.Double).ToDouble());
            Assert.Equal((float)v, (float)MachineNumber.FromDouble(v, FloatFormat.Single).ToDouble());
            Assert.Equal(BitConverter.SingleToInt32Bits((float)v), Convert.ToInt32(MachineNumber.FromDouble(v, FloatFormat.Single).ToBitString().Replace(" ", ""), 2));
        }
        Assert.Equal(1.0 / 3.0, (MachineNumber.FromDouble(1, FloatFormat.Double) / MachineNumber.FromDouble(3, FloatFormat.Double)).ToDouble());
        Assert.True(MachineNumber.MinSubnormal(FloatFormat.Half).IsSubnormal);
        Assert.Equal(new Rational(1, 1 << 24), MachineNumber.MinSubnormal(FloatFormat.Half).ToRational());
    }

    [Fact]
    public void DecimalMachineNumbers()
    {
        #region DecimalMachineNumbers
        var d64 = DecimalFloatFormat.Decimal64;                        // p = 16, emax = 384, bias 398

        // 0.1 + 0.2 is exact in a decimal format (unlike binary64)
        var sum = DecimalMachineNumber.Parse("0.1", d64) + DecimalMachineNumber.Parse("0.2", d64);
        string text = sum.ToString();                                  // "0.3"  (coefficient 3, exponent -1)
        BigInteger bid = sum.ToBid();                                  // 0x31A0000000000003

        // the cohort: 1.20 * 3.0 = 3.600 keeps the trailing zeros (preferred exponent -2 + -1)
        var d32 = DecimalFloatFormat.Decimal32;
        string product = (DecimalMachineNumber.Parse("1.20", d32) * DecimalMachineNumber.Parse("3.0", d32)).ToString();   // "3.600"

        // bit patterns of 1: BID and DPD
        var one = DecimalMachineNumber.Round(1, d32);
        BigInteger oneBid = one.ToBid();                               // 0x32800001
        BigInteger oneDpd = one.ToDpd();                               // 0x22500001

        // correctly rounded division in the five rounding modes: 1/3 to 7 digits
        var three = DecimalMachineNumber.Round(3, d32);
        string nearest = (one / three).ToString();                                                       // "0.3333333"
        string up = DecimalMachineNumber.Divide(one, three, RoundingMode.TowardPositive).ToString();     // "0.3333334"

        // binary <-> decimal: the double 0.1 has 16 significant digits 1000000000000000 in decimal64
        var fromDouble = DecimalMachineNumber.FromDouble(0.1, d64);    // 1000000000000000E-16
        double back = DecimalMachineNumber.Parse("0.1", d64).ToDouble();   // 0.1 (correctly rounded to binary64)

        // range of decimal32: largest 9.999999E+96, overflow to infinity, subnormals down to 1E-101
        var max = DecimalMachineNumber.MaxValue(d32);
        bool overflow = (max + max).IsInfinity;                        // true
        var tiny = DecimalMachineNumber.Parse("1.5E-100", d32);        // subnormal: 15E-101
        #endregion

        Assert.Equal("0.3", text);
        Assert.Equal(BigInteger.Parse("031A0000000000003", System.Globalization.NumberStyles.HexNumber), bid);
        Assert.Equal("3.600", product);
        Assert.Equal(new BigInteger(0x32800001), oneBid);
        Assert.Equal(new BigInteger(0x22500001), oneDpd);
        Assert.Equal("0.3333333", nearest);
        Assert.Equal("0.3333334", up);
        Assert.Equal((BigInteger.Pow(10, 15), -16), (fromDouble.Coefficient, fromDouble.Exponent));
        Assert.Equal(0.1, back);
        Assert.Equal("9.999999E+96", max.ToString());
        Assert.True(overflow);
        Assert.True(tiny.IsSubnormal);
        Assert.Equal((new BigInteger(15), -101), (tiny.Coefficient, tiny.Exponent));
    }

    // Not included in the documentation: pins the remaining limitations.
    [Fact]
    public void KnownLimitations()
    {
        // ToDecimal is a double: beyond 2^53 it is rounded, ToRational stays exact.
        var big = PolyadicNumber.FromDecimal((1L << 53) + 1, 2);
        Assert.NotEqual((1L << 53) + 1, (long)big.ToDecimal());
        Assert.Equal(new Rational((1L << 53) + 1), big.ToRational());

        // Equality compares the representation, not the value.
        Assert.NotEqual(PolyadicNumber.Parse("1010", 2), PolyadicNumber.Parse("A", 16));

        // Parse is limited to base 36.
        Assert.Throws<ArgumentException>(() => PolyadicNumber.Parse("1", 40));
    }
}
