using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class ExactIirTests
{
    // e^(jw) with tan(w/2) = t is the Gaussian rational (1 + jt)/(1 - jt), so z^-1 is (1 - jt)/(1 + jt)
    private static CyclotomicNumber InverseZ(Rational t) => CyclotomicNumber.Gaussian(1, -t) / CyclotomicNumber.Gaussian(1, t);

    private static CyclotomicNumber At(IReadOnlyList<CyclotomicNumber> c, CyclotomicNumber w) =>
        c.Reverse().Aggregate(CyclotomicNumber.Zero, (sum, a) => sum * w + a);

    // N = 1, t = 1/2 and 2: Omega0^2 = 1, B = 3/2 and the pole -1, so the denominator is (1+1+3/2) + (2-2) w + (1+1-3/2) w^2
    [Fact]
    public void FirstOrderButterworthBandsByHand()
    {
        var pass = Butterworth.BandFactorization(1, new(1, 2), 2);
        Assert.Equal([1, 0, new(1, 7)], pass.Denominator.Select(c => c.ToRational()));
        Assert.Equal([new(3, 7), 0, new(-3, 7)], pass.Numerator.Select(c => c.ToRational()));
        var stop = Butterworth.BandFactorization(1, new(1, 2), 2, stop: true);
        Assert.Equal(pass.Denominator, stop.Denominator);
        Assert.Equal([new(4, 7), 0, new(4, 7)], stop.Numerator.Select(c => c.ToRational()));
    }

    // the defining property of the Butterworth edges, |H|^2 = 1/2, holds exactly
    [Theory]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public void ButterworthBandsHaveExactlyHalfThePowerAtTheEdges(int order, bool stop)
    {
        Rational lower = new(1, 3), upper = new(5, 4);
        var band = Butterworth.BandFactorization(order, lower, upper, stop);
        Assert.Equal(2 * order + 1, band.Denominator.Count);
        Assert.All(band.Denominator, c => Assert.True(c.IsReal));
        foreach (var t in new[] { lower, upper })
        {
            var w = InverseZ(t);
            var h = At(band.Numerator, w) / At(band.Denominator, w);
            Assert.Equal((Rational)1 / 2, (h * h.Conjugate()).ToRational());
        }
    }

    // independent path: the numeric design takes the complex poles from sinh and cosh of the prototype
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public void ChebyshevSectionsAgreeWithTheNumericDesign(int order, bool highPass)
    {
        Rational t = new(2, 3);
        var exact = ChebyshevI.Sections(order, 1, t, highPass).ToFilter(20);
        var numeric = highPass ? ChebyshevI.HighPass(order, (Rational)1, t, 20) : ChebyshevI.LowPass(order, (Rational)1, t, 20);
        Close(numeric.Numerator, exact.Numerator);
        Close(numeric.Denominator, exact.Denominator);
    }

    // |H|^2 = 10^(-Rp/10) at both edges; the gain at DC (band-stop) is 1 for odd and 10^(-Rp/20) for even orders
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void ChebyshevBandSectionsHaveTheRippleAtTheEdges(int order, bool stop)
    {
        Rational lower = new(1, 3), upper = new(5, 4), ripple = 1;
        var filter = ChebyshevI.BandSections(order, ripple, lower, upper, stop).ToFilter(30);
        Assert.Equal(2 * order, filter.Denominator.Degree);
        var level = RationalMath.Exp(-RationalMath.Ln(10, 40) / 10, 30);
        foreach (var t in new[] { lower, upper })
        {
            var w = InverseZ(t);
            var h = At(Coefficients(filter.Numerator), w) / At(Coefficients(filter.Denominator), w);
            Assert.True(Rational.Abs((h * h.Conjugate()).ToRational() - level) < new Rational(1, BigInteger.Pow(10, 20)));
        }

        if (stop)
        {
            var dc = At(Coefficients(filter.Numerator), CyclotomicNumber.One) / At(Coefficients(filter.Denominator), CyclotomicNumber.One);
            var expected = order % 2 == 1 ? 1 : RationalMath.Sqrt(level, 30);
            Assert.True(Rational.Abs(dc.ToRational() - expected) < new Rational(1, BigInteger.Pow(10, 20)));
        }
    }

    [Fact]
    public void ExactBandDesignsCheckTheirArguments()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Butterworth.BandFactorization(2, 2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevI.BandSections(2, 1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevI.Sections(9, 1, 1));
    }

    private static CyclotomicNumber[] Coefficients(AxiomSharp.Core.Algebra.Polynomial<Rational> p) =>
        [.. Enumerable.Range(0, p.Degree + 1).Select(i => CyclotomicNumber.Of(p[i]))];

    private static void Close(AxiomSharp.Core.Algebra.Polynomial<Rational> expected, AxiomSharp.Core.Algebra.Polynomial<Rational> actual)
    {
        Assert.Equal(expected.Degree, actual.Degree);
        for (int i = 0; i <= expected.Degree; i++)
        {
            Assert.True(Rational.Abs(expected[i] - actual[i]) < new Rational(1, BigInteger.Pow(10, 17)), $"coefficient {i}");
        }
    }
}
