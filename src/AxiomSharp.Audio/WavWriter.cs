using System.Buffers.Binary;
using System.Numerics;
using AxiomSharp.Streaming;

namespace AxiomSharp.Audio;

/// <summary>When a written WAV file uses the 64-bit form RF64.</summary>
public enum Rf64Mode
{
    /// <summary>Reserve room on seekable streams and switch to RF64 if the file outgrows 4 GiB.</summary>
    Auto,

    /// <summary>Always write RF64.</summary>
    Always,

    /// <summary>Plain RIFF without reserved room; writing more than 4 GiB fails.</summary>
    Never,
}

/// <summary>
/// Streaming writer of WAV and RF64 files. The sizes in the header are completed by <see cref="Complete"/> or
/// <see cref="Dispose"/> on seekable streams; other streams need the number of frames in advance. Integer formats follow the rules of
/// <see cref="SampleConvert"/>: nearest value with ties upwards, saturation at full scale; dither is not applied.
/// </summary>
/// <example><code>
/// using var writer = new WavWriter(File.Create("out.wav"), SampleFormat.Int16, 48000, ChannelLayout.Stereo);
/// writer.Write&lt;float&gt;(interleavedBlock);
/// </code></example>
public sealed class WavWriter : IDisposable, IAsyncDisposable
{
    internal static ReadOnlySpan<byte> SubFormatTail => [0, 0, 0, 0, 0x10, 0, 0x80, 0, 0, 0xAA, 0, 0x38, 0x9B, 0x71];

    private readonly Stream _stream;
    private readonly bool _leaveOpen;
    private readonly long? _declaredFrames;
    private readonly byte[] _bytes;
    private readonly long _start;
    private readonly int _headerLength;
    private readonly byte[] _header;
    private readonly int _ds64Offset;
    private readonly int _factOffset;
    private readonly int _frameBytes;
    private readonly Rf64Mode _mode;
    private long _dataBytes;
    private bool _completed;

    // largest size of a RIFF file; lowered by tests to exercise the switch to RF64
    internal long RiffLimit { get; set; } = uint.MaxValue - 1L;

    /// <summary>Writes the header.</summary>
    /// <param name="stream">The destination.</param>
    /// <param name="format">How the samples are stored.</param>
    /// <param name="sampleRate">The sample rate in hertz.</param>
    /// <param name="layout">The channel layout; a mid/side flag cannot be stored.</param>
    /// <param name="frames">The number of frames that will be written; required if the stream cannot seek.</param>
    /// <param name="rf64">When to use the 64-bit form.</param>
    /// <param name="leaveOpen">Keep the stream open on disposal.</param>
    public WavWriter(Stream stream, SampleFormat format, int sampleRate, ChannelLayout layout, long? frames = null,
        Rf64Mode rf64 = Rf64Mode.Auto, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(layout.Count, 1, nameof(layout));
        if (!stream.CanSeek && frames is null)
        {
            throw new ArgumentException("A stream that cannot seek needs the number of frames in advance.", nameof(frames));
        }

        _frameBytes = SampleConvert.BytesPerSample(format) * layout.Count;
        if (_frameBytes > ushort.MaxValue || (long)sampleRate * _frameBytes > uint.MaxValue)
        {
            throw new ArgumentException("The format does not fit into the header fields.", nameof(layout));
        }

        if (frames is < 0 || frames > (long.MaxValue - 128) / _frameBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(frames), frames, "Invalid number of frames.");
        }

        (_stream, _leaveOpen, _declaredFrames, _mode, Format, SampleRate, Layout) = (stream, leaveOpen, frames, rf64, format, sampleRate, layout);
        _bytes = new byte[Math.Max(1, 32768 / _frameBytes) * _frameBytes];
        _start = stream.CanSeek ? stream.Position : 0;

        uint mask = layout.SpeakerMask;
        bool extensible = layout.Count > 2 || format is SampleFormat.Int24 or SampleFormat.Int32
            || (!layout.IsMidSide && mask != ChannelLayout.Default(layout.Count).SpeakerMask && mask != 0);
        bool isFloat = !SampleConvert.IsInteger(format);
        int formatSize = extensible ? 40 : isFloat ? 18 : 16;
        long declaredData = (frames ?? 0) * _frameBytes;
        bool large = rf64 == Rf64Mode.Always
            || (!stream.CanSeek && declaredData + 80 + formatSize > RiffLimit);
        if (large && rf64 == Rf64Mode.Never)
        {
            throw new ArgumentException("The data do not fit into a RIFF file.", nameof(frames));
        }

        bool reserve = large || (rf64 == Rf64Mode.Auto && stream.CanSeek);
        _ds64Offset = reserve ? 12 : -1;
        _headerLength = 12 + (reserve ? 36 : 0) + 8 + formatSize + (isFloat ? 12 : 0) + 8;
        _factOffset = isFloat ? _headerLength - 12 : -1;

        var header = new byte[_headerLength];
        var h = header.AsSpan();
        "RIFF"u8.CopyTo(h);
        "WAVE"u8.CopyTo(h[8..]);
        int at = 12;
        if (reserve)
        {
            "JUNK"u8.CopyTo(h[at..]);
            BinaryPrimitives.WriteUInt32LittleEndian(h[(at + 4)..], 28);
            at += 36;
        }

        "fmt "u8.CopyTo(h[at..]);
        BinaryPrimitives.WriteUInt32LittleEndian(h[(at + 4)..], (uint)formatSize);
        var f = h.Slice(at + 8, formatSize);
        int tag = isFloat ? 3 : 1;
        BinaryPrimitives.WriteUInt16LittleEndian(f, (ushort)(extensible ? 0xFFFE : tag));
        BinaryPrimitives.WriteUInt16LittleEndian(f[2..], (ushort)layout.Count);
        BinaryPrimitives.WriteUInt32LittleEndian(f[4..], (uint)sampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(f[8..], (uint)(sampleRate * (long)_frameBytes));
        BinaryPrimitives.WriteUInt16LittleEndian(f[12..], (ushort)_frameBytes);
        BinaryPrimitives.WriteUInt16LittleEndian(f[14..], (ushort)(8 * SampleConvert.BytesPerSample(format)));
        if (extensible)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(f[16..], 22);
            BinaryPrimitives.WriteUInt16LittleEndian(f[18..], (ushort)(8 * SampleConvert.BytesPerSample(format)));
            BinaryPrimitives.WriteUInt32LittleEndian(f[20..], mask);
            BinaryPrimitives.WriteUInt16LittleEndian(f[24..], (ushort)tag);
            SubFormatTail.CopyTo(f[26..]);
        }

        at += 8 + formatSize;
        if (isFloat)
        {
            "fact"u8.CopyTo(h[at..]);
            BinaryPrimitives.WriteUInt32LittleEndian(h[(at + 4)..], 4);
            at += 12;
        }

        "data"u8.CopyTo(h[at..]);
        Sizes(header, declaredData, large);
        stream.Write(header);
        _header = header;
    }

    /// <summary>How the samples are stored.</summary>
    public SampleFormat Format { get; }

    /// <summary>The sample rate in hertz.</summary>
    public int SampleRate { get; }

    /// <summary>The channel layout.</summary>
    public ChannelLayout Layout { get; }

    /// <summary>The number of frames written so far.</summary>
    public long FramesWritten => _dataBytes / _frameBytes;

    /// <summary>Writes interleaved samples; the length must be a multiple of the number of channels.</summary>
    public void Write<T>(ReadOnlySpan<T> interleaved)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        CheckBlock(interleaved.Length);
        int size = SampleConvert.BytesPerSample(Format);
        while (!interleaved.IsEmpty)
        {
            int count = Math.Min(interleaved.Length, _bytes.Length / size);
            SampleConvert.Encode(interleaved[..count], Format, _bytes);
            _stream.Write(_bytes.AsSpan(0, count * size));
            _dataBytes += count * size;
            interleaved = interleaved[count..];
        }
    }

    /// <summary>Asynchronous <see cref="Write{T}(ReadOnlySpan{T})"/>.</summary>
    public async ValueTask WriteAsync<T>(ReadOnlyMemory<T> interleaved, CancellationToken cancellationToken = default)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        CheckBlock(interleaved.Length);
        int size = SampleConvert.BytesPerSample(Format);
        while (!interleaved.IsEmpty)
        {
            int count = Math.Min(interleaved.Length, _bytes.Length / size);
            SampleConvert.Encode(interleaved.Span[..count], Format, _bytes);
            await _stream.WriteAsync(_bytes.AsMemory(0, count * size), cancellationToken).ConfigureAwait(false);
            _dataBytes += count * size;
            interleaved = interleaved[count..];
        }
    }

    /// <summary>Writes a whole buffer; its channel count must match.</summary>
    public void Write<T>(AudioBuffer<T> buffer)
        where T : unmanaged, IBinaryFloatingPointIeee754<T>
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (buffer.Channels != Layout.Count)
        {
            throw new ArgumentException("The number of channels differs.", nameof(buffer));
        }

        var block = new T[1024 * buffer.Channels];
        for (int start = 0; start < buffer.Frames; start += 1024)
        {
            var slice = buffer.Slice(start, Math.Min(1024, buffer.Frames - start));
            slice.CopyInterleaved(block);
            Write<T>(block.AsSpan(0, slice.Frames * slice.Channels));
        }
    }

    /// <summary>Writes integer samples unchanged: interleaved values of the bit depth of the format.</summary>
    /// <exception cref="InvalidOperationException">The format is floating point.</exception>
    public void WritePcm(ReadOnlySpan<int> interleaved)
    {
        if (!SampleConvert.IsInteger(Format))
        {
            throw new InvalidOperationException("Integer samples need an integer format.");
        }

        CheckBlock(interleaved.Length);
        int size = SampleConvert.BytesPerSample(Format);
        while (!interleaved.IsEmpty)
        {
            int count = Math.Min(interleaved.Length, _bytes.Length / size);
            SampleConvert.EncodeIntegers(interleaved[..count], Format, _bytes);
            _stream.Write(_bytes.AsSpan(0, count * size));
            _dataBytes += count * size;
            interleaved = interleaved[count..];
        }
    }

    private void CheckBlock(int samples)
    {
        ObjectDisposedException.ThrowIf(_completed, this);
        if (samples % Layout.Count != 0)
        {
            throw new ArgumentException("The number of samples must be a multiple of the number of channels.", nameof(samples));
        }

        long total = _dataBytes + (long)samples * SampleConvert.BytesPerSample(Format);
        if (_declaredFrames is { } frames && !_stream.CanSeek && total > frames * _frameBytes)
        {
            throw new InvalidOperationException("More frames than declared.");
        }

        if (_ds64Offset < 0 && total + _headerLength > RiffLimit)
        {
            throw new InvalidOperationException("The data do not fit into a RIFF file; use Rf64Mode.Auto or Always.");
        }
    }

    // sizes into a header: RIFF, or RF64 with the reserved chunk turned into ds64
    // the size field of the file: everything after the first eight bytes, data padded to an even length
    private static long RiffSize(int headerLength, long data) => headerLength - 8 + data + (data & 1);

    private void Sizes(Span<byte> header, long data, bool large)
    {
        long riff = RiffSize(_headerLength, data);
        long frames = data / _frameBytes;
        "RIFF"u8.CopyTo(header);
        if (_ds64Offset >= 0)
        {
            "JUNK"u8.CopyTo(header[_ds64Offset..]);
            BinaryPrimitives.WriteUInt32LittleEndian(header[(_ds64Offset + 4)..], 28);
            header.Slice(_ds64Offset + 8, 28).Clear();
        }

        if (large)
        {
            "RF64"u8.CopyTo(header);
            "ds64"u8.CopyTo(header[_ds64Offset..]);
            var ds = header[(_ds64Offset + 8)..];
            BinaryPrimitives.WriteInt64LittleEndian(ds, riff);
            BinaryPrimitives.WriteInt64LittleEndian(ds[8..], data);
            BinaryPrimitives.WriteInt64LittleEndian(ds[16..], frames);
        }

        BinaryPrimitives.WriteUInt32LittleEndian(header[4..], large ? uint.MaxValue : (uint)riff);
        BinaryPrimitives.WriteUInt32LittleEndian(header[(_headerLength - 4)..], large ? uint.MaxValue : (uint)data);
        if (_factOffset >= 0)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(header[_factOffset..], large ? uint.MaxValue : (uint)frames);
        }
    }

    /// <summary>Finishes the file: padding byte and header sizes. Further writes are not possible.</summary>
    /// <exception cref="InvalidOperationException">A stream that cannot seek received another number of frames than declared.</exception>
    public void Complete()
    {
        if (_completed)
        {
            return;
        }

        _completed = true;
        if ((_dataBytes & 1) != 0)
        {
            _stream.WriteByte(0);
        }

        if (_stream.CanSeek)
        {
            long end = _stream.Position;
            bool large = _mode == Rf64Mode.Always || _headerLength - 8 + _dataBytes + 1 > RiffLimit;
            Sizes(_header, _dataBytes, large);
            _stream.Position = _start;
            _stream.Write(_header);
            _stream.Position = end;
        }
        else if (_dataBytes != _declaredFrames * _frameBytes)
        {
            throw new InvalidOperationException("The number of frames written differs from the declared number.");
        }

        _stream.Flush();
    }

    /// <summary>Completes the file and closes the stream unless <c>leaveOpen</c> was set.</summary>
    public void Dispose()
    {
        if (!_completed && (_stream.CanSeek || _dataBytes == _declaredFrames * _frameBytes))
        {
            Complete();
        }

        _completed = true;
        if (!_leaveOpen)
        {
            _stream.Dispose();
        }
    }

    /// <summary>Asynchronous <see cref="Dispose"/>.</summary>
    public async ValueTask DisposeAsync()
    {
        if (!_completed && (_stream.CanSeek || _dataBytes == _declaredFrames * _frameBytes))
        {
            Complete();
        }

        _completed = true;
        if (!_leaveOpen)
        {
            await _stream.DisposeAsync().ConfigureAwait(false);
        }
    }
}
