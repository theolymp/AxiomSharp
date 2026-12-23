using System.Globalization;
using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberSystems.Conversion;
using Xunit;

namespace AxiomSharp.Tests.NumberSystems;

/// <summary>
/// IEEE 754 decimal formats (<see cref="DecimalMachineNumber"/>). The bit patterns are derived by hand from the field layout:
/// sign | combination field | trailing significand, with $E = q + b$ ($b$ = 101, 398, 6176). BID: if $c &lt; 2^{t+3}$ the $w+2$ exponent
/// bits follow the sign, then $c$; otherwise <c>11</c>, $E$, and $c$ without its implicit leading <c>100</c>. DPD: combination
/// <c>EEddd</c> / <c>11EEd</c>, $w$ further exponent bits, then 10-bit declets. Decimal-to-binary references come from the
/// correctly rounded <see cref="double.Parse(string, IFormatProvider)"/> and <see cref="float"/> conversion.
/// </summary>
public class DecimalMachineNumberTests
{
    private static readonly DecimalFloatFormat D32 = DecimalFloatFormat.Decimal32;
    private static readonly DecimalFloatFormat D64 = DecimalFloatFormat.Decimal64;
    private static readonly DecimalFloatFormat D128 = DecimalFloatFormat.Decimal128;

    private static BigInteger Hex(string hex) => BigInteger.Parse("0" + hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    private static DecimalMachineNumber P(string s, DecimalFloatFormat f) => DecimalMachineNumber.Parse(s, f);

    [Fact]
    public void FormatParameters()
    {
        Assert.Equal((7, 96, -95, 101, -101, 90, 6, 20), (D32.Precision, D32.Emax, D32.Emin, D32.Bias, D32.MinQuantum, D32.MaxQuantum, D32.ExponentContinuationBits, D32.TrailingSignificandBits));
        Assert.Equal((16, 384, 398, -398, 369, 8, 50), (D64.Precision, D64.Emax, D64.Bias, D64.MinQuantum, D64.MaxQuantum, D64.ExponentContinuationBits, D64.TrailingSignificandBits));
        Assert.Equal((34, 6144, 6176, -6176, 6111, 12, 110), (D128.Precision, D128.Emax, D128.Bias, D128.MinQuantum, D128.MaxQuantum, D128.ExponentContinuationBits, D128.TrailingSignificandBits));
        Assert.Equal(191, D32.MaxBiasedExponent);       // q_max + b = 90 + 101
        Assert.Equal(Rational.Pow(new Rational(10), -15), D64.Epsilon);
        Assert.Throws<ArgumentOutOfRangeException>(() => new DecimalFloatFormat(48));
    }

    [Theory]
    [InlineData(32, "32800001", "22500001")]
    [InlineData(64, "31C0000000000001", "2238000000000001")]
    [InlineData(128, "30400000000000000000000000000001", "22080000000000000000000000000001")]
    public void OneEncodings(int bits, string bid, string dpd)
    {
        var f = new DecimalFloatFormat(bits);
        var one = DecimalMachineNumber.Round(Rational.One, f);
        Assert.Equal((BigInteger.One, 0), (one.Coefficient, one.Exponent));
        Assert.Equal(Hex(bid), one.ToBid());
        Assert.Equal(Hex(dpd), one.ToDpd());
        Assert.Equal(one, DecimalMachineNumber.FromBid(Hex(bid), f));
        Assert.Equal(one, DecimalMachineNumber.FromDpd(Hex(dpd), f));
    }

    [Fact]
    public void ExtremeValueEncodings()
    {
        // decimal32 max 9999999E+90: c = 0x98967F >= 2^23 -> "11" form, E = 191; DPD: 11101 111111 + declets 999 999 = 0x0FF 0x0FF
        var max32 = DecimalMachineNumber.MaxValue(D32);
        Assert.Equal(Hex("77F8967F"), max32.ToBid());
        Assert.Equal(Hex("77F3FCFF"), max32.ToDpd());
        Assert.Equal("9.999999E+96", max32.ToString());
        // decimal64 max 9999999999999999E+369 (E = 767)
        var max64 = DecimalMachineNumber.MaxValue(D64);
        Assert.Equal(Hex("77FB86F26FC0FFFF"), max64.ToBid());
        Assert.Equal(Hex("77FCFF3FCFF3FCFF"), max64.ToDpd());
        // decimal128 max: 10^34 - 1 < 2^113 fits the first form, E = 12287 = 0x2FFF
        Assert.Equal(Hex("5FFFED09BEAD87C0378D8E63FFFFFFFF"), DecimalMachineNumber.MaxValue(D128).ToBid());
        // smallest subnormal 1E-101, smallest normal 1000000E-101 = 1E-95
        Assert.Equal(BigInteger.One, DecimalMachineNumber.MinSubnormal(D32).ToBid());
        Assert.Equal(Hex("000F4240"), DecimalMachineNumber.MinNormal(D32).ToBid());
        Assert.Equal(Hex("04000000"), DecimalMachineNumber.MinNormal(D32).ToDpd());
        Assert.True(DecimalMachineNumber.MinSubnormal(D32).IsSubnormal);
        Assert.False(DecimalMachineNumber.MinNormal(D32).IsSubnormal);
        Assert.Equal(Rational.Pow(new Rational(10), -95), DecimalMachineNumber.MinNormal(D32).ToRational());
    }

    [Fact]
    public void SpecialEncodings()
    {
        Assert.Equal(Hex("78000000"), DecimalMachineNumber.Infinity(D32).ToBid());
        Assert.Equal(Hex("F8000000"), DecimalMachineNumber.Infinity(D32, true).ToBid());
        Assert.Equal(Hex("7C000000"), DecimalMachineNumber.NaN(D32).ToBid());
        Assert.Equal(Hex("7E000000"), DecimalMachineNumber.NaN(D32, signaling: true).ToBid());
        Assert.Equal(Hex("7E00000C"), P("sNaN12", D32).ToBid());
        Assert.Equal(Hex("7C000000"), DecimalMachineNumber.NaN(D32).ToDpd());
        Assert.Equal(Hex("80000000"), DecimalMachineNumber.Zero(D32, true, -101).ToBid());   // -0E-101: E = 0
        Assert.Equal(Hex("B2800000"), P("-0", D32).ToBid());                                 // -0E+0
        foreach (var bits in new[] { "78000000", "7C000000", "7E00000C", "FC000001" })
        {
            var x = DecimalMachineNumber.FromBid(Hex(bits), D32);
            Assert.Equal(Hex(bits), x.ToBid());
        }
        Assert.True(DecimalMachineNumber.FromBid(Hex("7E00000C"), D32).IsSignalingNaN);
        Assert.Equal(new BigInteger(12), DecimalMachineNumber.FromBid(Hex("7E00000C"), D32).Coefficient);
        Assert.True(DecimalMachineNumber.FromBid(Hex("79123456"), D32).IsInfinity);       // the rest of an infinity is ignored
        Assert.Equal(BigInteger.Zero, DecimalMachineNumber.FromBid(Hex("7C0FFFFF"), D32).Coefficient); // payload 1048575 >= 10^6
    }

    [Fact]
    public void SecondSignificandFormAndNonCanonical()
    {
        // 9999999E+0: c = 0x98967F needs the "11" form: 11 | E = 101 = 0x65 | low 21 bits 0x18967F
        var c = new DecimalMachineNumber(D32, false, 9999999, 0);
        Assert.Equal(Hex("6CB8967F"), c.ToBid());
        Assert.Equal(c, DecimalMachineNumber.FromBid(Hex("6CB8967F"), D32));
        // the same form with c = 2^24 - 1 > 10^7 - 1 is non-canonical: value 0, the exponent is kept
        var z = DecimalMachineNumber.FromBid(Hex("6CBFFFFF"), D32);
        Assert.True(z.IsZero);
        Assert.Equal(0, z.Exponent);
        // first form with c = 2^23 - 1 = 8388607 is canonical; in decimal64 the second form beyond 10^16 - 1 is non-canonical
        Assert.Equal(new BigInteger(8388607), DecimalMachineNumber.FromBid(Hex("32FFFFFF"), D32).Coefficient);
        Assert.True(DecimalMachineNumber.FromBid(Hex("6FFFFFFFFFFFFFFF"), D64).IsZero);
        // decimal128 has no canonical second form: 100... * 2^111 >= 2^113 > 10^34
        var form2 = (new BigInteger(3) << 125) | (new BigInteger(6176) << 111) | ((BigInteger.One << 111) - 1);
        var z128 = DecimalMachineNumber.FromBid(form2, D128);
        Assert.True(z128.IsZero && z128.Exponent == 0);
    }

    [Fact]
    public void Declets()
    {
        // hand-encoded: 000 -> 000 0000000, 005 -> 0x005, 099: aei = 011 -> pqr 000 stu 10h v 1 wxy 11m = 000 101 1 111
        Assert.Equal(0x000, DecimalMachineNumber.EncodeDeclet(0));
        Assert.Equal(0x005, DecimalMachineNumber.EncodeDeclet(5));
        Assert.Equal(0x05F, DecimalMachineNumber.EncodeDeclet(99));
        Assert.Equal(0x0FF, DecimalMachineNumber.EncodeDeclet(999));
        Assert.Equal(0x0A3, DecimalMachineNumber.EncodeDeclet(123));          // all digits < 8: 001 010 0 011
        foreach (int d in new[] { 0x1FF, 0x2FF, 0x3FF })
        {
            Assert.Equal(999, DecimalMachineNumber.DecodeDeclet(d));
        }
        // every value round-trips; the 1024 declets cover the 1000 values, 24 of them twice or more (non-canonical)
        var seen = new HashSet<int>();
        for (int v = 0; v < 1000; v++)
        {
            int e = DecimalMachineNumber.EncodeDeclet(v);
            Assert.InRange(e, 0, 1023);
            Assert.Equal(v, DecimalMachineNumber.DecodeDeclet(e));
            Assert.True(seen.Add(e));
        }
        var values = Enumerable.Range(0, 1024).Select(DecimalMachineNumber.DecodeDeclet).ToList();
        Assert.All(values, v => Assert.InRange(v, 0, 999));
        Assert.Equal(1000, values.Distinct().Count());
    }

    [Fact]
    public void EncodingRoundTrips()
    {
        foreach (var f in new[] { D32, D64, D128 })
        {
            foreach (var s in new[] { "0", "-0.00", "1", "-123.4560", "9.999999E+50", "1E-101", "7E+90", "8000000", "9000001E-3", "Infinity", "-NaN7", "sNaN" })
            {
                var x = P(s, f);
                Assert.Equal(x, DecimalMachineNumber.FromBid(x.ToBid(), f));
                Assert.Equal(x, DecimalMachineNumber.FromDpd(x.ToDpd(), f));
            }
        }
    }

    [Fact]
    public void ParseAndToStringKeepTheCohort()
    {
        Assert.Equal((new BigInteger(120), -2), (P("1.20", D32).Coefficient, P("1.20", D32).Exponent));
        Assert.Equal("1.20", P("1.20", D32).ToString());
        Assert.Equal("1.2E+3", P("12e2", D32).ToString());      // 12 * 10^2: q > 0 -> scientific
        Assert.Equal("1200", P("1200", D32).ToString());
        Assert.Equal("0.000001", P("1E-6", D32).ToString());
        Assert.Equal("1E-7", P("1E-7", D32).ToString());
        Assert.Equal("-0.00", P("-0.00", D32).ToString());
        Assert.Equal("-Infinity", P("-inf", D32).ToString());
        // more digits than p: rounded (ties to even)
        Assert.Equal("1.234568", P("1.2345675", D32).ToString());
        Assert.Equal("1.234568", P("1.2345685", D32).ToString());
        // q beyond q_max but representable with padded zeros (clamping): 1E+96 = 1000000E+90
        Assert.Equal((new BigInteger(1000000), 90), (P("1E+96", D32).Coefficient, P("1E+96", D32).Exponent));
        Assert.True(P("1E+97", D32).IsInfinity);
        Assert.True(P("1E+999999999999", D32).IsInfinity);
        Assert.True(P("1E-999999999999", D32).IsZero);
        Assert.Equal(P("1E-101", D32), DecimalMachineNumber.Parse("1E-999999", D32, RoundingMode.TowardPositive));
        Assert.Throws<FormatException>(() => P("1.2.3", D32));
    }

    [Fact]
    public void OneThirdInEveryMode()
    {
        // 1/3 = 0.333..., the digit after the last kept one is 3 (< 5): nearest modes and toward 0/-inf truncate
        foreach (var f in new[] { D32, D64, D128 })
        {
            int p = f.Precision;
            var threes = (BigInteger.Pow(10, p) - 1) / 3;            // 33...3 with p digits
            var third = new Rational(1, 3);
            foreach (var mode in new[] { RoundingMode.NearestEven, RoundingMode.NearestAway, RoundingMode.TowardZero, RoundingMode.TowardNegative })
            {
                var r = DecimalMachineNumber.Round(third, f, mode);
                Assert.Equal((threes, -p), (r.Coefficient, r.Exponent));
            }
            Assert.Equal(threes + 1, DecimalMachineNumber.Round(third, f, RoundingMode.TowardPositive).Coefficient);
            Assert.Equal(threes + 1, DecimalMachineNumber.Round(-third, f, RoundingMode.TowardNegative).Coefficient);
            Assert.Equal(threes, DecimalMachineNumber.Round(-third, f, RoundingMode.TowardPositive).Coefficient);
            // 2/3 = 0.666...: nearest rounds up, toward zero truncates
            var sixes = 2 * threes;
            Assert.Equal(sixes + 1, DecimalMachineNumber.Round(new Rational(2, 3), f).Coefficient);
            Assert.Equal(sixes, DecimalMachineNumber.Round(new Rational(2, 3), f, RoundingMode.TowardZero).Coefficient);
            // the same through the division operator
            var one = DecimalMachineNumber.Round(Rational.One, f);
            var three = DecimalMachineNumber.Round(new Rational(3), f);
            Assert.Equal(DecimalMachineNumber.Round(third, f), one / three);
        }
        Assert.Equal("0.3333333", (P("1", D32) / P("3", D32)).ToString());
    }

    [Fact]
    public void TiesAndCarries()
    {
        var tie = new Rational(10000005, 10000000);                   // 1.0000005, exactly halfway
        Assert.Equal(new BigInteger(1000000), DecimalMachineNumber.Round(tie, D32).Coefficient);
        Assert.Equal(new BigInteger(1000001), DecimalMachineNumber.Round(tie, D32, RoundingMode.NearestAway).Coefficient);
        Assert.Equal(new BigInteger(1000002), DecimalMachineNumber.Round(new Rational(10000015, 10000000), D32).Coefficient);
        var awayNegative = DecimalMachineNumber.Round(-tie, D32, RoundingMode.NearestAway);
        Assert.True(awayNegative.IsNegative && awayNegative.Coefficient == 1000001);
        // 9.9999995 rounds up into the next decade: 1.000000E+1
        var carry = DecimalMachineNumber.Round(new Rational(99999995, 10000000), D32);
        Assert.Equal((new BigInteger(1000000), -5), (carry.Coefficient, carry.Exponent));
    }

    [Fact]
    public void OverflowAndUnderflow()
    {
        var big = Rational.Pow(new Rational(10), 97);
        Assert.True(DecimalMachineNumber.Round(big, D32).IsInfinity);
        Assert.Equal(DecimalMachineNumber.MaxValue(D32), DecimalMachineNumber.Round(big, D32, RoundingMode.TowardZero));
        Assert.Equal(-DecimalMachineNumber.MaxValue(D32), DecimalMachineNumber.Round(-big, D32, RoundingMode.TowardPositive));
        Assert.True(DecimalMachineNumber.Round(-big, D32, RoundingMode.TowardNegative).IsInfinity);
        var max = DecimalMachineNumber.MaxValue(D32);
        Assert.True((max + max).IsInfinity);
        Assert.True((max * P("10", D32)).IsInfinity);

        // below the smallest subnormal 1E-101: 0.4E-101 -> +0, 0.6E-101 -> 1E-101, the sign survives
        var tiny = Rational.Pow(new Rational(10), -102);
        var zero = DecimalMachineNumber.Round(4 * tiny, D32);
        Assert.True(zero.IsZero && !zero.IsNegative && zero.Exponent == -101);
        Assert.Equal(DecimalMachineNumber.MinSubnormal(D32), DecimalMachineNumber.Round(6 * tiny, D32));
        Assert.True(DecimalMachineNumber.Round(-4 * tiny, D32).IsNegative);
        Assert.Equal(-DecimalMachineNumber.MinSubnormal(D32), DecimalMachineNumber.Round(-4 * tiny, D32, RoundingMode.TowardNegative));
        // subnormal results have fewer than p digits: 1.5E-100 = 15E-101 is exact
        var sub = P("1.5E-100", D32);
        Assert.True(sub.IsSubnormal);
        Assert.Equal((new BigInteger(15), -101), (sub.Coefficient, sub.Exponent));
        // 1.23456789E-99 = 123.456789E-101 keeps only the digits down to 10^-101: 123E-101 (.456789 < 1/2)
        Assert.Equal(new BigInteger(123), P("1.23456789E-99", D32).Coefficient);
    }

    [Fact]
    public void ArithmeticPreferredExponents()
    {
        // 0.1 + 0.2 = 0.3 exactly in decimal (preferred exponent min(-1, -1))
        var sum = P("0.1", D64) + P("0.2", D64);
        Assert.Equal(P("0.3", D64), sum);
        Assert.Equal(Hex("31A0000000000003"), sum.ToBid());
        Assert.Equal("2.00", (P("1.0", D32) + P("1.00", D32)).ToString());       // min(q_a, q_b) = -2
        Assert.Equal("0.9", (P("1.0", D32) - P("0.1", D32)).ToString());
        Assert.Equal("3.600", (P("1.20", D32) * P("3.0", D32)).ToString());      // q_a + q_b = -3
        Assert.Equal("0.25", (P("1.00", D32) / P("4", D32)).ToString());        // q_a - q_b = -2
        Assert.Equal("0.25", (P("1", D32) / P("4", D32)).ToString());           // 0 preferred, -2 needed
        Assert.Equal("3", (P("6", D32) / P("2", D32)).ToString());
        Assert.Equal("1E+2", (P("1E+3", D32) / P("1E+1", D32)).ToString());
        Assert.Equal("0.125", (P("1", D32) / P("8", D32)).ToString());
        // inexact results use all p digits: 2/3 = 0.6666667
        Assert.Equal("0.6666667", (P("2", D32) / P("3", D32)).ToString());
        // exact sum that needs rounding: 1234567 + 0.5 = 1234567.5 -> 1234568 (tie, even)
        Assert.Equal("1234568", (P("1234567", D32) + P("0.5", D32)).ToString());
        // fused multiply-add rounds once: 1234567 * 1234567 - 1524155677489 = 0 exactly (the product alone needs 13 digits)
        var a = P("1234567", D32);
        var fma = DecimalMachineNumber.FusedMultiplyAdd(a, a, P("-1.524155E+12", D32));
        Assert.Equal(new Rational(677489), fma.ToRational());
        Assert.NotEqual(fma, a * a + P("-1.524155E+12", D32));
    }

    [Fact]
    public void SpecialOperands()
    {
        var one = P("1", D32);
        var zero = P("0", D32);
        var inf = DecimalMachineNumber.Infinity(D32);
        Assert.True((one / zero).IsInfinity);
        Assert.True((-one / zero).IsNegative);
        Assert.True((zero / zero).IsNaN);
        Assert.True((inf - inf).IsNaN);
        Assert.True((zero * inf).IsNaN);
        Assert.True((one / inf).IsZero && (one / inf).Exponent == D32.MinQuantum);
        // NaN propagation: a signalling NaN becomes quiet and keeps its payload
        var s = P("sNaN12", D32);
        var r = one + s;
        Assert.True(r.IsNaN && !r.IsSignalingNaN && r.Coefficient == 12);
        Assert.Equal(P("NaN5", D32), P("NaN5", D32) * one);
        // signed zeros: x + x keeps the sign of a zero x, other exact zero sums are +0 (-0 toward -infinity)
        var negZero = P("-0", D32);
        Assert.True((negZero + negZero).IsNegative);
        Assert.False((one - one).IsNegative);
        Assert.True(DecimalMachineNumber.Subtract(one, one, RoundingMode.TowardNegative).IsNegative);
        Assert.False(DecimalMachineNumber.Add(zero, zero, RoundingMode.TowardNegative).IsNegative);
        Assert.True((negZero * one).IsNegative);
        Assert.Equal(-3, (P("0.0", D32) * P("0.00", D32)).Exponent);
    }

    [Fact]
    public void SquareRootQuantizeRemainderIntegral()
    {
        Assert.Equal("2", DecimalMachineNumber.Sqrt(P("4", D32)).ToString());
        Assert.Equal("1.0", DecimalMachineNumber.Sqrt(P("1.00", D32)).ToString());   // preferred floor(-2/2) = -1
        Assert.Equal("0.1", DecimalMachineNumber.Sqrt(P("0.01", D32)).ToString());
        Assert.Equal("1.2E+2", DecimalMachineNumber.Sqrt(P("1.44E+4", D32)).ToString());
        // sqrt 2 = 1.41421356237309504880...: 16 digits 1.414213562373095 (next digit 0), toward +inf ...096
        Assert.Equal("1.414213562373095", DecimalMachineNumber.Sqrt(P("2", D64)).ToString());
        Assert.Equal("1.414213562373096", DecimalMachineNumber.Sqrt(P("2", D64), RoundingMode.TowardPositive).ToString());
        Assert.Equal("1.414214", DecimalMachineNumber.Sqrt(P("2", D32)).ToString());   // 1.4142135|6...: up
        Assert.Equal("3.162278E-51", DecimalMachineNumber.Sqrt(P("1E-101", D32)).ToString()); // sqrt(10) = 3.16227766
        Assert.True(DecimalMachineNumber.Sqrt(P("-1", D32)).IsNaN);
        Assert.True(DecimalMachineNumber.Sqrt(P("-0", D32)).IsNegative);

        Assert.Equal("2.170", DecimalMachineNumber.Quantize(P("2.17", D32), P("0.001", D32)).ToString());
        Assert.Equal("2.2", DecimalMachineNumber.Quantize(P("2.17", D32), P("0.1", D32)).ToString());
        Assert.Equal("2.1", DecimalMachineNumber.Quantize(P("2.17", D32), P("0.1", D32), RoundingMode.TowardZero).ToString());
        Assert.Equal("-0", DecimalMachineNumber.Quantize(P("-0.1", D32), P("1", D32)).ToString());
        Assert.True(DecimalMachineNumber.Quantize(P("9999999", D32), P("0.1", D32)).IsNaN);   // 8 digits needed

        Assert.Equal("-0.5", DecimalMachineNumber.Remainder(P("7.5", D32), P("2", D32)).ToString());
        Assert.Equal("1", DecimalMachineNumber.Remainder(P("5", D32), P("2", D32)).ToString());
        Assert.Equal("2", DecimalMachineNumber.RoundToIntegral(P("2.5", D32)).ToString());
        Assert.Equal("3", DecimalMachineNumber.RoundToIntegral(P("2.5", D32), RoundingMode.NearestAway).ToString());
        Assert.Equal("-0", DecimalMachineNumber.RoundToIntegral(P("-0.3", D32)).ToString());
        Assert.Equal("1.2E+3", DecimalMachineNumber.RoundToIntegral(P("12E2", D32)).ToString());
        Assert.Equal(new BigInteger(3), DecimalMachineNumber.ConvertToInteger(P("2.1", D32), RoundingMode.TowardPositive));
        Assert.Null(DecimalMachineNumber.ConvertToInteger(P("NaN", D32)));
    }

    [Fact]
    public void BinaryDecimalConversions()
    {
        // the double nearest to 0.1 is 0.1000000000000000055511151231257827021181583404541015625
        var d64 = DecimalMachineNumber.FromDouble(0.1, D64);
        Assert.Equal((BigInteger.Pow(10, 15), -16), (d64.Coefficient, d64.Exponent));
        var d128 = DecimalMachineNumber.FromDouble(0.1, D128);
        Assert.Equal((BigInteger.Parse("1000000000000000055511151231257827"), -34), (d128.Coefficient, d128.Exponent));
        // the float nearest to 0.1 is 0.100000001490116119384765625 -> 1.000000E-1 in decimal32
        var f32 = DecimalMachineNumber.FromMachineNumber(MachineNumber.FromDouble(0.1f, FloatFormat.Single), D32);
        Assert.Equal("0.1000000", f32.ToString());
        // exact binary values take exponent 0 where possible: 0.5 -> 5E-1, 3 -> 3
        Assert.Equal("0.5", DecimalMachineNumber.FromDouble(0.5, D32).ToString());
        Assert.Equal("3", DecimalMachineNumber.FromDouble(3, D32).ToString());
        Assert.True(DecimalMachineNumber.FromDouble(-0.0, D32).IsNegative);
        Assert.True(DecimalMachineNumber.FromDouble(double.NegativeInfinity, D32).IsInfinity);
        Assert.True(DecimalMachineNumber.FromDouble(double.NaN, D32).IsNaN);
        Assert.True(DecimalMachineNumber.FromDouble(1e300, D32).IsInfinity);

        // decimal -> binary agrees with the correctly rounded double.Parse / float conversion
        // (decimal64 only for strings of at most 16 digits: longer ones are first rounded to 16 digits)
        foreach (var s in new[] { "0.1", "0.3", "123.456", "1E-300", "4.9E-324", "2.2250738585072014E-308", "1.7976931348623157E+308", "9.999999999999999E+300", "0.30000000000000004" })
        {
            double expected = double.Parse(s, CultureInfo.InvariantCulture);
            if (s.Count(char.IsDigit) - (s.Contains('E') ? s[(s.IndexOf('E') + 1)..].Count(char.IsDigit) : 0) <= 16)
            {
                Assert.Equal(expected, P(s, D64).ToDouble());
            }

            Assert.Equal(expected, P(s, D128).ToDouble());
            Assert.Equal(expected, DecimalMachineNumber.FromDouble(expected, D128).ToDouble());   // 34 digits round-trip a double
        }
        Assert.Equal(BitConverter.SingleToInt32Bits(0.1f),
            Convert.ToInt32(P("0.1", D32).ToMachineNumber(FloatFormat.Single).ToBitString().Replace(" ", ""), 2));
        Assert.True(P("1E+96", D32).ToMachineNumber(FloatFormat.Single).IsInfinity);
        Assert.True(P("-0", D32).ToMachineNumber(FloatFormat.Double).IsNegative);
        Assert.True(P("0.1", D64).ToMachineNumber(FloatFormat.Double, RoundingMode.TowardZero).ToRational() < new Rational(1, 10));

        // decimal -> decimal: the exponent is kept when possible
        Assert.Equal("1.20", P("1.20", D64).ToFormat(D32).ToString());
        Assert.Equal("0.3333333", (P("1", D128) / P("3", D128)).ToFormat(D32).ToString());
        Assert.True(DecimalMachineNumber.MaxValue(D64).ToFormat(D32).IsInfinity);
    }

    [Fact]
    public void SystemDecimalIsNotDecimal128()
    {
        // System.Decimal: 96-bit coefficient (28-29 digits) and scale 0..28, so 1E-29 and 1E+29 are out of its range; decimal128
        // has 34 digits and exponents down to 1E-6176.
        Assert.Equal(0m, decimal.Parse("1E-29", NumberStyles.Float, CultureInfo.InvariantCulture));
        Assert.Throws<OverflowException>(() => decimal.Parse("1E+29", NumberStyles.Float, CultureInfo.InvariantCulture));
        Assert.Equal("1E-29", P("1E-29", D128).ToString());
        Assert.Equal("1E+29", P("1E+29", D128).ToString());
    }

    [Fact]
    public void BinaryZeroSumKeepsTheSignOfEqualZeros()
    {
        // x + x = x for a zero x, also when rounding toward -infinity; (+0) + (-0) = -0 only toward -infinity
        var pz = MachineNumber.Zero(FloatFormat.Double);
        var nz = MachineNumber.Zero(FloatFormat.Double, true);
        Assert.False(MachineNumber.Add(pz, pz, RoundingMode.TowardNegative).IsNegative);
        Assert.True(MachineNumber.Add(nz, nz).IsNegative);
        Assert.True(MachineNumber.Add(pz, nz, RoundingMode.TowardNegative).IsNegative);
        Assert.False(MachineNumber.Add(pz, nz).IsNegative);
        Assert.False(MachineNumber.FusedMultiplyAdd(pz, pz, pz, RoundingMode.TowardNegative).IsNegative);
    }
}
