using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.SignalProcessing.Tests;

public class EqualizerTests
{
    private static Rational Magnitude(DigitalFilter filter, Rational frequency, Rational sampleRate, int digits)
    {
        var h = filter.ResponseAt(2 * RationalMath.Pi(digits + 10) * frequency / sampleRate, digits);
        return RationalMath.Sqrt(h.Re * h.Re + h.Im * h.Im, digits);
    }

    private static void Close(Rational expected, Rational actual, int digits) =>
        Assert.True(Rational.Abs(expected - actual) < Rational.Pow(10, -digits), $"{expected.ToDouble()} != {actual.ToDouble()}");

    [Theory]
    [InlineData(EqualizerShape.Peaking)]
    [InlineData(EqualizerShape.LowShelf)]
    [InlineData(EqualizerShape.HighShelf)]
    [InlineData(EqualizerShape.LowPass)]
    [InlineData(EqualizerShape.HighPass)]
    [InlineData(EqualizerShape.BandPass)]
    [InlineData(EqualizerShape.Notch)]
    [InlineData(EqualizerShape.AllPass)]
    public void CentreGainIsProvenAndHoldsForTheDigitalBiquad(EqualizerShape shape)
    {
        Assert.True(Equalizer.ProveCentreGain(shape));
        var q = new Rational(3, 2);
        var band = shape switch
        {
            EqualizerShape.Peaking => EqualizerBand.Peaking(5000, 6, q),
            EqualizerShape.LowShelf => EqualizerBand.LowShelf(5000, 6, q),
            EqualizerShape.HighShelf => EqualizerBand.HighShelf(5000, 6, q),
            EqualizerShape.LowPass => EqualizerBand.LowPass(5000, q),
            EqualizerShape.HighPass => EqualizerBand.HighPass(5000, q),
            EqualizerShape.BandPass => EqualizerBand.BandPass(5000, q),
            EqualizerShape.Notch => EqualizerBand.Notch(5000, q),
            _ => EqualizerBand.AllPass(5000, q),
        };
        var expected = band.CentreGain.Evaluate(60);
        // second route: the response of the rounded biquad, and of the exact sections
        Close(expected, Magnitude(band.Digital(48000, 40), 5000, 48000, 40), 30);
        Close(expected, Magnitude(band.Digital(48000).ToFilter(40), 5000, 48000, 40), 30);
    }

    [Fact]
    public void ShelvesAndPeakingReachTheirGainAtTheEnds()
    {
        var full = RationalMath.Pow(10, new Rational(6, 20), 40);
        Close(full, EqualizerBand.LowShelf(1000, 6).Digital(48000, 40).DcGain!.Value, 30);
        Close(1, EqualizerBand.HighShelf(1000, 6).Digital(48000, 40).DcGain!.Value, 30);
        Close(1, EqualizerBand.Peaking(1000, 6, 1).Digital(48000, 40).DcGain!.Value, 30);
    }

    [Fact]
    public void OctaveBandwidthIsMeasuredAtHalfTheGain()
    {
        // at f0 = 10 Hz the bilinear warping at 48 kHz is negligible; edges of one octave: 10/sqrt2 and 10 sqrt2
        var band = EqualizerBand.Peaking(10, 12, EqualizerBand.QFromOctaves(1));
        var filter = band.Digital(48000, 40);
        var half = RationalMath.Pow(10, new Rational(6, 20), 40);
        var root = RationalMath.Sqrt(2, 40);
        Close(half, Magnitude(filter, 10 * root, 48000, 30), 4);
        Close(half, Magnitude(filter, 10 / root, 48000, 30), 4);
        Close(RationalMath.Sqrt(2, 30), EqualizerBand.QFromOctaves(1).Evaluate(30), 25);
    }

    [Fact]
    public void CascadeIsTheProduct()
    {
        EqualizerBand[] bands = [EqualizerBand.Peaking(1000, 3, 1), EqualizerBand.Notch(3000, 5)];
        var both = Equalizer.Digital(bands, 48000, 40);
        Assert.Equal(4, both.Order);
        var product = Magnitude(bands[0].Digital(48000, 40), 500, 48000, 30) * Magnitude(bands[1].Digital(48000, 40), 500, 48000, 30);
        Close(product, Magnitude(both, 500, 48000, 30), 25);
        Assert.Equal(2, Equalizer.Digital(bands, 48000).Sections.Count);
    }

    [Fact]
    public void AnalogFunctionKeepsLettersAndListsTheirConditions()
    {
        var q = Expression.Variable("Q");
        var band = EqualizerBand.BandPass(1000, q);
        Assert.Equal(["Q > 0"], band.Requirements);
        var s = Expression.Variable("s");
        // at s = 0 a band-pass is 0
        Assert.Equal(Rational.Zero, band.AnalogTransfer(s).Evaluate(30, ("s", 0), ("Q", 2)));
    }

    [Fact]
    public void InvalidParametersAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EqualizerBand.Notch(1000, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => EqualizerBand.Notch(-1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => EqualizerBand.Peaking(1000, 1000, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => EqualizerBand.Notch(24000, 1).Digital(48000, 30));
        Assert.Throws<ArgumentOutOfRangeException>(() => EqualizerBand.Notch(1000, 1).Digital(48000, 501));
    }

    [Fact]
    public void LargestAccuracyWorks()
    {
        var f = EqualizerBand.Peaking(1000, 6, 1).Digital(48000, 500);
        Close(1, f.DcGain!.Value, 480);
    }
}
