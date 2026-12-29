using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.SignalProcessing.Tests;

public class DistortionTests
{
    private static double Value(Expression? e) => e!.Evaluate(30).ToDouble();

    [Fact]
    public void AmplitudesGiveTheDefinitions()
    {
        // fundamental 1, third harmonic 3/4, noise 0: S = 1/2, D = 9/32, so THD_F = 3/4 and THD_total = 3/5
        var tone = Distortion.FromAmplitudes([1, 0, new Rational(3, 4)]);
        Assert.Equal(new Rational(3, 4), tone.ThdRelativeToFundamental.Evaluate(30));
        Assert.Equal(new Rational(3, 5), tone.ThdRelativeToTotal.Evaluate(30));
        Assert.Equal(new Rational(3, 5), tone.ThdPlusNoiseRelativeToTotal.Evaluate(30));
        Assert.Null(tone.SnrDecibels);
        Assert.Equal(10 * Math.Log10(16.0 / 9), Value(tone.SinadDecibels), 1e-12);
    }

    [Fact]
    public void NoiseEntersSnrAndSinadOnly()
    {
        var tone = Distortion.FromMeanSquares(1, new Rational(1, 100), new Rational(1, 1000));
        Assert.Equal(30, Value(tone.SnrDecibels), 1e-12);
        Assert.Equal(-20, Value(tone.ThdDecibels), 1e-12);
        Assert.Equal(10 * Math.Log10(1 / 0.011), Value(tone.SinadDecibels), 1e-12);
        Assert.Equal((10 * Math.Log10(1 / 0.011) - 10 * Math.Log10(1.5)) / (20 * Math.Log10(2)), Value(tone.EffectiveNumberOfBits), 1e-12);
        var clean = Distortion.FromMeanSquares(1, 0);
        Assert.Null(clean.SinadDecibels);
        Assert.Null(clean.EffectiveNumberOfBits);
        Assert.Equal(Rational.Zero, clean.ThdRelativeToFundamental.Evaluate(10));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 4)]
    [InlineData(1, 10)]
    public void ClippedSineAgreesWithNumericalIntegration(int n, int d)
    {
        var c = (double)n / d;
        const int Points = 20000;
        double square = 0, b1 = 0, b3 = 0, b5 = 0;
        for (int i = 0; i < Points; i++)
        {
            var t = 2 * Math.PI * (i + 0.5) / Points;
            var y = Math.Clamp(Math.Sin(t), -c, c);
            square += y * y / Points;
            b1 += 2 * y * Math.Sin(t) / Points;
            b3 += 2 * y * Math.Sin(3 * t) / Points;
            b5 += 2 * y * Math.Sin(5 * t) / Points;
        }

        var level = new Rational(n, d);
        Assert.Equal(b1, Value(Distortion.ClippedSineHarmonic(level, 1)), 1e-6);
        Assert.Equal(b3, Value(Distortion.ClippedSineHarmonic(level, 3)), 1e-6);
        Assert.Equal(b5, Value(Distortion.ClippedSineHarmonic(level, 5)), 1e-6);
        var tone = Distortion.OfClippedSine(level);
        Assert.Equal(Math.Sqrt(square - b1 * b1 / 2) / Math.Sqrt(b1 * b1 / 2), Value(tone.ThdRelativeToFundamental), 1e-6);
        Assert.Equal(Rational.Zero, Distortion.OfClippedSine(1).ThdRelativeToFundamental.Evaluate(20));
    }

    [Fact]
    public void PolynomialShaperIsExact()
    {
        // x + x^3 with amplitude 1: sin + (3 sin - sin 3t)/4 = 7/4 sin - 1/4 sin 3t
        var tone = Distortion.OfPolynomialShaper([0, 1, 0, 1], 1);
        Assert.Equal(new Rational(1, 7), tone.ThdRelativeToFundamental.Evaluate(30));
        // x^2 adds a second harmonic of amplitude 1/2
        var even = Distortion.OfPolynomialShaper([5, 1, 1], 1);
        Assert.Equal(new Rational(1, 2), even.ThdRelativeToFundamental.Evaluate(30));
        Assert.Throws<ArgumentException>(() => Distortion.OfPolynomialShaper([0, 0, 1], 1));
    }

    [Fact]
    public void SpectrumOfTwoSines()
    {
        const int N = 64;
        var x = new double[N];
        for (int i = 0; i < N; i++)
        {
            x[i] = Math.Sin(2 * Math.PI * 5 * i / N) + 0.01 * Math.Sin(2 * Math.PI * 10 * i / N);
        }

        var tone = Distortion.FromSpectrum(SpectralEstimation.Periodogram(x, N), 5, 4, 0.5);
        Assert.Equal(0.01, Value(tone.ThdRelativeToFundamental), 1e-9);
        var exact = SpectralEstimation.Periodogram(Sequence.From(x.Select(v => Rational.FromDouble(v, 0))), N);
        Assert.Equal(0.01, Value(Distortion.FromSpectrum(exact, 5, 4, new Rational(1, 2)).ThdRelativeToFundamental), 1e-9);
    }

    [Fact]
    public void IntermodulationDefinitions()
    {
        // one order with sidebands 3/100 and 1/100 on a tone of amplitude 1
        Assert.Equal(new Rational(1, 25), Intermodulation.Smpte(1, [(new Rational(3, 100), new Rational(1, 100))]).Evaluate(30));
        Assert.Equal(new Rational(1, 100), Intermodulation.DifferenceFrequency(1, 1, new Rational(1, 50)));

        // the same from spectra: low tone 4 (amplitude 4), high tone 20 (amplitude 1), sidebands 16 and 24
        const int N = 64;
        var x = new double[N];
        for (int i = 0; i < N; i++)
        {
            double S(int k) => Math.Sin(2 * Math.PI * k * i / N);
            x[i] = 4 * S(4) + S(20) + 0.03 * S(16) + 0.01 * S(24);
        }

        var spectrum = SpectralEstimation.Periodogram(Sequence.From(x.Select(v => Rational.FromDouble(v, 0))), N);
        Assert.Equal(0.04, Value(Intermodulation.Smpte(spectrum, 4, 20, 1, 1)), 1e-9);
        // f2 - f1 = 16 carries 3/100, the tones 4 and 1
        Assert.Equal(3.0 / 500, Value(Intermodulation.DifferenceFrequency(spectrum, 20, 4, 1)), 1e-9);
    }

    [Fact]
    public void InvalidInputsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Distortion.FromAmplitudes([0]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Distortion.FromAmplitudes([1, -1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Distortion.OfClippedSine(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => Distortion.FromSpectrum(new PowerSpectrum([0, 1], [1, double.NaN]), 1, 2, 0));
    }
}
