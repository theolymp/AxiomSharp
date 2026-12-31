using System.Numerics;
using System.Runtime.CompilerServices;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.Core.NumberSystems;

/// <summary>
/// <see cref="Rational"/> holds values with parts in $[-(2^{63}-1), 2^{63}-1]$ in machine words and all others in
/// <see cref="BigInteger"/>. Every operation is compared with the textbook formulas in <see cref="BigInteger"/>
/// (cross-multiplication, then division by the gcd), which share no code with the implementation.
/// </summary>
public class RationalWordTests
{
    private static (BigInteger N, BigInteger D) Reduced(BigInteger n, BigInteger d)
    {
        if (d.Sign < 0)
        {
            (n, d) = (-n, -d);
        }

        var g = BigInteger.GreatestCommonDivisor(n, d);
        return (n / g, d / g);
    }

    private static void AssertValue((BigInteger N, BigInteger D) expected, Rational actual)
    {
        Assert.Equal(expected.N, actual.Numerator);
        Assert.Equal(expected.D, actual.Denominator);
        // the same value built through the constructor has the same representation
        var built = new Rational(expected.N, expected.D);
        Assert.True(built.Equals(actual));
        Assert.Equal(built.GetHashCode(), actual.GetHashCode());
    }

    private static void AssertOperations(Rational x, Rational y)
    {
        BigInteger a = x.Numerator, b = x.Denominator, c = y.Numerator, d = y.Denominator;
        AssertValue(Reduced(a * d + c * b, b * d), x + y);
        AssertValue(Reduced(a * d - c * b, b * d), x - y);
        AssertValue(Reduced(a * c, b * d), x * y);
        if (!c.IsZero)
        {
            AssertValue(Reduced(a * d, b * c), x / y);
        }

        Assert.Equal((a * d).CompareTo(c * b), x.CompareTo(y));
        Assert.Equal(a == c && b == d, x == y);
    }

    private static readonly BigInteger[] Borders =
    [
        0, 1, 2, 3, 6, 1000, int.MaxValue - 1, int.MaxValue, (BigInteger)int.MaxValue + 1, (BigInteger)int.MaxValue + 2,
        1L << 32, 3037000499, (1L << 62) - 1, 1L << 62, (1L << 62) + 1, long.MaxValue - 1, long.MaxValue,
        (BigInteger)long.MaxValue + 1, (BigInteger)long.MaxValue + 2, ulong.MaxValue, BigInteger.One << 64,
        (BigInteger.One << 127) - 1, BigInteger.One << 128, BigInteger.Pow(10, 40) + 7,
    ];

    [Fact]
    public void Operations_at_the_word_borders()
    {
        var values = new List<Rational> { default };
        foreach (var n in Borders)
        {
            foreach (var d in new[] { 1, 2, 3, (BigInteger)int.MaxValue, 1L << 31, (1L << 62) - 1, long.MaxValue, (BigInteger)long.MaxValue + 1 })
            {
                values.Add(new Rational(n, d));
                values.Add(new Rational(-n, d));
            }
        }

        var x = values.Distinct().ToArray();
        for (int i = 0; i < x.Length; i++)
        {
            for (int j = i % 3; j < x.Length; j += 3)
            {
                AssertOperations(x[i], x[j]);
            }

            AssertOperations(x[i], x[i]);
            AssertOperations(x[i], -x[i]);
        }
    }

    [Theory]
    [InlineData(8)]
    [InlineData(20)]
    [InlineData(31)]
    [InlineData(32)]
    [InlineData(62)]
    [InlineData(63)]
    [InlineData(70)]
    public void Operations_on_random_values(int bits)
    {
        var random = new Random(bits);
        var bytes = new byte[(bits + 7) / 8];
        BigInteger Next()
        {
            random.NextBytes(bytes);
            var v = new BigInteger(bytes, isUnsigned: true) >> (bytes.Length * 8 - bits);
            // half of the values are much shorter, so that unbalanced operands occur
            return random.Next(2) == 0 ? v >> random.Next(bits) : v;
        }

        Rational Value() => new(random.Next(2) == 0 ? Next() : -Next(), random.Next(4) == 0 ? 1 : Next() + 1);

        for (int i = 0; i < 50_000; i++)
        {
            var x = Value();
            var y = Value();
            // every eighth pair shares the denominator
            if ((i & 7) == 0)
            {
                y = new Rational(y.Numerator, x.Denominator);
            }

            AssertOperations(x, y);
        }
    }

    [Fact]
    public void Long_MinValue_and_its_negation()
    {
        Rational min = long.MinValue;
        Assert.Equal((BigInteger)long.MinValue, min.Numerator);
        Assert.Equal(-(BigInteger)long.MinValue, (-min).Numerator);
        Assert.Equal(min, -(-min));
        Assert.Equal(min, new Rational((BigInteger)long.MinValue));
        // 1/long.MinValue = -1/2^63
        Assert.Equal(new Rational(-1, BigInteger.One << 63), min.Reciprocal());
        Assert.Equal(min, min.Reciprocal().Reciprocal());
        // the result of an operation returns to the words: (2^63) - 1 = long.MaxValue
        var back = -min - Rational.One;
        Assert.True(back.Equals(new Rational(long.MaxValue)));
        Assert.Equal(new Rational(long.MaxValue).GetHashCode(), back.GetHashCode());
    }

    [Fact]
    public void Default_is_zero_in_every_operation()
    {
        var zeros = new Rational[1];
        var zero = zeros[0];
        Assert.Equal(Rational.Zero, zero);
        Assert.Equal(BigInteger.One, zero.Denominator);
        Assert.True(zero.IsZero && zero.IsInteger && !zero.IsNegative && !zero.IsPositive);
        AssertOperations(zero, new Rational(3, 7));
        AssertOperations(new Rational(BigInteger.One << 80, 3), zero);
    }

    [Fact]
    public void Predicates_and_text_beyond_the_words()
    {
        var huge = new Rational(-(BigInteger.One << 70), 3);
        Assert.True(huge.IsNegative && !huge.IsInteger && !huge.IsZero && !huge.IsOne && !huge.IsPositive);
        Assert.Equal(huge, Rational.Parse("-1180591620717411303424/3"));
        Assert.Equal("-1180591620717411303424/3", huge.ToString());
        Assert.Equal(-huge, Rational.Abs(huge));
        Assert.Equal(huge * huge * huge, Rational.Pow(huge, 3));
        Assert.Equal(Rational.One, Rational.Pow(huge, -2) * huge * huge);
    }

    [Fact]
    public void Reduction_moves_values_back_into_the_words()
    {
        BigInteger two63 = BigInteger.One << 63;
        Assert.Equal(new Rational(1, 2), new Rational(BigInteger.One << 64, BigInteger.One << 65));
        Assert.Equal(Rational.One, new Rational(long.MinValue, long.MinValue));
        Assert.Equal(new Rational(two63), new Rational(long.MinValue, -1));
        var ratio = new Rational(long.MaxValue, long.MinValue); // 2^63 - 1 is odd, so nothing cancels
        Assert.Equal((-(two63 - 1), two63), (ratio.Numerator, ratio.Denominator));
        Rational unsigned = 1UL << 63;
        Assert.Equal(two63, unsigned.Numerator);
        Assert.Equal(new Rational(1, 1L << 62), Rational.FromDyadic(1, 62));
        Assert.Equal(two63, Rational.FromDyadic(1, 63).Denominator);
    }

    [Fact]
    public void Doubles_round_to_even_next_to_two_to_the_53()
    {
        long p = 1L << 53;
        Assert.Equal((double)p, new Rational(p).ToDouble());
        Assert.Equal((double)p, new Rational(p + 1).ToDouble()); // tie between 2^53 and 2^53 + 2
        Assert.Equal(1.0, new Rational(p + 1, p).ToDouble()); // 1 + 2^-53 is a tie as well
        Assert.Equal(Math.BitDecrement(1.0), new Rational(p, p + 1).ToDouble()); // 1 - 2^-53 + 2^-106 - ...
    }

    [Fact]
    public void Integer_parts_at_the_edge_of_the_words()
    {
        // (2^63 - 1)/2 = 2^62 - 1/2 lies in the words, 2^63/3 = 3074457345618258602 + 2/3 does not.
        BigInteger two62 = BigInteger.One << 62, third = 3074457345618258602;
        var half = new Rational(long.MaxValue, 2);
        var big = new Rational(BigInteger.One << 63, 3);
        Assert.Equal((two62 - 1, -(two62 - 1), third, -third), (half.WholePart, (-half).WholePart, big.WholePart, (-big).WholePart));
        Assert.Equal(new Rational(1, 2), half.FractionalPart);
        Assert.Equal(new Rational(-1, 2), (-half).FractionalPart);
        Assert.Equal(new Rational(2, 3), big.FractionalPart);
        Assert.Equal(new Rational(-2, 3), -big % Rational.One);
        Assert.Equal(new Rational(two62 - 1), Rational.Floor(half));
        Assert.Equal(new Rational(-two62), Rational.Floor(-half));
        Assert.Equal(new Rational(two62), Rational.Ceiling(half));
        Assert.Equal(new Rational(1 - two62), Rational.Ceiling(-half));
        Assert.Equal(new Rational(third), Rational.Floor(big));
        Assert.Equal(new Rational(-third - 1), Rational.Floor(-big));
        Assert.Equal(new Rational(third + 1), Rational.Ceiling(big));
        Assert.Equal(new Rational(two62), Rational.Round(half)); // tie to even
        Assert.Equal(new Rational(-two62), Rational.Round(-half));
        Assert.Equal(new Rational(third + 1), Rational.Round(big));
        Assert.Equal(Rational.Zero, Rational.Floor(new Rational(1, 3)));
        Assert.Equal(new Rational(-1), Rational.Floor(new Rational(-1, 3)));
        Assert.Equal(Rational.Zero, Rational.Ceiling(new Rational(-1, 3)));
    }

    [Theory]
    [InlineData("9223372036854775808")]
    [InlineData("-9223372036854775808")]
    [InlineData("-9223372036854775807")]
    [InlineData("1/9223372036854775808")]
    public void Text_round_trips_around_two_to_the_63(string text)
    {
        var value = Rational.Parse(text);
        Assert.Equal(text, value.ToString());
        Span<char> buffer = stackalloc char[64];
        Assert.True(value.TryFormat(buffer, out int written, default, null));
        Assert.Equal(text, buffer[..written].ToString());
    }

    [Fact]
    public void Large_values_with_equal_and_different_denominators_compare()
    {
        var ten = BigInteger.Pow(10, 1000);
        Assert.True(new Rational(ten) < new Rational(ten + 1));
        Assert.True(new Rational(-ten - 1, 7) < new Rational(-ten, 7)); // neither 10^1000 nor 10^1000 + 1 is a multiple of 7
        Assert.True(new Rational(1, ten) > new Rational(1, ten + 1));
        Assert.Equal(0, new Rational(ten, 3).CompareTo(new Rational(ten * 2, 6)));
    }

    [Fact]
    public void A_value_takes_three_machine_words()
    {
        if (IntPtr.Size == 8)
        {
            Assert.Equal(24, Unsafe.SizeOf<Rational>());
        }
    }
}
