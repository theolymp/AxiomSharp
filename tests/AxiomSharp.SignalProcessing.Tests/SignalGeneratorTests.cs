using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.TestSupport;

namespace AxiomSharp.SignalProcessing.Tests;

public class SignalGeneratorTests
{
    private static Rational R(long p, long q = 1) => new(p, q);

    [Fact]
    public void SineTakesThePhaseInPeriods()
    {
        // 1 cycle in 8 samples; the phase 1/4 gives a cosine
        var y = SignalGenerator.Sine<double>(8, 8, 1, 2, R(1, 4));
        for (int n = 0; n < y.Length; n++)
        {
            Assert.Equal(2 * Math.Cos(2 * Math.PI * n / 8), y[n], 1e-15);
        }

        // only the ratio of frequency and rate matters: one sample a day, one cycle in 365 days
        Assert.Equal(SignalGenerator.Sine<double>(365, 400, 1), SignalGenerator.Sine<double>(1, 400, R(1, 365)));
        Assert.Equal(1f, SignalGenerator.Sine<float>(4, 2, 1)[1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => SignalGenerator.Sine<double>(8, 1, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => SignalGenerator.Sine<double>(0, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SignalGenerator.Sine<double>(8, -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => SignalGenerator.Sine<float>(8, 1, 1, Rational.Pow(10, 50)));
    }

    [Fact]
    public void IdealWavesAreExact()
    {
        var square = SignalGenerator.Square(8, 10, 1, R(1, 3));
        var a = R(1, 3);
        Assert.Equal(Sequence.Of(a, a, a, a, -a, -a, -a, -a, a, a), square);
        var saw = SignalGenerator.Sawtooth(3, 7, 1);
        Assert.Equal(Sequence.Of(-1, R(-1, 3), R(1, 3), -1, R(-1, 3), R(1, 3), -1), saw);
        // the generic samples are the rounded exact ones
        Assert.Equal(square.ToDoubles(), SignalGenerator.Square<double>(8, 10, 1, a));
        Assert.Equal(saw.ToDoubles(), SignalGenerator.Sawtooth<double>(3, 7, 1));
        // decimal keeps its digits instead of going through double
        Assert.InRange(SignalGenerator.Sawtooth<decimal>(3, 2, 1)[1] + 1m / 3m, -1e-27m, 1e-27m);
        Assert.Equal(1m / 3m, SignalGenerator.Square<decimal>(8, 1, 1, a)[0]);
    }

    [Fact]
    public void AStepWithHugeTermsStillWraps()
    {
        var frequency = new Rational(System.Numerics.BigInteger.Pow(10, 30) + 1, System.Numerics.BigInteger.Pow(10, 30));
        Assert.Equal(SignalGenerator.Square(8, 20, frequency).ToDoubles(), SignalGenerator.Square<double>(8, 20, frequency));
    }

    [Fact]
    public void SweepPhasesAreExact()
    {
        // f from 1 to 3 over 8 samples at rate 8 (duration 1): phase t + t^2
        var phase = SignalGenerator.LinearSweepPhase(8, 8, 1, 3);
        for (int n = 0; n < 8; n++)
        {
            Assert.Equal(R(n, 8) + R(n * n, 64), phase[n]);
        }

        var y = SignalGenerator.LinearSweep<double>(8, 8, 1, 3);
        for (int n = 0; n < 8; n++)
        {
            Assert.Equal(Math.Sin(2 * Math.PI * phase[n].ToDouble()), y[n], 1e-14);
        }

        // exponential from 1 to 4 over 16 samples at rate 16: (4^(n/16) - 1) / ln 4
        var e = SignalGenerator.ExponentialSweep<double>(16, 16, 1, 4);
        for (int n = 0; n < 16; n++)
        {
            double turns = (Math.Pow(4, n / 16.0) - 1) / Math.Log(4);
            Assert.Equal(turns, SignalGenerator.ExponentialSweepPhase(16, 16, 1, 4, n).Evaluate().ToDouble(), 1e-12);
            Assert.Equal(Math.Sin(2 * Math.PI * turns), e[n], 1e-12);
        }

        Assert.Equal(Expression.Constant(R(3, 4)), SignalGenerator.ExponentialSweepPhase(4, 8, 1, 1, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => SignalGenerator.ExponentialSweep<double>(16, 4, 0, 4));
    }

    [Fact]
    public void NoiseIsReproducibleAndExactlyDyadic()
    {
        var exact = SignalGenerator.WhiteNoise(100, 42);
        Assert.Equal(SignalGenerator.WhiteNoise<double>(100, 42), exact.ToDoubles());
        Assert.Equal(exact[3].ToDouble() / 2, SignalGenerator.WhiteNoise<double>(100, 42, R(1, 2))[3]);
        var pink = SignalGenerator.PinkNoise<double>(1000, 3);
        Assert.Equal(1, pink.Max(Math.Abs), 1e-12);
        var single = SignalGenerator.PinkNoise<float>(1000, 3, 2);
        Assert.Equal((float)(2 * pink[500]), single[500], 1e-6f);
    }

    [Fact]
    public void FillingASpanDoesNotDependOnItsOwner()
    {
        var buffer = new double[12];
        SignalGenerator.Square<double>(buffer.AsSpan(2, 8), 4, 1);
        Assert.Equal([0, 0, 1, 1, -1, -1, 1, 1, -1, -1, 0, 0], buffer);
    }
}
