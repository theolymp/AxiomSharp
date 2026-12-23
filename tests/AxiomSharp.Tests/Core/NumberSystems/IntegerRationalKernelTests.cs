using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.Core.NumberSystems;

/// <summary>
/// The allocation-free kernels behind <c>Rational&lt;Integer&gt;</c> switch strategy at 2^31 and 2^62 (plain 64-bit,
/// Int128, BigInteger). Every operation is compared with the BigInteger-backed <see cref="Rational"/>, an independent
/// implementation, on operands around each boundary.
/// </summary>
public class IntegerRationalKernelTests
{
    // Magnitudes just below, at and above the tier limits, plus mixed small values.
    private static readonly long[] Magnitudes =
    [
        1, 2, 3, 6, 12, 1000, int.MaxValue - 1, int.MaxValue, (long)int.MaxValue + 1, 1L << 32,
        (1L << 40) + 7, (1L << 61) - 1, 1L << 61, (1L << 62) - 1, 1L << 62, (1L << 62) + 1, long.MaxValue,
    ];

    private static IEnumerable<(BigInteger n, BigInteger d)> Operands()
    {
        foreach (long m in Magnitudes)
        {
            foreach (long q in new long[] { 1, 2, 3, 12, 1000, int.MaxValue, 1L << 31, 1L << 40, (1L << 62) - 1, 1L << 62 })
            {
                yield return (m, q);
                yield return (-m, q);
            }
        }

        yield return (0, 1);
        yield return (long.MinValue, 1);
        yield return (long.MinValue, 3);
    }

    [Fact]
    public void Arithmetic_MatchesBigIntegerRational_AroundTierBoundaries()
    {
        var ops = Operands().Select(o => (Fast: new Rational<Integer>((Integer)o.n, (Integer)o.d), Ref: new Rational(o.n, o.d))).ToArray();
        // All pairs would be ~ 700^2 combinations; stride keeps the run short but still covers every boundary pairing.
        for (int i = 0; i < ops.Length; i++)
        {
            for (int j = 0; j < ops.Length; j += 3)
            {
                var (x, rx) = ops[i];
                var (y, ry) = ops[(j + i) % ops.Length];
                Assert.Equal(rx + ry, (Rational)(x + y));
                Assert.Equal(rx - ry, (Rational)(x - y));
                Assert.Equal(rx * ry, (Rational)(x * y));
                if (!ry.IsZero)
                {
                    Assert.Equal(rx / ry, (Rational)(x / y));
                }

                Assert.Equal(rx.CompareTo(ry), x.CompareTo(y));
                Assert.Equal(rx == ry, x == y);
            }
        }
    }

    [Fact]
    public void Cancellation_ToZeroAndToIntegers_IsReduced()
    {
        // 1/6 + 1/3 = 1/2; 1/6 - 1/6 = 0 (denominator 1); (2/3)(3/2) = 1; (4/6 reduced 2/3) / (2/3) = 1.
        Assert.Equal(new Rational<Integer>(1, 2), new Rational<Integer>(1, 6) + new Rational<Integer>(1, 3));
        var zero = new Rational<Integer>(1, 6) - new Rational<Integer>(1, 6);
        Assert.True(zero.IsZero);
        Assert.Equal((Integer)1, zero.Denominator);
        Assert.Equal(Rational<Integer>.One, new Rational<Integer>(2, 3) * new Rational<Integer>(3, 2));
        Assert.Equal(Rational<Integer>.One, new Rational<Integer>(4, 6) / new Rational<Integer>(2, 3));
        // Sign handling in division: (1/2) / (-3/4) = -2/3.
        Assert.Equal(new Rational<Integer>(-2, 3), new Rational<Integer>(1, 2) / new Rational<Integer>(-3, 4));
    }
}
