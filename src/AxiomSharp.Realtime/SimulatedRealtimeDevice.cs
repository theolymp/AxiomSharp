using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Realtime;

/// <summary>
/// A device in memory: it delivers a given signal block by block without waiting and keeps what is written. With a
/// <see cref="SimulatedClock"/> it also simulates the time: the block that ends with frame $n$ is due $n / f_s$ seconds after
/// <see cref="Start"/>, and <see cref="Read"/> moves the clock there, plus the wake-up delay. A clock that is already later
/// stays, so slow processing shows up as lateness.
/// </summary>
/// <typeparam name="T">The sample type.</typeparam>
public sealed class SimulatedRealtimeDevice<T> : IRealtimeDevice<T>
    where T : unmanaged, IBinaryFloatingPointIeee754<T>
{
    private readonly T[][] _input;
    private readonly T[][] _output;
    private readonly SimulatedClock? _clock;
    private readonly Func<int, TimeSpan>? _wakeUpDelay;
    private readonly BlockClock _blocks;
    private readonly int _frames;
    private long _origin;
    private int _read;
    private int _written;
    private int _block;
    private volatile bool _stopped;

    /// <summary>The same with the sample rate given with its unit, such as <c>48.Kilohertz()</c>.</summary>
    public SimulatedRealtimeDevice(IReadOnlyList<T[]> input, HertzValue sampleRate, int blockSize, SimulatedClock? clock = null,
        Func<int, TimeSpan>? wakeUpDelay = null)
        : this(input, sampleRate.Hertz, blockSize, clock, wakeUpDelay)
    {
    }

    /// <summary>A device over one signal per channel, all of the same length. The signals are copied.</summary>
    /// <param name="input">The input of each channel.</param>
    /// <param name="sampleRate">Frames per second.</param>
    /// <param name="blockSize">Frames per block; the last block may be shorter.</param>
    /// <param name="clock">The simulated time; without it the device reports no due times.</param>
    /// <param name="wakeUpDelay">The delay after the due time of the block with the given index, from 0 on.</param>
    /// <exception cref="ArgumentException">No channel, or channels of different length.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A sample rate or block size out of range.</exception>
    public SimulatedRealtimeDevice(IReadOnlyList<T[]> input, Rational sampleRate, int blockSize, SimulatedClock? clock = null,
        Func<int, TimeSpan>? wakeUpDelay = null)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(blockSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(blockSize, 1 << 24);
        if (input.Count == 0 || input.Any(c => c is null) || input.Any(c => c.Length != input[0].Length))
        {
            throw new ArgumentException("Every channel needs a signal of the same length.", nameof(input));
        }

        _input = [.. input.Select(c => (T[])c.Clone())];
        _frames = _input[0].Length;
        _output = [.. input.Select(_ => new T[_frames])];
        _blocks = new BlockClock(sampleRate, clock ?? TimeProvider.System);
        _clock = clock;
        _wakeUpDelay = wakeUpDelay;
        SampleRate = sampleRate;
        BlockSize = blockSize;
    }

    /// <inheritdoc/>
    public int ChannelCount => _input.Length;

    /// <inheritdoc/>
    public Rational SampleRate { get; }

    /// <inheritdoc/>
    public int BlockSize { get; }

    /// <summary>The number of frames written so far.</summary>
    public int FramesWritten => Volatile.Read(ref _written);

    /// <summary>The frames written to a channel so far.</summary>
    public ReadOnlySpan<T> Output(int channel) => _output[channel].AsSpan(0, FramesWritten);

    /// <inheritdoc/>
    public void Start()
    {
        _origin = _clock?.GetTimestamp() ?? 0;
        _read = _block = 0;
        _stopped = false;
        Volatile.Write(ref _written, 0);
    }

    /// <inheritdoc/>
    public int Read(Span<T> input, out long? due)
    {
        due = null;
        int frames = Math.Min(BlockSize, _frames - _read);
        if (_stopped || frames == 0)
        {
            return 0;
        }

        for (int k = 0; k < _input.Length; k++)
        {
            _input[k].AsSpan(_read, frames).CopyTo(input.Slice(k * frames, frames));
        }

        _read += frames;
        if (_clock is not null)
        {
            long ready = _origin + _blocks.Ticks(_read);
            var delay = _wakeUpDelay?.Invoke(_block) ?? TimeSpan.Zero;
            _clock.AdvanceTo(ready + delay.Ticks);
            due = ready;
        }

        _block++;
        return frames;
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">More samples than are left, or not the same number for every channel.</exception>
    public void Write(ReadOnlySpan<T> output)
    {
        int frames = output.Length / _input.Length;
        if (output.Length % _input.Length != 0 || frames > _frames - _written)
        {
            throw new ArgumentException($"{output.Length} samples do not fit the output.", nameof(output));
        }

        for (int k = 0; k < _output.Length; k++)
        {
            output.Slice(k * frames, frames).CopyTo(_output[k].AsSpan(_written));
        }

        Volatile.Write(ref _written, _written + frames);
    }

    /// <inheritdoc/>
    public void Stop() => _stopped = true;
}
