using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class BandStopZeroTests
{
    // For edges 1/10 and 1/5 the centre cosine cos(3 pi/10) / cos(pi/10) is irrational. The numerator of an order N band-stop must
    // still be exactly b0 (1 - 2c w + w^2)^N with one rational |c| < 1, so its zeros are N-fold and exactly on the unit circle.
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(8)]
    public void TheIrrationalCentreIsAnExactMultipleZeroOnTheCircle(int order)
    {
        var (lower, upper) = (new Rational(1, 10), new Rational(1, 5));
        foreach (var filter in new[]
        {
            Butterworth.BandStopAt(order, lower, upper, 20),
            ChebyshevI.BandStopAt(order, 1, lower, upper, 20),
        })
        {
            var b = filter.Numerator;
            var c = -b[1] / (2 * order * b[0]);
            Assert.True(Rational.Abs(c) < 1);
            var expected = Polynomial.Of(b[0]);
            for (int k = 0; k < order; k++)
            {
                expected *= Polynomial.Of(1, -2 * c, 1);
            }

            Assert.Equal(expected, b);

            // the double value of the irrational cosine, computed independently
            Assert.Equal(Math.Cos(0.3 * Math.PI) / Math.Cos(0.1 * Math.PI), c.ToDouble(), 12);
        }
    }
}
