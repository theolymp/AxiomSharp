using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.SignalProcessing.Tests;

public class ExactSiblingTests
{
    private static readonly Rational Tolerance = new(1, 1_000_000_000_000);

    private static void Near(Rational expected, Rational actual) =>
        Assert.True(Rational.Abs(expected - actual) < Tolerance, $"{expected} != {actual}");

    [Fact]
    public void DftToDigitsMatchesTheHandSum()
    {
        // length 4 has roots 1, -j, -1, j: X = (10, -2+2j, -2, -2-2j)
        var x = Dft.Transform(Sequence.Of(1, 2, 3, 4));
        Assert.Equal((Rational)10, x[0].Re);
        Assert.Equal((Rational)(-2), x[1].Re);
        Assert.Equal((Rational)2, x[1].Im);
        Assert.Equal((Rational)(-2), x[2].Re);
        Assert.Equal((Rational)(-2), x[3].Im);
        // impulse at n = 1, length 8: X[1] = e^(-j pi/4) = (sqrt2/2)(1 - j)
        var y = Dft.Transform(Sequence.Of(0, 1, 0, 0, 0, 0, 0, 0));
        var half = RationalMath.Sqrt(new Rational(1, 2), 30);
        Near(half, y[1].Re);
        Near(-half, y[1].Im);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(5)]
    public void HilbertOfACosineIsTheSine(int n)
    {
        // one period of cos(2 pi m / n) maps to sin(2 pi m / n), for even and odd length
        var x = Sequence.Of([.. Enumerable.Range(0, n).Select(m => RationalMath.Cos(2 * RationalMath.Pi(40) * new Rational(m, n), 40))]);
        var h = Hilbert.Transform(x);
        var doubles = Hilbert.Transform(x.ToDoubles());
        for (int m = 0; m < n; m++)
        {
            var sine = RationalMath.Sin(2 * RationalMath.Pi(40) * new Rational(m, n), 40);
            Near(sine, h[m]);
            Assert.Equal(sine.ToDouble(), doubles[m], 12);
            Near(1, Hilbert.Envelope(x)[m]);
            Assert.Equal(x[m], Hilbert.AnalyticSignal(x)[m].Re);
        }
    }

    [Fact]
    public void PeriodogramIsExactForRationalRoots()
    {
        // x = (1, 0, -1, 0), N = 4: |X_1|^2 = 4, P_1 = 2 * 4 / (fs * 4) = 2
        var p = SpectralEstimation.Periodogram(Sequence.Of(1, 0, -1, 0));
        Assert.Equal(Sequence.Of(0, new Rational(1, 4), new Rational(1, 2)), p.Frequency);
        Assert.Equal(Sequence.Of(0, 2, 0), p.Power);
        // two equal segments average to the same values; frequencies scale with the rate
        var w = SpectralEstimation.Welch(Sequence.Of(1, 0, -1, 0, 1, 0, -1, 0), 4, 0, 4, WindowType.Rectangular);
        Assert.Equal(Sequence.Of(0, 1, 2), w.Frequency);
        Assert.Equal(Sequence.Of(0, new Rational(1, 2), 0), w.Power);
    }

    [Fact]
    public void PeriodogramMatchesTheFloatingPointEstimate()
    {
        var x = Sequence.Of(3, 1, -2, 5, 0, 4, -1, 2, 1, -3);
        var exact = SpectralEstimation.Welch(x, 8, new Rational(3, 4));
        var floating = SpectralEstimation.Welch(x.ToDoubles(), 8, 0.75);
        for (int k = 0; k < exact.Power.Length; k++)
        {
            Assert.Equal(floating.Power[k], exact.Power[k].ToDouble(), 9);
        }
    }

    [Fact]
    public void ResponseAndGainOfTheTwoTapAverage()
    {
        // H = (1 + z^-1)/2: |H| = cos(omega/2), phase = -omega/2
        var f = DigitalFilter.Of([1, 1], [2]);
        var h = f.ResponseAt((Rational)1, 30);
        var c = RationalMath.Cos(1, 40);
        Near((1 + c) / 2, h.Re);
        Near(-RationalMath.Sin(1, 40) / 2, h.Im);
        var r = f.FrequencyResponse(3, 30);
        Near(RationalMath.Sqrt(new Rational(1, 2), 40), r.Magnitude[1]);
        Near(-RationalMath.Pi(40) / 4, r.Phase[1]);
        Near(0, r.Magnitude[2]);
        Near(RationalMath.Sqrt(new Rational(1, 2), 40), FirDesign.Gain(Sequence.Of(new Rational(1, 2), new Rational(1, 2)), new Rational(1, 4)));
    }
}
