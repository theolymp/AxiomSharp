using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;

namespace AxiomSharp.Audio;

/// <summary>The common part of the readers of uncompressed files: blocks of samples from a stream, without allocation per block.</summary>
public abstract class PcmStreamReader : IAudioReader, IAsyncDisposable
{
    private readonly Stream _stream;
    private readonly bool _leaveOpen;
    private readonly byte[] _bytes;
    private readonly bool _bigEndian;
    private long _remaining;

    private protected PcmStreamReader(Stream stream, bool leaveOpen, FormatHeader header)
    {
        (_stream, _leaveOpen, _bigEndian) = (stream, leaveOpen, header.BigEndian);
        (SampleRate, Layout, Format, Frames) = (header.SampleRate, header.Layout, header.Format, header.Frames);
        _remaining = header.Frames ?? long.MaxValue;
        int frame = SampleConvert.BytesPerSample(Format) * Layout.Count;
        _bytes = new byte[Math.Max(1, 32768 / frame) * frame];
    }

    internal readonly record struct FormatHeader(Rational SampleRate, ChannelLayout Layout, SampleFormat Format, long? Frames, bool BigEndian);

    /// <inheritdoc/>
    public Rational SampleRate { get; }

    /// <inheritdoc/>
    public ChannelLayout Layout { get; }

    /// <summary>How the samples are stored.</summary>
    public SampleFormat Format { get; }

    /// <summary>
    /// The number of frames according to the header; <see langword="null"/> if the header leaves it open and the stream cannot
    /// seek. Then the data end with the stream.
    /// </summary>
    public long? Frames { get; }

    // AIFF stores signed 8-bit samples; flipping the top bit turns them into the unsigned form
    private protected virtual bool Signed8 => false;

    private int FrameBytes => SampleConvert.BytesPerSample(Format) * Layout.Count;

    /// <inheritdoc/>
    public int Read(Span<float> interleaved) => ReadBlocks(interleaved);

    /// <inheritdoc/>
    public int Read(Span<double> interleaved) => ReadBlocks(interleaved);

    /// <inheritdoc/>
    public ValueTask<int> ReadAsync(Memory<float> interleaved, CancellationToken cancellationToken = default) =>
        ReadBlocksAsync(interleaved, cancellationToken);

    /// <inheritdoc/>
    public ValueTask<int> ReadAsync(Memory<double> interleaved, CancellationToken cancellationToken = default) =>
        ReadBlocksAsync(interleaved, cancellationToken);

    /// <summary>Reads the stored integers without rounding; only for integer formats.</summary>
    /// <exception cref="InvalidOperationException">The file holds floating-point samples.</exception>
    public int ReadPcm(Span<int> interleaved)
    {
        if (!SampleConvert.IsInteger(Format))
        {
            throw new InvalidOperationException("The file holds floating-point samples, not integers.");
        }

        int done = 0, want = Wanted(interleaved.Length);
        while (done < want && _remaining > 0)
        {
            var block = Block(want - done);
            block = block[..Complete(_stream.ReadAtLeast(block, block.Length, false), block.Length)];
            SampleConvert.DecodeIntegers(block, Format, interleaved[(done * Layout.Count)..], _bigEndian);
            done += block.Length / FrameBytes;
        }

        return done;
    }

    private int ReadBlocks<T>(Span<T> destination)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        int done = 0, want = Wanted(destination.Length);
        while (done < want && _remaining > 0)
        {
            var block = Block(want - done);
            block = block[..Complete(_stream.ReadAtLeast(block, block.Length, false), block.Length)];
            SampleConvert.Decode(block, Format, destination[(done * Layout.Count)..], _bigEndian);
            done += block.Length / FrameBytes;
        }

        return done;
    }

    private async ValueTask<int> ReadBlocksAsync<T>(Memory<T> destination, CancellationToken token)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        int done = 0, want = Wanted(destination.Length);
        while (done < want && _remaining > 0)
        {
            int length = Block(want - done).Length;
            var memory = _bytes.AsMemory(0, length);
            length = Complete(await _stream.ReadAtLeastAsync(memory, length, false, token).ConfigureAwait(false), length);
            SampleConvert.Decode(memory.Span[..length], Format, destination.Span[(done * Layout.Count)..], _bigEndian);
            done += length / FrameBytes;
        }

        return done;
    }

    private int Wanted(int samples)
    {
        int frames = samples / Layout.Count;
        return frames == 0 && _remaining > 0
            ? throw new ArgumentException("The destination cannot hold one frame.", nameof(samples))
            : (int)Math.Min(frames, _remaining);
    }

    private Span<byte> Block(int frames) => _bytes.AsSpan(0, (int)Math.Min(_bytes.Length, (long)frames * FrameBytes));

    // the number of valid bytes; without a declared length the stream ends the data, an incomplete last frame is dropped
    private int Complete(int read, int expected)
    {
        if (read < expected)
        {
            _remaining = 0;
            expected = Frames is null ? read - read % FrameBytes : throw new InvalidDataException("The file ends inside the sample data.");
        }
        else if (Frames is not null)
        {
            _remaining -= expected / FrameBytes;
        }

        if (Signed8 && Format == SampleFormat.UInt8)
        {
            foreach (ref var b in _bytes.AsSpan(0, expected))
            {
                b ^= 0x80;
            }
        }

        return expected;
    }

    /// <summary>Closes the stream unless the reader was opened with <c>leaveOpen</c>.</summary>
    public void Dispose()
    {
        if (!_leaveOpen)
        {
            _stream.Dispose();
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>Asynchronous <see cref="Dispose"/>.</summary>
    public async ValueTask DisposeAsync()
    {
        if (!_leaveOpen)
        {
            await _stream.DisposeAsync().ConfigureAwait(false);
        }

        GC.SuppressFinalize(this);
    }
}
