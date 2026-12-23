using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
using NComplex = System.Numerics.Complex;

namespace AxiomSharp.Tests.Core.Algebra;

/// <summary>
/// Law suite for field witnesses: every witness must satisfy the field axioms (associativity and commutativity of
/// + and ×, distributivity, identities, additive and multiplicative inverses). Exact witnesses must hold them exactly;
/// approximate ones up to a relative tolerance, measured with the witness's own <c>Magnitude</c>. A new witness gets
/// its laws checked by adding one line with sample elements.
/// </summary>
public class FieldLawTests
{
    private static void Laws<T, TF>(params T[] xs) where TF : IFieldOps<T>
    {
        bool Eq(T a, T b) => TF.IsExact
            ? TF.IsZero(TF.Subtract(a, b))
            : TF.IsNegligible(TF.Subtract(a, b), 64 * Math.Max(1, Math.Max(TF.Magnitude(a), TF.Magnitude(b))));   // a few ulps
        void Holds(bool law, string name, T a, T b, T c) => Assert.True(law, $"{name} fails for {a}, {b}, {c} ({typeof(TF).Name})");
        foreach (var a in xs)
        {
            foreach (var b in xs)
            {
                foreach (var c in xs)
                {
                    Holds(Eq(TF.Add(TF.Add(a, b), c), TF.Add(a, TF.Add(b, c))), "(a+b)+c = a+(b+c)", a, b, c);
                    Holds(Eq(TF.Multiply(TF.Multiply(a, b), c), TF.Multiply(a, TF.Multiply(b, c))), "(ab)c = a(bc)", a, b, c);
                    Holds(Eq(TF.Add(a, b), TF.Add(b, a)), "a+b = b+a", a, b, c);
                    Holds(Eq(TF.Multiply(a, b), TF.Multiply(b, a)), "ab = ba", a, b, c);
                    Holds(Eq(TF.Multiply(a, TF.Add(b, c)), TF.Add(TF.Multiply(a, b), TF.Multiply(a, c))), "a(b+c) = ab+ac", a, b, c);
                }
            }
        }

        foreach (var a in xs)
        {
            Holds(Eq(TF.Add(a, TF.Zero), a), "a+0 = a", a, a, a);
            Holds(Eq(TF.Multiply(a, TF.One), a), "a·1 = a", a, a, a);
            Holds(TF.IsZero(TF.Subtract(a, a)), "a-a = 0", a, a, a);
            if (!TF.IsZero(a))
            {
                Holds(Eq(TF.Multiply(a, TF.Divide(TF.One, a)), TF.One), "a·(1/a) = 1", a, a, a);
            }
        }
        Assert.False(TF.IsZero(TF.One));
    }

    [Fact]
    public void RationalsAreAField() =>
        Laws<Rational, ElementField<Rational>>(0, 1, -2, new Rational(3, 7), new Rational(-5, 4));

    [Fact]
    public void GaussianRationalsAreAField() =>
        Laws<ComplexOf<Rational>, ElementField<ComplexOf<Rational>>>(
            ComplexOf<Rational>.Zero, ComplexOf<Rational>.One, ComplexOf<Rational>.I, new(new Rational(1, 2), -3));

    [Fact]
    public void PrimeFieldIsAField() =>
        Laws<GF<P7>, ElementField<GF<P7>>>(new(0), new(1), new(3), new(6));

    [Fact]
    public void DecimalsAreAField() =>
        Laws<decimal, FieldOf<decimal>>(0m, 1m, -2m, 0.5m, 4m);

    [Fact]
    public void DoublesAreAFieldUpToRounding() =>
        Laws<double, ApproxField<double>>(0, 1, -2.5, 1.0 / 3, Math.PI, 1e8);

    [Fact]
    public void ComplexDoublesAreAFieldUpToRounding() =>
        Laws<NComplex, ApproxComplexField>(NComplex.Zero, NComplex.One, NComplex.ImaginaryOne, new(1.5, -2), new(-1e3, 0.25));

#if NET11_0_OR_GREATER
    [Fact]
    public void GenericComplexIsAFieldUpToRounding() =>
        Laws<System.Numerics.Complex<float>, ApproxComplexField<float>>(
            System.Numerics.Complex<float>.Zero, System.Numerics.Complex<float>.One, new(1.5f, -2f), new(0.25f, 3f));
#endif

    [Fact]
    public void WitnessesReportExactness()
    {
        Assert.True(IsExact<Rational, ElementField<Rational>>());
        Assert.False(IsExact<double, ApproxField<double>>());
        Assert.False(IsExact<NComplex, ApproxComplexField>());
        Assert.Equal(7, ElementField<GF<P7>>.Characteristic);       // GF(7) has characteristic 7
        Assert.Equal(0, ElementField<Rational>.Characteristic);
    }

    private static bool IsExact<T, TF>() where TF : IFieldOps<T> => TF.IsExact;
}
