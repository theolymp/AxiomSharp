using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.SignalProcessing.Tests;

public class QuantizationTests
{
    [Fact]
    public void RoundingAndClipping()
    {
        var q = Quantizer.MidTread(new Rational(1, 4));
        Assert.Equal(new Rational(1, 4), q.Quantize(new Rational(1, 8)));
        Assert.Equal(Rational.Zero, q.Quantize(new Rational(-1, 8)));
        Assert.Equal(new Rational(1, 8), Quantizer.MidRise(new Rational(1, 4)).Quantize(0));
        var pcm = Quantizer.OfBits(3);
        Assert.Equal([new Rational(3, 4), -1, new Rational(1, 4)], pcm.Quantize(Sequence.Of(5, -5, new Rational(1, 5))).ToArray());
        Assert.Equal(new Rational(10923, 32768), Quantizer.OfBits(16).Quantize(new Rational(1, 3)));
    }

    [Fact]
    public void SineSnrFollowsFromSignalAndNoisePower()
    {
        var q = Quantizer.OfBits(16);
        // full-scale sine: power 1/2
        Assert.Equal(Levels.Power(new Rational(1, 2) / q.NoisePower).Evaluate(30), Quantizer.SineSnr(16).Evaluate(30));
        Assert.Equal(20 * 16 * Math.Log10(2) + 10 * Math.Log10(1.5), Quantizer.SineSnr(16).Evaluate(30)!.Value.ToDouble(), 1e-9);
    }

    [Fact]
    public void ErrorPowersAgreeWithAveragingOverTheDither()
    {
        var q = Quantizer.MidTread(1);
        const int N = 400;
        foreach (var input in new[] { Rational.Zero, new Rational(3, 10), new Rational(-13, 5) })
        {
            double rect = 0, tri = 0;
            for (int i = 0; i < N; i++)
            {
                var d1 = new Rational(2 * i + 1, 2 * N) - new Rational(1, 2);
                var e = (q.Quantize(input + d1) - input).ToDouble();
                rect += e * e / N;
                for (int j = 0; j < N; j++)
                {
                    var d2 = new Rational(2 * j + 1, 2 * N) - new Rational(1, 2);
                    var f = (q.Quantize(input + d1 + d2) - input).ToDouble();
                    tri += f * f / (N * N);
                }
            }

            Assert.Equal(q.ErrorPower(DitherKind.Rectangular, input).ToDouble(), rect, 1e-2);
            Assert.Equal(q.ErrorPower(DitherKind.Triangular, input).ToDouble(), tri, 1e-2);
        }

        // averaged over the position in a step (midpoint rule)
        foreach (var kind in new[] { DitherKind.None, DitherKind.Rectangular, DitherKind.Triangular })
        {
            var mean = Rational.Zero;
            for (int i = 0; i < 1000; i++)
            {
                mean += q.ErrorPower(kind, new Rational(2 * i + 1, 2000)) / 1000;
            }

            Assert.Equal(q.TotalErrorPower(kind).ToDouble(), mean.ToDouble(), 1e-5);
        }
    }

    [Fact]
    public void DensitiesHaveTheStatedVariance()
    {
        var q = Quantizer.MidTread(new Rational(1, 2));
        foreach (var kind in new[] { DitherKind.Rectangular, DitherKind.Triangular })
        {
            double mass = 0, variance = 0;
            const double Width = 0.001;
            for (int i = -1000; i < 1000; i++)
            {
                var v = new Rational(2 * i + 1, 2000);
                var p = q.DitherDensity(kind, v).ToDouble() * Width;
                mass += p;
                variance += p * v.ToDouble() * v.ToDouble();
            }

            Assert.Equal(1, mass, 1e-3);
            Assert.Equal(q.DitherVariance(kind).ToDouble(), variance, 1e-4);
        }
    }

    [Fact]
    public void ShapedErrorPassesThroughTheNoiseTransferFunction()
    {
        var shaper = new NoiseShaper(2, -1); // NTF (1 - z^-1)^2
        var x = Sequence.Of([.. Enumerable.Range(0, 40).Select(n => new Rational(n * 7 % 23, 97))]);
        var (y, e) = shaper.Apply(x, Quantizer.MidTread(new Rational(1, 8)));
        for (int n = 0; n < x.Length; n++)
        {
            var shaped = e[n] - (n > 0 ? 2 * e[n - 1] : 0) + (n > 1 ? e[n - 2] : 0);
            Assert.Equal(shaped, y[n] - x[n]);
        }

        Assert.Equal(6, shaper.NoisePowerGain);
        Assert.Equal(new Rational[] { 1, -2, 1 }, shaper.NoiseTransfer.Numerator.Coefficients.ToArray());

    }

    [Fact]
    public void InvalidInputsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Quantizer.MidTread(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Quantizer.OfBits(65));
        Assert.Throws<ArgumentException>(() => new NoiseShaper());
    }
}
