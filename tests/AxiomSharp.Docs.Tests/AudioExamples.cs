using AxiomSharp.Audio;
using AxiomSharp.Units.Quantities;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Docs.Tests;

// the class, not the namespace AxiomSharp.Dynamics
using Dynamics = AxiomSharp.SignalProcessing.Dynamics;

/// <summary>Samples for the audio sections of docs/modules/signal-processing.md.</summary>
public class AudioExamples
{
    [Fact]
    public void ParametricEqualiser()
    {
        #region Equalizer
        var bell = EqualizerBand.Peaking(1000, 6, 2);              // +6 dB at 1 kHz, Q = 2
        var wide = EqualizerBand.Peaking(1000, 6, EqualizerBand.QFromOctaves(1));   // one octave: Q = sqrt 2
        var h = bell.AnalogTransfer(Expression.Variable("s"));     // exact, with pi symbolic
        var sections = bell.Digital(48000);                        // exact biquad in tan(pi/48)
        var filter = bell.Digital(48000, 30);                      // coefficients with 30 decimals
        var cascade = Equalizer.Digital([EqualizerBand.LowShelf(100, -3), bell], 48000, 30);
        var centre = bell.CentreGain.Evaluate(20);                 // 10^(6/20), proven for every Q
        var proven = Equalizer.ProveCentreGain(EqualizerShape.Peaking);
        #endregion

        Assert.True(proven);
        Assert.Single(sections.Sections);
        Assert.Equal(2, filter.Order);
        Assert.Equal(4, cascade.Order);
        Assert.NotNull(h);
        Assert.Equal(1.99526231496888, centre.ToDouble(), 1e-12);
        Assert.Equal(Math.Sqrt(2), wide.Q.Evaluate(20).ToDouble(), 1e-12);
        var response = filter.ResponseAt(2 * RationalMath.Pi(40) / 48, 30);
        var squared = response.Re * response.Re + response.Im * response.Im;
        Assert.Equal(centre.ToDouble(), Math.Sqrt(squared.ToDouble()), 1e-12);
    }


    [Fact]
    public void Crossovers()
    {
        #region Crossover
        var lr4 = CrossoverNetwork.LinkwitzRiley(4, 2000);
        var allPass = lr4.IsSumAllPass();                  // true, proven
        var (low, high) = lr4.Digital(48000, 30);          // add the two outputs
        var lr2 = CrossoverNetwork.LinkwitzRiley(2, 2000);        // needs the inverted high-pass
        var inverted = lr2.HighPassInverted;               // true
        var wrong = lr2.IsSumAllPass(invertHighPass: false);   // false: a notch at 2 kHz
        #endregion

        Assert.True(allPass);
        Assert.True(inverted);
        Assert.False(wrong);
        var sum = (low + high).ResponseAt(2 * RationalMath.Pi(40) * 3000 / 48000, 25);
        Assert.Equal(1.0, (sum.Re * sum.Re + sum.Im * sum.Im).ToDouble(), 1e-12);
    }


    [Fact]
    public void DynamicsCurves()
    {
        #region Dynamics
        var comp = DynamicsCurve.Compressor(threshold: -20, ratio: 4, knee: 6, makeupGain: 3);
        var output = comp.Output(-8);                       // -14 dB: 12 dB over become 3, plus 3 dB
        var gainAtThreshold = comp.Gain(-20);               // 39/16 dB, inside the knee
        var pieces = comp.Segments(Expression.Variable("x"));
        var gate = DynamicsCurve.Expander(-50, 10, knee: 4).WithRange(60);
        var closed = gate.Output(-90);                      // -150 dB
        var alpha = Dynamics.SmoothingCoefficient(new Rational(1, 100), 48000, 30);   // e^(-1/480)
        var samples = comp.Apply([0.1, 0.9, 0.9, 0.1], 48000, attack: 0.001, release: 0.1);
        double[] signal = [0.1, 0.9, 0.9, 0.1];             // sample rate and times with units
        var envelope = comp.Apply(signal, 48.Kilohertz(), 5.Milliseconds(), 100.Milliseconds());
        #endregion

        Assert.Equal(comp.Apply(signal, 48000, attack: 0.005, release: 0.1), envelope);

        Assert.Equal(-14, output);
        Assert.Equal(new Rational(39, 16), gainAtThreshold);
        Assert.Equal(3, pieces.Count);
        Assert.Equal(-150, closed);
        Assert.Equal(Math.Exp(-1.0 / 480), alpha.ToDouble(), 1e-12);
        Assert.Equal(4, samples.Length);
    }


    [Fact]
    public void DistortionMeasures()
    {
        #region Distortion
        var tone = Distortion.FromAmplitudes([1, 0, new Rational(3, 4)]);
        var thdF = tone.ThdRelativeToFundamental.Evaluate(30);      // 3/4
        var thdR = tone.ThdRelativeToTotal.Evaluate(30);            // 3/5
        var clipped = Distortion.OfClippedSine(new Rational(1, 2)); // closed form with pi and asin
        var cubic = Distortion.OfPolynomialShaper([0, 1, 0, 1], 1); // x + x^3: THD 1/7
        var smpte = Intermodulation.Smpte(1, [(new Rational(3, 100), new Rational(1, 100))]);
        var bits = Distortion.FromAmplitudes([new Rational(1, 2)], new Rational(1, 1000))
            .EffectiveNumberOfBitsAtFullScale(1)!.Evaluate(30);    // one bit more than referred to the tone
        #endregion
        Assert.Equal(9.17, bits.ToDouble(), 5e-3);

        Assert.Equal(new Rational(3, 4), thdF);
        Assert.Equal(new Rational(3, 5), thdR);
        Assert.InRange(clipped.ThdRelativeToFundamental.Evaluate(30).ToDouble(), 0.2, 0.3);
        Assert.Equal(new Rational(1, 7), cubic.ThdRelativeToFundamental.Evaluate(30));
        Assert.Equal(new Rational(1, 25), smpte.Evaluate(30));
    }


    [Fact]
    public void QuantisationAndDither()
    {
        #region Quantization
        var pcm = Quantizer.OfBits(16);
        var y = pcm.Quantize(new Rational(1, 3));                  // 10923/32768
        var snr = Quantizer.SineSnr(16).Evaluate(10);              // 98.09... dB
        var total = pcm.TotalErrorPower(DitherKind.Triangular);    // q^2/4
        var shaper = new NoiseShaper(2, -1);                       // noise transfer (1 - z^-1)^2
        var gain = shaper.NoisePowerGain;                          // 6
        var (output, error) = shaper.Apply(Sequence.Of(new Rational(1, 3), new Rational(1, 7)), pcm);
        #endregion

        Assert.Equal(new Rational(10923, 32768), y);
        Assert.Equal(98.09, snr!.Value.ToDouble(), 1e-2);
        Assert.Equal(pcm.Step * pcm.Step / 4, total);
        Assert.Equal(6, gain);
        Assert.Equal(output[1] - new Rational(1, 7), error[1] - 2 * error[0]);
    }


    [Fact]
    public void RoomAcousticsBasics()
    {
        #region Rooms
        var room = new RectangularRoom(5, 4, new Rational(5, 2));
        RoomSurface[] surfaces = [new(room.SurfaceArea, new Rational(1, 5))];
        var c = RoomAcoustics.SpeedOfSound;                                  // 343
        var t = RoomAcoustics.Eyring(room.Volume, surfaces, c);              // exact expression with logarithms
        var modes = room.Modes(100, c);                                      // first: (1,0,0) at 34.3 Hz
        var distance = RoomAcoustics.CriticalDistance(2, RoomAcoustics.AbsorptionArea(surfaces));
        var delay = RoomAcoustics.Delay(new Rational(343, 100), c);          // 1/100 s
        #endregion

        Assert.InRange(t.Evaluate(20).ToDouble(), 0.4, 0.5);
        Assert.Equal(34.3, modes[0].Frequency.Evaluate(20).ToDouble(), 1e-12);
        Assert.InRange(distance.Evaluate(20).ToDouble(), 0.8, 1);
        Assert.Equal(new Rational(1, 100), delay);
    }


    [Fact]
    public void CombAndAlignment()
    {
        #region Comb
        var comb = new CombFilter(delaySeconds: new Rational(1, 1000));
        var notches = comb.NotchFrequencies(2000);                  // 500, 1500
        var speakers = SpeakerAlignment.Align([2, new Rational(3343, 1000)], 343, 48000);
        var samples = speakers[0].WholeSamples;                     // 188
        #endregion

        Assert.Equal([500, 1500], notches);
        Assert.Equal(188, samples);
    }

    [Fact]
    public void RoomAndCombWithQuantities()
    {
        #region RoomUnits
        var room = new RectangularRoom(5.Meters(), 400.Centimeters(), 3.Meters());   // plain numbers are metres
        var modes = room.Modes(100.Hertz(), 343.MetersPerSecond());
        var delay = RoomAcoustics.Delay(3.43.Meters(), 343.MetersPerSecond());       // 1/100 s
        var comb = new CombFilter(1.Milliseconds());
        var notches = comb.NotchFrequencies(2.Kilohertz());                          // 500, 1500
        #endregion

        Assert.Equal(60, room.Volume);
        Assert.NotEmpty(modes);
        Assert.Equal(new Rational(1, 100), delay.As(DurationUnit.Second));
        Assert.Equal([500, 1500], notches);
    }

    [Fact]
    public void TimesAndFrequenciesWithUnits()
    {
        #region Units
        var tone = ToneGenerator.Sine(48.Kilohertz(), 48000, 440.Hertz());
        var echo = new DelayEffect<double>(48000, 250.Milliseconds(), maxSeconds: 1.Seconds());
        var chorus = ModulatedDelays.Chorus<double>(48000, 1.5.Hertz());
        var limiter = new LookAheadLimiter<double>(48000, -1, 5.Milliseconds(), 50.Milliseconds());

        Assert.Equal((Rational)48000, tone.SampleRate);
        Assert.Equal((Rational)12000, echo.DelaySamples);
        Assert.Equal(new Rational(3, 2), chorus.Rate);
        #endregion
    }
}
