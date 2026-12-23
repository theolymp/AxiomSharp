using System.Numerics;
using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using R = AxiomSharp.AdvancedFunctions.RationalSpecialFunctions;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Arbitrary-precision ${}_1F_1$ and ${}_2F_1$. References are elementary closed forms evaluated with
/// <see cref="RationalMath"/>: ${}_2F_1(1,1;2;x) = -\ln(1-x)/x$, ${}_2F_1(a,b;b;x) = (1-x)^{-a}$,
/// ${}_2F_1(\frac12,\frac12;\frac32;x^2) = \arcsin(x)/x$, ${}_2F_1(\frac12,1;\frac32;-x^2) = \arctan(x)/x$,
/// ${}_1F_1(1;2;x) = (e^x-1)/x$, ${}_1F_1(a;a;x) = e^x$, ${}_1F_1(\frac12;\frac32;-x^2) = \frac{\sqrt\pi}{2x}\operatorname{erf}x$.
/// </summary>
public class RationalHypergeometricTests
{
    private static Rational Eps(int digits) => new(BigInteger.One, BigInteger.Pow(10, digits));
    private static Rational Q(int n, int d = 1) => new(n, d);

    [Theory]
    [InlineData(1, 3)]       // series
    [InlineData(-3, 1)]      // Pfaff, x/(x-1) = 3/4: continuation
    [InlineData(9, 10)]      // continuation, logarithmic case c - a - b = 0
    [InlineData(999, 1000)]
    [InlineData(-1000, 1)]
    [InlineData(-2, 5)]
    public void LogarithmCase(int n, int d)
    {
        var x = Q(n, d);
        var f = R.GaussHypergeometric2F1(1, 1, 2, x, 40);
        var expected = -RationalMath.Ln(1 - x, 50) / x;
        Assert.True(Rational.Abs(f - expected) < Eps(38), $"x = {x}: {f.ToDouble()} vs {expected.ToDouble()}");
    }

    [Fact]
    public void ClosedFormsAcrossTheRegions()
    {
        // (1-x)^{-a} with c - a - b = -1/3 (continuation towards the singular point) and via Pfaff
        var a = Q(1, 3);
        var b = Q(2, 5);
        foreach (var x in new[] { Q(4, 5), Q(-5), Q(1, 2), Q(-7, 10) })
        {
            Assert.True(Rational.Abs(R.GaussHypergeometric2F1(a, b, b, x, 35) - RationalMath.Pow(1 - x, -a, 45)) < Eps(33));
        }
        // arcsin(x)/x at x = 9/10 (x² = 81/100), arctan(3)/3 (Pfaff to 9/10)
        var s = Q(9, 10);
        Assert.True(Rational.Abs(R.GaussHypergeometric2F1(Q(1, 2), Q(1, 2), Q(3, 2), s * s, 35) - RationalMath.Asin(s, 45) / s) < Eps(33));
        Assert.True(Rational.Abs(R.GaussHypergeometric2F1(Q(1, 2), 1, Q(3, 2), -9, 35) - RationalMath.Atan(3, 45) / 3) < Eps(33));
    }

    [Fact]
    public void HighPrecision()
    {
        var x = Q(99, 100);
        var f = R.GaussHypergeometric2F1(1, 1, 2, x, 60);
        Assert.True(Rational.Abs(f - (-RationalMath.Ln(Q(1, 100), 70) / x)) < Eps(58));
    }

    [Fact]
    public void SpecialValuesAndPolynomials()
    {
        // Gauss: 2F1(1/2, 1/2; 2; 1) = Γ(2)Γ(1) / Γ(3/2)² = 4/π
        Assert.True(Rational.Abs(R.GaussHypergeometric2F1(Q(1, 2), Q(1, 2), 2, 1, 30) - 4 / RationalMath.Pi(40)) < Eps(29));
        // polynomial, exact for every x: 2F1(-2, 3; 5; 7) = 1 - 42/5 + 49·24/60 = 61/5
        Assert.Equal(Q(61, 5), R.GaussHypergeometric2F1(-2, 3, 5, 7));
        // 1F1(-2; 1; x) = L_2(x) = 1 - 2x + x²/2
        Assert.Equal(1 - 3 + Q(9, 8), R.ConfluentHypergeometric1F1(-2, 1, Q(3, 2)));
        Assert.Equal(Rational.One, R.GaussHypergeometric2F1(Q(1, 3), Q(1, 7), Q(2, 9), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => R.GaussHypergeometric2F1(1, 1, 2, 2));
        Assert.Throws<ArgumentException>(() => R.GaussHypergeometric2F1(1, 1, -1, Q(1, 2)));
        Assert.Throws<ArgumentException>(() => R.GaussHypergeometric2F1(1, 1, 2, 1));       // c - a - b = 0 diverges
    }

    [Theory]
    [InlineData(5, 1)]
    [InlineData(-30, 1)]     // Kummer's transformation
    [InlineData(1, 7)]
    [InlineData(80, 1)]
    public void ConfluentExponentialCase(int n, int d)
    {
        var x = Q(n, d);
        var f = R.ConfluentHypergeometric1F1(1, 2, x, 40);
        var expected = (RationalMath.Exp(x, 50) - 1) / x;
        Assert.True(Rational.Abs(f - expected) < Eps(38));
    }

    [Fact]
    public void ConfluentClosedForms()
    {
        // 1F1(a; a; x) = e^x
        Assert.True(Rational.Abs(R.ConfluentHypergeometric1F1(Q(7, 3), Q(7, 3), -12, 35) - RationalMath.Exp(-12, 45)) < Eps(34));
        // 1F1(1/2; 3/2; -x²) = √π erf(x) / (2x), x = 3
        var erf = R.Erf(3, 45);
        var expected = RationalMath.Sqrt(RationalMath.Pi(50), 45) * erf / 6;
        Assert.True(Rational.Abs(R.ConfluentHypergeometric1F1(Q(1, 2), Q(3, 2), -9, 35) - expected) < Eps(33));
    }
}
