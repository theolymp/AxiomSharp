using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class EllipticByOrderTests
{
    private static readonly Rational Edge = new(1, 8);

    // |H(e^(2 pi j f))|^2 in decibels, in rational arithmetic (double evaluation of a high order direct form cancels)
    private static double Db(DigitalFilter filter, Rational f)
    {
        var angle = 2 * RationalMath.Pi(80) * f;
        Rational cos = RationalMath.Cos(angle, 80), sin = RationalMath.Sin(angle, 80);
        Rational Square(IEnumerable<Rational> coefficients)
        {
            Rational re = 0, im = 0;
            foreach (var c in coefficients.Reverse())
            {
                (re, im) = (RationalMath.Round(re * cos - im * sin + c, 80), RationalMath.Round(re * sin + im * cos, 80));
            }

            return (re * re) + (im * im);
        }

        return 10 * Math.Log10((Square(filter.Numerator.Coefficients) / Square(filter.Denominator.Coefficients)).ToDouble());
    }

    private static void AssertSame(DigitalFilter expected, DigitalFilter actual, double tolerance)
    {
        Assert.Equal(expected.Order, actual.Order);
        foreach (var f in new Rational[] { 0, new(1, 16), Edge, new(1, 5), new(2, 5) })
        {
            Assert.Equal(Math.Pow(10, Db(expected, f) / 20), Math.Pow(10, Db(actual, f) / 20), tolerance);
        }
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(8, false)]
    [InlineData(9, true)]
    [InlineData(12, false)]
    [InlineData(12, true)]
    public void RippleAndAttenuationAreMetAtTheEdges(int order, bool highPass)
    {
        var filter = highPass ? EllipticFilter.HighPassOfOrder(order, 1, 40, Edge) : EllipticFilter.LowPassOfOrder(order, 1, 40, Edge);
        var stop = highPass ? EllipticFilter.HighPassStopEdge(order, 1, 40, Edge) : EllipticFilter.LowPassStopEdge(order, 1, 40, Edge);
        Rational passEnd = highPass ? Rational.Half : 0, stopEnd = highPass ? 0 : Rational.Half;

        Assert.Equal(order, filter.Order);
        Assert.True(filter.IsStable);
        Assert.True(highPass ? stop < Edge : stop > Edge);
        Assert.Equal(-1, Db(filter, Edge), 1e-9);
        Assert.Equal(-40, Db(filter, stop), 1e-9);
        // odd orders pass the far end of the passband unchanged, even orders at the bottom of the ripple
        Assert.Equal(order % 2 == 1 ? 0 : -1, Db(filter, passEnd), 1e-9);
        for (int i = 1; i < 12; i++)
        {
            Assert.InRange(Db(filter, passEnd + ((Edge - passEnd) * i / 12)), -1 - 1e-9, 1e-9);
            Assert.True(Db(filter, stop + ((stopEnd - stop) * i / 12)) <= -40 + 1e-9);
        }
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(4, false)]
    [InlineData(4, true)]
    public void AgreesWithTheExactSections(int order, bool highPass)
    {
        // the edge 1/4 cycles per sample is the pre-warped edge t = tan(pi/4) = 1
        var quarter = new Rational(1, 4);
        var exact = EllipticFilter.Sections(order, 1, 40, 1, highPass).ToFilter(30);
        var numeric = highPass ? EllipticFilter.HighPassOfOrder(order, 1, 40, quarter) : EllipticFilter.LowPassOfOrder(order, 1, 40, quarter);

        AssertSame(exact, numeric, 1e-12);
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(5, true)]
    [InlineData(8, false)]
    public void TheStopbandEdgeGivesTheSameFilterInTheDesignByEdges(int order, bool highPass)
    {
        var byOrder = highPass ? EllipticFilter.HighPassOfOrder(order, 1, 40, Edge) : EllipticFilter.LowPassOfOrder(order, 1, 40, Edge);
        var stop = highPass ? EllipticFilter.HighPassStopEdge(order, 1, 40, Edge) : EllipticFilter.LowPassStopEdge(order, 1, 40, Edge);
        var byEdges = highPass ? EllipticFilter.HighPassAt(1, 40, Edge, stop) : EllipticFilter.LowPassAt(1, 40, Edge, stop);

        AssertSame(byEdges, byOrder, 1e-12);
    }

    [Theory]
    [InlineData(12, 10, 11)]
    [InlineData(12, 1, 2)]
    public void ANarrowTransitionBandGetsMoreDecimals(int order, int ripple, int attenuation)
    {
        var filter = EllipticFilter.LowPassOfOrder(order, ripple, attenuation, Edge);

        Assert.True(filter.IsStable);
        Assert.Equal(-ripple, Db(filter, Edge), 1e-6);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    [InlineData(7, true)]
    [InlineData(8, false)]
    [InlineData(12, false)]
    public void TheSectionsMultiplyToTheFilterInOnePiece(int order, bool highPass)
    {
        var edge = new Rational(1, 24);
        var parts = highPass ? EllipticFilter.HighPassSections(order, 1, 40, edge) : EllipticFilter.LowPassSections(order, 1, 40, edge);
        var whole = highPass ? EllipticFilter.HighPassOfOrder(order, 1, 40, edge) : EllipticFilter.LowPassOfOrder(order, 1, 40, edge);
        var each = parts.Sections.Select(s => new FilterSections(Expression.Constant(1), [s]).ToFilter()).ToList();

        // order / 2 second-order sections, and one of first order in front for odd orders
        Assert.Equal((order + 1) / 2, each.Count);
        Assert.Equal(order % 2 == 1 ? 1 : 2, each[0].Order);
        Assert.All(each.Skip(1), f => Assert.Equal(2, f.Order));
        Assert.All(each, f => Assert.True(f.IsStable));
        // every section passes DC (low-pass) or Nyquist (high-pass) with gain 1, the ripple of even orders is in the gain
        Assert.All(each, f => Assert.Equal(1, f.ResponseAt(highPass ? Math.PI : 0).Magnitude, 1e-12));
        double gain = order % 2 == 1 ? 1 : Math.Pow(10, -1.0 / 20);
        Assert.Equal(gain, parts.Gain.Evaluate(EvaluationContext.Empty).ToDouble(), 1e-12);
        // The same response, compared exactly at rational points of the unit circle: z^-1 = (1 - ju)^2 / (1 + u^2) with u = tan(pi f). In double
        // the filter in one piece loses the comparison at order 8 already, which is the reason for the sections.
        foreach (var u in new Rational[] { new(1, 30), new(1, 10), new(13, 100), new(1, 6), new(1, 3), 1, 6 })
        {
            var product = each.Aggregate((Re: parts.Gain.Evaluate(EvaluationContext.Empty), Im: Rational.Zero), (h, f) => Times(h, Response(f, u)));
            var direct = Response(whole, u);
            Assert.True(Rational.Abs(product.Re - direct.Re) < new Rational(1, 1_000_000_000_000), $"{u}: {(product.Re - direct.Re).ToDouble()}");
            Assert.True(Rational.Abs(product.Im - direct.Im) < new Rational(1, 1_000_000_000_000), $"{u}: {(product.Im - direct.Im).ToDouble()}");
        }

        static (Rational Re, Rational Im) Times((Rational Re, Rational Im) x, (Rational Re, Rational Im) y) =>
            (x.Re * y.Re - x.Im * y.Im, x.Re * y.Im + x.Im * y.Re);

        static (Rational Re, Rational Im) Response(DigitalFilter filter, Rational u)
        {
            var w = ((1 - u * u) / (1 + u * u), -2 * u / (1 + u * u));
            (Rational Re, Rational Im) top = (0, 0), bottom = (0, 0);
            for (int i = filter.Order; i >= 0; i--)
            {
                (top, bottom) = (Times(top, w), Times(bottom, w));
                top.Re += filter.Numerator[i];
                bottom.Re += filter.Denominator[i];
            }

            var size = bottom.Re * bottom.Re + bottom.Im * bottom.Im;
            return Times(top, (bottom.Re / size, -bottom.Im / size));
        }
    }

    [Fact]
    public void DoubleArgumentsGiveTheRoundedFilter()
    {
        AssertSame(EllipticFilter.LowPassOfOrder(5, 1, 40, Edge), EllipticFilter.LowPassOfOrder(5, 1.0, 40, 0.125), 1e-9);
        AssertSame(EllipticFilter.HighPassOfOrder(4, 1, 40, Edge), EllipticFilter.HighPassOfOrder(4, 1.0, 40, 0.125), 1e-9);
    }

    [Fact]
    public void TheLargestNumberOfDigitsIsAccepted() =>
        Assert.True(EllipticFilter.LowPassOfOrder(2, 1, 40, Edge, 500).IsStable);

    [Fact]
    public void WrongSpecificationsThrow()
    {
        Assert.Equal("order", Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.LowPassOfOrder(0, 1, 40, Edge)).ParamName);
        Assert.Equal("order", Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.HighPassOfOrder(13, 1, 40, Edge)).ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.LowPassOfOrder(4, 3, 2, Edge));
        Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.LowPassOfOrder(4, 1, 40, Rational.Half));
        Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.LowPassStopEdge(4, 1, 40, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.LowPassOfOrder(4, 1, 40, Edge, 501));
        // 0.0001 dB between ripple and attenuation: the edges would differ only far beyond the working precision
        var narrow = Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.LowPassOfOrder(12, 10, new Rational(100001, 10000), Edge));
        Assert.Contains("transition band", narrow.Message);
        // poles so close to the circle that double coefficients cannot hold them
        var crowded = Assert.Throws<ArgumentOutOfRangeException>(() => EllipticFilter.LowPassOfOrder(12, 1.0, 40, 0.002));
        Assert.Contains("unit circle", crowded.Message);
    }
}
