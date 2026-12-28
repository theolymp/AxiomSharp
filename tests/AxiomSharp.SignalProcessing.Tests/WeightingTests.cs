using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using Xunit;

namespace AxiomSharp.SignalProcessing.Tests;

public class WeightingTests
{
    // second route: the analog function as a product of complex first-order factors
    private static double Magnitude(FrequencyWeighting w, double f)
    {
        var s = new Complex(0, f);
        double p1 = 20.598997, p2 = 107.65265, p3 = 737.86223, p4 = 12194.217, p5 = 158.48932;
        Complex h = w switch
        {
            FrequencyWeighting.A => s * s * s * s / ((s + p1) * (s + p1) * (s + p2) * (s + p3) * (s + p4) * (s + p4)),
            FrequencyWeighting.B => s * s * s / ((s + p1) * (s + p1) * (s + p5) * (s + p4) * (s + p4)),
            FrequencyWeighting.C => s * s / ((s + p1) * (s + p1) * (s + p4) * (s + p4)),
            _ => s * (s * s + 1039.6 * s + 1037918.48) / ((s + 282.7) * (s + 1160) * (s * s + 3424 * s + 9837328)),
        };
        return h.Magnitude;
    }

    [Theory]
    [InlineData(FrequencyWeighting.A)]
    [InlineData(FrequencyWeighting.B)]
    [InlineData(FrequencyWeighting.C)]
    [InlineData(FrequencyWeighting.D)]
    public void GainAgainstComplexProduct(FrequencyWeighting w)
    {
        Assert.Equal((Rational)1, Weighting.PowerGain(w, 1000));
        Assert.Equal((Rational)0, Weighting.Gain(w, 1000).Evaluate());
        Assert.True(Weighting.Gain(w, 0).IsNegativeInfinity);
        foreach (int f in new[] { 20, 100, 500, 4000, 10000, 20000 })
        {
            double expected = 20 * Math.Log10(Magnitude(w, f) / Magnitude(w, 1000));
            Assert.Equal(expected, Weighting.Gain(w, (Rational)f).ToDouble(), 1e-9);
            Assert.Equal(expected, Weighting.Gain(w, (double)f), 1e-9);
        }
    }

    [Fact]
    public void KnownBehaviourAndInput()
    {
        // usual rounded values: A(100 Hz) = -19.1 dB, A(20 kHz) = -9.3 dB, C(31.5 Hz) = -3.0 dB
        Assert.Equal(-19.1, Weighting.Gain(FrequencyWeighting.A, 100.0), 1e-1);
        Assert.Equal(-9.3, Weighting.Gain(FrequencyWeighting.A, 20000.0), 1e-1);
        Assert.Equal(-3.0, Weighting.Gain(FrequencyWeighting.C, 31.5), 1e-1);
        Assert.Equal((Rational)1, Weighting.PowerGain(FrequencyWeighting.Z, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Weighting.PowerGain(FrequencyWeighting.A, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Weighting.Digital(FrequencyWeighting.A, 2000));
        Assert.Throws<ArgumentOutOfRangeException>(() => Weighting.Apply(FrequencyWeighting.A, new double[4], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Weighting.Gain((FrequencyWeighting)9, (Rational)1));
    }

    [Theory]
    [InlineData(FrequencyWeighting.A)]
    [InlineData(FrequencyWeighting.B)]
    [InlineData(FrequencyWeighting.C)]
    [InlineData(FrequencyWeighting.D)]
    public void AnalogTransferOnTheRealAxis(FrequencyWeighting w)
    {
        var h = Weighting.AnalogTransfer(w, Expression.Variable("s"));
        // at s = 2 pi 1000 every factor is real: the same function in hertz, divided by its magnitude on the imaginary axis
        var value = h.Evaluate(("s", new Rational(628318530717959, 100000000000)));
        double x = 1000, p1 = 20.598997, p2 = 107.65265, p3 = 737.86223, p4 = 12194.217, p5 = 158.48932;
        double real = w switch
        {
            FrequencyWeighting.A => Math.Pow(x, 4) / (Math.Pow(x + p1, 2) * (x + p2) * (x + p3) * Math.Pow(x + p4, 2)),
            FrequencyWeighting.B => Math.Pow(x, 3) / (Math.Pow(x + p1, 2) * (x + p5) * Math.Pow(x + p4, 2)),
            FrequencyWeighting.C => x * x / (Math.Pow(x + p1, 2) * Math.Pow(x + p4, 2)),
            _ => x * (x * x + 1039.6 * x + 1037918.48) / ((x + 282.7) * (x + 1160) * (x * x + 3424 * x + 9837328)),
        };
        Assert.Equal(real / Magnitude(w, 1000), value.ToDouble(), 1e-9);
    }

    [Theory]
    [InlineData(FrequencyWeighting.A)]
    [InlineData(FrequencyWeighting.B)]
    [InlineData(FrequencyWeighting.C)]
    [InlineData(FrequencyWeighting.D)]
    public void DigitalFilterAndSections(FrequencyWeighting w)
    {
        var filter = Weighting.Digital(w, 48000, 30);
        double Gain(double f) => Math.Sqrt(filter.MagnitudeSquared().Evaluate(
            (Rational)Math.Cos(2 * Math.PI * f / 48000)).ToDouble());
        // exactly 1 at 1 kHz up to coefficient rounding, and the bilinear value g(f) = H(j fs/pi tan(pi f / fs))
        foreach (double f in new[] { 100.0, 1000, 6000 })
        {
            double warped = 48000 / Math.PI * Math.Tan(Math.PI * f / 48000);
            double warpedRef = 48000 / Math.PI * Math.Tan(Math.PI * 1000 / 48000);
            Assert.Equal(Magnitude(w, warped) / Magnitude(w, warpedRef), Gain(f), 1e-5);
        }

        // the floating-point cascade and the rational recursion give the same impulse response
        var impulse = new double[40];
        impulse[0] = 1;
        var exact = filter.ImpulseResponse(40);
        var cascade = Weighting.Apply(w, impulse, 48000);
        for (int n = 0; n < 40; n++)
        {
            Assert.Equal(exact[n].ToDouble(), cascade[n], 1e-9);
        }
    }

    [Fact]
    public void WeightedSpectrumAndTimeWeighting()
    {
        var spectrum = SpectralEstimation.Periodogram(Sequence.Of(0, 1, 0, -1), 4000);   // 1 kHz tone
        Assert.Equal(spectrum.BandMeanSquare(), spectrum.Weighted(FrequencyWeighting.A).BandMeanSquare());
        Assert.Equal(10 * Math.Log10(0.5), spectrum.TotalLevel(FrequencyWeighting.C, 1).ToDouble(), 1e-12);
        var measured = SpectralEstimation.Periodogram(new double[] { 0, 1, 0, -1 }, 4000);
        Assert.Equal(10 * Math.Log10(0.5), measured.TotalLevel(FrequencyWeighting.A, 1.0), 1e-9);
        Assert.Throws<ArgumentOutOfRangeException>(() => spectrum.TotalLevel(FrequencyWeighting.A, 0));

        // a unit step reaches 1 - 1/e of its final value after one time constant
        var x = new double[1000];
        Array.Fill(x, 1.0);
        var fast = ExponentialAveraging.MeanSquares(x, TimeWeighting.Fast, 8000);
        Assert.Equal(1 - Math.Exp(-1), fast[999], 1e-9);
        var filter = ExponentialAveraging.Filter(TimeWeighting.Fast, 8000, 30);
        Assert.Equal(fast[9], filter.StepResponse(10)[9].ToDouble(), 1e-12);
        Assert.Equal(Math.Exp(-1.0 / 8000), ExponentialAveraging.Pole(TimeWeighting.Slow, 8000)
            .Evaluate(EvaluationContext.Empty).ToDouble(), 12);
        Assert.Throws<ArgumentOutOfRangeException>(() => ExponentialAveraging.Filter(TimeWeighting.Slow, 0));
    }
}
