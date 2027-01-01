using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;

namespace AxiomSharp.Realtime;

/// <summary>
/// Runs one <see cref="IBlockProcessor{T}"/> per channel on one block at a time and measures how long each block takes
/// compared with how long it lasts. A block of $N$ frames at the sample rate $f_s$ lasts $N / f_s$ seconds; a block
/// whose processing takes longer has missed its deadline. This is soft real time: the deadline is observed, not enforced.
/// </summary>
/// <typeparam name="T">The sample type.</typeparam>
/// <remarks>
/// <para>Blocks are planar: with $C$ channels and $N$ frames, channel $k$ is the $N$ samples from index $kN$ on.</para>
/// <para><see cref="Process"/> may be called from any thread, for example from the callback of an audio API, but not from
/// two threads at once. <see cref="Statistics"/> may be read from any thread at any time. <see cref="Process"/> allocates
/// nothing and takes no lock as long as the processors do not.</para>
/// <para>Parameters are handed over by the processors themselves: <c>Set</c> and <c>Ramp</c> of a
/// <see cref="Core.Compilation.RunningRecursion{T}"/> may be called from a control thread while blocks are processed. They
/// allocate on the calling thread, not on the processing thread.</para>
/// </remarks>
public sealed class RealtimeDriver<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private const int StalledLimit = 100_000;

    private readonly IBlockProcessor<T>[] _processors;
    private readonly TimingHistogram _histogram = new();
    private readonly BlockClock _clock;
    private int _busy;

    /// <summary>The same with the sample rate given with its unit, such as <c>48.Kilohertz()</c>.</summary>
    public RealtimeDriver(IReadOnlyList<IBlockProcessor<T>> processors, HertzValue sampleRate, int maxBlockSize, TimeProvider? timeProvider = null)
        : this(processors, sampleRate.Hertz, maxBlockSize, timeProvider)
    {
    }

    /// <summary>A driver with one processor per channel.</summary>
    /// <param name="processors">One processor for each channel, all different instances.</param>
    /// <param name="sampleRate">Frames per second.</param>
    /// <param name="maxBlockSize">The largest number of frames of a block, at most $2^{24}$.</param>
    /// <param name="timeProvider">The clock of the measurements, by default <see cref="TimeProvider.System"/>.</param>
    /// <exception cref="ArgumentException">No processor, a null one, or one instance for two channels.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A sample rate or block size out of range.</exception>
    public RealtimeDriver(IReadOnlyList<IBlockProcessor<T>> processors, Rational sampleRate, int maxBlockSize,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(processors);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBlockSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxBlockSize, 1 << 24);
        _processors = [.. processors];
        if (_processors.Length == 0 || _processors.Any(p => p is null)
            || _processors.Distinct(ReferenceEqualityComparer.Instance).Count() != _processors.Length)
        {
            throw new ArgumentException("Every channel needs a processor of its own.", nameof(processors));
        }

        TimeProvider = timeProvider ?? TimeProvider.System;
        _clock = new BlockClock(sampleRate, TimeProvider);
        SampleRate = sampleRate;
        MaxBlockSize = maxBlockSize;
    }

    /// <summary>The number of channels.</summary>
    public int ChannelCount => _processors.Length;

    /// <summary>Frames per second.</summary>
    public Rational SampleRate { get; }

    /// <summary>The largest number of frames of a block.</summary>
    public int MaxBlockSize { get; }

    /// <summary>The clock of the measurements.</summary>
    public TimeProvider TimeProvider { get; }

    /// <summary>The processing times of the blocks since the start or the last <see cref="Reset"/> or <see cref="WarmUp"/>.</summary>
    public TimingStatistics Statistics => _histogram.Read();

    /// <summary>The exact duration of a block in seconds, $N / f_s$.</summary>
    public Rational BlockDuration(int frames)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frames);
        return (Rational)frames / SampleRate;
    }

    /// <summary>
    /// Processes one planar block and records its duration. An empty block does nothing and is not counted.
    /// </summary>
    /// <param name="input"><see cref="ChannelCount"/> times the number of frames samples.</param>
    /// <param name="output">As long as the input; the same memory or separate memory.</param>
    /// <exception cref="ArgumentException">A length or overlap does not fit.</exception>
    /// <exception cref="InvalidOperationException">
    /// A processor does not return as many samples as it gets, or a block is already being processed.
    /// </exception>
    /// <remarks>
    /// If a processor fails, the output is set to silence (all zeros) and the exception is passed on; the block is not
    /// counted, and the processors are in an undefined state until <see cref="Reset"/>.
    /// </remarks>
    public void Process(ReadOnlySpan<T> input, Span<T> output)
    {
        int channels = _processors.Length;
        int frames = input.Length / channels;
        if (input.Length % channels != 0 || frames > MaxBlockSize)
        {
            throw new ArgumentException(
                $"A block has {channels} channel(s) of at most {MaxBlockSize} frames each, not {input.Length} samples.", nameof(input));
        }

        if (output.Length != input.Length)
        {
            throw new ArgumentException($"Input and output differ in length ({input.Length} and {output.Length}).", nameof(output));
        }

        if (input.Overlaps(output, out int offset) && offset != 0)
        {
            throw new ArgumentException("Input and output overlap partially; use the same memory or separate memory.", nameof(output));
        }

        if (frames == 0)
        {
            return;
        }

        Enter();
        try
        {
            long start = TimeProvider.GetTimestamp();
            // all channels are asked before any of them consumes the block
            for (int k = 0; k < channels; k++)
            {
                RequireCount(_processors[k].OutputCount(frames), frames, k);
            }

            for (int k = 0; k < channels; k++)
            {
                RequireCount(_processors[k].Process(input.Slice(k * frames, frames), output.Slice(k * frames, frames)), frames, k);
            }

            long elapsed = TimeProvider.GetTimestamp() - start;
            _histogram.Record(_clock.Nanoseconds(elapsed), _clock.Exceeds(elapsed, frames));
        }
        catch
        {
            output.Clear();
            throw;
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    /// <summary>
    /// Processes blocks of <see cref="MaxBlockSize"/> frames of seeded noise until both <paramref name="blocks"/> blocks and
    /// <paramref name="duration"/> have passed, then calls <see cref="Reset"/>. Call it before the start, so that the runtime
    /// has compiled the code of the processors with full optimisation (tiered compilation counts calls and waits for a
    /// quiet time, so both a number of calls and a time are needed).
    /// </summary>
    /// <remarks>
    /// The reset clears the state of the processors and the statistics. For a compiled recursion, parameters keep their
    /// values, but a ramp that a block of the warm-up has picked up is at its end afterwards: start ramps after the warm-up.
    /// Allocates its buffers.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">A negative number of blocks or duration.</exception>
    /// <exception cref="InvalidOperationException">
    /// The duration is positive and the clock does not move, as with a <see cref="SimulatedClock"/> that nothing advances.
    /// </exception>
    public void WarmUp(int blocks, TimeSpan duration)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(blocks);
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        var input = new T[checked(_processors.Length * MaxBlockSize)];
        var output = new T[input.Length];
        uint seed = 1;
        for (int i = 0; i < input.Length; i++)
        {
            seed = unchecked((seed * 1664525) + 1013904223);
            input[i] = T.CreateTruncating((int)(seed >> 16) - 32768) / T.CreateTruncating(65536);
        }

        long start = TimeProvider.GetTimestamp();
        for (long done = 0; done < blocks || TimeProvider.GetElapsedTime(start) < duration; done++)
        {
            Process(input, output);
            if (done == (long)blocks + StalledLimit && TimeProvider.GetTimestamp() == start)
            {
                Reset();
                throw new InvalidOperationException("The clock does not advance, so the warm-up time would never pass.");
            }
        }

        Reset();
    }

    /// <summary>Resets every processor and clears the statistics.</summary>
    /// <exception cref="InvalidOperationException">A block is being processed.</exception>
    public void Reset()
    {
        Enter();
        try
        {
            foreach (var processor in _processors)
            {
                processor.Reset();
            }

            _histogram.Clear();
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    private void Enter()
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0)
        {
            throw new InvalidOperationException("The driver is processing a block; it is for one thread at a time.");
        }
    }

    private static void RequireCount(int count, int frames, int channel)
    {
        if (count != frames)
        {
            throw new InvalidOperationException(
                $"The processor of channel {channel} returns {count} samples for {frames}; a real-time block needs as many out as in.");
        }
    }
}
