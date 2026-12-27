using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Calculus.Tests;

public class ComplexArgumentGammaTests
{
    private static readonly CQ I = CQ.I;

    private static readonly CQ Half = (CQ)new Rational(1, 2);

    private static CQ Pi => (CQ)RationalMath.Pi(80);

    private static CQ Sin(CQ w) => (Close.Exp(I * w) - Close.Exp(-I * w)) / (2 * I);

    // reflection formula Gamma(z) Gamma(1 - z) = pi/sin(pi z)
    [Theory]
    [InlineData(3, 7)]
    [InlineData(-33, 20)]
    [InlineData(48, -35)]
    public void Reflection(int re, int im)
    {
        var z = Close.Z(re, 10, im, 10);
        var product = RationalSpecialFunctions.Gamma(z, 45) * RationalSpecialFunctions.Gamma(1 - z, 45);
        Close.Equal(Pi / Sin(Pi * z), product, 30);
    }

    // ln Gamma(z+1) - ln Gamma(z) = Ln z for the analytic logarithm, also where the values leave the principal strip;
    // and exp(ln Gamma(z)) = Gamma(z).
    [Theory]
    [InlineData(-305, 1)]
    [InlineData(-305, -1)]
    [InlineData(20, 900)]
    public void LogGammaRecurrence(int re, int im)
    {
        var z = Close.Z(re, 10, im, 10);
        var difference = RationalSpecialFunctions.LnGamma(z + 1, 40) - RationalSpecialFunctions.LnGamma(z, 40);
        Close.Equal(z, Close.Exp(difference), 36);
        Assert.True(Rational.Abs(difference.Im) < new Rational(31416, 10000));
    }

    // on the cut the value from above: ln Gamma(-1/2) = ln(2 sqrt(pi)) - i pi, because Gamma(-1/2) = -2 sqrt(pi)
    // and one factor of the recurrence, -1/2, has argument +pi.
    [Fact]
    public void LogGammaOnTheCut()
    {
        var expected = new CQ(RationalMath.Ln(4 * RationalMath.Pi(60), 50) / 2, -RationalMath.Pi(50));
        Close.Equal(expected, RationalSpecialFunctions.LnGamma(-Half, 35), 34);
        Assert.Throws<ArgumentException>(() => RationalSpecialFunctions.Gamma((CQ)(-3), 20));
    }

    // psi(1 - z) - psi(z) = pi cot(pi z); psi^(1)(z) + psi^(1)(1 - z) = pi^2/sin^2(pi z)
    [Theory]
    [InlineData(3, 7)]
    [InlineData(-24, -11)]
    public void PolygammaReflection(int re, int im)
    {
        var z = Close.Z(re, 10, im, 10);
        var sine = Sin(Pi * z);
        var cosine = Sin(Pi * (Half - z));
        Close.Equal(Pi * cosine / sine, RationalSpecialFunctions.Digamma(1 - z, 40) - RationalSpecialFunctions.Digamma(z, 40), 30);
        var sum = RationalSpecialFunctions.Polygamma(1, z, 40) + RationalSpecialFunctions.Polygamma(1, 1 - z, 40);
        Close.Equal(Pi * Pi / (sine * sine), sum, 30);
    }

    // psi^(m)(z+1) - psi^(m)(z) = (-1)^m m!/z^(m+1) for m = 2 and 5
    [Fact]
    public void PolygammaRecurrence()
    {
        var z = Close.Z(-7, 3, 1, 5);
        var cube = z * z * z;
        Close.Equal(2 / cube, RationalSpecialFunctions.Polygamma(2, z + 1, 30) - RationalSpecialFunctions.Polygamma(2, z, 30), 29);
        Close.Equal(-120 / (cube * cube), RationalSpecialFunctions.Polygamma(5, z + 1, 30) - RationalSpecialFunctions.Polygamma(5, z, 30), 29);
    }

    // erf z = 2z/sqrt(pi) M(1/2, 3/2, -z^2), with M evaluated by its own series
    [Theory]
    [InlineData(10, 10)]
    [InlineData(-35, 42)]
    [InlineData(60, 1)]
    public void ErrorFunctionAsKummer(int re, int im)
    {
        var z = Close.Z(re, 10, im, 10);
        var kummer = RationalSpecialFunctions.ConfluentHypergeometric1F1(Half, Half + 1, -z * z, 50);
        var two = (CQ)(2 / RationalMath.Sqrt(RationalMath.Pi(80), 70));
        Close.Equal(two * z * kummer, RationalSpecialFunctions.Erf(z, 40), 38);
        Close.Equal(1 - RationalSpecialFunctions.Erf(z, 40), RationalSpecialFunctions.Erfc(z, 40), 38);
    }

    // E1(x) = e^{-x} U(1, 1, x); E1(-x + i0) = -Ei(x) - i pi for x > 0, with the real Ei of another algorithm
    [Fact]
    public void ExponentialIntegrals()
    {
        var z = Close.Z(5, 2, 17, 3);
        Close.Equal(Close.Exp(-z) * RationalSpecialFunctions.TricomiU(1, 1, z, 50), RationalSpecialFunctions.E1(z, 40), 38);

        var ei = (CQ)RationalSpecialFunctions.Ei((Rational)3, 50);
        Close.Equal(-ei - I * Pi, RationalSpecialFunctions.E1((CQ)(-3), 40), 38);
        Close.Equal(ei, RationalSpecialFunctions.Ei((CQ)3, 40), 38);
        Close.Equal(RationalSpecialFunctions.E1(z, 40).Conjugate(), RationalSpecialFunctions.E1(z.Conjugate(), 40), 38);
        Assert.Throws<ArgumentException>(() => RationalSpecialFunctions.E1(CQ.Zero, 20));
    }

    // Gamma(3, z) = (z^2 + 2z + 2) e^{-z}, gamma(1, z) = 1 - e^{-z}; in general gamma + Gamma = Gamma(s)
    [Fact]
    public void IncompleteGamma()
    {
        var z = Close.Z(-31, 10, 22, 10);
        Close.Equal((z * z + 2 * z + 2) * Close.Exp(-z), RationalSpecialFunctions.UpperIncompleteGamma(3, z, 35), 33);
        Close.Equal(1 - Close.Exp(-z), RationalSpecialFunctions.LowerIncompleteGamma(1, z, 35), 33);
        foreach (var s in new[] { Close.Z(7, 3, -2, 1), Half, -Half, Close.Z(-5, 2, 1, 9) })
        {
            var sum = RationalSpecialFunctions.UpperIncompleteGamma(s, z, 35) + RationalSpecialFunctions.LowerIncompleteGamma(s, z, 35);
            Close.Equal(RationalSpecialFunctions.Gamma(s, 35), sum, 33);
        }

        // Gamma(0, z) = E1(z)
        Close.Equal(RationalSpecialFunctions.E1(z, 35), RationalSpecialFunctions.UpperIncompleteGamma(CQ.Zero, z, 35), 33);
    }

    // Li_2(1/2) = pi^2/12 - ln^2 2/2, Li_2(-1) = -pi^2/12, Li_1(z) = -Ln(1 - z), Li_{-2}(z) = z(1+z)/(1-z)^3
    [Fact]
    public void PolylogarithmClosedForms()
    {
        var ln2 = (CQ)RationalMath.Ln(2, 70);
        Close.Equal(Pi * Pi / 12 - ln2 * ln2 / 2, RationalSpecialFunctions.Polylogarithm(2, Half, 40), 39);
        Close.Equal(-Pi * Pi / 12, RationalSpecialFunctions.Polylogarithm(2, -1, 40), 39);
        foreach (var z in new[] { Close.Z(1, 5, 1, 7), Close.Z(3, 2, 1, 1), Close.Z(-9, 1, 4, 1), (CQ)3 })
        {
            Close.Equal(1 - z, Close.Exp(-RationalSpecialFunctions.Polylogarithm(1, z, 40)), 36);
        }

        var w = Close.Z(2, 1, 3, 1);
        var d = 1 - w;
        Close.Equal(w * (1 + w) / (d * d * d), RationalSpecialFunctions.Polylogarithm(-2, w, 40), 39);
    }

    // square relation Li_n(z) + Li_n(-z) = 2^{1-n} Li_n(z^2): connects the series, the expansion near |z| = 1 and the
    // inversion formula
    [Theory]
    [InlineData(2, 6, 3)]
    [InlineData(3, 12, 5)]
    [InlineData(5, -4, 17)]
    [InlineData(4, 30, 0)]
    public void PolylogarithmSquareRelation(int n, int re, int im)
    {
        var z = Close.Z(re, 10, im, 10);
        // on the cut z^2 > 1 both sides are limits from below (z > 0: z^2 - i0)
        var left = RationalSpecialFunctions.Polylogarithm(n, z, 40) + RationalSpecialFunctions.Polylogarithm(n, -z, 40);
        var right = RationalSpecialFunctions.Polylogarithm(n, z * z, 40) / (1 << (n - 1));
        if (z.Im.IsZero)
        {
            // Li_n(-z) is real there, Li_n(z) and Li_n(z^2) carry the imaginary parts of the lower side
            Assert.True(right.Im.IsNegative);
        }

        Close.Equal(right, left, 36);
    }

    [Fact]
    public void MoreDigitsAgree()
    {
        var z = Close.Z(-13, 3, 22, 7);
        Close.Equal(RationalSpecialFunctions.Gamma(z, 60), RationalSpecialFunctions.Gamma(z, 30), 30);
        Close.Equal(RationalSpecialFunctions.Erf(z, 60), RationalSpecialFunctions.Erf(z, 30), 30);
        Close.Equal(RationalSpecialFunctions.Ei(z, 60), RationalSpecialFunctions.Ei(z, 30), 30);
        Close.Equal(RationalSpecialFunctions.Polylogarithm(3, z, 60), RationalSpecialFunctions.Polylogarithm(3, z, 30), 30);
    }
}
