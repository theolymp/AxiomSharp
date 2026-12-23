using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.Core.Algebra;

/// <summary>Witnesses, Euclid algorithms and GF(p); reference values are hand-computed or from independent sources
/// (Python's pow/extended Euclid on the same inputs).</summary>
public class AlgebraWitnessTests
{
    private readonly struct P4 : IPrimeModulus { public static int Value => 4; }

    private static bool Exact<TF, T>() where TF : IFieldOps<T> => TF.IsExact;

    /// <summary>The modulus may use the full range of the type. Expected values: BigInteger.ModPow as independent source,
    /// including the limits around m² = MaxValue, negative bases and m = 1.</summary>
    [Fact]
    public void ModPow_FullRangeOfTheType()
    {
        long[] moduli = [1, 2, 3037000499, 3037000500, 1L << 31, 1L << 32, (1L << 61) - 1, long.MaxValue];
        foreach (long m in moduli)
        {
            foreach (long a in (long[])[0, 1, -1, 12345678901, long.MaxValue - 1, long.MinValue + 1])
            {
                foreach (long e in (long[])[0, 1, 2, 77, long.MaxValue])
                {
                    var expected = System.Numerics.BigInteger.ModPow(a, e, m);
                    if (expected.Sign < 0)
                    {
                        expected += m;
                    }

                    Assert.Equal((long)expected, Euclid.ModPow(a, e, m));
                }
            }
        }

        Assert.Equal(1, Euclid.ModPow(2, int.MaxValue - 1, int.MaxValue)); // 2^31 - 1 is prime
        Assert.Equal((sbyte)1, Euclid.ModPow<sbyte>(5, 126, 127));          // 127 is prime
        var big = (Int128.One << 89) - 1;            // 2^89 - 1 is prime
        Assert.Equal(Int128.One, Euclid.ModPow(3, big - 1, big));
    }

    [Fact]
    public void PolyMathDividesWithRemainder()
    {
        // x³ − 2x + 1 = (x² + x − 1)(x − 1) + 0 ; coefficients lowest degree first
        var (q, r) = PolyMath.DivRem<Rational>([1, -2, 0, 1], [-1, 1]);
        Assert.Equal([new Rational(-1), new Rational(1), new Rational(1)], q);
        Assert.Equal([Rational.Zero], r);
        // 2x² + 1 by 2x: quotient x, remainder 1 (leading coefficient not 1); a trailing zero of a is ignored
        (q, r) = PolyMath.DivRem<Rational>([1, 0, 2, 0], [0, 2]);
        Assert.Equal([Rational.Zero, Rational.One], q);
        Assert.Equal([Rational.One], r);
        Assert.Throws<DivideByZeroException>(() => PolyMath.DivRem<Rational>([1], [0]));
    }

    [Fact]
    public void SolveIsTheSharedExactKernel()
    {
        // 2x + y = 5, x − y = 1  →  x = 2, y = 1 (adding the equations gives 3x = 6)
        var x = FieldMath.Solve(new Rational[,] { { 2, 1 }, { 1, -1 } }, [5, 1]);
        Assert.Equal([new Rational(2), new Rational(1)], x!);
        // a zero first pivot needs a row swap: y = 3, x = 1/2
        Assert.Equal([new Rational(1, 2), new Rational(3)], FieldMath.Solve(new Rational[,] { { 0, 1 }, { 2, 0 } }, [3, 1])!);
        Assert.Null(FieldMath.Solve(new Rational[,] { { 1, 2 }, { 2, 4 } }, [1, 2]));   // rows are proportional
        // [[2, 1], [1, 1]]⁻¹ = [[1, −1], [−1, 2]] (det 1, adjugate)
        var inv = FieldMath.Inverse(new Rational[,] { { 2, 1 }, { 1, 1 } })!;
        Assert.Equal(new Rational[,] { { 1, -1 }, { -1, 2 } }, inv);
        Assert.Null(FieldMath.Inverse(new Rational[,] { { 1, 2 }, { 2, 4 } }));
        // [[0, 2, 4], [1, 1, 1]] → [[1, 0, −1], [0, 1, 2]], pivots in columns 0 and 1
        var r = new Rational[,] { { 0, 2, 4 }, { 1, 1, 1 } };
        Assert.Equal([0, 1], FieldMath.RowReduce(r));
        Assert.Equal(new Rational[,] { { 1, 0, -1 }, { 0, 1, 2 } }, r);
    }

    [Fact]
    public void GcdLcmForAllIntegerTypes()
    {
        Assert.Equal(6, Euclid.Gcd(12, -18));
        Assert.Equal(6L, Euclid.Gcd(12L, 18L));
        Assert.Equal(new BigInteger(6), Euclid.Gcd(new BigInteger(12), new BigInteger(18)));
        Assert.Equal((Integer)6, Euclid.Gcd((Integer)12, (Integer)18));
        Assert.Equal(5, Euclid.Gcd(0, -5));
        Assert.Equal(12, Euclid.Lcm(4, 6));
        Assert.Equal(0, Euclid.Lcm(0, 6));
        // gcd(2^70 * 3, 2^65 * 9) = 2^65 * 3 beyond long
        Assert.Equal((Integer)BigInteger.Pow(2, 65) * 3, Euclid.Gcd((Integer)BigInteger.Pow(2, 70) * 3, (Integer)BigInteger.Pow(2, 65) * 9));
    }

    [Fact]
    public void ExtendedGcdSatisfiesBezout()
    {
        // 240 x + 46 y = 2 with the standard coefficients x = -9, y = 47
        var (g, x, y) = Euclid.ExtendedGcd(240, 46);
        Assert.Equal(2, g);
        Assert.Equal(-9, x);
        Assert.Equal(47, y);
        var (g2, x2, y2) = Euclid.ExtendedGcd(-35L, 15L);
        Assert.Equal(5L, g2);
        Assert.Equal(g2, -35L * x2 + 15L * y2);
    }

    [Fact]
    public void ModularInverseAndPower()
    {
        Assert.Equal(5, Euclid.ModInverse(3, 7));   // 3*5 = 15 = 1 mod 7
        Assert.Equal(2, Euclid.ModInverse(-3, 7));  // -3 = 4 mod 7 and 4 * 2 = 8 = 1
        Assert.Throws<ArithmeticException>(() => Euclid.ModInverse(2, 4));
        Assert.Equal(445, Euclid.ModPow(4, 13, 497)); // textbook example
    }

    [Fact]
    public void GfArithmetic()
    {
        GF<P7> a = 3, b = 5;
        Assert.Equal((GF<P7>)1, a * b);          // 15 = 1
        Assert.Equal((GF<P7>)5, 1 / a);          // 3 * 5 = 1
        Assert.Equal((GF<P7>)5, a - b); // -2 = 5
        Assert.Equal((GF<P7>)4, -a);
        Assert.Equal((GF<P7>)3, GF<P7>.Zero + a);
        Assert.Equal((GF<P7>)1, a.Pow(6));       // Fermat
        Assert.Equal((GF<P7>)5, a.Pow(-1));
        Assert.Equal((GF<P7>)6, (GF<P7>)(-1));
        Assert.Equal(7, GF<P7>.Modulus);
        Assert.Throws<DivideByZeroException>(() => a / GF<P7>.Zero);
        Assert.Equal(1000000006, (int)(GF<P1000000007>.Zero - 1)); // no overflow near 2^31
        Assert.Equal((GF<P1000000007>)1, (GF<P1000000007>)500000004 * 2); // 2^-1 = 500000004
    }

    [Fact]
    public void GfCharacteristicAndRejectedModulus()
    {
        Assert.Equal(7, ElementField<GF<P7>>.Characteristic);
        Assert.Equal(0, ElementField<Rational>.Characteristic);
        Assert.Throws<TypeInitializationException>(() => (GF<P4>)1 * (GF<P4>)1); // 4 is not prime
    }

    [Fact]
    public void WitnessesOfDefaultTypes()
    {
        Assert.False(Exact<ApproxField<double>, double>());
        Assert.True(Exact<ElementField<Rational>, Rational>());
        Assert.True(ApproxField<double>.IsNegligible(1e-17, 1.0));
        Assert.False(ApproxField<double>.IsNegligible(1e-10, 1.0));
        Assert.True(OrderedElementField<Rational>.Compare(new Rational(1, 3), new Rational(1, 2)) < 0);
        Assert.Equal(0, ApproxField<double>.Compare(2, 2));
        Assert.Equal(2.0, FieldMath.Horner<double, ApproxField<double>>([1, 1], 1));
    }

    [Fact]
    public void WitnessDomainsExposeStaticWitnessesAsValues()
    {
        // GF(7): 3 * 5 = 15 = 1, so 3 is a unit with inverse 5; characteristic 7.
        var gf = WitnessField<GF<P7>, ElementField<GF<P7>>>.Instance;
        Assert.True(gf.IsField);
        Assert.Equal(7, gf.Characteristic);
        Assert.True(gf.TryInverse(3, out var inv));
        Assert.Equal((GF<P7>)5, inv);
        Assert.False(gf.TryInverse(0, out _));
        Assert.Equal((GF<P7>)4, gf.Negate(3));
        Assert.True(gf.AreEqual(10, 3));       // 10 = 3 in GF(7)
        // Integers: only ±1 are units.
        var z = WitnessRing<BigInteger, RingOf<BigInteger>>.Instance;
        Assert.False(z.IsField);
        Assert.True(z.TryInverse(-1, out var m)); Assert.Equal(-1, m);
        Assert.False(z.TryInverse(2, out _));
        // Division through the value kernel agrees with the static one: (x^2 - 1) / (x - 1) = x + 1 over Q.
        Rational[] a = [-1, 0, 1], b = [-1, 1];
        var (q, r) = PolyMath.DivRemByUnit(a, b, 1, WitnessField<Rational, FieldOf<Rational>>.Instance);
        Assert.Equal([1, 1], q);
        Assert.Equal([0], r);
    }
}
