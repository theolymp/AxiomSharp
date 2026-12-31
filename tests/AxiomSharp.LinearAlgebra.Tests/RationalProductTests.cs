using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using Xunit;

namespace AxiomSharp.LinearAlgebra.Tests;

public class RationalProductTests
{
    // the definition c_ij = sum_t a_it b_tj in plain Rational arithmetic
    private static void AgreesWithTheDefinition(Matrix<Rational> a, Matrix<Rational> b)
    {
        var c = a * b;
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < b.Columns; j++)
            {
                var sum = Rational.Zero;
                for (int t = 0; t < a.Columns; t++)
                {
                    sum += a[i, t] * b[t, j];
                }

                Assert.Equal(sum, c[i, j]);
            }
        }
    }

    [Theory]
    [InlineData(0)]   // small integers
    [InlineData(1)]   // small fractions
    [InlineData(2)]   // numerators and denominators near 2^61: the integer path overflows its denominators or its accumulator
    [InlineData(3)]   // tiny and huge entries mixed, beyond 64 bits
    public void Random_products_agree_with_the_definition(int kind)
    {
        var random = new Random(11 + kind);
        BigInteger huge = BigInteger.Pow(10, 40);
        Rational Entry() => kind switch
        {
            0 => new Rational(random.Next(-9, 10)),
            1 => new Rational(random.Next(-99, 100), random.Next(1, 13)),
            2 => new Rational(random.NextInt64(-(1L << 61), 1L << 61), random.Next(2) == 0 ? 1 : random.NextInt64(1, 1L << 61)),
            _ => random.Next(4) switch
            {
                0 => Rational.Zero,
                1 => new Rational(random.Next(1, 100), huge + random.Next()),
                2 => new Rational(huge * random.Next(-5, 6), 7),
                _ => new Rational(random.Next(-9, 10), random.Next(1, 10)),
            },
        };

        for (int round = 0; round < 20; round++)
        {
            var (m, k, n) = (random.Next(1, 6), random.Next(1, 8), random.Next(1, 6));
            AgreesWithTheDefinition(Matrix<Rational>.FromFunction(m, k, (_, _) => Entry()), Matrix<Rational>.FromFunction(k, n, (_, _) => Entry()));
        }
    }

    // every length up to beyond several vector widths, so that vector blocks and the scalar rest are both met
    [Fact]
    public void Small_integer_dot_matches_BigInteger_at_every_length()
    {
        var random = new Random(31);
        long Next() => random.Next(4) switch
        {
            0 => int.MaxValue,
            1 => -int.MaxValue,
            _ => random.NextInt64(-int.MaxValue, 1L << 31),
        };

        for (int length = 0; length <= 130; length++)
        {
            var x = new long[length];
            var y = new long[length];
            BigInteger expected = 0;
            for (int t = 0; t < length; t++)
            {
                (x[t], y[t]) = (Next(), Next());
                expected += (BigInteger)x[t] * y[t];
            }

            Assert.Equal(expected, (BigInteger)SmallIntegerDot.Sum(x, y));
        }

        // the largest products of one sign: 4096 (2^31 - 1)^2 is beyond 64 bits
        var max = Enumerable.Repeat((long)int.MaxValue, 4096).ToArray();
        Assert.Equal((Int128)4096 * int.MaxValue * int.MaxValue, SmallIntegerDot.Sum(max, max));
        Assert.Equal(-(Int128)4096 * int.MaxValue * int.MaxValue,
            SmallIntegerDot.Sum(max, Enumerable.Repeat((long)-int.MaxValue, 4096).ToArray()));
    }

    // long rows take the vector dot product, entries around 2^31 switch between it and the 128-bit loop
    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData((long)int.MaxValue + 1)]
    [InlineData((long)int.MaxValue + 2)]
    public void Long_rows_around_31_bits_agree_with_the_definition(long bound)
    {
        var random = new Random(3);
        Rational Entry() => new(random.Next(3) == 0 ? (random.Next(2) == 0 ? bound : -bound) : random.Next(-9, 10));
        AgreesWithTheDefinition(Matrix<Rational>.FromFunction(3, 41, (_, _) => Entry()), Matrix<Rational>.FromFunction(41, 3, (_, _) => Entry()));
    }

    private static BigInteger Bits(Random random, int bits)
    {
        var bytes = new byte[bits / 8 + 1];
        random.NextBytes(bytes);
        return (new BigInteger(bytes, isUnsigned: true) % (BigInteger.One << bits)) | (BigInteger.One << (bits - 1));
    }

    private static BigInteger Signed(Random random, int bits) => random.Next(2) == 0 ? Bits(random, bits) : -Bits(random, bits);

    private static Rational[]? Kernel(Matrix<Rational> a, Matrix<Rational> b)
        => RationalProduct.TryMultiply(a.AsSpan(), b.AsSpan(), a.Rows, a.Columns, b.Columns);

    [Theory]
    [InlineData(62)]
    [InlineData(100)]
    [InlineData(300)]
    [InlineData(2000)]
    public void Large_entries_are_multiplied_over_common_denominators(int bits)
    {
        var random = new Random(bits);
        var shared = Bits(random, bits);
        foreach (var (m, k, n) in new[] { (1, 1, 1), (3, 7, 2), (8, 8, 8), (5, 1, 6) })
        {
            // integers, one shared denominator, unrelated denominators; a zero row in A and a zero column in B
            foreach (Func<BigInteger> denominator in new Func<BigInteger>[] { () => 1, () => shared, () => Bits(random, bits) })
            {
                var a = Matrix<Rational>.FromFunction(m, k, (i, _) => i == 1 ? Rational.Zero : new Rational(Signed(random, bits), denominator()));
                var b = Matrix<Rational>.FromFunction(k, n, (_, j) => j == 1 ? Rational.Zero : new Rational(Signed(random, bits), denominator()));
                Assert.NotNull(Kernel(a, b));
                AgreesWithTheDefinition(a, b);
            }
        }
    }

    [Theory]
    [InlineData(8)]    // unrelated 100-bit denominators of 8 entries stay below the limit of dense matrices
    [InlineData(40)]   // those of 40 entries do not
    public void Dense_products_fall_back_only_for_huge_common_denominators(int size)
    {
        var random = new Random(size);
        var a = Matrix<Rational>.FromFunction(2, size, (_, _) => new Rational(Signed(random, 100), Bits(random, 100)));
        var b = Matrix<Rational>.FromFunction(size, 2, (_, _) => new Rational(Signed(random, 100), Bits(random, 100)));
        Assert.Equal(size == 8, Kernel(a, b) is not null);
        AgreesWithTheDefinition(a, b);
    }

    [Theory]
    [InlineData(2, true)]    // the common denominator of 2 entries with 300 bits each is small enough
    [InlineData(8, false)]   // that of 8 entries is not: the identity would be scaled to thousands of bits for one term per entry
    public void Mostly_zero_matrices_fall_back_earlier(int size, bool common)
    {
        var random = new Random(size);
        var identity = Matrix<Rational>.FromFunction(size, size, (i, j) => i == j ? Rational.One : Rational.Zero);
        var b = Matrix<Rational>.FromFunction(size, size, (_, _) => new Rational(Signed(random, 300), Bits(random, 300)));
        if (size == 2)
        {
            identity = Matrix<Rational>.FromFunction(size, size, (i, j) => i == 0 && j == 0 ? Rational.One : Rational.Zero);
        }

        Assert.Equal(common, Kernel(identity, b) is not null);
        AgreesWithTheDefinition(identity, b);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Random_mixtures_agree_with_the_definition(int seed)
    {
        var random = new Random(seed);
        for (int round = 0; round < 60; round++)
        {
            var (m, k, n) = (random.Next(1, 7), random.Next(1, 9), random.Next(1, 7));
            int bits = random.Next(1, 4) switch { 1 => random.Next(55, 70), 2 => random.Next(70, 400), _ => random.Next(1, 30) };
            int zeros = random.Next(0, 101);
            var pool = Enumerable.Range(0, random.Next(1, 6)).Select(_ => Bits(random, bits)).ToArray();
            Rational Entry() => random.Next(100) < zeros ? Rational.Zero
                : new Rational(Signed(random, bits), random.Next(2) == 0 ? BigInteger.One : pool[random.Next(pool.Length)]);
            AgreesWithTheDefinition(Matrix<Rational>.FromFunction(m, k, (_, _) => Entry()), Matrix<Rational>.FromFunction(k, n, (_, _) => Entry()));
        }
    }

    [Theory]
    [InlineData(16, 16, 16, 62, 1, true)]     // smallest dimension at the threshold
    [InlineData(15, 16, 16, 100, 100, false)]
    [InlineData(16, 15, 16, 100, 100, false)]
    [InlineData(16, 16, 15, 100, 100, false)]
    [InlineData(16, 16, 16, 957, 957, true)]  // 32 primes, the most for dimension 16
    [InlineData(16, 16, 16, 958, 958, false)]
    [InlineData(64, 64, 64, 3000, 3000, true)]
    public void Residues_are_used_from_the_measured_sizes_on(int m, int k, int n, int leftBits, int rightBits, bool residues)
        => Assert.Equal(residues, MultiModularProduct.PrimeCount(m, k, n, leftBits, rightBits) > 0);

    [Theory]
    [InlineData(16, 16, 16, 27, 27)]      // bound 27 + 27 + 5 + 1 = 60: exactly one prime
    [InlineData(16, 16, 16, 28, 27)]      // one bit more: two
    [InlineData(17, 31, 19, 63, 64)]
    [InlineData(16, 33, 16, 129, 300)]
    [InlineData(20, 16, 18, 700, 1)]
    [InlineData(16, 16, 16, 957, 957)]
    public void Residues_recover_the_integer_product(int m, int k, int n, int leftBits, int rightBits)
    {
        var random = new Random(leftBits + k);
        var left = BigInteger.One << leftBits;
        var right = BigInteger.One << rightBits;
        int primes = MultiModularProduct.PrimeCount(m, k, n, leftBits, rightBits);
        Assert.True(primes > 0);
        // random entries of both signs, and the extremes: every term of an entry has the largest size and the same sign
        foreach (var (a, b) in new (Func<int, BigInteger>, Func<int, BigInteger>)[]
        {
            (_ => Signed(random, leftBits), _ => Signed(random, rightBits)),
            (i => i < k ? left - 1 : 1 - left, _ => right - 1),
            (_ => random.Next(3) - 1, _ => random.Next(3) - 1),
        })
        {
            var x = Enumerable.Range(0, m * k).Select(a).ToArray();
            var y = Enumerable.Range(0, n * k).Select(b).ToArray(); // the columns of B, one after the other
            var c = MultiModularProduct.Multiply(x, y, m, k, n, primes);
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    var sum = BigInteger.Zero;
                    for (int t = 0; t < k; t++)
                    {
                        sum += x[i * k + t] * y[j * k + t];
                    }

                    Assert.Equal(sum, c[i * n + j]);
                }
            }
        }
    }

    [Theory]
    [InlineData(63)]
    [InlineData(300)]
    public void Large_products_of_residue_size_agree_with_the_definition(int bits)
    {
        var random = new Random(bits);
        var shared = Bits(random, bits);
        foreach (var (m, k, n) in new[] { (16, 16, 16), (18, 25, 17) })
        {
            var a = Matrix<Rational>.FromFunction(m, k, (i, _) => i == 1 ? Rational.Zero : new Rational(Signed(random, bits), shared));
            var b = Matrix<Rational>.FromFunction(k, n, (_, j) => j == 1 ? Rational.Zero : new Rational(Signed(random, bits), random.Next(2) == 0 ? BigInteger.One : shared));
            AgreesWithTheDefinition(a, b);
        }
    }

    [Fact]
    public void Long_dot_products_of_large_integers_do_not_overflow()
    {
        // 40 terms (2^62 - 1)^2 ≈ 2^124 each sum to about 2^129, beyond Int128
        var v = new Rational((1L << 62) - 1);
        var a = Matrix<Rational>.FromFunction(1, 40, (_, _) => v);
        var b = Matrix<Rational>.FromFunction(40, 2, (_, j) => j == 0 ? v : -v);
        var c = a * b;
        Assert.Equal(new Rational(40 * BigInteger.Pow((BigInteger.One << 62) - 1, 2)), c[0, 0]);
        Assert.Equal(-c[0, 0], c[0, 1]);
    }
}
