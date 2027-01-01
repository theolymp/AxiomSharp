using Xunit;

namespace AxiomSharp.Calculus.Tests;

public sealed class AdaptiveIntegratorTests
{
    private static readonly RateFunction<double> Oscillator = (t, y, rate) => (rate[0], rate[1]) = (y[1], -y[0]);

    private static readonly RateFunction<double> Clock = (t, y, rate) => rate[0] = 1;

    [Fact]
    public void DenseOutputFollowsTheCircle()
    {
        var run = AdaptiveIntegrator.Integrate(Oscillator, 0, [1.0, 0.0], 10);

        // x = cos t, x' = -sin t, also between the steps
        for (int i = 0; i <= 1000; i++)
        {
            var y = run.At(i / 100.0);
            Assert.Equal(Math.Cos(i / 100.0), y[0], 1e-7);
            Assert.Equal(-Math.Sin(i / 100.0), y[1], 1e-7);
        }

        Assert.Equal(10, run.Times[^1]);
        Assert.False(run.StoppedByEvent);
    }

    [Fact]
    public void RunsBackwards()
    {
        var run = AdaptiveIntegrator.Integrate<double>((t, y, rate) => rate[0] = y[0], 1, [Math.E], 0);

        Assert.Equal(1, run.States[^1][0], 1e-9);
        Assert.Equal(Math.Exp(0.5), run.At(0.5)[0], 1e-7);
    }

    [Fact]
    public void WorksInSinglePrecision()
    {
        var run = AdaptiveIntegrator.Integrate<float>((t, y, rate) => rate[0] = y[0], 0, [1f], 1);

        Assert.Equal(MathF.E, run.States[^1][0], 1e-3f);
    }

    [Fact]
    public void CrossingsAreLocatedWithTheirDirection()
    {
        // x = cos t has the zeros pi/2 (falling) and 3 pi/2 (rising)
        var all = new CrossingEvent<double>((t, y) => y[0]);
        var rising = new CrossingEvent<double>((t, y) => y[0], CrossingDirection.Rising);
        var run = AdaptiveIntegrator.Integrate(Oscillator, 0, [1.0, 0.0], 6, null, all);
        var up = AdaptiveIntegrator.Integrate(Oscillator, 0, [1.0, 0.0], 6, null, rising);

        Assert.Equal([CrossingDirection.Falling, CrossingDirection.Rising], run.Events.Select(e => e.Direction));
        Assert.Equal(Math.PI / 2, run.Events[0].Time, 1e-8);
        Assert.Equal(3 * Math.PI / 2, run.Events[1].Time, 1e-8);
        Assert.Equal(3 * Math.PI / 2, Assert.Single(up.Events).Time, 1e-8);
    }

    [Fact]
    public void TwoCrossingsWithinOneStepAreBothFound()
    {
        // a constant rate gives very long steps; (t - 1/2)^2 - 10^-6 vanishes at 0.499 and 0.501
        var near = new CrossingEvent<double>((t, y) => (t - 0.5) * (t - 0.5) - 1e-6);
        var run = AdaptiveIntegrator.Integrate(Clock, 0, [0.0], 10, null, near);

        Assert.Equal(2, run.Events.Length);
        Assert.Equal(0.499, run.Events[0].Time, 1e-9);
        Assert.Equal(0.501, run.Events[1].Time, 1e-9);
    }

    [Fact]
    public void TangencyIsATouchAndNoCrossing()
    {
        // x = sin t touches 1 at pi/2
        var top = new CrossingEvent<double>((t, y) => y[0] - 1);
        var run = AdaptiveIntegrator.Integrate(Oscillator, 0, [0.0, 1.0], 3, null, top);

        var touch = Assert.Single(run.Events);
        Assert.Equal(ContactKind.Touch, touch.Kind);
        Assert.Equal(Math.PI / 2, touch.Time, 1e-3);
    }

    [Fact]
    public void AStartOnTheSectionIsNoEventAndTheReturnIs()
    {
        var section = new CrossingEvent<double>((t, y) => y[1], CrossingDirection.Falling, StopAfter: 1);
        var run = AdaptiveIntegrator.Integrate(Oscillator, 0, [1.0, 0.0], 100, null, section);

        // x' = -sin t starts at zero going down and comes back to that after one period
        Assert.True(run.StoppedByEvent);
        Assert.Equal(2 * Math.PI, Assert.Single(run.Events).Time, 1e-8);
        Assert.Equal(2 * Math.PI, run.Times[^1], 1e-8);
        Assert.Equal(1, run.States[^1][0], 1e-8);
    }

    [Fact]
    public void MisuseThrows()
    {
        Assert.Throws<ArgumentException>(() => AdaptiveIntegrator.Integrate(Clock, 0, Array.Empty<double>(), 1));
        Assert.Throws<ArgumentException>(() => AdaptiveIntegrator.Integrate(Clock, 0, [double.NaN], 1));
        Assert.Throws<ArgumentException>(() => AdaptiveIntegrator.Integrate(Clock, 0, [0.0], double.PositiveInfinity));
        Assert.Throws<ArgumentException>(() => AdaptiveIntegrator.Integrate(Clock, 0, [0.0], 1, new() { RelativeTolerance = -1 }));
        var run = AdaptiveIntegrator.Integrate(Clock, 0, [0.0], 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => run.At(2));

        // y' = y^2, y(0) = 1 has a pole at t = 1
        var blowup = Assert.Throws<InvalidOperationException>(
            () => AdaptiveIntegrator.Integrate<double>((t, y, rate) => rate[0] = y[0] * y[0], 0, [1.0], 2));
        Assert.Contains("cannot be continued", blowup.Message, StringComparison.Ordinal);
    }
}
