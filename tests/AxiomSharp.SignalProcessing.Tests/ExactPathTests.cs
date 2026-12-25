using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class ExactPathTests
{
    private static readonly Rational Tolerance = RationalMath.Pow(10, -28, 40);

    private static void Near(Rational expected, Rational actual) =>
        Assert.True(Rational.Abs(expected - actual) < Tolerance, $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    private static Sequence Ones(int n) => Sequence.From(Enumerable.Repeat(Rational.One, n));

    [Fact]
    public void SignalOverloadsAreExact()
    {
        // (1 + z/3)(1 + 3z) = 1 + (10/3) z + z^2
        var x = Sequence.Of(1, new Rational(1, 3));
        Assert.Equal(Sequence.Of(1, new Rational(10, 3), 1).ToArray(), Signal.Convolve(x, Sequence.Of(1, 3)).ToArray());
        Assert.Equal(x.MovingAverage(2).ToArray(), Signal.MovingAverage(x, 2).ToArray());
    }

    [Fact]
    public void WindowsWithRationalCosinesAreExact()
    {
        Assert.Equal(Sequence.Of(0, new Rational(1, 2), 1, new Rational(1, 2), 0).ToArray(), WindowFunctions.Exact(WindowType.Hann, 5).ToArray());
        // cos(pi/2) = 0, cos(pi) = -1: 21/50 - 2/25 = 17/50
        Assert.Equal(Sequence.Of(0, new Rational(17, 50), 1, new Rational(17, 50), 0).ToArray(), WindowFunctions.Exact(WindowType.Blackman, 5).ToArray());
        Assert.Equal(new Rational(2, 25), WindowFunctions.Exact(WindowType.Hamming, 7)[0]);
        Assert.Equal(new Rational(31, 100), WindowFunctions.Exact(WindowType.Hamming, 7)[1]);
    }

    [Fact]
    public void FirTapsMatchTheClosedForm()
    {
        // taps 1/pi, 1/2, 1/pi divided by their sum
        var h = FirDesign.LowPass(3, new Rational(1, 4), WindowType.Rectangular);
        var pi = RationalMath.Pi(40);
        Near(pi / (pi + 4), h[1]);
        Near(2 / (pi + 4), h[0]);
        Assert.Equal(Rational.One, h[0] + h[1] + h[2]);
        var high = FirDesign.HighPass(3, new Rational(1, 4), WindowType.Rectangular);
        Assert.Equal(Rational.Zero, high[0] + high[1] + high[2]);
        var band = FirDesign.BandPass(21, new Rational(1, 10), new Rational(3, 10));
        Near(1, FirDesign.Gain(band, new Rational(1, 5)));
        Assert.Throws<ArgumentException>(() => FirDesign.LowPass(2, new Rational(1, 4), WindowType.Hann));
    }

    [Fact]
    public void WaveletsAreAccurateToTheRequestedDigits()
    {
        var x = Sequence.Of(1, 1, 3, -1);
        var (a, d) = Wavelets.Forward(x, WaveletFamily.Haar);
        var root2 = RationalMath.Sqrt(2, 40);
        Near(root2, a[0]);
        Near(root2, a[1]);
        Assert.Equal(Rational.Zero, d[0]);
        Near(2 * root2, d[1]);
        // the high-pass coefficients of Daubechies-4 sum to exactly 0
        var (_, constant) = Wavelets.Forward(Sequence.Of(5, 5, 5, 5, 5, 5), WaveletFamily.Daubechies4);
        Assert.All(constant.ToArray(), v => Assert.Equal(Rational.Zero, v));
        var y = Sequence.Of(1, 4, -2, 0, 7, 3, -5, 2);
        var back = Wavelets.Reconstruct(Wavelets.Decompose(y, WaveletFamily.Daubechies4, 3), WaveletFamily.Daubechies4);
        for (int i = 0; i < y.Length; i++)
        {
            Near(y[i], back[i]);
        }
    }

    [Fact]
    public void AdaptiveFiltersAreExact()
    {
        // one tap, input 1, desired 1: the LMS error contracts by 1 - mu, RLS gives w_n = n / (n + 1)
        var one = Ones(3);
        Assert.Equal(1 - new Rational(27, 64), AdaptiveFilter.Lms(one, one, 1, new Rational(1, 4)).Weights[0]);
        Assert.Equal(Rational.One, AdaptiveFilter.Nlms(one, one, 1, 1).Weights[0]);
        Assert.Equal(new Rational(3, 4), AdaptiveFilter.Rls(one, one, 1).Weights[0]);
        Assert.Throws<ArgumentException>(() => AdaptiveFilter.Lms(Ones(2000), Ones(2000), 1, 1));
    }

    [Fact]
    public void IirDesignsMatchTheClosedForms()
    {
        var root2 = RationalMath.Sqrt(2, 40);
        // second-order Butterworth at t = 1: b0 = 1 - sqrt2/2, a2 = 3 - 2 sqrt2
        var butterworth = Butterworth.LowPassAt(2, new Rational(1, 4));
        Near(1 - root2 / 2, butterworth.Numerator[0]);
        Near(3 - 2 * root2, butterworth.Denominator[2]);
        Assert.True(butterworth.IsStable);
        // first order: b0 = 1 / (1 + eps), eps = sqrt(10^(1/10) - 1); the elliptic order-1 design is the same filter
        var eps = RationalMath.Sqrt(RationalMath.Exp(RationalMath.Ln(10, 50) / 10, 45) - 1, 40);
        var chebyshev = ChebyshevI.LowPassAt(1, Rational.One, new Rational(1, 4));
        Near(1 / (1 + eps), chebyshev.Numerator[0]);
        var elliptic = EllipticFilter.LowPassAt(1, 3, new Rational(1, 4), new Rational(9, 20));
        Near(1 / (1 + eps), elliptic.Numerator[0]);
    }

    [Fact]
    public void EllipticAndBandDesignsKeepTheirDigits()
    {
        var coarse = EllipticFilter.LowPassAt(1, 40, new Rational(1, 5), new Rational(1, 4), 30);
        var fine = EllipticFilter.LowPassAt(1, 40, new Rational(1, 5), new Rational(1, 4), 60);
        for (int i = 0; i <= fine.Order; i++)
        {
            Near(fine.Numerator[i], coarse.Numerator[i]);
            Near(fine.Denominator[i], coarse.Denominator[i]);
        }

        Assert.True(coarse.IsStable);
        var band = Butterworth.BandPassAt(4, new Rational(1, 10), new Rational(1, 5));
        Assert.True(band.IsStable);
        var wide = Butterworth.BandPassAt(8, new Rational(1, 10), new Rational(1, 5));
        Assert.True(wide.IsStable);
        Assert.False(DigitalFilter.Of([1], [1, new Rational(-5, 2), 1]).IsStable);   // poles 2 and 1/2
        var stop = ChebyshevII.BandStopAt(3, 40, new Rational(1, 10), new Rational(1, 5));
        Assert.True(stop.IsStable);
    }
}
