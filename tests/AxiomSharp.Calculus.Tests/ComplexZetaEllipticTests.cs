using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;
using Complex = System.Numerics.Complex;
using RSF = AxiomSharp.AdvancedFunctions.RationalSpecialFunctions;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Zeta, beta, erfi and the elliptic integrals of complex arguments.</summary>
public class ComplexZetaEllipticTests
{
    private static CQ C(long re, long reDen, long im = 0, long imDen = 1) => new(new Rational(re, reDen), new Rational(im, imDen));

    private static void Close(CQ expected, CQ actual, int digits = 35)
    {
        var bound = 1 / Rational.Pow(10, digits);
        Assert.True(Rational.Abs(expected.Re - actual.Re) < bound && Rational.Abs(expected.Im - actual.Im) < bound,
            $"expected {expected.Re.ToDouble()} + {expected.Im.ToDouble()}i, got {actual.Re.ToDouble()} + {actual.Im.ToDouble()}i, off {Rational.Abs(expected.Re - actual.Re).ToDouble()} {Rational.Abs(expected.Im - actual.Im).ToDouble()}");
    }

    private static Complex D(CQ z) => new(z.Re.ToDouble(), z.Im.ToDouble());

    private static void Near(Complex expected, CQ actual, double tolerance = 1e-10) =>
        Assert.True(Complex.Abs(expected - D(actual)) < tolerance, $"expected {expected}, got {D(actual)}");

    // Simpson's rule for the integral over [0, 1]: an evaluation independent of Carlson's forms and of the Taylor steps
    private static Complex Simpson(Func<double, Complex> f, int n = 4000)
    {
        var sum = f(0) + f(1);
        for (int i = 1; i < n; i++)
        {
            sum += (i % 2 == 1 ? 4 : 2) * f((double)i / n);
        }

        return sum / (3 * n);
    }

    // real arguments use other algorithms (Borwein's series), so they are an independent reference on both half planes
    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    [InlineData(1, 3)]
    [InlineData(-1, 2)]
    [InlineData(-15, 4)]
    [InlineData(1001, 1000)]
    [InlineData(1, 1000000)]
    public void ZetaOfRealArgumentsAgreesWithTheRealFunction(int num, int den)
    {
        var s = new Rational(num, den);
        Close(RSF.Zeta(s, 45), RSF.Zeta((CQ)s, 40));
    }

    [Fact]
    public void ZetaVanishesAtTheFirstZeroAndAtTrivialZeros()
    {
        // ordinate of the first zero on the critical line, to 30 places; |zeta'| is below 1 there
        var t = Rational.Parse("14134725141734693790457251983562") / Rational.Pow(10, 30);
        Close(CQ.Zero, RSF.Zeta(new CQ(new Rational(1, 2), t), 40), 28);
        Close(CQ.Zero, RSF.Zeta((CQ)(-4), 40));
    }

    // left of 1/2 Zeta uses the functional equation; the Euler-Maclaurin sum of the Hurwitz function continues directly
    [Theory]
    [InlineData(-7, 2, 2, 1)]
    [InlineData(1, 4, -9, 1)]
    [InlineData(0, 1, 1, 1)]
    public void ZetaFunctionalEquationAgreesWithEulerMaclaurin(int re, int reDen, int im, int imDen) =>
        Close(RSF.HurwitzZeta(C(re, reDen, im, imDen), 1, 45), RSF.Zeta(C(re, reDen, im, imDen), 40));

    [Fact]
    public void ZetaPoleAndLimits()
    {
        Assert.Throws<ArgumentException>(() => RSF.Zeta(CQ.One, 10));
        Assert.Throws<NotSupportedException>(() => RSF.Zeta((CQ)2000, 10));
    }

    [Fact]
    public void BetaMatchesClosedForms()
    {
        var i = C(0, 1, 1);
        // reflection formula: B(i, 1-i) = pi / sin(pi i) = -i pi / sinh(pi)
        var pi = RationalMath.Pi(50);
        Close(new CQ(0, -pi / RationalMath.Sinh(pi, 45)), RSF.Beta(i, 1 - i, 40));
        // B(a, 1) = 1/a
        Close(C(0, 1, -1), RSF.Beta(i, CQ.One, 40));
        Close(new CQ(pi, 0), RSF.Beta(C(1, 2), C(1, 2), 40));
        Close(CQ.Zero, RSF.Beta(C(-1, 2), C(1, 2), 40));
        // B(a+1, b) = a/(a+b) B(a, b)
        CQ a = C(2, 3, 5, 2), b = C(-7, 4, -1);
        Close(a / (a + b) * RSF.Beta(a, b, 50), RSF.Beta(a + 1, b, 40));
        Assert.Throws<ArgumentException>(() => RSF.Beta((CQ)(-2), C(1, 2), 10));
    }

    [Fact]
    public void ErfiMatchesRealAndImaginaryAxes()
    {
        var x = new Rational(7, 3);
        Close(RSF.Erfi(x, 45), RSF.Erfi((CQ)x, 40));
        Close(new CQ(0, RSF.Erf(x, 45)), RSF.Erfi(new CQ(0, x), 40));
    }

    [Fact]
    public void CompleteIntegralsMatchTheRealFunctionsInsideTheUnitDisc()
    {
        var k = new Rational(9, 10);
        Close(RSF.EllipticK(k, 45), RSF.EllipticK((CQ)k, 40));
        Close(RSF.EllipticE(k, 45), RSF.EllipticE((CQ)k, 40));
        Close(CQ.One, RSF.EllipticE((CQ)(-1), 40));
        Assert.Throws<ArgumentException>(() => RSF.EllipticK(CQ.One, 10));
    }

    // k = 2: int dθ/sqrt(1 - 4 sin²θ) with the root +i sqrt(...) beyond θ = π/6 splits into (K(1/2) - i K(√3/2))/2
    [Fact]
    public void CompleteIntegralOnTheCut()
    {
        var k = RSF.EllipticK((CQ)2, 40);
        Close(RSF.EllipticK(new Rational(1, 2), 45) / 2, k.Re);
        Close(-RSF.EllipticK(RationalMath.Sqrt(new Rational(3, 4), 60), 45) / 2, k.Im);
        Close(k, RSF.EllipticK((CQ)(-2), 40));
        // the value on the cut is the limit from Im k < 0 for k > 1
        Near(D(k), RSF.EllipticK(new CQ(2, -1 / Rational.Pow(10, 15)), 30));
    }

    // E K' + E' K - K K' = π/2 with k = 2t/(1+t²), k' = (1-t²)/(1+t²), both rational for rational complex t
    [Theory]
    [InlineData(1, 3, 1, 3)]
    [InlineData(1, 5, -2, 3)]
    public void LegendreRelationForComplexModuli(int re, int reDen, int im, int imDen)
    {
        var t = C(re, reDen, im, imDen);
        CQ k = 2 * t / (1 + t * t), c = (1 - t * t) / (1 + t * t);
        CQ kk = RSF.EllipticK(k, 50), kc = RSF.EllipticK(c, 50), e = RSF.EllipticE(k, 50), ec = RSF.EllipticE(c, 50);
        Close((CQ)(RationalMath.Pi(50) / 2), e * kc + ec * kk - kk * kc);
    }

    [Theory]
    [InlineData(1, 1, 1, 2, 1, 2, 1, 3, 1, 4, 3, 2)]
    [InlineData(-4, 3, 1, 1, 3, 2, 1, 1, -5, 2, 1, 1)]
    [InlineData(3, 2, -1, 3, 0, 1, 2, 1, 2, 3, -1, 1)]
    public void IncompleteIntegralsMatchQuadrature(
        int pr, int prd, int pi, int pid, int kr, int krd, int ki, int kid, int nr, int nrd, int ni, int nid)
    {
        CQ phi = C(pr, prd, pi, pid), k = C(kr, krd, ki, kid), n = C(nr, nrd, ni, nid);
        Complex s = Complex.Sin(D(phi)), m = D(k) * D(k), nu = D(n);
        Complex Root(double u, Complex c) => Complex.Sqrt(1 - c * s * s * u * u);
        Near(Simpson(u => s / (Root(u, 1) * Root(u, m))), RSF.EllipticF(phi, k, 30));
        Near(Simpson(u => s * Root(u, m) / Root(u, 1)), RSF.EllipticE(phi, k, 30));
        Near(Simpson(u => s / ((1 - nu * s * s * u * u) * Root(u, 1) * Root(u, m))), RSF.EllipticPi(n, phi, k, 30));
    }

    // Π(0; φ, k) = F(φ, k): Taylor steps along the path against Carlson's duplication, also across cuts and beyond a half period
    [Theory]
    [InlineData(1, 1, 0, 3, 1, 0)]
    [InlineData(3, 2, 0, -2, 1, 0)]
    [InlineData(1, 1, 1, 1, 2, 1)]
    [InlineData(4, 1, 0, 2, 1, 0)]
    [InlineData(-9, 2, 1, 1, 3, 0)]
    [InlineData(2, 1, -2, 5, 7, 3)]
    public void ThirdKindWithoutCharacteristicIsTheFirstKind(int pr, int prd, int pi, int kr, int krd, int ki)
    {
        CQ phi = C(pr, prd, pi), k = C(kr, krd, ki);
        Close(RSF.EllipticF(phi, k, 45), RSF.EllipticPi(CQ.Zero, phi, k, 40));
    }

    [Fact]
    public void ThirdKindMatchesTheRealFunction()
    {
        Rational n = new(1, 3), k = new(4, 5);
        foreach (var phi in new Rational[] { 1, new(-3, 2), 5 })
        {
            Close(RSF.EllipticPi(n, phi, k, 45), RSF.EllipticPi((CQ)n, (CQ)phi, (CQ)k, 40));
            Close(RSF.EllipticF(phi, k, 45), RSF.EllipticF((CQ)phi, (CQ)k, 40));
            Close(RSF.EllipticE(phi, k, 45), RSF.EllipticE((CQ)phi, (CQ)k, 40));
        }

        // next to a right angle the singularity of the integrand is 1e-24 from the end of the path
        var near = RationalMath.Pi(60) / 2 - 1 / Rational.Pow(10, 12);
        Close(RSF.EllipticPi(n, near, k, 45), RSF.EllipticPi((CQ)n, (CQ)near, (CQ)k, 40));
    }

    [Fact]
    public void ThirdKindRejectsThePoleOnThePath()
    {
        Assert.Throws<ArgumentException>(() => RSF.EllipticPi((CQ)2, CQ.One, C(1, 2), 10));
        Assert.Throws<ArgumentException>(() => RSF.EllipticPi((CQ)1, (CQ)4, C(1, 2), 10));
    }
}
