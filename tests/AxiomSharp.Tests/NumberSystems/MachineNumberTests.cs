using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberSystems.Conversion;
using Xunit;

namespace AxiomSharp.Tests.NumberSystems;

/// <summary>
/// IEEE 754 semantics of <see cref="MachineNumber"/>: special operands, signed zeros, square root, fused multiply-add and
/// the rounding modes. Reference values come from the hardware <see cref="double"/>/<see cref="float"/> arithmetic
/// (which implements IEEE 754 binary64/binary32 with nearest-even) and from the definition of the directed roundings.
/// </summary>
public class MachineNumberTests
{
    private static readonly FloatFormat D = FloatFormat.Double;
    private static MachineNumber M(double v) => MachineNumber.FromDouble(v, D);

    private static readonly double[] Samples =
    [
        0.0, -0.0, 1.0, -1.0, 0.1, -2.5, 3.0, 1e-310, -4.9e-324, 1.7976931348623157e308, 2.0, 7.0, 1e16, 123456.789,
        double.PositiveInfinity, double.NegativeInfinity, double.NaN, 1.0000000000000002, 0.9999999999999999,
    ];

    private static void SameAsHardware(double expected, MachineNumber actual)
    {
        if (double.IsNaN(expected)) { Assert.True(actual.IsNaN); return; }
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual.ToDouble()));
        Assert.Equal(double.IsNegative(expected), actual.IsNegative);  // also the sign of zero
    }

    [Fact]
    public void ArithmeticAgreesWithBinary64IncludingSpecialValues()
    {
        foreach (var a in Samples)
        {
            foreach (var b in Samples)
            {
                SameAsHardware(a + b, M(a) + M(b));
                SameAsHardware(a - b, M(a) - M(b));
                SameAsHardware(a * b, M(a) * M(b));
                SameAsHardware(a / b, M(a) / M(b));
            }
        }
    }

    [Fact]
    public void SignedZeros()
    {
        // x - x = +0 with nearest rounding, -0 when rounding toward -infinity; (-0) + (-0) = -0; (-0) * 3 = -0
        Assert.False((M(5) - M(5)).IsNegative);
        Assert.True(MachineNumber.Subtract(M(5), M(5), RoundingMode.TowardNegative).IsNegative);
        Assert.True((M(-0.0) + M(-0.0)).IsNegative);
        Assert.False((M(-0.0) + M(0.0)).IsNegative);
        Assert.True((M(-0.0) * M(3)).IsNegative);
        // a negative value below the smallest subnormal rounds to -0
        Assert.True((M(-4.9e-324) / M(4)).IsNegative);
        Assert.True((M(-4.9e-324) / M(4)).IsZero);
        // 1 / -0 = -infinity, 1 / +infinity = +0
        Assert.Equal(double.NegativeInfinity, (M(1) / M(-0.0)).ToDouble());
        Assert.True((M(1) / M(double.PositiveInfinity)).IsZero);
    }

    [Fact]
    public void SquareRootIsCorrectlyRounded()
    {
        // Math.Sqrt is correctly rounded (IEEE 754 requires it), so the bit patterns must agree.
        var values = new List<double> { 0.0, -0.0, 1.0, 2.0, 3.0, 0.5, 1e-310, 4.9e-324, 1.7976931348623157e308, double.PositiveInfinity, -1.0, double.NaN, 1e300, 0.1 };
        var random = new Random(12345);
        for (int i = 0; i < 300; i++)
        {
            values.Add(BitConverter.Int64BitsToDouble(random.NextInt64(0, 0x7FF0000000000000L)));
        }

        foreach (var v in values)
        {
            SameAsHardware(Math.Sqrt(v), MachineNumber.Sqrt(M(v)));
        }
        // binary32 against MathF.Sqrt
        foreach (var v in values.Where(v => double.IsFinite(v) && v >= 0).Select(v => (float)v))
        {
            var f = MachineNumber.FromDouble(v, FloatFormat.Single);
            Assert.Equal(BitConverter.SingleToInt32Bits(MathF.Sqrt(v)), BitConverter.SingleToInt32Bits((float)MachineNumber.Sqrt(f).ToDouble()));
        }
        // exact squares stay exact: sqrt(9/16) = 3/4
        Assert.Equal(new Rational(3, 4), MachineNumber.Sqrt(M(0.5625)).ToRational());
    }

    [Fact]
    public void FusedMultiplyAddRoundsOnce()
    {
        var random = new Random(271828);
        for (int i = 0; i < 500; i++)
        {
            double a = random.NextDouble() * 4 - 2, b = random.NextDouble() * 4 - 2, c = random.NextDouble() * 4 - 2;
            SameAsHardware(Math.FusedMultiplyAdd(a, b, c), MachineNumber.FusedMultiplyAdd(M(a), M(b), M(c)));
        }
        foreach (var a in Samples)
        {
            foreach (var c in Samples)
            {
                SameAsHardware(Math.FusedMultiplyAdd(a, 3.0, c), MachineNumber.FusedMultiplyAdd(M(a), M(3.0), M(c)));
            }
        }
        // the textbook case: a*b + c with a*b = 1 - 2^-104 exactly; separate rounding loses the tail, fma keeps it
        double x = 1.0 + Math.Pow(2, -52), y = 1.0 - Math.Pow(2, -52);
        var fma = MachineNumber.FusedMultiplyAdd(M(x), M(y), M(-1));
        Assert.Equal(-Math.Pow(2, -104), fma.ToDouble());
        Assert.True((M(x) * M(y) - M(1)).IsZero);
    }

    [Fact]
    public void DirectedRoundings()
    {
        var half = FloatFormat.Half;
        // 1 + 2^-11 is exactly halfway between 1 and 1 + 2^-10 in binary16
        var tie = 1 + new Rational(1, 2048);
        Assert.Equal(Rational.One, MachineNumber.Round(tie, half, RoundingMode.NearestEven).ToRational());
        Assert.Equal(1 + new Rational(1, 1024), MachineNumber.Round(tie, half, RoundingMode.NearestAway).ToRational());

        // for every value: down <= x <= up, they are equal or neighbours, toward zero is the one of smaller magnitude
        var random = new Random(31415);
        for (int i = 0; i < 300; i++)
        {
            var x = new Rational(random.Next(-200000, 200000), random.Next(1, 1000));
            var down = MachineNumber.Round(x, half, RoundingMode.TowardNegative);
            var up = MachineNumber.Round(x, half, RoundingMode.TowardPositive);
            var zero = MachineNumber.Round(x, half, RoundingMode.TowardZero);
            var nearest = MachineNumber.Round(x, half);
            if (up.IsInfinity || down.IsInfinity)
            {
                continue;
            }

            Assert.True(down.ToRational() <= x && x <= up.ToRational());
            if (down.ToRational() != up.ToRational())
            {
                // neighbours: the next number after down is up (one unit in the last place)
                var next = MachineNumber.Round(down.ToRational() + (up.ToRational() - down.ToRational()) / 2, half, RoundingMode.TowardPositive);
                Assert.Equal(up.ToRational(), next.ToRational());
            }
            Assert.Equal(x.IsNegative ? up.ToRational() : down.ToRational(), zero.ToRational());
            Assert.True(nearest.ToRational() == down.ToRational() || nearest.ToRational() == up.ToRational());
        }

        // overflow: nearest -> infinity, toward zero -> largest finite, toward -infinity keeps -infinity for negatives
        var big = new Rational(70000);
        Assert.True(MachineNumber.Round(big, half).IsInfinity);
        Assert.Equal(new Rational(65504), MachineNumber.Round(big, half, RoundingMode.TowardZero).ToRational());
        Assert.Equal(new Rational(65504), MachineNumber.Round(big, half, RoundingMode.TowardNegative).ToRational());
        Assert.True(MachineNumber.Round(-big, half, RoundingMode.TowardNegative).IsInfinity);
        Assert.Equal(new Rational(-65504), MachineNumber.Round(-big, half, RoundingMode.TowardPositive).ToRational());

        // a directed division: 1/3 in binary64 rounded down and up bracket 1/3 and differ by one ulp 2^-54
        var lo = MachineNumber.Divide(M(1), M(3), RoundingMode.TowardNegative).ToRational();
        var hi = MachineNumber.Divide(M(1), M(3), RoundingMode.TowardPositive).ToRational();
        Assert.True(lo < new Rational(1, 3) && new Rational(1, 3) < hi);
        Assert.Equal(Rational.Pow(new Rational(2), -54), hi - lo);
    }

    [Fact]
    public void RemainderAgreesWithIeeeRemainder()
    {
        // Math.IEEERemainder implements the IEEE 754 remainder x - y * round_half_even(x / y) on binary64
        double[] extra = [5.5, -5.5, 2.5, 0.75, 1e300, 3e-320, 7.5, -0.5];
        foreach (var a in Samples.Concat(extra))
        {
            foreach (var b in Samples.Concat(extra))
            {
                SameAsHardware(Math.IEEERemainder(a, b), MachineNumber.Remainder(M(a), M(b)));
            }
        }
        // 7.5 / 2 = 3.75 -> n = 4, r = -0.5; 5 / 2 = 2.5 -> n = 2 (even), r = 1; 6 / 4 = 1.5 -> n = 2, r = -2
        Assert.Equal(new Rational(-1, 2), MachineNumber.Remainder(M(7.5), M(2)).ToRational());
        Assert.Equal(Rational.One, MachineNumber.Remainder(M(5), M(2)).ToRational());
        Assert.Equal(new Rational(-2), MachineNumber.Remainder(M(6), M(4)).ToRational());
    }

    [Fact]
    public void RoundToIntegralAndConvertToInteger()
    {
        // Math.Round with the matching MidpointRounding is the IEEE 754 roundToIntegral of binary64 (it keeps the sign of zero)
        var modes = new (RoundingMode Mode, MidpointRounding Net)[]
        {
            (RoundingMode.NearestEven, MidpointRounding.ToEven), (RoundingMode.NearestAway, MidpointRounding.AwayFromZero),
            (RoundingMode.TowardZero, MidpointRounding.ToZero), (RoundingMode.TowardPositive, MidpointRounding.ToPositiveInfinity),
            (RoundingMode.TowardNegative, MidpointRounding.ToNegativeInfinity),
        };
        double[] values = [.. Samples, 2.5, -2.5, 3.5, -0.3, 0.5, -0.5, 4503599627370495.5, -1.5, 1e300];
        foreach (var (mode, net) in modes)
        {
            foreach (var v in values)
            {
                SameAsHardware(Math.Round(v, net), MachineNumber.RoundToIntegral(M(v), mode));
                var n = MachineNumber.ConvertToInteger(M(v), mode);
                if (double.IsNaN(v) || double.IsInfinity(v))
                {
                    Assert.Null(n);
                }
                else
                {
                    Assert.Equal(new System.Numerics.BigInteger(Math.Round(v, net)), n);
                }
            }
        }
        // half format: 2049.5 is not representable (spacing 2 above 2048), so only integers appear: 2050 stays 2050
        var h = MachineNumber.Round(new Rational(4101, 2), FloatFormat.Half);
        Assert.Equal(h.ToRational(), MachineNumber.RoundToIntegral(h).ToRational());
    }
}
