using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing.Tests;

public class SlidingMeterTests
{
    private static double[] Sine(int length, int period, double phase = 0) =>
        [.. Enumerable.Range(0, length).Select(n => Math.Sin((2 * Math.PI * n / period) + phase))];

    [Fact]
    public void SineHasPeakOneAndCrestRootTwo()
    {
        var meter = new SlidingMeter(480);
        meter.Process<double>(Sine(4800, 48));
        Assert.Equal(1, meter.Peak, 1e-12);
        Assert.Equal(0.5, meter.MeanSquare, 1e-12);                     // over whole periods
        Assert.Equal(Math.Sqrt(2), meter.CrestFactor!.Value, 1e-12);
        Assert.Equal(480, meter.Count);
    }

    [Fact]
    public void OnlyTheLastSamplesCount()
    {
        var meter = new SlidingMeter(2);
        Assert.Equal((0d, 0d, (double?)null), (meter.Peak, meter.MeanSquare, meter.CrestFactor));
        meter.Process<float>([9, 3, -4]);
        Assert.Equal((4d, 12.5), (meter.Peak, meter.MeanSquare));       // (9 + 16) / 2
        meter.Add(double.NaN);                                          // counts as 0
        Assert.Equal((4d, 8d), (meter.Peak, meter.MeanSquare));
        meter.Reset();
        Assert.Equal(0, meter.Count);
    }

    [Fact]
    public void WindowInSecondsAndLimits()
    {
        Assert.Equal(14400, new SlidingMeter(48000, new Rational(3, 10)).Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SlidingMeter(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SlidingMeter(48000, Rational.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SlidingCorrelation(-1, 1));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(90, 0)]
    [InlineData(180, -1)]
    public void CorrelationOfSines(int degrees, double expected)
    {
        var correlation = new SlidingCorrelation(480);
        correlation.Process<double>(Sine(1000, 48), Sine(1000, 48, degrees * Math.PI / 180));
        Assert.Equal(expected, correlation.Coefficient!.Value, 1e-12);
    }

    [Fact]
    public void SilenceHasNoCorrelation()
    {
        var correlation = new SlidingCorrelation(4);
        Assert.Null(correlation.Coefficient);
        correlation.Process<double>([1, 2], [0, 0]);
        Assert.Null(correlation.Coefficient);
        Assert.Throws<ArgumentException>(() => correlation.Process<double>([1], []));
    }

    [Fact]
    public void ExactCorrelationOfSequences()
    {
        // one period of a sine and of a cosine sampled four times
        var sine = Sequence.Of(0, 1, 0, -1);
        var cosine = Sequence.Of(1, 0, -1, 0);
        Assert.Equal("0", SlidingCorrelation.Of(sine, cosine)!.ToString());
        Assert.Equal("1", SlidingCorrelation.Of(sine, sine)!.ToString());
        Assert.Equal("-1", SlidingCorrelation.Of(sine, Sequence.Of(0, -2, 0, 2))!.ToString());
        Assert.Null(SlidingCorrelation.Of(sine, Sequence.Of(0, 0, 0, 0)));

        // 3*1 + 4*0 over sqrt(25 * 1)
        Assert.Equal("3/5", SlidingCorrelation.Of(Sequence.Of(3, 4), Sequence.Of(1, 0))!.ToString());
    }

    [Fact]
    public void ProcessingDoesNotAllocate()
    {
        var meter = new SlidingMeter(64);
        var correlation = new SlidingCorrelation(64);
        var block = Sine(256, 16);
        meter.Process<double>(block);
        correlation.Process<double>(block, block);
        long before = GC.GetAllocatedBytesForCurrentThread();
        meter.Process<double>(block);
        correlation.Process<double>(block, block);
        _ = correlation.Read();
        _ = meter.Peak + meter.MeanSquare;
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }
}
