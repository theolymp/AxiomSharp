using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class ExactStopbandSectionTests
{
    private static readonly Rational Tolerance = new(1, BigInteger.Pow(10, 18));

    // |H|^2 at the pre-warped frequency t, from z^-1 = (1 - jt)/(1 + jt) in exact Gaussian arithmetic
    private static Rational Power(DigitalFilter filter, Rational t)
    {
        var w = CyclotomicNumber.Gaussian(1, -t) / CyclotomicNumber.Gaussian(1, t);
        CyclotomicNumber At(Polynomial<Rational> p) =>
            Enumerable.Range(0, p.Degree + 1).Reverse().Aggregate(CyclotomicNumber.Zero, (sum, i) => sum * w + CyclotomicNumber.Of(p[i]));
        var h = At(filter.Numerator) / At(filter.Denominator);
        return (h * h.Conjugate()).ToRational();
    }

    // the power ratio of d decibels of attenuation, 10^(-d/10)
    private static Rational Level(int db) => RationalMath.Exp(-db * RationalMath.Ln(10, 60) / 10, 40);

    private static void Near(Rational expected, Rational actual) =>
        Assert.True(Rational.Abs(expected - actual) < Tolerance, $"{expected.ToDouble()} != {actual.ToDouble()}");

    private static void Near(Polynomial<Rational> expected, Polynomial<Rational> actual)
    {
        Assert.Equal(expected.Degree, actual.Degree);
        for (int i = 0; i <= expected.Degree; i++)
        {
            Near(expected[i], actual[i]);
        }
    }

    // independent path: the numeric design takes complex poles from the type I poles by division
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void ChebyshevIISectionsAgreeWithTheNumericDesign(int order, bool highPass)
    {
        Rational t = new(2, 3);
        var exact = ChebyshevII.Sections(order, 30, t, highPass).ToFilter(25);
        var numeric = highPass ? ChebyshevII.HighPass(order, (Rational)30, t, 25) : ChebyshevII.LowPass(order, (Rational)30, t, 25);
        Near(numeric.Numerator, exact.Numerator);
        Near(numeric.Denominator, exact.Denominator);
        Near(Level(30), Power(exact, t));
    }

    // the band transform maps the unit edge of the prototype to both edges, so |H|^2 = 10^(-As/10) there; DC of a band-stop has gain 1
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void ChebyshevIIBandSectionsHaveTheAttenuationAtTheEdges(int order, bool stop)
    {
        Rational lower = new(1, 3), upper = new(5, 4);
        var filter = ChebyshevII.BandSections(order, 30, lower, upper, stop).ToFilter(30);
        Assert.Equal(2 * order, filter.Denominator.Degree);
        Near(Level(30), Power(filter, lower));
        Near(Level(30), Power(filter, upper));
        if (stop)
        {
            Near(1, Power(filter, 0));
        }
    }

    // the selectivity k: kappa_0 = d = eps/sqrt(A^2 - 1) and, for every doubling of the order, the Landen step kappa -> 2 sqrt(kappa)/(1 + kappa)
    private static Rational Selectivity(int order, int ripple, int attenuation)
    {
        var k = RationalMath.Sqrt((1 / Level(ripple) - 1) / (1 / Level(attenuation) - 1), 50);
        for (int n = 1; n < order; n *= 2)
        {
            k = RationalMath.Round(2 * RationalMath.Sqrt(k, 50) / (1 + k), 50);
        }

        return k;
    }

    // equiripple: the passband power stays in [level, 1], the stopband power below the attenuation, both reached at the edges
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(4, false)]
    [InlineData(2, true)]
    [InlineData(4, true)]
    public void EllipticSectionsAreEquirippleInBothBands(int order, bool highPass)
    {
        const int ripple = 1, attenuation = 40;
        Rational t = new(3, 4);
        var filter = EllipticFilter.Sections(order, ripple, attenuation, t, highPass).ToFilter(30);
        var k = Selectivity(order, ripple, attenuation);
        var stopEdge = RationalMath.Round(highPass ? t * k : t / k, 40);
        Assert.Equal(order, filter.Denominator.Degree);
        Assert.True(filter.IsStable);
        Near(Level(ripple), Power(filter, t));
        Near(Level(attenuation), Power(filter, stopEdge));
        // R_N(0) is 0 for order 1 and of modulus 1 for even orders; Nyquist (t = infinity) is taken as a very large t
        Near(order == 1 ? 1 : Level(ripple), Power(filter, highPass ? BigInteger.Pow(10, 30) : 0));
        for (int i = 1; i < 12; i++)
        {
            var inside = Power(filter, highPass ? t * (12 + i) / 12 : t * i / 12);
            Assert.InRange(inside, Level(ripple) - Tolerance, 1 + Tolerance);
            var outside = Power(filter, highPass ? stopEdge * i / 12 : stopEdge * (12 + i) / 12);
            Assert.InRange(outside, Rational.Zero, Level(attenuation) + Tolerance);
        }
    }

    // tan(pi/4) = 1, so the design from the frequency 1/4 has the same pre-warped edge t = 1 and the same fitted selectivity
    [Theory]
    [InlineData(2, false, 2, 5)]
    [InlineData(2, true, 1, 10)]
    public void EllipticSectionsAgreeWithTheNumericDesign(int order, bool highPass, int stopNumerator, int stopDenominator)
    {
        Rational pass = new(1, 4), stop = new(stopNumerator, stopDenominator);
        Assert.Equal(order, EllipticFilter.Order(1, 20, pass, stop));
        var exact = EllipticFilter.Sections(order, 1, 20, 1, highPass).ToFilter(25);
        var numeric = highPass
            ? EllipticFilter.HighPassAt(1, 20, pass, stop, 25)
            : EllipticFilter.LowPassAt(1, 20, pass, stop, 25);
        Near(numeric.Numerator, exact.Numerator);
        Near(numeric.Denominator, exact.Denominator);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(4, false)]
    public void EllipticBandSectionsHaveTheRippleAtTheEdges(int order, bool stop)
    {
        Rational lower = new(1, 3), upper = new(5, 4);
        var filter = EllipticFilter.BandSections(order, 1, 40, lower, upper, stop).ToFilter(30);
        Assert.Equal(2 * order, filter.Denominator.Degree);
        Near(Level(1), Power(filter, lower));
        Near(Level(1), Power(filter, upper));
    }

    [Fact]
    public void ExactStopbandSectionsCheckTheirArguments()
    {
        Assert.Throws<NotSupportedException>(() => EllipticFilter.Sections(3, 1, 40, 1));
        Assert.Throws<NotSupportedException>(() => EllipticFilter.BandSections(8, 1, 40, 1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.Sections(9, 1, 40, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.Sections(2, 3, 2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.BandSections(2, 1, 40, 2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevII.Sections(9, 30, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevII.BandSections(2, 30, 1, 1));
    }
}
