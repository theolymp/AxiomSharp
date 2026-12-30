using System.Runtime;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;

namespace AxiomSharp.Realtime.Tests;

[CollectionDefinition("Latency mode", DisableParallelization = true)]
public class LatencyModeSetting;

[Collection("Latency mode")]
public class RealtimeRunnerTests
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(60);

    private static TimeSpan Ms(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    private static double[] Ramp(int length) => [.. Enumerable.Range(0, length).Select(i => (double)i)];

    [Fact]
    public void RunsTheWholeSignalWithAShortLastBlock()
    {
        var clock = new SimulatedClock();
        var driver = new RealtimeDriver<double>([new Gain(2), new Gain(3)], 1000, 4, clock);
        var device = new SimulatedRealtimeDevice<double>([Ramp(10), Ramp(10)], 1000, 4, clock);
        using var runner = new RealtimeRunner<double>(driver, device);
        runner.Start();
        Assert.True(runner.WaitForEnd(Long));
        runner.Stop();
        Assert.False(runner.IsRunning);
        Assert.Equal(10, device.FramesWritten);
        Assert.Equal(Ramp(10).Select(v => 2 * v), device.Output(0).ToArray());
        Assert.Equal(Ramp(10).Select(v => 3 * v), device.Output(1).ToArray());
        Assert.Equal(3, driver.Statistics.Count);
        Assert.Equal((3L, 0L, default(TimeSpan)), (runner.Lateness.Count, runner.Lateness.Missed, runner.Lateness.Max));
        Assert.Equal(10 * TimeSpan.TicksPerMillisecond, clock.GetTimestamp());      // ten frames at 1 kHz
    }

    [Fact]
    public void SeparatesLatenessFromProcessingTime()
    {
        var clock = new SimulatedClock();
        // blocks of 4 ms; the third takes 9 ms, so the fourth (due 4 ms after it) is read 5 ms late
        var processor = new Gain(1, clock) { Cost = i => i == 2 ? Ms(9) : Ms(1) };
        var driver = new RealtimeDriver<double>([processor], 1000, 4, clock);
        var device = new SimulatedRealtimeDevice<double>([Ramp(20)], 1000, 4, clock, i => i == 1 ? Ms(2) : TimeSpan.Zero);
        using var runner = new RealtimeRunner<double>(driver, device);
        runner.Start();
        Assert.True(runner.WaitForEnd(Long));
        Assert.Equal((5L, 1L, Ms(9)), (driver.Statistics.Count, driver.Statistics.Missed, driver.Statistics.Max));
        // lateness per block: 0, 2, 0, 5, 2 ms
        Assert.Equal((5L, 1L, Ms(5)), (runner.Lateness.Count, runner.Lateness.Missed, runner.Lateness.Max));
    }

    [Fact]
    public void StoresTheExceptionWritesSilenceAndThrowsOnStop()
    {
        var clock = new SimulatedClock();
        var processor = new Gain(1) { Before = i => { if (i == 1) { throw new FormatException("boom"); } } };
        var driver = new RealtimeDriver<double>([processor], 1000, 2, clock);
        var device = new SimulatedRealtimeDevice<double>([[1.0, 2, 3, 4, 5, 6]], 1000, 2, clock);
        var runner = new RealtimeRunner<double>(driver, device);
        runner.Start();
        Assert.True(runner.WaitForEnd(Long));
        Assert.IsType<FormatException>(runner.Error);
        Assert.Equal([1.0, 2, 0, 0, 0, 0], device.Output(0).ToArray());
        Assert.Equal(1, processor.Blocks);                   // not called again after the failure
        Assert.Equal("boom", Assert.Throws<FormatException>(runner.Stop).Message);
        runner.Stop();                                       // only once
        runner.Dispose();
    }

    [Fact]
    public void DisposeDoesNotThrowTheStoredException()
    {
        var driver = new RealtimeDriver<double>([new Gain(1) { Shortfall = 1 }], 1000, 2);
        var device = new SimulatedRealtimeDevice<double>([[1.0, 2]], 1000, 2);
        var runner = new RealtimeRunner<double>(driver, device);
        runner.Start();
        Assert.True(runner.WaitForEnd(Long));
        runner.Dispose();
        Assert.IsType<InvalidOperationException>(runner.Error);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void ABrokenDeviceEndsTheThread(int frames)
    {
        var driver = new RealtimeDriver<double>([new Gain(1)], 1000, 4);
        using var broken = new Broken(frames);
        using var runner = new RealtimeRunner<double>(driver, broken);
        runner.Start();
        Assert.True(runner.WaitForEnd(Long));
        Assert.Throws<InvalidOperationException>(runner.Stop);
    }

    [Fact]
    public void StopEndsAWaitingDevice()
    {
        var driver = new RealtimeDriver<double>([new Gain(1)], 1000, 4);
        using var device = new Broken(0) { Waits = true };
        var runner = new RealtimeRunner<double>(driver, device);
        runner.Start();
        Assert.False(runner.WaitForEnd(TimeSpan.Zero));
        Assert.True(runner.IsRunning);
        runner.Stop();
        Assert.False(runner.IsRunning);
        Assert.Null(runner.Error);
    }

    [Fact]
    public void StartsOnce()
    {
        var driver = new RealtimeDriver<double>([new Gain(1)], 1000, 4);
        var device = new SimulatedRealtimeDevice<double>([Ramp(4)], 1000, 4);
        var runner = new RealtimeRunner<double>(driver, device);
        runner.Start();
        Assert.Throws<InvalidOperationException>(runner.Start);
        runner.Stop();
        Assert.Throws<InvalidOperationException>(runner.Start);

        var unused = new RealtimeRunner<double>(driver, device);
        Assert.True(unused.WaitForEnd(TimeSpan.Zero));
        unused.Stop();
        Assert.Throws<InvalidOperationException>(unused.Start);
    }

    [Fact]
    public void AProcessorCannotStopItsOwnRunner()
    {
        RealtimeRunner<double>? runner = null;
        var processor = new Gain(1) { Before = _ => runner!.Stop() };
        var driver = new RealtimeDriver<double>([processor], 1000, 4);
        runner = new RealtimeRunner<double>(driver, new SimulatedRealtimeDevice<double>([Ramp(4)], 1000, 4));
        runner.Start();
        Assert.True(runner.WaitForEnd(Long));
        Assert.Throws<InvalidOperationException>(runner.Stop);
    }

    [Fact]
    public void RejectsADeviceThatDoesNotFit()
    {
        var driver = new RealtimeDriver<double>([new Gain(1)], 1000, 4);
        SimulatedRealtimeDevice<double> Device(int channels, int rate, int size)
            => new([.. Enumerable.Range(0, channels).Select(_ => Ramp(4))], rate, size);
        Assert.Throws<ArgumentException>(() => new RealtimeRunner<double>(driver, Device(2, 1000, 4)));
        Assert.Throws<ArgumentException>(() => new RealtimeRunner<double>(driver, Device(1, 999, 4)));
        Assert.Throws<ArgumentException>(() => new RealtimeRunner<double>(driver, Device(1, 1000, 5)));
        Assert.Throws<ArgumentException>(() => new RealtimeRunner<double>(driver, Device(1, 1000, 4),
            new RealtimeRunnerOptions { LatencyMode = GCLatencyMode.NoGCRegion }));
        Assert.Throws<ArgumentException>(() => new RealtimeRunner<double>(driver, Device(1, 1000, 4),
            new RealtimeRunnerOptions { Priority = (ThreadPriority)99 }));
    }

    [Fact]
    public void RejectsWrongSignalsAndWrites()
    {
        Assert.Throws<ArgumentException>(() => new SimulatedRealtimeDevice<double>([], 1000, 4));
        Assert.Throws<ArgumentException>(() => new SimulatedRealtimeDevice<double>([Ramp(2), Ramp(3)], 1000, 4));
        var device = new SimulatedRealtimeDevice<double>([Ramp(2), Ramp(2)], 1000, 4);
        Assert.Throws<ArgumentException>(() => device.Write(new double[3]));
        Assert.Throws<ArgumentException>(() => device.Write(new double[6]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SimulatedClock().Advance(TimeSpan.FromTicks(-1)));
    }

    [Fact]
    public void LeavesTheLatencyModeAloneByDefaultAndRestoresOnlyItsOwn()
    {
        var before = GCSettings.LatencyMode;
        var driver = new RealtimeDriver<double>([new Gain(1)], 1000, 4);
        RealtimeRunner<double> Runner(GCLatencyMode? mode) => new(driver,
            new SimulatedRealtimeDevice<double>([Ramp(4)], 1000, 4), new RealtimeRunnerOptions { LatencyMode = mode });
        try
        {
            GCSettings.LatencyMode = GCLatencyMode.Interactive;
            var plain = Runner(null);
            plain.Start();
            Assert.Equal(GCLatencyMode.Interactive, GCSettings.LatencyMode);
            plain.Stop();

            var low = Runner(GCLatencyMode.SustainedLowLatency);
            low.Start();
            Assert.Equal(GCLatencyMode.SustainedLowLatency, GCSettings.LatencyMode);
            low.Stop();
            Assert.Equal(GCLatencyMode.Interactive, GCSettings.LatencyMode);

            var changed = Runner(GCLatencyMode.SustainedLowLatency);
            changed.Start();
            GCSettings.LatencyMode = GCLatencyMode.Batch;       // other code takes over
            changed.Stop();
            Assert.Equal(GCLatencyMode.Batch, GCSettings.LatencyMode);
        }
        finally
        {
            GCSettings.LatencyMode = before;
        }
    }

    [Fact]
    public void TheLoopAllocatesNothing()
    {
        var clock = new SimulatedClock();
        var device = new SimulatedRealtimeDevice<double>([Ramp(64 * 200)], 48000, 64, clock);
        var measuring = new Measuring(device);
        var driver = new RealtimeDriver<double>([Gain.Sum().AsBlockProcessor()], 48000, 64, clock);
        using var runner = new RealtimeRunner<double>(driver, measuring);
        runner.Start();
        Assert.True(runner.WaitForEnd(Long));
        runner.Stop();
        Assert.Equal(200, driver.Statistics.Count);
        Assert.Equal(0, measuring.Allocated);
    }

    // The fewest bytes the processing thread allocates in 18 blocks, from its 20th read on. The minimum, because the counter
    // can jump while other threads allocate (see tests/Shared/Allocated.cs); the helper there only measures its own thread.
    private sealed class Measuring(IRealtimeDevice<double> inner) : IRealtimeDevice<double>
    {
        private int _reads;
        private long _from;

        public long Allocated { get; private set; } = long.MaxValue;

        public int ChannelCount => inner.ChannelCount;

        public Rational SampleRate => inner.SampleRate;

        public int BlockSize => inner.BlockSize;

        public void Start() => inner.Start();

        public int Read(Span<double> input, out long? due)
        {
            int frames = inner.Read(input, out due);
            if (++_reads >= 20 && (_reads - 20) % 18 == 0)
            {
                long now = GC.GetAllocatedBytesForCurrentThread();
                if (_reads > 20)
                {
                    Allocated = Math.Min(Allocated, now - _from);
                }

                _from = now;
            }

            return frames;
        }

        public void Write(ReadOnlySpan<double> output) => inner.Write(output);

        public void Stop() => inner.Stop();
    }

    // returns a given number of frames, or waits until it is stopped
    private sealed class Broken(int frames) : IRealtimeDevice<double>, IDisposable
    {
        private readonly ManualResetEventSlim _stopped = new();

        public bool Waits { get; init; }

        public int ChannelCount => 1;

        public Rational SampleRate => 1000;

        public int BlockSize => 4;

        public void Dispose() => _stopped.Dispose();

        public void Start()
        {
        }

        public int Read(Span<double> input, out long? due)
        {
            due = null;
            if (Waits)
            {
                _stopped.Wait();
            }

            return frames;
        }

        public void Write(ReadOnlySpan<double> output)
        {
        }

        public void Stop() => _stopped.Set();
    }
}
