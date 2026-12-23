using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.Core.Algebra;

/// <summary>The one univariate polynomial type of Core; expected values are expanded by hand.</summary>
public class PolynomialTests
{
    private static readonly Polynomial<Rational> X = Polynomial.X;

    private static Polynomial<Rational> Random(Random r, int degree)
    {
        var c = new Rational[degree + 1];
        for (int i = 0; i <= degree; i++)
        {
            c[i] = new Rational(r.Next(-9, 10), r.Next(1, 4));
        }

        return Polynomial.Of(c);
    }

    [Fact]
    public void ArithmeticAndFormatting()
    {
        var p = X * X - 3 * X + Polynomial.Of(2);             // (x - 1)(x - 2)
        Assert.Equal("x^2 - 3x + 2", p.ToString());
        Assert.Equal("t^{2} - 3 t + 2", p.ToLatex("t"));
        Assert.Equal(p, (X - Polynomial.Of(1)) * (X - Polynomial.Of(2)));
        Assert.Equal(2, p.Degree);
        Assert.Equal((Rational)0, p.Evaluate(2));
        Assert.Equal(Polynomial.Of(-3, 2), p.Derivative());  // 2x - 3
        Assert.Equal(Polynomial.Of(0, -1, 1), p.Compose(X + Polynomial.Of(1)));  // (x+1)^2 - 3(x+1) + 2 = x^2 - x
        Assert.Equal("(1/2)x - 1", Polynomial.Of(-1, new Rational(1, 2)).ToString());
        Assert.True(Polynomial.Of(0, 0).IsZero);                // trailing zeros are trimmed
        Assert.Equal(-1, Polynomial.Of(0).Degree);
        Assert.Equal((Rational)0, p[7]);
        Assert.Equal(Polynomial.Of(1, 3, 3, 1), (X + Polynomial.Of(1)).Pow(3));
    }

    [Fact]
    public void RingLawsAndKaratsubaAgreeWithSchoolbook()
    {
        var r = new Random(7);
        for (int n = 0; n < 20; n++)
        {
            var a = Random(r, r.Next(0, 60)); var b = Random(r, r.Next(0, 60)); var c = Random(r, r.Next(0, 8));
            Assert.Equal(a * (b + c), a * b + a * c);
            Assert.Equal(a * b, b * a);
            Assert.Equal((a * b) * c, a * (b * c));
            Assert.True((a - a).IsZero);
            // Schoolbook product, coefficient by coefficient.
            var expected = new Rational[Math.Max(0, a.Coefficients.Length + b.Coefficients.Length - 1)];
            for (int i = 0; i < a.Coefficients.Length; i++)
            {
                for (int j = 0; j < b.Coefficients.Length; j++)
                {
                    expected[i + j] += a.Coefficients[i] * b.Coefficients[j];
                }
            }

            Assert.Equal(Polynomial.Of(expected), a * b);
            if (!b.IsZero)
            {
                var (q, rem) = a.DivRem(b);
                Assert.Equal(a, q * b + rem);
                Assert.True(rem.Degree < b.Degree);
            }
        }
    }

    [Fact]
    public void GcdResultantAndSquarefree()
    {
        var p = (X - Polynomial.Of(1)).Pow(2) * (X + Polynomial.Of(2)).Pow(3);
        var q = (X - Polynomial.Of(1)) * (X - Polynomial.Of(5));
        Assert.Equal(X - Polynomial.Of(1), PolyMath.Gcd(2 * p, q));    // monic
        Assert.True(PolyMath.Gcd(Polynomial.Of(), Polynomial.Of()).IsZero);  // gcd(0, 0) = 0
        var (g, s, t) = PolyMath.ExtendedGcd(p, q);
        Assert.Equal(g, s * p + t * q);
        Assert.Equal(p * q / g, PolyMath.Lcm(p, q));                   // p monic, q monic
        // Res(x^2 - 1, x - 2) = (1 - 2)(-1 - 2) = 3 (product of b over the roots ±1 of a).
        Assert.Equal((Rational)3, PolyMath.Resultant(X * X - Polynomial.Of(1), X - Polynomial.Of(2)));
        Assert.Equal((Rational)0, PolyMath.Resultant(p, q));           // common root 1
        var parts = PolyMath.SquarefreeDecomposition(3 * p);
        Assert.Equal([new FactorPower<Polynomial<Rational>>(X - Polynomial.Of(1), 2), new FactorPower<Polynomial<Rational>>(X + Polynomial.Of(2), 3)], parts);
        // x^2 = x * x + 0 mod (x^2 + 1) ⇒ x^4 = 1 mod x^2 + 1.
        Assert.Equal(Polynomial.Of(1), PolyMath.PowerMod(X, 4, X * X + Polynomial.Of(1)));
        // s (x^2 - 1) + t (x - 2) = x with deg s < 1: s = 2/3, t = -(2/3)x - 1/3 ... checked by the identity.
        var (ds, dt) = PolyMath.Diophantine(X * X - Polynomial.Of(1), X - Polynomial.Of(2), X)!.Value;
        Assert.Equal(X, ds * (X * X - Polynomial.Of(1)) + dt * (X - Polynomial.Of(2)));
        Assert.True(ds.Degree < 1);
        Assert.Null(PolyMath.Diophantine(q, q, X));                     // gcd x^2 - 6x + 5 does not divide x
    }

    [Fact]
    public void OtherDomains()
    {
        // GF(7): (x + 1)^7 = x^7 + 1 (the binomial coefficients 7 choose k vanish for 0 < k < 7).
        var y = Polynomial.Of<GF<P7>>(1, 1);
        Assert.Equal(Polynomial.Of<GF<P7>>(1, 0, 0, 0, 0, 0, 0, 1), y.Pow(7));
        Assert.True(Polynomial.Of<GF<P7>>(0, 0, 0, 0, 0, 0, 0, 1).Derivative().IsZero);  // 7x^6 = 0
        // Integers: division by a monic divisor works, by 2x does not (2 is no unit in Z).
        var z = WitnessRing<BigInteger, RingOf<BigInteger>>.Instance;
        var a = Polynomial.Over<BigInteger>(z, -1, 0, 1);
        Assert.Equal(Polynomial.Over<BigInteger>(z, 1, 1), a / Polynomial.Over<BigInteger>(z, -1, 1));
        Assert.Throws<ArgumentException>(() => a / Polynomial.Over<BigInteger>(z, 0, 2));
        Assert.Throws<InvalidOperationException>(() => PolyMath.Gcd(a, a));
        Assert.Throws<DivideByZeroException>(() => a / Polynomial.Over<BigInteger>(z));
        // Different domains do not mix, and are not equal.
        Assert.Throws<ArgumentException>(() => Polynomial.Approx(1.0, 1.0).Compose(Polynomial.Over(WitnessField<double, FieldOf<double>>.Instance, 1.0)));
        Assert.Equal("-x + 1", Polynomial.Approx(1.0, -1.0).ToString());
        Assert.Equal(Polynomial.Of(2, 3), Polynomial.Of(1, 2, 3).Map(c => c + 1, Polynomial.Of(1).Domain) - Polynomial.Of(0, 0, 4));
    }

    [Fact]
    public void SuppressPausesRecordingAndRestoresIt()
    {
        var p = (X - Polynomial.Of(1)) * (X + Polynomial.Of(2));
        var q = (X - Polynomial.Of(1)) * (X - Polynomial.Of(3));
        var recorded = Steps.Capture(() => PolyMath.Gcd(p, q));
        Assert.NotEmpty(recorded.Steps);                                  // Euclid reports its remainders
        var quiet = Steps.Capture(() =>
        {
            using (Steps.Suppress())
            {
                PolyMath.Gcd(p, q);
            }

            Steps.Add("after the scope");
            return 0;
        });
        Assert.Equal(["after the scope"], quiet.Steps.Select(s => s.Description));
        Assert.False(Steps.IsRecording);
        using (Steps.Suppress())
        {
            Assert.False(Steps.IsRecording);         // no-op without a capture
        }
    }

    [Fact]
    public void Euclid_OverRationalsAndPrimeField()
    {
        Check(WitnessField<Rational, FieldOf<Rational>>.Instance, default(FieldOf<Rational>), n => n);
        Check(WitnessField<GF<P7>, ElementField<GF<P7>>>.Instance, default(ElementField<GF<P7>>), n => (GF<P7>)n);

        // a = 2(x-1)(x-2), b = 3(x-2)(x-3): gcd x-2, lcm (x-1)(x-2)(x-3)
        static void Check<T, TField>(WitnessField<T, TField> domain, TField _, Func<int, T> c) where TField : IFieldOps<T>
        {
            var x = Polynomial.XOver(domain);
            Polynomial<T> L(int root) => x - c(root);
            var (a, b) = (c(2) * (L(1) * L(2)), c(3) * (L(2) * L(3)));
            Assert.Equal(L(2), Euclid.Gcd(a, b));
            Assert.Equal(L(2), Euclid.Gcd<Polynomial<T>, PolynomialEuclid<T, TField>>(a, b));
            Assert.Equal(L(1) * L(2) * L(3), Euclid.Lcm(a, b));
            Assert.Equal(L(1) * L(2) * L(3), Euclid.Lcm<Polynomial<T>, PolynomialEuclid<T, TField>>(a, b));
            foreach (var (g, s, t) in new[] { Euclid.ExtendedGcd(a, b), Euclid.ExtendedGcd<Polynomial<T>, PolynomialEuclid<T, TField>>(a, b) })
            {
                Assert.Equal(L(2), g);
                Assert.Equal(g, s * a + t * b);
            }
            Assert.Equal(L(1), Euclid.Gcd(x.Zero, c(2) * L(1)));
            Assert.True(Euclid.Gcd(x.Zero, x.Zero).IsZero);
            Assert.True(Euclid.Lcm(x.Zero, a).IsZero);
        }
    }
}
