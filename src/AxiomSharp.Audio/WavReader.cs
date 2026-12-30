using System.Buffers.Binary;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;

namespace AxiomSharp.Audio;

/// <summary>
/// Streaming reader of RIFF/WAVE files and their 64-bit form RF64 (also BW64): PCM with 8, 16, 24 or 32 bits, IEEE float with 32 or
/// 64 bits, plain or WAVE_FORMAT_EXTENSIBLE. Unknown chunks are skipped, chunks of odd length are padded to even length. Every
/// length of the header is checked against the format and, for seekable streams, against the file; a malformed file raises
/// <see cref="InvalidDataException"/>. Chunks behind the sample data are not read.
/// A RIFF data size of $2^{32}-1$, which programs write into a pipe, means that the data reach to the end of the stream.
/// </summary>
/// <example><code>
/// using var reader = WavReader.Open(File.OpenRead("in.wav"));
/// var block = new float[1024 * reader.Layout.Count];
/// int frames;
/// while ((frames = reader.Read(block)) > 0) { /* ... */ }
/// </code></example>
public sealed class WavReader : PcmStreamReader
{
    private WavReader(Stream stream, bool leaveOpen, FormatHeader header, bool extensible, bool rf64)
        : base(stream, leaveOpen, header) => (IsExtensible, IsRf64) = (extensible, rf64);

    /// <summary>True if the format chunk is WAVE_FORMAT_EXTENSIBLE.</summary>
    public bool IsExtensible { get; }

    /// <summary>True if the file is in the 64-bit form.</summary>
    public bool IsRf64 { get; }

    /// <summary>Reads the header and returns a reader positioned at the first sample.</summary>
    /// <exception cref="InvalidDataException">The file is not a supported WAV file.</exception>
    public static WavReader Open(Stream stream, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
#pragma warning disable CA2012 // without async the task is complete when it returns
        return Parse(stream, leaveOpen, false, default).GetAwaiter().GetResult();
#pragma warning restore CA2012
    }

    /// <summary>Asynchronous <see cref="Open"/>.</summary>
    public static Task<WavReader> OpenAsync(Stream stream, bool leaveOpen = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return Parse(stream, leaveOpen, true, cancellationToken).AsTask();
    }

    private static async ValueTask<WavReader> Parse(Stream stream, bool leaveOpen, bool useAsync, CancellationToken token)
    {
        var source = new ChunkSource(stream, useAsync, token);
        var head = await source.Read(12).ConfigureAwait(false);
        bool rf64 = head.Span[..4].SequenceEqual("RF64"u8) || head.Span[..4].SequenceEqual("BW64"u8);
        if (!(rf64 || head.Span[..4].SequenceEqual("RIFF"u8)) || !head.Span[8..12].SequenceEqual("WAVE"u8))
        {
            throw new InvalidDataException("Not a RIFF/WAVE or RF64 file.");
        }

        long? largeData = null;
        Fmt? format = null;
        while (true)
        {
            var chunk = await source.Read(8).ConfigureAwait(false);
            uint id = BinaryPrimitives.ReadUInt32LittleEndian(chunk.Span);
            long size = BinaryPrimitives.ReadUInt32LittleEndian(chunk.Span[4..]);
            if (id == Id("ds64"u8))
            {
                if (!rf64 || size < 24)
                {
                    throw new InvalidDataException("Invalid ds64 chunk.");
                }

                var body = await source.Read(24).ConfigureAwait(false);
                largeData = BinaryPrimitives.ReadInt64LittleEndian(body.Span[8..]);
                if (largeData < 0)
                {
                    throw new InvalidDataException("Invalid data size in the ds64 chunk.");
                }

                await source.Skip(size - 24).ConfigureAwait(false);
            }
            else if (id == Id("fmt "u8))
            {
                if (size < 16 || format is not null)
                {
                    throw new InvalidDataException("Invalid format chunk.");
                }

                int length = (int)Math.Min(size & ~1L, 40);
                var body = await source.Read(length).ConfigureAwait(false);
                format = ReadFormat(body.Span);
                // the last byte of an odd chunk is skipped together with its padding byte
                await source.Skip(size - length).ConfigureAwait(false);
            }
            else if (id == Id("data"u8))
            {
                var fmt = format ?? throw new InvalidDataException("The format chunk must precede the data.");
                if (rf64 && size == uint.MaxValue)
                {
                    size = largeData ?? throw new InvalidDataException("The ds64 chunk is missing.");
                }

                int frameBytes = SampleConvert.BytesPerSample(fmt.Format) * fmt.Layout.Count;
                bool open = !rf64 && size == uint.MaxValue;
                if (open && stream.CanSeek)
                {
                    long rest = stream.Length - stream.Position;
                    size = Math.Min(size, rest - rest % frameBytes);
                }
                else if (open)
                {
                    return new WavReader(stream, leaveOpen, new FormatHeader(fmt.SampleRate, fmt.Layout, fmt.Format, null, false), fmt.Extensible, rf64);
                }

                if (stream.CanSeek && size > stream.Length - stream.Position)
                {
                    throw new InvalidDataException("The data chunk is longer than the file.");
                }

                if (size % frameBytes != 0)
                {
                    throw new InvalidDataException("The data chunk does not hold whole frames.");
                }

                var header = new FormatHeader(fmt.SampleRate, fmt.Layout, fmt.Format, size / frameBytes, false);
                return new WavReader(stream, leaveOpen, header, fmt.Extensible, rf64);
            }
            else
            {
                await source.Skip(size).ConfigureAwait(false);
            }
        }
    }

    private static uint Id(ReadOnlySpan<byte> name) => BinaryPrimitives.ReadUInt32LittleEndian(name);

    private sealed record Fmt(Rational SampleRate, ChannelLayout Layout, SampleFormat Format, bool Extensible);

    private static Fmt ReadFormat(ReadOnlySpan<byte> b)
    {
        int tag = BinaryPrimitives.ReadUInt16LittleEndian(b);
        int channels = BinaryPrimitives.ReadUInt16LittleEndian(b[2..]);
        uint rate = BinaryPrimitives.ReadUInt32LittleEndian(b[4..]);
        int align = BinaryPrimitives.ReadUInt16LittleEndian(b[12..]);
        int bits = BinaryPrimitives.ReadUInt16LittleEndian(b[14..]);
        uint mask = 0;
        bool extensible = tag == 0xFFFE;
        if (extensible)
        {
            if (b.Length < 40 || BinaryPrimitives.ReadUInt16LittleEndian(b[16..]) < 22)
            {
                throw new InvalidDataException("The extensible format chunk is too short.");
            }

            mask = BinaryPrimitives.ReadUInt32LittleEndian(b[20..]);
            tag = BinaryPrimitives.ReadUInt16LittleEndian(b[24..]);
            if (!b[26..40].SequenceEqual(WavWriter.SubFormatTail))
            {
                throw new InvalidDataException("Unsupported sub-format.");
            }
        }

        if (channels is < 1 or > ChannelLayout.MaxChannels || rate == 0)
        {
            throw new InvalidDataException("Invalid number of channels or sample rate.");
        }

        // fewer valid bits than the container are stored left-justified, so the container decides
        var format = (tag, (bits + 7) / 8) switch
        {
            (1, 1) => SampleFormat.UInt8,
            (1, 2) => SampleFormat.Int16,
            (1, 3) => SampleFormat.Int24,
            (1, 4) => SampleFormat.Int32,
            (3, 4) when bits == 32 => SampleFormat.Float32,
            (3, 8) when bits == 64 => SampleFormat.Float64,
            _ => throw new InvalidDataException($"Unsupported sample format (tag {tag}, {bits} bits)."),
        };
        if (bits == 0 || align != channels * SampleConvert.BytesPerSample(format))
        {
            throw new InvalidDataException("The block alignment does not match the format.");
        }

        var layout = mask == 0 ? ChannelLayout.Default(channels) : ChannelLayout.Of(channels, mask);
        return new Fmt(rate, layout, format, extensible);
    }
}
