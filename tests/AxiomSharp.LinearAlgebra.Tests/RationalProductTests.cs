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
