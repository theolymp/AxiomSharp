using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using Xunit;

namespace AxiomSharp.SignalProcessing.Tests;

public class OctaveBandTests
{
    private static double Value(Expression e) => e.Evaluate(EvaluationContext.Empty).ToDouble();

    [Fact]
    public void MidFrequenciesEdgesAndLabels()
    {
        var reference = OctaveBand.At(BandWidth.ThirdOctave, 0);
        Assert.Equal(1000, Value(reference.Mid), 1e-9);
        Assert.Equal(1000 * Math.Pow(10, -0.05), Value(reference.Lower), 1e-9);
        Assert.Equal(1000 * Math.Pow(10, 0.05), Value(reference.Upper), 1e-9);
        var octave = OctaveBand.At(BandWidth.Octave, 1);
        Assert.Equal(1000 * Math.Pow(10, 0.3), Value(octave.Mid), 1e-9);      // 1995.26 Hz, labelled 2000
        Assert.Equal((Rational)2000, octave.Nominal);
        // neighbouring bands share an edge
        Assert.Equal(Value(OctaveBand.At(BandWidth.ThirdOctave, 1).Lower), Value(reference.Upper), 1e-9);
        Rational[] labels = [new(63, 2), 40, 50, 63, 80, 100, 125, 160, 200, 250];
        Assert.Equal(labels, OctaveBand.Range(BandWidth.ThirdOctave, -15, -6).Select(b => b.Nominal));
        Assert.Equal("31.5 Hz", OctaveBand.At(BandWidth.Octave, -5).ToString());
        Assert.Equal(10, OctaveBand.Range(BandWidth.Octave, -5, 4).Count);
    }

    [Fact]
    public void ContainingIsExact()
    {
        Assert.Equal(0, OctaveBand.Containing(BandWidth.ThirdOctave, 1000).Index);
        // the upper edge of the 1 kHz third is 1122.0184543...
        Assert.Equal(0, OctaveBand.Containing(BandWidth.ThirdOctave, new Rational(11220184, 10000)).Index);
        Assert.Equal(1, OctaveBand.Containing(BandWidth.ThirdOctave, new Rational(11220185, 10000)).Index);
        Assert.Equal(-1, OctaveBand.Containing(BandWidth.Octave, 500).Index);
        Assert.False(OctaveBand.At(BandWidth.Octave, 0).Contains(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => OctaveBand.Containing(BandWidth.Octave, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => OctaveBand.At(BandWidth.Octave, 1000));
    }

    [Fact]
    public void BandLevelsAndTotal()
    {
        // one period of a 1 kHz sine at 4 kHz: all power in the 1 kHz bands
        var spectrum = SpectralEstimation.Periodogram(Sequence.Of(0, 1, 0, -1), 4000);
        var bands = OctaveBand.Range(BandWidth.Octave, -3, 1);
        var levels = spectrum.Bands(bands, 1);
        Assert.Equal(new Rational(1, 2), levels[3].MeanSquare);
        Assert.True(levels[0].Level.IsNegativeInfinity);
        Assert.Equal(-10 * Math.Log10(2), levels.Total(1).ToDouble(), 1e-12);
        var measured = SpectralEstimation.Periodogram(new double[] { 0, 1, 0, -1 }, 4000).BandMeanSquares(bands);
        Assert.Equal(0.5, measured[3], 1e-12);
        Assert.Equal(0.5, measured.Sum(), 1e-12);
        Assert.Throws<ArgumentOutOfRangeException>(() => spectrum.Bands(bands, 0));
    }
}
