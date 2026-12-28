using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using Xunit;

namespace AxiomSharp.SignalProcessing.Tests;

public class RmsTests
{
    [Fact]
    public void ExactMeasuresOfASequence()
    {
        var square = Sequence.Of(3, -3, 3, -3);
        Assert.Equal((Rational)0, square.Mean);
        Assert.Equal((Rational)9, square.MeanSquare);
        Assert.Equal((Rational)3, square.Peak);
        Assert.Equal((Rational)3, square.Rms().Evaluate(EvaluationContext.Empty));
        Assert.Equal((Rational)1, square.CrestFactor()!.Evaluate(EvaluationContext.Empty));
        // sine sampled 4 times: 0, 1, 0, -1 has RMS 1/sqrt(2) and crest factor sqrt(2), both irrational and kept symbolic
        var sine = Sequence.Of(0, 1, 0, -1);
        Assert.IsNotType<ConstantExpression>(sine.Rms());
        Assert.Equal(Math.Sqrt(0.5), sine.Rms().Evaluate(EvaluationContext.Empty).ToDouble(), 1e-12);
        Assert.Equal(Math.Sqrt(2), sine.CrestFactor(30)!.Value.ToDouble(), 1e-14);
        Assert.Null(Sequence.Of(0, 0).CrestFactor());
        Assert.Throws<InvalidOperationException>(() => Sequence.Of().Rms());
        Assert.Equal((Rational)5, Sequence.Of(-5).Rms(10));
    }

    [Fact]
    public void PeriodicExpression()
    {
        var t = Expression.Variable("t");
        // A sin(2 pi t) has RMS A / sqrt(2), a sawtooth t on [0, 1) has RMS 1 / sqrt(3)
        var sine = Rms.OfPeriodic(3 * Expression.Sin(2 * Expression.Pi * t), t, Expression.Constant(1));
        Assert.Equal(3 / Math.Sqrt(2), sine!.Evaluate(EvaluationContext.Empty).ToDouble(), 1e-12);
        var saw = Rms.OfPeriodic(t, t, Expression.Constant(1));
        Assert.Equal(1 / Math.Sqrt(3), saw!.Evaluate(EvaluationContext.Empty).ToDouble(), 1e-12);
        Assert.Null(Rms.OfPeriodic(Expression.Exp(Expression.Exp(Expression.Sin(t))), t, 2 * Expression.Pi));
    }

    [Fact]
    public void ParsevalAgainstTimeDomain()
    {
        var x = Sequence.Of(1, 2, -1, 3, 0, -2);        // N = 6: rational cosines
        var dft = Dft.Transform(x, 40);
        Assert.Equal(x.MeanSquare.ToDouble(), Rms.MeanSquareOfDft(dft).ToDouble(), 1e-14);
        // rectangular periodogram: sum of P df is exactly the mean square
        var spectrum = SpectralEstimation.Periodogram(x, 48000);
        Assert.Equal(x.MeanSquare, spectrum.BandMeanSquare());
        // odd length: the highest bin is not Nyquist and must be doubled
        var odd = Sequence.Of(1, 2, -1, 3, 5);
        Assert.Equal(odd.MeanSquare.ToDouble(), SpectralEstimation.Periodogram(odd).BandMeanSquare().ToDouble(), 1e-14);
    }

    [Fact]
    public void MeasuredSamplesAndBands()
    {
        // 64 samples, 2 and 0.5 amplitude tones at bins 5 and 12 (fs = 64)
        var x = new double[64];
        for (int n = 0; n < x.Length; n++)
        {
            x[n] = 2 * Math.Sin(2 * Math.PI * 5 * n / 64) + 0.5 * Math.Cos(2 * Math.PI * 12 * n / 64);
        }

        Assert.Equal(Math.Sqrt(4.0 / 2 + 0.25 / 2), Rms.Of(x), 1e-12);
        var spectrum = SpectralEstimation.Periodogram(x, 64);
        Assert.Equal(Rms.MeanSquare(x), spectrum.BandMeanSquare(), 1e-12);
        Assert.Equal(Math.Sqrt(2), spectrum.BandRms(3, 7), 1e-12);
        Assert.Equal(0.5 / Math.Sqrt(2), spectrum.BandRms(10, 14), 1e-12);
        // the (symmetric) Hann window keeps the tone power within the neighbouring bins, up to a small leakage
        var hann = SpectralEstimation.Periodogram(x, 64, WindowType.Hann);
        Assert.Equal(Math.Sqrt(2), hann.BandRms(2, 8), 1e-4);
        Assert.Equal(Rms.MeanSquare(x), Rms.MeanSquareOfDft(Fft.Transform(x)), 1e-12);
        Assert.Equal(Rms.Peak(x) / Rms.Of(x), Rms.CrestFactor(x)!.Value, 1e-12);
        Assert.Null(Rms.CrestFactor(new double[4]));
        Assert.Throws<ArgumentException>(() => Rms.Of([]));
        // odd length (arbitrary-length FFT)
        var odd = new double[] { 1, 2, -1, 3, 5 };
        Assert.Equal(Rms.MeanSquare(odd), SpectralEstimation.Periodogram(odd).BandMeanSquare(), 1e-12);
        Assert.Throws<InvalidOperationException>(() => SpectralEstimation.Periodogram(Sequence.Of(1)).BandMeanSquare());
    }
}
