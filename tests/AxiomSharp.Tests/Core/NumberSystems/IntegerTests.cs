using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.Core.NumberSystems;

/// <summary>
/// Reference values are computed with <see cref="BigInteger"/> (an independent implementation) or are
/// textbook identities (e.g. 2^64 = 18446744073709551616).
/// </summary>
public class IntegerTests
{
    private static readonly long[] Edge =
        [0, 1, -1, 2, -2, 3, 7, int.MaxValue, int.MinValue, long.MaxValue, long.MinValue, long.MaxValue - 1, long.MinValue + 1,
         1L << 62, -(1L << 62), 4611686018427387905];

    [Fact]
    public void ArithmeticMatchesBigIntegerAtEveryRepresentationBoundary()
    {
        foreach (long a in Edge)
        {
            foreach (long b in Edge)
            {
                Integer x = a, y = b;
                BigInteger bx = a, by = b;
                Assert.Equal(bx + by, (BigInteger)(x + y));
                Assert.Equal(bx - by, (BigInteger)(x - y));
                Assert.Equal(bx * by, (BigInteger)(x * y));
                Assert.Equal(bx.CompareTo(by), x.CompareTo(y));
                Assert.Equal(bx == by, x == y);
                Assert.Equal(BigInteger.GreatestCommonDivisor(bx, by), (BigInteger)Integer.Gcd(x, y));
                Assert.Equal(bx & by, (BigInteger)(x & y));
                Assert.Equal(bx | by, (BigInteger)(x | y));
                Assert.Equal(bx ^ by, (BigInteger)(x ^ y));
                if (b != 0)
                {
                    Assert.Equal(bx / by, (BigInteger)(x / y));
                    Assert.Equal(bx % by, (BigInteger)(x % y));
                    var (q, r) = Integer.DivRem(x, y);
                    Assert.Equal(BigInteger.DivRem(bx, by, out var rem), (BigInteger)q);
                    Assert.Equal(rem, (BigInteger)r);
                }
            }
        }
    }

    [Fact]
    public void GrowsOnDemandAndShrinksBack()
    {
        Integer big = Integer.Pow(2, 64); // 2^64 = 18446744073709551616
        Assert.Equal("18446744073709551616", big.ToString());
        Assert.False(big.IsSmall);

        Integer back = big - big + 5;
        Assert.True(back.IsSmall);
        Assert.Equal(5L, (long)back);

        Integer max = long.MaxValue;
        Assert.False((max + 1).IsSmall);                // 2^63
        Assert.True((max + 1 - 1).IsSmall);             // canonical again
        Assert.Equal(Integer.Zero, default(Integer));   // default is a valid zero
        Assert.Equal((max + 1).GetHashCode(), ((Integer)(BigInteger.One << 63)).GetHashCode());
    }

    [Fact]
    public void NegatingLongMinValueDoesNotOverflow()
    {
        Integer min = long.MinValue;
        Assert.Equal("9223372036854775808", (-min).ToString());
        Assert.Equal(min, -(-min));
        Assert.Equal((Integer)long.MinValue, min / Integer.MinusOne * Integer.MinusOne);
    }

    [Fact]
    public void ShiftsNeverOverflow()
    {
        Assert.Equal("4611686018427387904", ((Integer)1 << 62).ToString());
        Assert.Equal("9223372036854775808", ((Integer)1 << 63).ToString());
        Assert.Equal((BigInteger.One << 200), (BigInteger)((Integer)1 << 200));
        Assert.Equal((Integer)(-1), (Integer)(-5) >> 100);
        Assert.Equal((Integer)(-3), (Integer)(-5) >> 1); // arithmetic shift rounds toward -infinity
        Assert.Equal((Integer)(-40), (Integer)(-5) << 3);
    }

    [Fact]
    public void ConversionsAreCheckedAndLossless()
    {
        Integer v = int.MaxValue;
        Assert.Equal(int.MaxValue, (int)v);
        Assert.Throws<OverflowException>(() => (int)(v + 1));
        Assert.Throws<OverflowException>(() => (long)Integer.Pow(2, 70));
        Assert.Equal(ulong.MaxValue, (ulong)(Integer)ulong.MaxValue);
        Assert.Equal((Integer)(Int128.MaxValue), (Integer)(BigInteger)Int128.MaxValue);

        // Generic-math conversions
        Assert.Equal((Integer)42, Integer.CreateChecked(42.9));      // truncates toward zero, like (long)42.9
        Assert.Equal((Integer)(-42), Integer.CreateChecked(-42.9));
        Assert.Equal(42uL, ulong.CreateChecked((Integer)42));
        Assert.Throws<OverflowException>(() => int.CreateChecked(Integer.Pow(2, 40)));
        Assert.Equal(int.MaxValue, int.CreateSaturating(Integer.Pow(2, 40)));
        Assert.Equal(Integer.Pow(10, 30), Integer.CreateChecked(BigInteger.Pow(10, 30)));
    }

    [Fact]
    public void WorksWithBclGenericAlgorithms()
    {
        static T SumOfSquares<T>(IEnumerable<T> xs) where T : INumber<T> => xs.Aggregate(T.Zero, (s, x) => s + x * x);
        Assert.Equal((Integer)14, SumOfSquares<Integer>([1, 2, 3]));

        // 25! = 15511210043330985984000000 exceeds long: the type simply grows.
        Integer f = 1;
        for (int i = 2; i <= 25; i++)
        {
            f *= i;
        }

        Assert.Equal("15511210043330985984000000", f.ToString());

        // IBinaryInteger: bit tricks of the BCL
        Assert.Equal((Integer)3, Integer.PopCount(7));
        Assert.True(Integer.IsPow2(1024));
        Assert.Equal((Integer)10, Integer.Log2(1024));
        Assert.Equal((Integer)3, Integer.TrailingZeroCount(8));
        Assert.Equal(BigInteger.Parse("123456789012345678901234567890"), (BigInteger)Integer.Parse("123456789012345678901234567890"));
    }

    [Fact]
    public void ByteSerialisationRoundTrips()
    {
        Integer v = Integer.Pow(3, 100) * -1;
        byte[] bytes = new byte[((IBinaryInteger<Integer>)v).GetByteCount()];
        Assert.True(((IBinaryInteger<Integer>)v).TryWriteBigEndian(bytes, out int written));
        Assert.Equal(bytes.Length, written);
        Assert.True(Read<Integer>(bytes, out Integer back));
        Assert.Equal(v, back);
    }

    private static bool Read<T>(byte[] b, out T v) where T : IBinaryInteger<T> => T.TryReadBigEndian(b, false, out v);

    [Fact]
    public void DivisionByZeroThrows()
    {
        Assert.Throws<DivideByZeroException>(() => (Integer)1 / Integer.Zero);
        Assert.Throws<DivideByZeroException>(() => (Integer)1 % Integer.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() => Integer.Pow(2, -1));
    }
}
