using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class ChebyshevTests
{
    private static double Mag(DigitalFilter f, double omega) => f.ResponseAt(omega).Magnitude;

    // digital frequency of the pre-warped analog edge t: omega = 2 atan(t)
    private static double Edge(double t) => 2 * Math.Atan(t);

    [Fact]
    public void TypeIFirstOrderHitsRippleLevelAtCutoff()
    {
        // N = 1: |H|^2 = 1/(1 + eps^2 (Omega/t)^2); at Omega = t this is 1/(1 + eps^2) = 10^(-Rp/10) for every t
        var f = ChebyshevI.LowPass(1, 1, 1);
        Assert.Equal(1, Mag(f, 0), 12);
        Assert.Equal(Math.Pow(10, -0.05), Mag(f, Edge(1)), 10);
        Assert.True(f.IsStable);
    }

    [Fact]
    public void TypeIEvenOrderDcGainIsRippleLevel()
    {
        // N even: T_N(0)^2 = 1 gives |H(0)|^2 = 1/(1+eps^2) = 10^(-Rp/10), so the DC gain is 10^(-Rp/20) = 0.8912509...
        var f = ChebyshevI.LowPass(2, 1, Rational.One);
        Assert.Equal(Math.Pow(10, -0.05), Mag(f, 0), 10);
        Assert.Equal(Math.Pow(10, -0.05), Mag(f, Edge(1)), 10);
        Assert.True(f.IsStable);
    }

    [Fact]
    public void TypeIOddOrderPassbandIsEquiripple()
    {
        // N = 3, Rp = 0.5 dB: the passband gain lies between 10^(-Rp/20) and 1, touches 1 at DC and 10^(-Rp/20) at the cutoff
        var f = ChebyshevI.LowPass(3, 0.5, new Rational(1, 2));
        double low = Math.Pow(10, -0.5 / 20), wc = Edge(0.5);
        double max = 0, min = 1;
        for (int i = 0; i <= 200; i++)
        {
            double m = Mag(f, wc * i / 200);
            max = Math.Max(max, m);
            min = Math.Min(min, m);
        }
        Assert.Equal(1, max, 9);
        Assert.True(min >= low - 1e-9, $"min {min}");
        Assert.Equal(low, Mag(f, wc), 9);
        // the stopband decays: |H| at Nyquist is far below the passband
        Assert.True(Mag(f, Math.PI) < 0.01);
    }

    [Fact]
    public void TypeIHighPassMirrorsLowPassAtNyquist()
    {
        // HP of even order: the Nyquist gain is the ripple level, and so is the gain at the cutoff; DC is blocked
        var f = ChebyshevI.HighPass(2, 1, 1);
        Assert.Equal(Math.Pow(10, -0.05), Mag(f, Math.PI), 10);
        Assert.Equal(Math.Pow(10, -0.05), Mag(f, Edge(1)), 10);
        Assert.True(Mag(f, 0) < 1e-6);
        Assert.True(f.IsStable);
        // odd order HP: Nyquist gain 1 (the s-plane infinity maps to z = -1)
        Assert.Equal(1, Mag(ChebyshevI.HighPass(3, 1, 1), Math.PI), 12);
    }

    [Fact]
    public void TypeIAtFrequencyVariantsMatchTheRationalCutoff()
    {
        // 0.125 cycles per sample: t = tan(pi/8), omega_c = pi/4
        var a = ChebyshevI.LowPassAt(2, 1, 0.125);
        var b = ChebyshevI.LowPass(2, 1, Rational.FromDouble(Math.Tan(Math.PI / 8), 1e-12));
        Assert.Equal(Mag(b, Math.PI / 4), Mag(a, Math.PI / 4), 9);
        Assert.Equal(Math.Pow(10, -0.05), Mag(a, Math.PI / 4), 9);
    }

    [Fact]
    public void TypeIIHitsStopbandLevelAtEdgeAndUnitDc()
    {
        // delta = 10^(-40/20) = 0.01: |H|^2 = 1/(1 + 1/(eps^2 T_N^2(Ws/Omega))) equals eps^2/(1+eps^2) = delta^2 at Omega = Ws
        var f = ChebyshevII.LowPass(3, 40, new Rational(1, 2));
        Assert.Equal(1, Mag(f, 0), 12);
        Assert.Equal(0.01, Mag(f, Edge(0.5)), 10);
        // every frequency from the edge to Nyquist stays within the stopband ripple
        for (int i = 0; i <= 100; i++)
        {
            Assert.True(Mag(f, Edge(0.5) + (Math.PI - Edge(0.5)) * i / 100) <= 0.01 + 1e-9);
        }

        Assert.True(f.IsStable);
    }

    [Fact]
    public void TypeIIFirstOrderPoleAtEpsilonEdge()
    {
        // N = 1: no finite zeros, |H|^2 = 1/(1 + Omega^2/(eps^2 Ws^2)), so |H(Ws)| = delta for any order-1 design
        var f = ChebyshevII.LowPass(1, 20, 1);
        Assert.Equal(0.1, Mag(f, Edge(1)), 10);
        Assert.Equal(1, Mag(f, 0), 12);
    }

    [Fact]
    public void TypeIIHighPassHasUnitNyquistGainAndStopbandDc()
    {
        // stopband edge t = 1 (omega = pi/2), delta = 0.01 at the edge, DC is in the stopband
        var f = ChebyshevII.HighPass(2, 40, 1);
        Assert.Equal(1, Mag(f, Math.PI), 12);
        Assert.Equal(0.01, Mag(f, Edge(1)), 10);
        Assert.True(Mag(f, 0) <= 0.01 + 1e-9);
        Assert.True(f.IsStable);
    }

    [Fact]
    public void InvalidArgumentsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevI.LowPass(0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevI.LowPass(9, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevI.LowPass(2, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevI.HighPass(2, 11, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevII.LowPass(2, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevII.HighPass(2, 101, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevII.LowPassAt(2, 40, 0.6));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevI.HighPassAt(2, 1, 0));
    }
}
