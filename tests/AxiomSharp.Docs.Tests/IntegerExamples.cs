using System.Numerics;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for the "Integers and the generic rational family" section of docs/modules/core.md.</summary>
public class IntegerExamples
{
    [Fact]
    public void IntegerGrowsOnDemand()
    {
        #region IntegerGrowsOnDemand
        // Explicit form
        Integer maxLong = Integer.Create(long.MaxValue);
        Integer next = maxLong + Integer.One;            // 2^63: no overflow, the representation switches to BigInteger

        // Short form: int, long and BigInteger convert implicitly, operators work as usual
        Integer a = long.MaxValue;
        Integer b = a * a + 1;                           // (2^63 - 1)^2 + 1
        long back = (long)(b - a * a);                   // explicit and checked on the way back: 1
        #endregion

        Assert.Equal("9223372036854775808", next.ToString());
        Assert.Equal(BigInteger.Pow(long.MaxValue, 2) + 1, (BigInteger)b); // independent reference: BigInteger
        Assert.Equal(1L, back);
        Assert.True((b - a * a).IsSmall);                // results that fit 64 bits are stored inline again
    }

    [Fact]
    public void RationalOverAnyIntegerType()
    {
        #region RationalOverAnyIntegerType
        // Explicit form: choose the integer type that fits, checked on overflow
        var fast = new Rational<long>(3, 4);             // numerator and denominator are long
        var mixed = new Rational<long, ulong>(1, 3);     // long over ulong
        var unbounded = new Rational<Integer>(1, 3);     // never overflows, small values stay inline

        // Short form: integers promote implicitly (int -> long -> Rational<long>)
        Rational<long> sum = fast + 1;                   // 7/4
        Rational<long> third = fast / 9 * 4;             // 1/3
        Rational<Integer> big = unbounded + Integer.Pow(10, 30);

        // Up to the BigInteger-backed Rational is implicit, back down is explicit and checked
        Rational widened = fast;
        var narrowed = (Rational<long>)widened;
        #endregion

        Assert.Equal(new Rational<long>(7, 4), sum);
        Assert.Equal(new Rational<long>(1, 3), third);
        Assert.Equal(new Rational(1, 3), (Rational)mixed);
        Assert.Equal(fast, narrowed);
        Assert.Equal("3000000000000000000000000000001/3", big.ToString());
        Assert.Throws<OverflowException>(() => new Rational<int>(1, int.MaxValue) + new Rational<int>(1, int.MaxValue - 1));
    }

    [Fact]
    public void GenericAlgorithms()
    {
        #region GenericAlgorithms
        // Explicit form: the generic algorithms ask only for the interface they need
        long g = IntegerMath.Gcd<long>(84, 36);                          // 12
        Integer p = IntegerMath.Pow<Integer>(3, 50);                     // multiplication + identity are enough
        Rational h = IntegerMath.Sum<Rational>([Rational.One, 1.Over(2), 1.Over(3)]); // 11/6, scalar fallback

        // Short form: type inference
        var l = IntegerMath.Lcm(4, 6);                                   // 12
        double s = IntegerMath.Sum<double>([0.5, 1.5, 2.0]);             // vectorised by TensorPrimitives
        var (d, x, y) = IntegerMath.ExtendedGcd(240L, 46L);              // Bezout: 240x + 46y = d
        #endregion

        Assert.Equal(12L, g);
        Assert.Equal(BigInteger.Pow(3, 50), (BigInteger)p);
        Assert.Equal(new Rational(11, 6), h);
        Assert.Equal(12, l);
        Assert.Equal(4.0, s);
        Assert.Equal(2L, d);
        Assert.Equal(d, 240 * x + 46 * y);
    }
}
