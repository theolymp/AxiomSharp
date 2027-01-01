using AxiomSharp.Units.Quantities;
using System.Runtime;
using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Realtime;
using AxiomSharp.Streaming;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/realtime.md.</summary>
public class RealtimeExamples
{
    // y[n] = g x[n]
    private static CompiledRecursion<float> Volume()
    {
        var x = Expression.Variable("x");
        var g = Expression.Variable("g");
        return CompiledRecursion.Create<float>([x], [], [g * x], [(g, 1f)]);
    }

    [Fact]
    public void Driver()
    {
        #region Driver
        var volume = Volume();                                             // y = g x, g = 1
        var driver = new RealtimeDriver<float>(
            [volume.Start().AsBlockProcessor(), volume.Start().AsBlockProcessor()], 48000, 256);
        driver.WarmUp(1000, TimeSpan.FromMilliseconds(50));                // before the start; resets

        float[] input = [0.1f, 0.2f, 0.3f, 0.4f];                          // two frames: left, left, right, right
        var output = new float[4];
        driver.Process(input, output);                                     // for example in an audio callback

        Rational lasts = driver.BlockDuration(2);                          // 1/24000 s
        TimingStatistics times = driver.Statistics;                        // from any thread
        #endregion

        Assert.Equal(input, output);
        Assert.Equal((Rational)1 / 24000, lasts);
        Assert.Equal(1, times.Count);
    }

    [Fact]
    public void Runner()
    {
        #region Runner
        var clock = new SimulatedClock();                                  // no real timing: the clock only follows the device
        var driver = new RealtimeDriver<float>([Volume().Start().AsBlockProcessor()], 1000, 4, clock);
        float[] signal = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
        var device = new SimulatedRealtimeDevice<float>([signal], 1000, 4, clock,
            block => TimeSpan.FromMilliseconds(block));                    // the second block wakes 1 ms late, ...
        using var runner = new RealtimeRunner<float>(driver, device,
            new RealtimeRunnerOptions { LatencyMode = GCLatencyMode.SustainedLowLatency });
        runner.Start();
        runner.WaitForEnd(TimeSpan.FromSeconds(10));
        runner.Stop();                                                     // throws what the thread has stored

        var processing = driver.Statistics;                                // 3 blocks, the last of 2 frames
        var lateness = runner.Lateness;                                    // 0, 1 and 2 ms
        #endregion

        Assert.Equal(signal, device.Output(0).ToArray());
        Assert.Equal((3L, 0L), (processing.Count, processing.Missed));
        Assert.Equal((3L, 0L, TimeSpan.FromMilliseconds(2)), (lateness.Count, lateness.Missed, lateness.Max));
    }

    [Fact]
    public void Parameters()
    {
        #region Parameters
        var left = Volume().Start();
        var driver = new RealtimeDriver<float>([left.AsBlockProcessor()], 48000, 64);
        var output = new float[4];
        driver.Process([1, 1, 1, 1], output);                              // 1, 1, 1, 1

        left.Ramp("g", 0.5f, 4);                                           // any thread, while blocks are processed
        driver.Process([1, 1, 1, 1], output);                              // 0.875, 0.75, 0.625, 0.5
        #endregion

        Assert.Equal([0.875f, 0.75f, 0.625f, 0.5f], output);
    }

    [Fact]
    public void SampleRateWithUnit()
    {
        #region Units
        var driver = new RealtimeDriver<float>([Volume().Start().AsBlockProcessor()], 48.Kilohertz(), 480);

        Assert.Equal((Rational)48000, driver.SampleRate);
        Assert.Equal(new Rational(1, 100), driver.BlockDuration(480));       // seconds
        #endregion
    }
}
