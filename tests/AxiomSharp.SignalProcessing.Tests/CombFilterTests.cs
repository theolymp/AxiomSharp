using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.SignalProcessing.Tests;

public class CombFilterTests
{
    [Fact]
    public void NotchesAndPeaks()
    {
        var comb = new CombFilter(new Rational(1, 1000));
        Assert.Equal([500, 1500, 2500], comb.NotchFrequencies(2500));
        Assert.Equal([0, 1000, 2000], comb.PeakFrequencies(2500));
        Assert.All(comb.NotchFrequencies(2500), f => Assert.Equal(0, comb.Magnitude(f).Evaluate(30).ToDouble(), 1e-12));
        Assert.All(comb.PeakFrequencies(2500), f => Assert.Equal(2, comb.Magnitude(f).Evaluate(30).ToDouble(), 1e-12));
        var inverted = new CombFilter(new Rational(1, 1000), new Rational(-1, 2));
        Assert.Equal([0, 1000], inverted.NotchFrequencies(1000));
        Assert.Equal([500], inverted.PeakFrequencies(1000));
        Assert.Equal(new Rational(1, 2), inverted.NotchMagnitude);
        Assert.Equal(new Rational(3, 2), inverted.PeakMagnitude);
        Assert.Empty(comb.NotchFrequencies(100));
    }

    [Fact]
    public void DigitalFilterAgreesWithTheFormula()
    {
        var comb = new CombFilter(new Rational(1, 1000), new Rational(1, 2));
        var filter = comb.Digital(8000);
        var response = filter.ResponseAt(RationalMath.Pi(40) / 16, 30); // 250 Hz at 8 kHz is pi/16
        Assert.Equal(comb.Magnitude(250).Evaluate(30).ToDouble(),
            Math.Sqrt((response.Re * response.Re + response.Im * response.Im).ToDouble()), 1e-12);
        Assert.Throws<ArgumentException>(() => comb.Digital(44100));
        Assert.Throws<ArgumentException>(() => comb.Digital(96000));
    }

    [Fact]
    public void SpeakersAreDelayedToTheFarthest()
    {
        var delays = SpeakerAlignment.Align([2, new Rational(3343, 1000)], 343, 48000);
        Assert.Equal(new Rational(1343, 1000) / 343, delays[0].Delay);
        Assert.Equal(delays[0].Delay * 48000, delays[0].Samples);
        Assert.Equal(188, delays[0].WholeSamples);
        Assert.Equal((188 - delays[0].Samples) / 48000, delays[0].Residual);
        Assert.Equal(Rational.Zero, delays[1].Delay);
        Assert.Throws<ArgumentOutOfRangeException>(() => SpeakerAlignment.Align([-1], 343, 48000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombFilter(1, 0));
    }
}
