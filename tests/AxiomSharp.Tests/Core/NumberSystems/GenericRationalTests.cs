using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.Core.NumberSystems;

/// <summary>
/// Every operation of the generic rational family is checked against the BigInteger-backed
/// <see cref="Rational"/> (a separate, benchmarked implementation) and against hand-computed fractions.
/// </summary>
public class GenericRationalTests
{
    private static readonly (long n, long d)[] Samples =
        [(0, 1), (1, 1), (-1, 1), (1, 2), (-1, 2), (3, 4), (-7, 3), (22, 7), (355, 113), (1000003, 999983), (-5, 30), (1L << 20, 3)];

    private static void CheckAgainstReference<TR, TN, TD>(Func<long, long, TR> make)
        where TR : IRational<TR, TN, TD>
        where TN : IBinaryInteger<TN>, ISignedNumber<TN>
        where TD : IBinaryInteger<TD>
    {
        foreach (var (an, ad) in Samples)
        {
            foreach (var (bn, bd) in Samples)
            {
                TR x = make(an, ad), y = make(bn, bd);
                Rational rx = new(an, ad), ry = new(bn, bd);
                Assert.Equal(rx + ry, (Rational)Widen<TR, TN, TD>(x + y));
                Assert.Equal(rx - ry, (Rational)Widen<TR, TN, TD>(x - y));
                Assert.Equal(rx * ry, (Rational)Widen<TR, TN, TD>(x * y));
                if (!ry.IsZero)
                {
                    Assert.Equal(rx / ry, (Rational)Widen<TR, TN, TD>(x / y));
                }

                Assert.Equal(rx.CompareTo(ry), x.CompareTo(y));
                Assert.Equal(rx == ry, x == y);
            }
        }
    }

    private static Rational Widen<TR, TN, TD>(TR r)
        where TR : IRational<TR, TN, TD>
        where TN : IBinaryInteger<TN>, ISignedNumber<TN>
        where TD : IBinaryInteger<TD>
        => new(BigInteger.CreateChecked(r.Numerator), BigInteger.CreateChecked(r.Denominator));

    [Fact]
    public void LongOverLong() => CheckAgainstReference<Rational<long>, long, long>((n, d) => new Rational<long>(n, d));

    [Fact]
    public void BigIntegerOverBigInteger() => CheckAgainstReference<Rational<BigInteger>, BigInteger, BigInteger>((n, d) => new Rational<BigInteger>(n, d));

    [Fact]
    public void IntegerOverInteger() => CheckAgainstReference<Rational<Integer>, Integer, Integer>((n, d) => new Rational<Integer>(n, d));

    [Fact]
    public void LongOverUlong() => CheckAgainstReference<Rational<long, ulong>, long, ulong>((n, d) => d < 0 ? new Rational<long, ulong>(-n, (ulong)(-d)) : new Rational<long, ulong>(n, (ulong)d));

    [Fact]
    public void DefaultIsZero()
    {
        // Unlike Rational, default(Rational<T>) is a valid 0/1.
        Assert.Equal(Rational<int>.Zero, default);
        Assert.Equal(1, default(Rational<int>).Denominator);
        Assert.Equal(new Rational<int>(3, 4), default(Rational<int>) + new Rational<int>(3, 4));
    }

    [Fact]
    public void NormalisesAndKeepsDenominatorPositive()
    {
        var r = new Rational<int>(6, -8);           // -3/4
        Assert.Equal(-3, r.Numerator);
        Assert.Equal(4, r.Denominator);
        Assert.Equal(Rational<long>.Zero, new Rational<long>(0, -5));
        Assert.Throws<DivideByZeroException>(() => new Rational<int>(1, 0));
        Assert.Throws<DivideByZeroException>(() => Rational<int>.One / default(Rational<int>));
    }

    [Fact]
    public void FixedWidthOverflowIsCheckedNeverWrong()
    {
        // 1/2147483647 + 1/2147483646: denominator product 2^62-ish does not fit int.
        var a = new Rational<int>(1, int.MaxValue);
        var b = new Rational<int>(1, int.MaxValue - 1);
        Assert.Throws<OverflowException>(() => a + b);
        Assert.Throws<OverflowException>(() => -new Rational<int>(int.MinValue));
        Assert.Throws<OverflowException>(() => new Rational<int>(int.MinValue, -1));

        // Comparison never overflows: it falls back to BigInteger.
        Assert.True(a < new Rational<int>(1, int.MaxValue - 1));
        Assert.True(new Rational<int>(int.MaxValue - 1, int.MaxValue) > new Rational<int>(int.MaxValue - 2, int.MaxValue - 1)); // (M-1)^2 > (M-2)M by 1

        // The same sum is exact with Integer: 1/p + 1/q = (p+q)/(pq).
        var ai = new Rational<Integer>(1, int.MaxValue);
        var bi = new Rational<Integer>(1, int.MaxValue - 1);
        Assert.Equal(new Rational<Integer>(2L * int.MaxValue - 1, (long)int.MaxValue * (int.MaxValue - 1)), ai + bi);
    }

    [Fact]
    public void ImplicitUpwardAndCheckedDownwardConversions()
    {
        Rational<int> small = new(3, 4);
        Rational<int, int> two = small;               // Rational<T> -> Rational<T,T>
        Rational big = small;                         // -> BigInteger specialisation
        Assert.Equal(new Rational(3, 4), big);
        Assert.Equal(small, (Rational<int>)big);
        Assert.Equal(new Rational<int>(5), (Rational<int>)5);  // from the integer type
        Rational<long> r = new Rational<long>(1, 2) + 3;       // int literal promotes along int -> long -> Rational<long>
        Assert.Equal(new Rational<long>(7, 2), r);
        Assert.Throws<OverflowException>(() => (Rational<int>)new Rational(1L << 40, 3));
        Assert.Equal(two.Numerator, 3);
    }

    [Fact]
    public void RationalIsAnIRational()
    {
        static (BigInteger, BigInteger) Parts<TR>(TR r) where TR : IRational<TR, BigInteger, BigInteger> => (r.Numerator, r.Denominator);
        Assert.Equal((new BigInteger(1), new BigInteger(3)), Parts(Rational.Create(2, 6)));
        Assert.Equal((new BigInteger(1), new BigInteger(3)), Parts(Rational<BigInteger>.Create(2, 6)));
    }

    [Fact]
    public void FloorCeilingTruncatePowRemainder()
    {
        var m = new Rational<long>(-7, 2);        // -3.5
        Assert.Equal(-4L, m.Floor());
        Assert.Equal(-3L, m.Ceiling());
        Assert.Equal(-3L, m.Truncate());
        Assert.Equal(new Rational<long>(-1, 2), m % 1);        // truncated remainder: -3.5 - 1 * (-3)
        Assert.Equal(new Rational<long>(8, 27), Rational<long>.Pow(new Rational<long>(2, 3), 3));
        Assert.Equal(new Rational<long>(27, 8), Rational<long>.Pow(new Rational<long>(2, 3), -3));
        Assert.Equal(new Rational<long>(3), new Rational<long>(5, 2).Ceiling());
    }

    [Fact]
    public void GenericMathAndConversions()
    {
        static T Mean<T>(ReadOnlySpan<T> v) where T : INumber<T> { T s = T.Zero; foreach (var x in v) { s += x; } return s / T.CreateChecked(v.Length); }
        Rational<long>[] data = [new(1, 2), new(1, 3), new(1, 6)];
        Assert.Equal(new Rational<long>(1, 3), Mean<Rational<long>>(data));
        Assert.Equal(new Rational<Integer>(1, 8), Rational<Integer>.CreateChecked(0.125));
        Assert.Equal(0.75, new Rational<int>(3, 4).ToDouble());
        Assert.Equal(1.0 / 3, new Rational<Integer>(Integer.Pow(10, 30), 3 * Integer.Pow(10, 30)).ToDouble());
        Assert.Equal(3.75m, decimal.CreateChecked(new Rational<int>(15, 4)));
        Assert.Equal("-3/4", new Rational<int>(3, -4).ToString());
        Assert.Equal("5", new Rational<int>(5).ToString());
        Assert.Equal(new Rational<long>(-3, 4), Rational<long>.Parse("-3/4"));
        Assert.False(Rational<int>.TryParse("1099511627776/3", null, out _)); // does not fit int
    }

    [Fact]
    public void IntegerMathAlgorithms()
    {
        Assert.Equal(6, IntegerMath.Gcd(12, -18));
        Assert.Equal(0, IntegerMath.Gcd(0, 0));
        Assert.Equal(36L, IntegerMath.Lcm(12L, 18L));
        Assert.Equal((Integer)6, IntegerMath.Gcd<Integer>(Integer.Pow(2, 70) * 3, 6));
        Assert.Equal(1024, IntegerMath.Pow(2, 10));
        Assert.Equal(new Rational(1, 1024), IntegerMath.Pow(new Rational(1, 2), 10));
        Assert.Equal(15.0, IntegerMath.Sum<double>([1, 2, 3, 4, 5]));
        Assert.Equal(new Rational(11, 6), IntegerMath.Sum<Rational>([Rational.One, new Rational(1, 2), new Rational(1, 3)]));
        Assert.Equal((Integer)(2L * int.MaxValue), IntegerMath.SumExact<int>([int.MaxValue, int.MaxValue])); // exact, no wrap
        Assert.Equal(32.0, IntegerMath.Dot<double>([1, 2, 3], [4, 5, 6]));
        var (g, x, y) = IntegerMath.ExtendedGcd(240L, 46L);
        Assert.Equal(2L, g);
        Assert.Equal(g, 240 * x + 46 * y);
    }

    [Fact]
    public void FieldWitnessAlgorithms()
    {
        // det [[2,1],[1,3]] = 5 ; with a pivot swap det [[0,1],[1,0]] = -1 ; hand-computed.
        Assert.Equal(5.0, FieldMath.Determinant<double>([2, 1, 1, 3], 2), 12);
        Assert.Equal(new Rational(-1), FieldMath.Determinant<Rational>([Rational.Zero, Rational.One, Rational.One, Rational.Zero], 2));
        // exact: det [[1/2,1/3],[1/4,1/5]] = 1/10 - 1/12 = 1/60
        Assert.Equal(new Rational<long>(1, 60), FieldMath.Determinant<Rational<long>>([new(1, 2), new(1, 3), new(1, 4), new(1, 5)], 2));
        // x^2 - 2x + 3 at x = 1/2 : 1/4 - 1 + 3 = 9/4
        Assert.Equal(new Rational(9, 4), FieldMath.Horner<Rational>([3, -2, 1], new Rational(1, 2)));
    }

    // Pins a known limit (docs/modules/core.md, "Generic numerics"): the gcd runs in the numerator type.
    [Fact]
    public void KnownLimit_MixedTypeGcdThrowsWhenDenominatorDoesNotFitNumeratorType()
    {
        Assert.Throws<OverflowException>(() => new Rational<int, ulong>(1, 1UL << 40));
        Assert.Equal(new Rational<long, ulong>(1, 1UL << 40), new Rational<long, ulong>(1, 1UL << 40)); // fits long: fine
    }

    // Pins a known limit: Sum over fixed-width integers wraps like the BCL; SumExact is the exact variant.
    [Fact]
    public void KnownLimit_IntegerMathSumWrapsForFixedWidthIntegers()
    {
        Assert.Equal(int.MinValue, IntegerMath.Sum<int>([int.MaxValue, 1]));
        Assert.Equal((Integer)(int.MaxValue + 1L), IntegerMath.SumExact<int>([int.MaxValue, 1]));
    }
}
