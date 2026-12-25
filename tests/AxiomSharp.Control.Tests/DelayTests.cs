using AxiomSharp.Control;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control.Tests;

public class DelayTests
{
    private static readonly TransferFunction Integrator = TransferFunction.Of([1], [1, 0]);

    private static void Close(double expected, Rational actual, int places = 12) => Assert.Equal(expected, actual.ToDouble(), places);

    [Fact]
    public void PadeOfLowOrders()
    {
        // order 1: (1 - x/2)/(1 + x/2); order 3: (1 - x/2 + x^2/10 - x^3/120)/(1 + x/2 + x^2/10 + x^3/120), here x = 2 s.
        Assert.Equal(TransferFunction.Of([-1, 1], [1, 1]), TransferFunction.PadeDelay(2, 1));
        Assert.Equal(TransferFunction.Of([new Rational(-1, 15), new Rational(2, 5), -1, 1], [new Rational(1, 15), new Rational(2, 5), 1, 1]),
            TransferFunction.PadeDelay(2, 3));
        Assert.Equal(TransferFunction.Gain(1), TransferFunction.PadeDelay(0, 4));
    }

    [Fact]
    public void PadeMatchesTheExponentialSeries()
    {
        // Defining property: N(s) - D(s) e^(-s) has no terms up to s^(2n). The series of e^(-s) is summed here independently.
        for (int n = 1; n <= 8; n++)
        {
            var g = TransferFunction.PadeDelay(1, n);
            for (int k = 0; k <= 2 * n; k++)
            {
                Rational coefficient = g.Numerator[k];
                Rational term = 1;   // (-1)^i / i!
                for (int i = 0; i <= k; i++)
                {
                    coefficient -= g.Denominator[k - i] * term;
                    term *= new Rational(-1, i + 1);
                }

                Assert.Equal((Rational)0, coefficient);
            }

            Assert.True(g.IsStable);
            var response = g.FrequencyResponseAt(new Rational(7, 3));
            Assert.Equal((Rational)1, response.Re * response.Re + response.Im * response.Im);   // all-pass
        }
    }

    [Fact]
    public void FrequencyResponseOfADelayedLag()
    {
        // 1/(j + 1) = (1 - j)/2; times cos 1 - j sin 1 it is (cos 1 - sin 1)/2 - j (cos 1 + sin 1)/2.
        var l = TransferFunction.Of([1], [1, 1]).WithDelay(1);
        var value = l.FrequencyResponseAt(1, 20);
        Close((Math.Cos(1) - Math.Sin(1)) / 2, value.Re);
        Close(-(Math.Cos(1) + Math.Sin(1)) / 2, value.Im);
        Close(Math.Sqrt(0.5), l.MagnitudeAt(1, 20));
        Close(-Math.PI / 4 - 1, l.PhaseRadiansAt(1, 20));
    }

    [Fact]
    public void DelayMarginOfAnIntegratorAndALag()
    {
        // s + k e^(-sT) is stable exactly for k T < pi/2.
        Close(Math.PI / 2, Integrator.DelayMargin(20)!.Value);
        Close(Math.PI / 6, (3 * Integrator).DelayMargin(20)!.Value);
        // 2/(s+1): |G| = 1 at w = sqrt 3, arg G = -pi/3, so the margin is (2 pi/3)/sqrt 3.
        Close(2 * Math.PI / 3 / Math.Sqrt(3), TransferFunction.Of([2], [1, 1]).DelayMargin(20)!.Value);
        // |G| < 1 everywhere: stable for every delay
        var weak = TransferFunction.Of([1], [2, 2]);
        Assert.Null(weak.DelayMargin(10));
        Assert.True(weak.WithDelay(1000).IsStable);
        // thirty digits of pi/2
        Assert.Equal(RationalMath.Round(RationalMath.Pi(40) / 2, 30), Integrator.DelayMargin(30)!.Value);
    }

    [Fact]
    public void RootsCountedForTheTrueDelay()
    {
        // s + e^(-sT): pairs cross to the right at T = pi/2 + 2 pi k (1.571, 7.854, 14.137).
        Assert.Equal(0, Integrator.WithDelay(new Rational(3, 2)).ClosedLoopRhpPoles());
        Assert.True(Integrator.WithDelay(new Rational(157, 100)).IsStable);
        Assert.False(Integrator.WithDelay(new Rational(158, 100)).IsStable);
        Assert.Equal(2, Integrator.WithDelay(7).ClosedLoopRhpPoles());
        Assert.Equal(4, Integrator.WithDelay(8).ClosedLoopRhpPoles());
        Assert.Equal(6, Integrator.WithDelay(15).ClosedLoopRhpPoles());
        Close(Math.PI / 2 - 1, Integrator.WithDelay(1).DelayMargin(20)!.Value);
        Assert.Throws<InvalidOperationException>(() => Integrator.WithDelay(2).DelayMargin(5));
    }

    [Fact]
    public void CrossingsInBothDirections()
    {
        // s^2 + 2 - e^(-sT): without delay the roots are +-j. Delta = (2 - u)^2 - 1 falls at u = 1 (delays 2 pi k, to the left)
        // and rises at u = 3 (delays (2k+1) pi/sqrt 3 = 1.814, 5.441, 9.069, to the right).
        var g = TransferFunction.Of([-1], [1, 0, 2]);
        Assert.False(g.WithDelay(0).IsStable);
        Assert.True(g.WithDelay(1).IsStable);
        Assert.Equal(2, g.WithDelay(2).ClosedLoopRhpPoles());
        Assert.Equal(4, g.WithDelay(6).ClosedLoopRhpPoles());
        Assert.Equal(2, g.WithDelay(7).ClosedLoopRhpPoles());
        Assert.Equal(4, g.WithDelay(10).ClosedLoopRhpPoles());
        Close(Math.PI / Math.Sqrt(3) - 1, g.WithDelay(1).DelayMargin(20)!.Value);
        Assert.Throws<InvalidOperationException>(() => g.DelayMargin(5));
    }

    [Fact]
    public void PhaseCrossoversOfADelayedIntegrator()
    {
        // -pi/2 - w = -pi (mod 2 pi) gives w = pi/2 + 2 pi k
        var w = Integrator.WithDelay(1).PhaseCrossovers(15, 15);
        Assert.Equal(3, w.Length);
        for (int k = 0; k < 3; k++)
        {
            Close(Math.PI / 2 + 2 * Math.PI * k, w[k]);
        }

        Assert.Empty(Integrator.WithDelay(1).PhaseCrossovers(1, 8));
        // phase margin: pi/2 - T at w = 1
        Close(90 - 180 / Math.PI, Integrator.WithDelay(1).PhaseMarginDegrees(20)!.Value, 10);
    }

    [Fact]
    public void PhaseCrossoverWhereThePhaseIsNotMonotonic()
    {
        // (10 s + 1)/(s^2 (s + 10)) with T = 1/10: the phase starts at -pi, rises and falls; it returns to -pi where
        // atan(10 w) - atan(w/10) = w/10, solved here by bisection in doubles.
        double lo = 1, hi = 100;
        for (int i = 0; i < 100; i++)
        {
            double mid = (lo + hi) / 2;
            if (Math.Atan(10 * mid) - Math.Atan(mid / 10) - mid / 10 > 0)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }

        var g = TransferFunction.Of([10, 1], [1, 10, 0, 0]);
        var first = g.WithDelay(new Rational(1, 10)).PhaseCrossovers(20, 12);
        Close(lo, Assert.Single(first), 10);
    }

    [Fact]
    public void RejectsUnsupportedInput()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TransferFunction.PadeDelay(-1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TransferFunction.PadeDelay(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => TransferFunction.PadeDelay(1, 65));
        Assert.Throws<ArgumentOutOfRangeException>(() => Integrator.WithDelay(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Integrator.WithDelay(1).PhaseCrossovers(0, 5));
        // |G(infinity)| >= 1
        Assert.Throws<NotSupportedException>(() => TransferFunction.Of([2, 0], [1, 1]).DelayMargin(5));
        Assert.Throws<NotSupportedException>(() => TransferFunction.Of([1, 0], [1, 1]).WithDelay(1).IsStable);
        // a pole pair on the axis
        Assert.Throws<NotSupportedException>(() => TransferFunction.Of([1], [1, 0, 1]).WithDelay(1).PhaseCrossovers(5, 5));
    }
}
