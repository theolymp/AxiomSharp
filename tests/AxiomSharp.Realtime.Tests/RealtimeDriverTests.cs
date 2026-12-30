using AxiomSharp.TestSupport;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;

namespace AxiomSharp.Realtime.Tests;

public class RealtimeDriverTests
{
    // 1000 frames per second: a block of n frames lasts n milliseconds
    private static RealtimeDriver<double> Driver(SimulatedClock clock, params IBlockProcessor<double>[] processors)
        => new(processors, 1000, 8, clock);

    private static TimeSpan Ms(double milliseconds) => TimeSpan.FromTicks((long)(milliseconds * TimeSpan.TicksPerMillisecond));

    [Fact]
    public void ProcessesEveryChannelWithItsOwnProcessor()
    {
        var driver = Driver(new SimulatedClock(), new Gain(2), new Gain(-1));
        var output = new double[6];
        driver.Process([1, 2, 3, 4, 5, 6], output);             // planar: channel 0 = 1,2,3 and channel 1 = 4,5,6
        Assert.Equal([2.0, 4, 6, -4, -5, -6], output);
        Assert.Equal((2, (Rational)1000, 8), (driver.ChannelCount, driver.SampleRate, driver.MaxBlockSize));
        Assert.Equal((Rational)3 / 1000, driver.BlockDuration(3));
    }

    [Fact]
    public void ProcessesInPlace()
    {
        var driver = Driver(new SimulatedClock(), new Gain(2));
        double[] block = [1, 2];
        driver.Process(block, block);
        Assert.Equal([2.0, 4], block);
    }

    [Fact]
    public void CountsMissedDeadlinesExactly()
    {
        var clock = new SimulatedClock();
        // 4 frames last 4 ms: 1 ms and exactly 4 ms are in time, 4 ms and one tick is late
        TimeSpan[] costs = [Ms(1), Ms(4), Ms(4) + TimeSpan.FromTicks(1), Ms(2)];
        var driver = Driver(clock, new Gain(1, clock) { Cost = i => costs[i] });
        var block = new double[4];
        for (int i = 0; i < costs.Length; i++)
        {
            driver.Process(block, block);
        }

        var statistics = driver.Statistics;
        Assert.Equal(4, statistics.Count);
        Assert.Equal(1, statistics.Missed);
        Assert.Equal(costs[2], statistics.Max);
        // the median of four values is the second smallest, 2 ms, within one class of 1/32
        Assert.InRange(statistics.P50, Ms(2), Ms(2 * 33.0 / 32));
        Assert.Equal(costs[2], statistics.P99);
    }

    [Fact]
    public void RationalSampleRatesCompareWithoutRounding()
    {
        var clock = new SimulatedClock();
        // 3 frames at 10^7/3 frames per second last 9e-7 s, exactly 9 ticks of 100 ns
        var driver = new RealtimeDriver<double>([new Gain(1, clock) { Cost = i => TimeSpan.FromTicks(9 + i) }],
            (Rational)10_000_000 / 3, 3, clock);
        var block = new double[3];
        driver.Process(block, block);
        Assert.Equal(0, driver.Statistics.Missed);
        driver.Process(block, block);
        Assert.Equal(1, driver.Statistics.Missed);
    }

    [Fact]
    public void EmptyBlocksAreNotCounted()
    {
        var driver = Driver(new SimulatedClock(), new Gain(1));
        driver.Process([], []);
        Assert.Equal(default, driver.Statistics);
    }

    [Fact]
    public void RejectsBlocksThatDoNotFit()
    {
        var driver = Driver(new SimulatedClock(), new Gain(1), new Gain(1));
        Assert.Throws<ArgumentException>(() => driver.Process(new double[3], new double[3]));       // not two channels
        Assert.Throws<ArgumentException>(() => driver.Process(new double[18], new double[18]));     // 9 frames > 8
        Assert.Throws<ArgumentException>(() => driver.Process(new double[4], new double[6]));
        var memory = new double[10];
        Assert.Throws<ArgumentException>(() => driver.Process(memory.AsSpan(0, 8), memory.AsSpan(2, 8)));
    }

    [Fact]
    public void RejectsWrongConstructorArguments()
    {
        var gain = new Gain(1);
        Assert.Throws<ArgumentException>(() => new RealtimeDriver<double>([], 1000, 8));
        Assert.Throws<ArgumentException>(() => new RealtimeDriver<double>([gain, gain], 1000, 8));
        Assert.Throws<ArgumentException>(() => new RealtimeDriver<double>([null!], 1000, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RealtimeDriver<double>([gain], 0, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RealtimeDriver<double>([gain], -1, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RealtimeDriver<double>([gain], (Rational)int.MaxValue + 1, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RealtimeDriver<double>([gain], 1000, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RealtimeDriver<double>([gain], 1000, (1 << 24) + 1));
    }

    [Fact]
    public void AProcessorThatHoldsSamplesBackGivesSilenceAndConsumesNothing()
    {
        var first = new Gain(1);
        var driver = Driver(new SimulatedClock(), first, new Gain(1) { Shortfall = 1 });
        double[] output = [7, 7, 7, 7];
        Assert.Throws<InvalidOperationException>(() => driver.Process([1, 2, 3, 4], output));
        Assert.Equal([0.0, 0, 0, 0], output);
        Assert.Equal(0, first.Blocks);
        Assert.Equal(0, driver.Statistics.Count);
    }

    [Fact]
    public void AFailingProcessorGivesSilenceAndTheDriverStaysUsable()
    {
        var driver = Driver(new SimulatedClock(),
            new Gain(1) { Before = i => { if (i == 0) { throw new FormatException("boom"); } } });
        double[] output = [7, 7];
        Assert.Throws<FormatException>(() => driver.Process([1, 2], output));
        Assert.Equal([0.0, 0], output);
        driver.Reset();
    }

    [Fact]
    public void IsForOneThreadAtATime()
    {
        RealtimeDriver<double>? driver = null;
        Exception? nested = null;
        driver = Driver(new SimulatedClock(),
            new Gain(1) { Before = _ => nested = Record.Exception(() => driver!.Reset()) });
        driver.Process([1], new double[1]);
        Assert.IsType<InvalidOperationException>(nested);
    }

    [Fact]
    public void WarmUpRunsByCountAndTimeThenResets()
    {
        var clock = new SimulatedClock();
        var processor = new Gain(1, clock) { Cost = _ => Ms(1) };
        var driver = Driver(clock, processor);
        driver.WarmUp(10, Ms(25));                              // 25 blocks of 1 ms
        Assert.Equal((25, 1), (processor.Blocks, processor.Resets));
        Assert.Equal(default, driver.Statistics);
        driver.WarmUp(40, Ms(25));                              // 40 blocks by count
        Assert.Equal(65, processor.Blocks);
    }

    [Fact]
    public void WarmUpResetsStateAndEndsRamps()
    {
        var sum = Gain.Sum();
        var driver = new RealtimeDriver<double>([sum.AsBlockProcessor()], 1000, 8, new SimulatedClock());
        sum.Ramp("k", 3.0, 1_000_000);
        driver.WarmUp(1, TimeSpan.Zero);
        var output = new double[2];
        driver.Process([1, 1], output);                          // from state 0 with k = 3
        Assert.Equal([3.0, 6], output);
    }

    [Fact]
    public void WarmUpRefusesAClockThatStands()
    {
        var driver = Driver(new SimulatedClock(), new Gain(1));
        Assert.Throws<InvalidOperationException>(() => driver.WarmUp(1, Ms(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => driver.WarmUp(-1, Ms(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => driver.WarmUp(1, Ms(-1)));
    }

    [Fact]
    public void AllocatesNothingPerBlock()
    {
        var input = new double[64];
        var output = new double[64];
        var drivers = new RealtimeDriver<double>[10];           // one per run, so that every run picks a ramp up
        for (int k = 0; k < drivers.Length; k++)
        {
            var sum = Gain.Sum();
            drivers[k] = new RealtimeDriver<double>([sum.AsBlockProcessor()], 48000, 64);
            drivers[k].WarmUp(100, TimeSpan.Zero);
            drivers[k].Process(input, output);
            _ = drivers[k].Statistics;
            sum.Ramp("k", 2.0, 32);                             // published before the measurement, picked up inside it
        }

        int run = 0;
        long bytes = Allocated.Bytes(() =>
        {
            var driver = drivers[run++];
            for (int i = 0; i < 100; i++)
            {
                driver.Process(input, output);
                _ = driver.Statistics;
            }
        });

        Assert.Equal(0, bytes);
        Assert.Equal(101, drivers[0].Statistics.Count);
    }

    [Fact]
    public void StatisticsAreReadableWhileProcessing()
    {
        var clock = new SimulatedClock();
        var driver = Driver(clock, new Gain(1, clock) { Cost = i => Ms(1 + (i % 10)) });
        var block = new double[4];
        var worker = new Thread(() =>
        {
            for (int i = 0; i < 20_000; i++)
            {
                driver.Process(block, block);
            }
        });
        worker.Start();
        long previous = 0;
        while (worker.IsAlive)
        {
            var now = driver.Statistics;
            Assert.True(now.Count >= previous && now.Missed <= now.Count && now.P50 <= now.P99 && now.P99 <= now.Max);
            previous = now.Count;
        }

        worker.Join();
        // of 1..10 ms, the six from 5 ms on are longer than the 4 ms of a block
        Assert.Equal((20_000L, 12_000L), (driver.Statistics.Count, driver.Statistics.Missed));
    }
}
