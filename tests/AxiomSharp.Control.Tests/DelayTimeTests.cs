using AxiomSharp.Control;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control.Tests;

public class DelayTimeTests
{
    private static readonly VariableExpression T = Expression.Variable("t");
    private static readonly TransferFunction Integrator = TransferFunction.Of([1], [1, 0]);
    private static readonly TransferFunction Lag = TransferFunction.Of([1], [1, 1]);

    private static double At(Expression f, Rational time) => f.Evaluate(T.Is(time)).ToDouble();

    [Fact]
    public void ResponsesAreShifted()
    {
        // 1/(s+1) behind 2 s: 1 - e^(-(t-2)) from t = 2 on, 0 before
        var step = Lag.WithDelay(2).StepResponse(T);
        Assert.Equal(0, At(step, 1));
        Assert.Equal(1 - Math.Exp(-1.5), At(step, new Rational(7, 2)), 12);
        Assert.Equal(Math.Exp(-1.5), At(Lag.WithDelay(2).ImpulseResponse(T), new Rational(7, 2)), 12);
        Assert.Equal(Lag.StepResponse(T).ToString(), Lag.WithDelay(0).StepResponse(T).ToString());

        // (s+2)/(s+1) = 1 + 1/(s+1): the impulse sits at t = 2 without a step factor
        var impulse = TransferFunction.Of([1, 2], [1, 1]).WithDelay(2).ImpulseResponse(T);
        Assert.Equal(Math.Exp(-1), At(impulse, 3), 12);
        Assert.Equal(0, At(impulse, 1));
        Assert.Throws<ArithmeticException>(() => impulse.Evaluate(T.Is(2)));
    }

    [Fact]
    public void ClosedLoopOfTheIntegratorByTheMethodOfSteps()
    {
        // y' = 1 - y(t-1) with y = 0 up to t = 1 (the input arrives one second late), integrated by hand piece by piece:
        // [1,2]: t-1; [2,3]: (t-1) - (t-2)^2/2; [3,4]: ... + (t-3)^3/6
        var y = Integrator.WithDelay(1).ClosedLoopStepResponse(T, 4);
        Rational Exact(Rational t) => y.Evaluate(T.Is(t));
        Assert.Equal(Rational.Zero, Exact(new Rational(1, 2)));
        Assert.Equal(new Rational(1, 2), Exact(new Rational(3, 2)));
        Assert.Equal(new Rational(11, 8), Exact(new Rational(5, 2)));
        Assert.Equal(new Rational(5, 2) - new Rational(9, 8) + new Rational(1, 48), Exact(new Rational(7, 2)));
    }

    [Fact]
    public void ClosedLoopSatisfiesTheDelayEquation()
    {
        // G = 2/(s+1), T = 1/2: y' + y = 2 (1 - y(t - 1/2)) for t > 1/2, checked with the exact derivative inside the pieces
        var delay = new Rational(1, 2);
        var y = TransferFunction.Of([2], [1, 1]).WithDelay(delay).ClosedLoopStepResponse(T, 3);
        foreach (var t in new[] { new Rational(7, 10), new Rational(6, 5), new Rational(9, 5), new Rational(14, 5) })
        {
            var h = new Rational(1, 100000);
            double slope = (At(y, t + h) - At(y, t - h)) / (2 * h.ToDouble());
            Assert.Equal(2 * (1 - At(y, t - delay)), slope + At(y, t), 6);
        }
    }

    [Fact]
    public void ClosedLoopWithFeedthroughIsAStaircase()
    {
        // L = e^(-s)/2: 1/2, 1/4, 3/8, ... towards 1/3
        var y = TransferFunction.Gain(new Rational(1, 2)).WithDelay(1).ClosedLoopStepResponse(T, 4);
        Assert.Equal(new Rational(1, 2), y.Evaluate(T.Is(new Rational(3, 2))));
        Assert.Equal(new Rational(1, 4), y.Evaluate(T.Is(new Rational(5, 2))));
        Assert.Equal(new Rational(3, 8), y.Evaluate(T.Is(new Rational(7, 2))));
    }

    [Fact]
    public void ClosedLoopRejectsWhatItCannotDo()
    {
        Assert.Throws<InvalidOperationException>(() => Lag.WithDelay(0).ClosedLoopStepResponse(T, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Lag.WithDelay(1).ClosedLoopStepResponse(T, 65));
        Assert.Throws<ArgumentOutOfRangeException>(() => Lag.WithDelay(1).ClosedLoopStepResponse(T, 0));
    }

    [Fact]
    public void GainMarginOfSimpleLoops()
    {
        // e^(-sT)/s: phase -pi/2 - w T = -pi at w = pi/(2T), gain 1/w
        Assert.Equal(RationalMath.Round(RationalMath.Pi(40) / 2, 25), Integrator.WithDelay(1).GainMargin(25));
        Assert.Equal(RationalMath.Round(RationalMath.Pi(40) / 6, 25), Integrator.WithDelay(3).GainMargin(25));

        // e^(-s)/(s+1): tan w = -w at w = 2.028757838110434, factor sqrt(1 + w^2)
        Assert.Equal(Math.Sqrt(1 + 2.028757838110434 * 2.028757838110434), Lag.WithDelay(1).GainMargin(15)!.Value.ToDouble(), 12);

        // without delay as the rational function: 1/(s(s+1)(s+2)) has 6; 1/(s+1) has none
        Assert.Equal(6, TransferFunction.Of([1], [1, 3, 2, 0]).WithDelay(0).GainMargin(20));
        Assert.Null(Lag.WithDelay(0).GainMargin(10));
    }

    [Fact]
    public void GainMarginSeesALaterResonance()
    {
        // the resonance at w = 10 exceeds the gain at the first crossovers; reference: scan of all crossovers up to w = 60
        var g = TransferFunction.Of([20], [1, new Rational(1, 5), 100]);
        var l = g.WithDelay(2);
        var reference = l.PhaseCrossovers(60, 15).Min(w => 1 / g.MagnitudeAt(w, 20).ToDouble());
        Assert.Equal(reference, l.GainMargin(12)!.Value.ToDouble(), 10);
        Assert.True(l.PhaseCrossovers(60, 5)[0] < 3);
    }

    [Fact]
    public void GainMarginWithFeedthrough()
    {
        // constant gain 1/2: every crossover has the gain 1/2
        Assert.Equal(2, TransferFunction.Gain(new Rational(1, 2)).WithDelay(1).GainMargin(10));

        // (s+1)/(2s+4): the gain rises towards 1/2 from below, so 2 is the infimum
        Assert.Equal(2, TransferFunction.Of([1, 1], [2, 4]).WithDelay(1).GainMargin(10));

        // (s+4)/(2s+2): the gain falls towards 1/2, the first crossover decides
        var g = TransferFunction.Of([1, 4], [2, 2]);
        var first = g.WithDelay(1).PhaseCrossovers(10, 15)[0];
        Assert.Equal(1 / g.MagnitudeAt(first, 20).ToDouble(), g.WithDelay(1).GainMargin(12)!.Value.ToDouble(), 10);
    }

    [Theory]
    [InlineData(1, 2, 1)]
    [InlineData(5, 2, 1)]
    [InlineData(2, 1, 1)]
    [InlineData(1, 3, 2)]
    public void SampledStepResponseEqualsTheContinuousOne(int numerator, int denominator, int sample)
    {
        // a step is constant between the samples, so the hold changes nothing and both responses agree at every sampling instant
        foreach (var g in new[] { Lag, TransferFunction.Of([1, 3], [1, 2, 5]), TransferFunction.Of([2, 3], [1, 1]), TransferFunction.Of([1], [1, 1, 0]) })
        {
            var l = g.WithDelay(new Rational(numerator, denominator));
            var y = l.StepResponse(T);
            var sampled = l.ZeroOrderHold(sample, 25).StepResponse(8);
            for (int k = 0; k < 8; k++)
            {
                Rational time = k * sample;
                if (time != l.Delay)
                {
                    Assert.Equal(At(y, time), sampled[k].ToDouble(), 11);
                }
            }
        }
    }

    [Fact]
    public void SampledDelayedIntegratorIsExact()
    {
        // 1/s, T = 1/4, Ts = 1: Gamma0 = 3/4, Gamma1 = 1/4, so H = (3z + 1)/(4 z (z - 1))
        var h = Integrator.WithDelay(new Rational(1, 4)).ZeroOrderHold(1, 10);
        Assert.Equal([0, new Rational(3, 4), new Rational(7, 4), new Rational(11, 4)], h.StepResponse(4));
        Assert.Equal([0, 0, 0, new Rational(3, 4), new Rational(7, 4)], Integrator.WithDelay(new Rational(9, 4)).ZeroOrderHold(1, 10).StepResponse(5));
    }
}
