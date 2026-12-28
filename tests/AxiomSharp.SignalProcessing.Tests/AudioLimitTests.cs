using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using Xunit;

namespace AxiomSharp.SignalProcessing.Tests;

public class AudioLimitTests
{
    [Fact]
    public void AWholeNumberAsTuningIsTheTuning()
    {
        // note 69 is A4 itself, note 57 one octave lower
        Assert.Equal(432.0, PitchScales.MidiFrequency(69, 432).Evaluate(EvaluationContext.Empty).ToDouble());
        Assert.Equal((Rational)216, PitchScales.MidiFrequency(57, 432, 10));
    }

    [Fact]
    public void TheLargestNumberOfDigitsIsAccepted()
    {
        // a power ratio of 4 is a sample factor of 2; sqrt(3/5) * 10^(4/20) = 1.22765... V
        Assert.Equal(2, new LoudnessUnits(Levels.Power(4)).SampleFactor(500).ToDouble(), 1e-12);
        Assert.Equal(1.2276530, Levels.VoltsFromDbu(4, 500).ToDouble(), 1e-6);
        Assert.Equal(KWeighting.PowerGain(997, 44100, 30).ToDouble(), KWeighting.PowerGain(997, 44100, 500).ToDouble(), 1e-12);
        Assert.Throws<ArgumentOutOfRangeException>(() => new LoudnessUnits(Levels.Power(4)).SampleFactor(501));
        Assert.Throws<ArgumentOutOfRangeException>(() => Levels.PowerRatio(3, 501));
        Assert.Throws<ArgumentOutOfRangeException>(() => KWeighting.PowerGain(997, 44100, 0));
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ChannelWeightsMustBeFiniteAndNotNegative(double weight) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => LoudnessMeter.Measure([new double[48000]], 48000, [weight]));

    [Theory]
    [InlineData(4000, -0.04)]
    [InlineData(10000, -1.2)]
    [InlineData(16000, -6.4)]
    public void TheDigitalAWeightingFallsBelowTheAnalogCurve(int frequency, double expected)
    {
        // the bilinear transform reads the analog curve at (fs/pi) tan(pi f/fs): 4094, 11724 and 26464 Hz
        var digital = Weighting.Digital(FrequencyWeighting.A, 48000).ResponseAt(2 * Math.PI * frequency / 48000);
        var analog = Weighting.Gain(FrequencyWeighting.A, frequency).ToDouble();
        Assert.InRange(20 * Math.Log10(digital.Magnitude) - analog, expected - 0.05, expected + 0.05);
    }

    [Theory]
    [InlineData(16000, 0.09)]
    [InlineData(8000, 0.21)]
    public void LowSampleRatesReadSlightlyHigher(int sampleRate, double expected)
    {
        var ratio = KWeighting.PowerGain(200, sampleRate) / KWeighting.PowerGain(200, 48000);
        Assert.InRange(10 * Math.Log10(ratio.ToDouble()), expected - 0.02, expected + 0.02);
    }
}
