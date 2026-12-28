using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Quantum;

namespace AxiomSharp.Quantum.Tests;

public class AngularMomentumTests
{
    private static Rational H(int twice) => new(twice, 2);

    [Fact]
    public void ClebschGordanValuesAndOrthogonality()
    {
        Assert.Equal(new SignedRoot(1, new Rational(1, 2)), AngularMomentum.ClebschGordan(H(1), H(1), H(1), H(-1), 1, 0));
        Assert.Equal(new SignedRoot(-1, new Rational(1, 2)), AngularMomentum.ClebschGordan(H(1), H(-1), H(1), H(1), 0, 0));
        Assert.Equal(new SignedRoot(1, new Rational(2, 3)), AngularMomentum.ClebschGordan(1, 0, H(1), H(1), H(3), H(1)));
        Assert.True(AngularMomentum.ClebschGordan(1, 0, 1, 0, 3, 0).IsZero);
        Assert.Throws<ArgumentException>(() => AngularMomentum.ClebschGordan(1, H(1), 1, 0, 1, 0));
        for (var a = 0; a <= 4; a++)
        {
            for (var b = 0; b <= 3; b++)
            {
                var states = AngularMomentum.Couple(H(a), H(b));
                Assert.Equal((a + 1) * (b + 1), states.Count);
                foreach (var s in states)
                {
                    foreach (var t in states.Where(t => t.M == s.M))
                    {
                        var overlap = CyclotomicNumber.Zero;
                        foreach (var term in s.Terms)
                        {
                            foreach (var other in t.Terms.Where(o => o.M1 == term.M1))
                            {
                                overlap += term.Coefficient.ToCyclotomic() * other.Coefficient.ToCyclotomic();
                            }
                        }

                        Assert.Equal(s.J == t.J ? CyclotomicNumber.One : CyclotomicNumber.Zero, overlap);
                    }
                }
            }
        }
    }

    [Fact]
    public void WignerSymbols()
    {
        // (1 1 0; 0 0 0) = -1/sqrt 3, {1 1 1; 1 1 1} = 1/6, {1/2 1/2 0; 1/2 1/2 0} = -1/2.
        Assert.Equal(new SignedRoot(-1, new Rational(1, 3)), AngularMomentum.Wigner3J(1, 1, 0, 0, 0, 0));
        Assert.Equal(new SignedRoot(1, new Rational(1, 36)), AngularMomentum.Wigner6J(1, 1, 1, 1, 1, 1));
        Assert.Equal(new SignedRoot(-1, new Rational(1, 4)), AngularMomentum.Wigner6J(H(1), H(1), 0, H(1), H(1), 0));
        Assert.True(AngularMomentum.Wigner6J(1, 1, 3, 1, 1, 1).IsZero);

        // sum over x of (2x+1)(2f+1) {a b x; d e f}{a b x; d e g} = delta_fg.
        int a = 3, b = 2, d = 3, e = 2;
        foreach (var f in new[] { 1, 3, 5 })
        {
            foreach (var g in new[] { 1, 3, 5 })
            {
                var sum = CyclotomicNumber.Zero;
                for (var x = 1; x <= 5; x += 2)
                {
                    var p = AngularMomentum.Wigner6J(H(a), H(b), H(x), H(d), H(e), H(f));
                    var q = AngularMomentum.Wigner6J(H(a), H(b), H(x), H(d), H(e), H(g));
                    sum += new Rational((x + 1) * (f + 1)) * (p.ToCyclotomic() * q.ToCyclotomic());
                }

                Assert.Equal(f == g ? CyclotomicNumber.One : CyclotomicNumber.Zero, sum);
            }
        }
    }

    [Fact]
    public void SpinMatricesSatisfyTheAlgebra()
    {
        for (var twice = 0; twice <= 5; twice++)
        {
            var (x, y, z, _, _) = AngularMomentum.SpinMatrices(H(twice));
            var n = twice + 1;
            CyclotomicNumber Product(CyclotomicNumber[,] p, CyclotomicNumber[,] q, int i, int j)
                => Enumerable.Range(0, n).Aggregate(CyclotomicNumber.Zero, (s, k) => s + p[i, k] * q[k, j]);
            for (var i = 0; i < n; i++)
            {
                for (var j = 0; j < n; j++)
                {
                    Assert.Equal(CyclotomicNumber.I * z[i, j], Product(x, y, i, j) - Product(y, x, i, j));
                    var casimir = Product(x, x, i, j) + Product(y, y, i, j) + Product(z, z, i, j);
                    Assert.Equal(i == j ? CyclotomicNumber.Of(new Rational(twice * (twice + 2), 4)) : CyclotomicNumber.Zero, casimir);
                }
            }
        }
    }
}
