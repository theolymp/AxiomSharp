using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.SignalProcessing.Tests;

public class AudioReviewTests
{
    private static Rational Sum(AxiomSharp.Core.Algebra.Polynomial<Rational> p, int sign)
    {
        var sum = Rational.Zero;
        for (int k = 0; k <= p.Degree; k++)
        {
            sum += k % 2 == 0 || sign > 0 ? p[k] : -p[k];
        }

        return sum;
    }

    [Theory]
    [InlineData(20)]
    [InlineData(100)]
    public void LowCrossoversKeepGainAndStabilityWithFewDigits(int frequency)
    {
        foreach (var order in new[] { 1, 2, 3, 4, 5, 7, 8 })
        {
            var crossover = order % 2 == 0 ? CrossoverNetwork.LinkwitzRiley(order, frequency) : CrossoverNetwork.Butterworth(order, frequency);
            var (low, high) = crossover.Digital(48000, 5);
            Assert.True(low.IsStable, $"order {order}");
            Assert.True(high.IsStable, $"order {order}");
            Assert.Equal(1, (Sum(low.Numerator, 1) / Sum(low.Denominator, 1)).ToDouble(), 1e-3);
            Assert.Equal(1, Math.Abs((Sum(high.Numerator, -1) / Sum(high.Denominator, -1)).ToDouble()), 1e-3);
        }
    }

    [Theory]
    [InlineData(20)]
    [InlineData(100)]
    public void LowEqualiserBandsKeepGainAndStabilityWithFewDigits(int frequency)
    {
        var f = EqualizerBand.LowPass(frequency).Digital(48000, 5);
        Assert.True(f.IsStable);
        Assert.Equal(1, (Sum(f.Numerator, 1) / Sum(f.Denominator, 1)).ToDouble(), 1e-3);
        var cascade = Equalizer.Digital([EqualizerBand.LowPass(frequency), EqualizerBand.LowPass(frequency)], 48000, 5);
        Assert.True(cascade.IsStable);
        Assert.Equal(1, (Sum(cascade.Numerator, 1) / Sum(cascade.Denominator, 1)).ToDouble(), 1e-3);
    }

    [Fact]
    public void ThirtyTwoLowBandsKeepTheGainAtDc()
    {
        var bands = Enumerable.Range(0, 32).Select(i => EqualizerBand.LowPass(20 + i)).ToArray();
        var f = Equalizer.Digital(bands, 48000, 5);
        Assert.Equal(1, (Sum(f.Numerator, 1) / Sum(f.Denominator, 1)).ToDouble(), 1e-3);
    }

    private static ExactPowerSpectrum Tones(params (int Bin, double Amplitude)[] tones)
    {
        const int N = 128;
        var x = new double[N];
        for (int i = 0; i < N; i++)
        {
            x[i] = tones.Sum(t => t.Amplitude * Math.Sin(2 * Math.PI * t.Bin * i / N));
        }

        return SpectralEstimation.Periodogram(Sequence.From(x.Select(v => Rational.FromDouble(v, 0))), N);
    }

    [Fact]
    public void ProductBandsThatHoldASignalToneAreRejected()
    {
        var spectrum = Tones((10, 1), (30, 1));
        Assert.Throws<ArgumentException>(() => Intermodulation.Smpte(spectrum, 10, 30, 2, 1));
        Assert.Throws<ArgumentException>(() => Intermodulation.DifferenceFrequency(Tones((10, 1), (20, 1)), 10, 20, 1));
        Assert.Throws<ArgumentException>(() => Intermodulation.DifferenceFrequency(Tones((10, 1), (20, 1)), 20, 10, 1));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(12)]
    public void NearlyUnclippedSineKeepsItsDigits(int nines)
    {
        var tone = Distortion.OfClippedSine(1 - new Rational(1, System.Numerics.BigInteger.Pow(10, nines)));
        foreach (var value in new[] { tone.ThdRelativeToFundamental, tone.ThdDecibels!, tone.SinadDecibels!, tone.EffectiveNumberOfBits! })
        {
            // the value at 15 digits against a much more accurate one
            var error = Rational.Abs(value.Evaluate(15) - value.Evaluate(80));
            Assert.True(error < new Rational(1, System.Numerics.BigInteger.Pow(10, 13)), $"{nines}: {error.ToDouble()}");
        }

        // for phi = arccos c the distortion power is 4 phi^5 / (15 pi) to first order, the signal power 1/2
        var phi = Math.Sqrt(2 * Math.Pow(10, -nines));
        var expected = Math.Sqrt(8 * Math.Pow(phi, 5) / (15 * Math.PI));
        Assert.Equal(1, tone.ThdRelativeToFundamental.Evaluate(30).ToDouble() / expected, 1e-2);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void CombMagnitudeNextToANotchKeepsItsDigits(int gain)
    {
        var comb = new CombFilter(new Rational(1, 1000), gain);
        var notch = gain > 0 ? 500 : 1000;
        foreach (var e in new[] { 7, 12 })
        {
            // |H| = 2 sin(pi d tau) at the distance d from the notch
            var f = notch + new Rational(1, System.Numerics.BigInteger.Pow(10, e));
            var error = comb.Magnitude(f).Evaluate(15).ToDouble() - (2 * Math.Sin(Math.PI * Math.Pow(10, -e - 3)));
            Assert.Equal(0, error, 2e-15);
        }
    }

    [Fact]
    public void SymbolicFrequenciesReportTheNyquistCondition()
    {
        var f = Expression.Variable("f");
        const string Expected = "f < 24000";
        Assert.Contains(Expected, EqualizerBand.LowPass(f).Digital(48000).Requirements);
        Assert.Contains(Expected, Equalizer.Digital([EqualizerBand.LowPass(f)], 48000).Requirements);
        var (low, high) = CrossoverNetwork.LinkwitzRiley(2, f).Digital(48000);
        Assert.Contains(Expected, low.Requirements);
        Assert.Contains(Expected, high.Requirements);
        Assert.Contains("f > 0", low.Requirements);
        Assert.Empty(EqualizerBand.LowPass(100).Digital(48000).Requirements);
    }

    [Fact]
    public void OverlapFrequencyNeedsAPositiveReverberationTime()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RoomAcoustics.OverlapFrequency(100, -1, 343));
        Assert.Throws<ArgumentOutOfRangeException>(() => RoomAcoustics.OverlapFrequency(100, 0, 343));
    }

    [Fact]
    public void EffectiveBitsCanBeReferredToFullScale()
    {
        // tone of amplitude 1/2 at full scale 1: 20 log10 2 dB, one bit, more than for the tone itself
        var tone = Distortion.FromAmplitudes([new Rational(1, 2)], new Rational(1, 1000));
        var own = tone.EffectiveNumberOfBits!.Evaluate(30).ToDouble();
        Assert.Equal(own + 1, tone.EffectiveNumberOfBitsAtFullScale(1)!.Evaluate(30).ToDouble(), 1e-12);
        Assert.Throws<ArgumentOutOfRangeException>(() => tone.EffectiveNumberOfBitsAtFullScale(0));
        Assert.Null(Distortion.FromAmplitudes([1]).EffectiveNumberOfBitsAtFullScale(1));
    }

    [Fact]
    public void OneBitSineIsFarFromTheUniformErrorModel()
    {
        // the figure quoted on the module page: mean squares over one period of a full-scale sine
        const int N = 100_000;
        var quantizer = Quantizer.OfBits(1);
        double signal = 0, noise = 0;
        for (int i = 0; i < N; i++)
        {
            var x = Math.Sin(2 * Math.PI * (i + 0.5) / N);
            var error = quantizer.Quantize(Rational.FromDouble(x, 0)).ToDouble() - x;
            signal += x * x;
            noise += error * error;
        }

        Assert.Equal(2.49, 10 * Math.Log10(signal / noise), 5e-3);
        Assert.Equal(7.78, Quantizer.SineSnr(1).ToDouble(), 5e-3);
    }

    [Fact]
    public void EmptySegmentsAreOmitted()
    {
        var segments = DynamicsCurve.Expander(-40, 2, knee: 10).WithRange(5).Segments(Expression.Variable("x"));
        Assert.All(segments, s => Assert.True(s.From is null || s.To is null || s.From < s.To));
        Assert.Equal(3, segments.Count);
        Assert.Equal(segments[0].To, segments[1].From);
    }

    // t = tan(pi f / fs): 1/1000 is about 15 Hz at 48 kHz. A low-pass has the gain 1 at z = 1.
    [Theory]
    [InlineData(1000)]
    [InlineData(100000)]
    public void ExactLowPassSectionsKeepGainAndStabilityWithFewDigits(int inverse)
    {
        foreach (var order in new[] { 1, 2, 5, 8 })
        {
            var filter = ChebyshevII.Sections(order, 40, new Rational(1, inverse)).ToFilter(6);
            Assert.True(filter.IsStable, $"order {order}");
            Assert.Equal(1, (Sum(filter.Numerator, 1) / Sum(filter.Denominator, 1)).ToDouble(), 1e-4);
        }
    }

    // The band sections have the order 4, their poles lie close to the unit circle at the centre c^2 = t1 t2,
    // where a Chebyshev filter of odd order has the gain 1.
    [Fact]
    public void NarrowBandSectionsKeepGainAndStabilityWithFewDigits()
    {
        Rational lower = new(1, 1000), upper = new(1001, 1000000);
        var filter = ChebyshevI.BandSections(3, 1, lower, upper, stop: false).ToFilter(6);
        Assert.True(filter.IsStable);
        var centre = Rational.FromDouble(2 * Math.Atan(Math.Sqrt(lower.ToDouble() * upper.ToDouble())));
        var response = filter.ResponseAt(centre, 40);
        Assert.Equal(1, ((response.Re * response.Re) + (response.Im * response.Im)).ToDouble(), 1e-3);
    }
}
