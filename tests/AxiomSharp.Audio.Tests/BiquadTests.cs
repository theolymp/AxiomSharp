using AxiomSharp.Core.NumberSystems;
using AxiomSharp.SignalProcessing;
using AxiomSharp.Streaming;
using AxiomSharp.TestSupport;

namespace AxiomSharp.Audio.Tests;

public class BiquadTests
{
    private static readonly BiquadCoefficients LowPass = new(0.25, 0.5, 0.25, -0.2, 0.1);

    [Fact]
    public void CascadeAgreesWithTheExactDifferenceEquation()
    {
        var filter = DigitalFilter.Of(
            [new Rational(1, 4), new Rational(1, 2), new Rational(1, 4)], [1, new Rational(-1, 5), new Rational(1, 10)]);
        var section = BiquadCoefficients.From(filter);
        Assert.Equal(LowPass, section);
        double[] y = [1, 0, 0, 0, 0, 0];
        new BiquadCascade<double>(section, section).Process(y);
        var exact = filter.Apply(filter.Apply(Sequence.Of(1, 0, 0, 0, 0, 0)));
        for (int n = 0; n < y.Length; n++)
        {
            Assert.Equal(exact[n].ToDouble(), y[n], 1e-15);
        }
    }

    [Fact]
    public void StabilityIsDecidedAtTheBoundary()
    {
        Assert.True(BiquadCoefficients.Identity.IsStable);
        Assert.False(new BiquadCoefficients(1, 0, 0, 1.5, 0.5).IsStable);
        Assert.True(new BiquadCoefficients(1, 0, 0, Math.BitDecrement(1.5), 0.5).IsStable);
        Assert.False(new BiquadCoefficients(1, 0, 0, 0, 1).IsStable);
        // 1 + 2^-60 rounds to 1, but |a1| = 1 is still below it
        Assert.True(new BiquadCoefficients(1, 0, 0, -1, Math.Pow(2, -60)).IsStable);
        Assert.False(new BiquadCoefficients(1, 0, 0, -1, -Math.Pow(2, -60)).IsStable);
        Assert.False(new BiquadCoefficients(double.NaN, 0, 0, 0, 0).IsStable);
        Assert.Throws<ArgumentException>(() => new BiquadCascade<float>(new BiquadCoefficients(1, 0, 0, -2, 1)));
        Assert.Throws<ArgumentException>(() => new BiquadCascade<float>());
    }

    [Fact]
    public void ANewGainIsReachedGradually()
    {
        var cascade = new BiquadCascade<double>(BiquadCoefficients.Identity);
        cascade.SetCoefficients([new(3, 0, 0, 0, 0)], rampSamples: 4);
        double[] y = [1, 1, 1, 1, 1, 1];
        cascade.Process(y.AsSpan(0, 3));
        cascade.Process(y.AsSpan(3));
        Assert.Equal([1.5, 2, 2.5, 3, 3, 3], y);
        cascade.SetCoefficients([BiquadCoefficients.Identity]);
        Assert.Equal(BiquadCoefficients.Identity, cascade.Sections[0]);
        Assert.Throws<ArgumentException>(() => cascade.SetCoefficients([LowPass, LowPass]));
    }

    [Fact]
    public void BlocksStateTailAndAllocation()
    {
        var x = ToneGenerator.WhiteNoise(48000, 3000, 5)[0].ToArray();
        var whole = new BiquadCascade<double>(LowPass).Run<double>(x);
        var cascade = new BiquadCascade<double>(LowPass);
        var pieces = (double[])x.Clone();
        cascade.Process(pieces.AsSpan(0, 1234));
        cascade.Process(pieces.AsSpan(1234));
        Assert.Equal(whole, pieces);

        // after the signal stops the tail becomes exactly zero instead of denormal
        var silence = new double[2000];
        cascade.Process(silence);
        Assert.Equal(0.0, silence[^1]);

        Assert.Equal(0, Allocated.Bytes(() =>
        {
            cascade.SetCoefficients([BiquadCoefficients.Identity], 100);
            cascade.Process(silence);
        }));
        Assert.Equal(AudioBuffer<double>.Mono(48000, x).Filter(LowPass)[0].ToArray(), whole);
    }

    [Fact]
    public void AnInputThatIsNotFiniteDoesNotStayInTheFilter()
    {
        // y[n] = x[n] + y[n-1]/2: after the bad sample the state is empty, so ones give 1, 3/2, 7/4
        foreach (double bad in new[] { double.NaN, double.PositiveInfinity })
        {
            var cascade = new BiquadCascade<double>(new BiquadCoefficients(1, 0, 0, -0.5, 0));
            double[] x = [1, bad, 1, 1, 1];
            cascade.Process(x);
            Assert.Equal([1, 1.5, 1.75], x[2..]);
        }
    }
}
