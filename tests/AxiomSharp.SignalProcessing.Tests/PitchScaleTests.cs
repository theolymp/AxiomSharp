using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using Xunit;

namespace AxiomSharp.SignalProcessing.Tests;

public class PitchScaleTests
{
    private static double Value(Expression e) => e.Evaluate(EvaluationContext.Empty).ToDouble();

    [Fact]
    public void Intervals()
    {
        Assert.Equal(1200, Value(PitchScales.Cents(440, 880)));
        Assert.Equal((Rational)(-2400), PitchScales.Cents(440, 110, 10));
        Assert.Equal(1200 * Math.Log2(1.5), Value(PitchScales.Cents(2, 3)), 1e-9);
        Assert.Equal(1200 * Math.Log2(1.5), PitchScales.Cents(2, 3, 30).ToDouble(), 1e-11);
        Assert.Equal(Math.Log2(10), Value(PitchScales.Octaves(1, 10)), 1e-12);
        Assert.Throws<ArgumentOutOfRangeException>(() => PitchScales.Cents(0, 1));
    }

    [Fact]
    public void MidiNotes()
    {
        Assert.Equal((Rational)440, PitchScales.MidiFrequency(69, 440, 10));
        Assert.Equal((Rational)220, PitchScales.MidiFrequency(57, 440, 10));
        Assert.Equal(440 * Math.Pow(2, -9 / 12.0), PitchScales.MidiFrequency(60, 440, 30).ToDouble(), 1e-10);
        Assert.Equal(432 * Math.Pow(2, 1 / 12.0), Value(PitchScales.MidiFrequency(70, 432)), 1e-9);
        Assert.Throws<ArgumentOutOfRangeException>(() => PitchScales.MidiFrequency(128));
    }

    [Fact]
    public void MelAndBark()
    {
        Assert.Equal(2595 * Math.Log10(1 + 1000 / 700.0), PitchScales.Mel(1000, 30).ToDouble(), 1e-10);
        Assert.Equal(1000, PitchScales.FrequencyFromMel(PitchScales.Mel(1000, 30), 20).ToDouble(), 1e-12);
        Assert.Equal(26.81 * 1000 / 2960 - 0.53, PitchScales.Bark(1000).ToDouble(), 1e-12);
        Assert.Equal((Rational)1000, PitchScales.FrequencyFromBark(PitchScales.Bark(1000)));
        Assert.Equal((Rational)0, PitchScales.FrequencyFromBark(new Rational(-53, 100)));
        Assert.Throws<ArgumentOutOfRangeException>(() => PitchScales.Bark(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PitchScales.FrequencyFromBark(27));
    }
}
