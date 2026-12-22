namespace AxiomSharp.SignalProcessing.Tests;

public class BandFilterTests
{
    private const double F1 = 0.1, F2 = 0.2; // edges in cycles per sample

    private static double Magnitude(DigitalFilter f, double cycles) => f.ResponseAt(2 * Math.PI * cycles).Magnitude;

    // digital centre frequency of the designs: omega_0 = 2 atan(sqrt(tan(pi f1) tan(pi f2)))
    private static double CentreCycles() => Math.Atan(Math.Sqrt(Math.Tan(Math.PI * F1) * Math.Tan(Math.PI * F2))) / Math.PI;

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void ButterworthBandPassHasExactHalfPowerEdgesAndUnitCentreGain(int order)
    {
        // the bilinear map with prewarping keeps the -3 dB points of the analog band-pass at the edges: |H|^2 = 1/2 there
        var f = Butterworth.BandPassAt(order, F1, F2);
        Assert.Equal(1 / Math.Sqrt(2), Magnitude(f, F1), 6);
        Assert.Equal(1 / Math.Sqrt(2), Magnitude(f, F2), 6);
        Assert.Equal(1, Magnitude(f, CentreCycles()), 9);
        // zeros of the band-pass at DC and Nyquist
        Assert.True(Magnitude(f, 0) < 1e-9);
        Assert.True(Magnitude(f, 0.5) < 1e-9);
        Assert.Equal(2 * order, f.Denominator.Degree);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ButterworthBandStopHasHalfPowerEdgesAndUnitDcAndNyquistGain(int order)
    {
        var f = Butterworth.BandStopAt(order, F1, F2);
        Assert.Equal(1 / Math.Sqrt(2), Magnitude(f, F1), 6);
        Assert.Equal(1 / Math.Sqrt(2), Magnitude(f, F2), 6);
        Assert.Equal(1, Magnitude(f, 0), 9);
        Assert.Equal(1, Magnitude(f, 0.5), 9);
        // the zeros at the centre frequency
        Assert.True(Magnitude(f, CentreCycles()) < 1e-9);
    }

    [Fact]
    public void ChebyshevIBandPassCentreGainIsTheRippleOfTheEvenOrderPrototype()
    {
        // even order 2 with 1 dB ripple: the prototype's DC gain is 1 / sqrt(1 + eps^2) with eps^2 = 10^(0.1) - 1,
        // so 1 + eps^2 = 10^(0.1) and the gain is 10^(-0.05)
        var f = ChebyshevI.BandPassAt(2, 1.0, F1, F2);
        Assert.Equal(Math.Pow(10, -0.05), Magnitude(f, CentreCycles()), 6);
        Assert.True(Magnitude(f, 0) < 1e-9);
        Assert.Equal(4, f.Denominator.Degree);
    }

    [Fact]
    public void ChebyshevIBandStopHasUnitGainAtDcForOddOrder()
    {
        var f = ChebyshevI.BandStopAt(3, 0.5, F1, F2);
        Assert.Equal(1, Magnitude(f, 0), 9);
        Assert.True(Magnitude(f, CentreCycles()) < 1e-9);
        Assert.Equal(6, f.Denominator.Degree);
    }

    [Fact]
    public void BandDesignsAreValidated()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Butterworth.BandPassAt(2, F2, F1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Butterworth.BandStopAt(2, 0, F2));
        Assert.Throws<ArgumentOutOfRangeException>(() => Butterworth.BandPassAt(2, F1, 0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => Butterworth.BandPassAt(9, F1, F2));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevI.BandPassAt(2, 0, F1, F2));
    }
}
