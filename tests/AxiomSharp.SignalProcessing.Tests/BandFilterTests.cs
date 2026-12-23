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

public class ChebyshevIIBandFilterTests
{
    private const double F1 = 0.1, F2 = 0.2; // stopband edges in cycles per sample
    private const double StopDb = 40;
    private static readonly double Delta = Math.Pow(10, -StopDb / 20);

    private static double Magnitude(DigitalFilter f, double cycles) => f.ResponseAt(2 * Math.PI * cycles).Magnitude;

    private static double CentreCycles() => Math.Atan(Math.Sqrt(Math.Tan(Math.PI * F1) * Math.Tan(Math.PI * F2))) / Math.PI;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void BandPassIsDeltaAtTheEdgesAndUnitAtTheCentre(int order)
    {
        // the prototype has |H| = delta at its stopband edge, which the band transform maps to F1 and F2 exactly;
        // the prototype is 1 at its centre, which maps to the geometric centre frequency
        var f = ChebyshevII.BandPassAt(order, StopDb, F1, F2);
        Assert.Equal(Delta, Magnitude(f, F1), 8);
        Assert.Equal(Delta, Magnitude(f, F2), 8);
        Assert.Equal(1, Magnitude(f, CentreCycles()), 9);
        Assert.Equal(2 * order, f.Denominator.Degree);
        Assert.True(f.IsStable);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void BandPassHasMonotonePassbandAndEquirippleStopband(int order)
    {
        // inside (F1, F2) the magnitude stays between delta and 1; outside it stays below delta (the stopband ripple bound)
        var f = ChebyshevII.BandPassAt(order, StopDb, F1, F2);
        for (int i = 1; i < 500; i++)
        {
            double x = 0.5 * i / 500;
            double m = Magnitude(f, x);
            if (x > F1 && x < F2)
            {
                Assert.InRange(m, Delta - 1e-9, 1 + 1e-9);
            }
            else
            {
                Assert.True(m <= Delta + 1e-9, $"|H({x})| = {m} exceeds the stopband bound {Delta}");
            }
        }
        // DC and Nyquist are in the stopband; the band-pass has zeros there only for the missing prototype zeros (odd order)
        Assert.True(Magnitude(f, 0) <= Delta + 1e-9);
        Assert.True(Magnitude(f, 0.5) <= Delta + 1e-9);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void BandStopHasUnitDcAndNyquistGainAndDeltaAtTheEdges(int order)
    {
        // the stopband lies between the edges; the prototype's DC gain 1 maps to DC
        var f = ChebyshevII.BandStopAt(order, StopDb, F1, F2);
        Assert.Equal(1, Magnitude(f, 0), 9);
        Assert.Equal(1, Magnitude(f, 0.5), 9);
        Assert.Equal(Delta, Magnitude(f, F1), 8);
        Assert.Equal(Delta, Magnitude(f, F2), 8);
        Assert.Equal(2 * order, f.Denominator.Degree);
        Assert.True(f.IsStable);
    }

    [Fact]
    public void BandStopHasTheStopbandBoundAndAZeroAtTheCentreForOddOrder()
    {
        var f = ChebyshevII.BandStopAt(3, StopDb, F1, F2);
        for (int i = 1; i < 500; i++)
        {
            double x = 0.5 * i / 500;
            double m = Magnitude(f, x);
            if (x > F1 && x < F2)
            {
                Assert.True(m <= Delta + 1e-9, $"|H({x})| = {m} exceeds the stopband bound {Delta}");
            }
            else
            {
                Assert.InRange(m, Delta - 1e-9, 1 + 1e-9);
            }
        }
        // odd order: the prototype has a zero at infinity, which becomes the zero pair at the centre frequency
        Assert.True(Magnitude(f, CentreCycles()) < 1e-9);
    }

    [Fact]
    public void ChebyshevIIBandDesignsAreValidated()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevII.BandPassAt(2, 0, F1, F2));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevII.BandStopAt(2, 101, F1, F2));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevII.BandPassAt(2, StopDb, F2, F1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChebyshevII.BandPassAt(9, StopDb, F1, F2));
    }
}
