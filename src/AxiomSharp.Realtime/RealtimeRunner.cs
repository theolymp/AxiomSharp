using System.Numerics;
using System.Runtime;
using System.Runtime.ExceptionServices;

namespace AxiomSharp.Realtime;

/// <summary>
/// A dedicated thread that reads blocks from an <see cref="IRealtimeDevice{T}"/>, runs them through a
/// <see cref="RealtimeDriver{T}"/> and writes the result. A runner runs once.
/// </summary>
/// <typeparam name="T">The sample type.</typeparam>
/// <remarks>
/// <para>After <see cref="Start"/> the loop itself allocates nothing.</para>
/// <para>If processing fails, the exception is stored in <see cref="Error"/>, the processors are not called again, and the
/// loop goes on writing silence until the end. If the device fails, the exception is stored and the thread ends. In both
/// cases <see cref="Stop"/> throws the first stored exception.</para>
/// </remarks>
public sealed class RealtimeRunner<T> : IDisposable
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly RealtimeDriver<T> _driver;
    private readonly IRealtimeDevice<T> _device;
    private readonly RealtimeRunnerOptions _options;
    private readonly TimingHistogram _lateness = new();
    private readonly BlockClock _clock;
    private readonly Lock _gate = new();
    private Thread? _thread;
    private Thread? _self;        // set by the processing thread itself, before it can call back
    private T[] _input = [];
    private T[] _output = [];
    private ExceptionDispatchInfo? _error;
    private GCLatencyMode _previousMode;
    private GCLatencyMode? _appliedMode;
    private volatile bool _stopRequested;
    private bool _used;
    private bool _stopped;

    /// <summary>A runner for a driver and a device with the same channels and sample rate.</summary>
    /// <exception cref="ArgumentException">
    /// Channels or sample rate differ, or the blocks of the device are larger than those of the driver.
    /// </exception>
    public RealtimeRunner(RealtimeDriver<T> driver, IRealtimeDevice<T> device, RealtimeRunnerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(driver);
        ArgumentNullException.ThrowIfNull(device);
        if (device.ChannelCount != driver.ChannelCount || device.SampleRate != driver.SampleRate
            || device.BlockSize <= 0 || device.BlockSize > driver.MaxBlockSize)
        {
            throw new ArgumentException(
                "The device needs the channels and the sample rate of the driver and blocks that are not larger.", nameof(device));
        }

        _options = options ?? new RealtimeRunnerOptions();
        if (!Enum.IsDefined(_options.Priority))
        {
            throw new ArgumentException("Unknown thread priority.", nameof(options));
        }

        if (_options.LatencyMode is { } mode && (!Enum.IsDefined(mode) || mode == GCLatencyMode.NoGCRegion))
        {
            throw new ArgumentException($"The latency mode {mode} cannot be set.", nameof(options));
        }

        _driver = driver;
        _device = device;
        _clock = new BlockClock(driver.SampleRate, driver.TimeProvider);
    }

    /// <summary>
    /// How long after its due time each block arrived, for the blocks whose device reports a due time.
    /// <see cref="TimingStatistics.Missed"/> counts blocks that arrived more than one block duration late. May be read from
    /// any thread. The processing times are in <see cref="RealtimeDriver{T}.Statistics"/>.
    /// </summary>
    public TimingStatistics Lateness => _lateness.Read();

    /// <summary>The first exception of the processing thread, or null.</summary>
    public Exception? Error => Volatile.Read(ref _error)?.SourceException;

    /// <summary>True while the processing thread is alive.</summary>
    public bool IsRunning => Volatile.Read(ref _thread) is { IsAlive: true };

    /// <summary>Starts the device and the thread.</summary>
    /// <exception cref="InvalidOperationException">The runner has been started or stopped before.</exception>
    public void Start()
    {
        lock (_gate)
        {
            if (_used)
            {
                throw new InvalidOperationException("A runner runs once.");
            }

            _used = true;
            _input = new T[checked(_device.ChannelCount * _device.BlockSize)];
            _output = new T[_input.Length];
            var thread = new Thread(Run) { IsBackground = true, Name = "AxiomSharp realtime", Priority = _options.Priority };
            Apply();
            try
            {
                _device.Start();
#pragma warning disable CA1416 // a real-time thread is the purpose of this type; the browser has none and throws here
                thread.Start();
#pragma warning restore CA1416
            }
            catch
            {
                _stopped = true;
                Restore();
                throw;
            }

            Volatile.Write(ref _thread, thread);
        }
    }

    /// <summary>
    /// Waits until the thread has ended by itself, because the device has no more blocks or has failed. It does not stop the
    /// runner and does not throw the stored exception; call <see cref="Stop"/> for that.
    /// </summary>
    /// <returns>False if the thread is still running after <paramref name="timeout"/>.</returns>
    public bool WaitForEnd(TimeSpan timeout)
    {
        ThrowOnOwnThread();
        return Volatile.Read(ref _thread)?.Join(timeout) ?? true;
    }

    /// <summary>
    /// Stops the device, waits for the thread, restores the latency mode and throws the stored exception with its original
    /// stack trace. A block that is being processed is finished first. Further calls do nothing.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Called from the processing thread; a processor or device must not stop its own runner.
    /// </exception>
    public void Stop() => Shutdown()?.Throw();

    /// <summary>As <see cref="Stop"/>, but without throwing the stored exception, which stays in <see cref="Error"/>.</summary>
    public void Dispose() => Shutdown();

    // the stored exception, if this call is the one that stopped the runner
    private ExceptionDispatchInfo? Shutdown()
    {
        ThrowOnOwnThread();
        lock (_gate)
        {
            if (_stopped)
            {
                return null;
            }

            _stopped = true;
            _used = true;
            if (_thread is not { } thread)
            {
                return null;
            }

            _stopRequested = true;
            try
            {
                _device.Stop();
            }
            catch (Exception e)
            {
                Store(e);
            }

            thread.Join();
            Restore();
            return Volatile.Read(ref _error);
        }
    }

    private void ThrowOnOwnThread()
    {
        if (Thread.CurrentThread == Volatile.Read(ref _self))
        {
            throw new InvalidOperationException("The processing thread cannot wait for itself.");
        }
    }

    private void Run()
    {
        Volatile.Write(ref _self, Thread.CurrentThread);
        try
        {
            int channels = _device.ChannelCount, size = _device.BlockSize;
            bool failed = false;
            while (!_stopRequested)
            {
                int frames = _device.Read(_input, out long? due);
                if (frames == 0)
                {
                    break;
                }

                if (frames < 0 || frames > size)
                {
                    throw new InvalidOperationException($"The device returned {frames} frames for blocks of at most {size}.");
                }

                if (due is { } ready)
                {
                    long late = Math.Max(0, _driver.TimeProvider.GetTimestamp() - ready);
                    _lateness.Record(_clock.Nanoseconds(late), _clock.Exceeds(late, frames));
                }

                var output = _output.AsSpan(0, frames * channels);
                if (!failed)
                {
                    try
                    {
                        _driver.Process(_input.AsSpan(0, output.Length), output);
                    }
                    catch (Exception e)
                    {
                        Store(e);
                        failed = true;
                    }
                }

                if (failed)
                {
                    output.Clear();
                }

                _device.Write(output);
            }
        }
        catch (Exception e)
        {
            // an exception that leaves a thread ends the process
            Store(e);
        }
    }

    private void Store(Exception e) => Interlocked.CompareExchange(ref _error, ExceptionDispatchInfo.Capture(e), null);

    private void Apply()
    {
        if (_options.LatencyMode is { } mode)
        {
            _previousMode = GCSettings.LatencyMode;
            GCSettings.LatencyMode = mode;
            _appliedMode = GCSettings.LatencyMode;   // the runtime may keep another mode
        }
    }

    private void Restore()
    {
        if (_appliedMode is { } mine && GCSettings.LatencyMode == mine)
        {
            GCSettings.LatencyMode = _previousMode;
        }

        _appliedMode = null;
    }
}
