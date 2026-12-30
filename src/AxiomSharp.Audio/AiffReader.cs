using System.Buffers.Binary;
using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Streaming;

namespace AxiomSharp.Audio;

/// <summary>
/// Streaming reader of AIFF files and of AIFF-C files without compression (big or little endian integers, 32 and 64-bit floats).
/// The sample rate, stored as an 80-bit float, is taken over exactly. The common chunk must precede the sound data.
/// </summary>
public sealed class AiffReader : PcmStreamReader
{
    private AiffReader(Stream stream, bool leaveOpen, FormatHeader header) : base(stream, leaveOpen, header) { }

    private protected override bool Signed8 => true;

    /// <summary>Reads the header and returns a reader positioned at the first sample.</summary>
    /// <exception cref="InvalidDataException">The file is not a supported AIFF file.</exception>
    public static AiffReader Open(Stream stream, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
#pragma warning disable CA2012 // without async the task is complete when it returns
        return Parse(stream, leaveOpen).GetAwaiter().GetResult();
#pragma warning restore CA2012
    }

    private static async ValueTask<AiffReader> Parse(Stream stream, bool leaveOpen)
    {
        var source = new ChunkSource(stream, false, default);
        var head = await source.Read(12).ConfigureAwait(false);
        bool compressed = head.Span[8..12].SequenceEqual("AIFC"u8);
        if (!head.Span[..4].SequenceEqual("FORM"u8) || !(compressed || head.Span[8..12].SequenceEqual("AIFF"u8)))
        {
            throw new InvalidDataException("Not an AIFF file.");
        }

        FormatHeader? header = null;
        while (true)
        {
            var chunk = await source.Read(8).ConfigureAwait(false);
            uint id = BinaryPrimitives.ReadUInt32BigEndian(chunk.Span);
            long size = BinaryPrimitives.ReadUInt32BigEndian(chunk.Span[4..]);
            if (id == Id("COMM"u8))
            {
                int length = compressed ? 22 : 18;
                if (size < length || header is not null)
                {
                    throw new InvalidDataException("Invalid common chunk.");
                }

                var body = await source.Read(length).ConfigureAwait(false);
                header = Common(body.Span, compressed);
                await source.Skip(size - length).ConfigureAwait(false);
            }
            else if (id == Id("SSND"u8))
            {
                var format = header ?? throw new InvalidDataException("The common chunk must precede the sound data.");
                if (size < 8)
                {
                    throw new InvalidDataException("Invalid sound data chunk.");
                }

                var body = await source.Read(8).ConfigureAwait(false);
                long offset = BinaryPrimitives.ReadUInt32BigEndian(body.Span);
                long bytes = format.Frames!.Value * SampleConvert.BytesPerSample(format.Format) * format.Layout.Count;
                if (offset + bytes > size - 8 || (stream.CanSeek && offset + bytes > stream.Length - stream.Position))
                {
                    throw new InvalidDataException("The sound data are shorter than the number of frames says.");
                }

                // an odd offset is skipped byte-exactly, without a padding byte
                await source.Skip(offset & ~1L).ConfigureAwait(false);
                if ((offset & 1) != 0)
                {
                    await source.Read(1).ConfigureAwait(false);
                }

                return new AiffReader(stream, leaveOpen, format);
            }
            else
            {
                await source.Skip(size).ConfigureAwait(false);
            }
        }
    }

    private static uint Id(ReadOnlySpan<byte> name) => BinaryPrimitives.ReadUInt32BigEndian(name);

    private static FormatHeader Common(ReadOnlySpan<byte> b, bool compressed)
    {
        int channels = BinaryPrimitives.ReadInt16BigEndian(b);
        long frames = BinaryPrimitives.ReadUInt32BigEndian(b[2..]);
        int bits = BinaryPrimitives.ReadInt16BigEndian(b[6..]);
        int exponent = BinaryPrimitives.ReadUInt16BigEndian(b[8..]);
        ulong mantissa = BinaryPrimitives.ReadUInt64BigEndian(b[10..]);
        if (channels is < 1 or > ChannelLayout.MaxChannels)
        {
            throw new InvalidDataException("Invalid number of channels.");
        }

        int shift = exponent - 16383 - 63;
        if (mantissa == 0 || (exponent & 0x8000) != 0 || shift is < -63 or > -32)
        {
            throw new InvalidDataException("The sample rate is not between 1 and 2^32 hertz.");
        }

        var rate = new Rational(mantissa, BigInteger.One << -shift);
        bool bigEndian = true;
        var type = compressed ? b[18..22] : "NONE"u8;
        SampleFormat? format = null;
        if (type.SequenceEqual("NONE"u8) || type.SequenceEqual("twos"u8) || type.SequenceEqual("sowt"u8))
        {
            bigEndian = !type.SequenceEqual("sowt"u8);
            format = bits is < 1 or > 32 ? null : ((bits + 7) / 8) switch
            {
                1 => SampleFormat.UInt8,
                2 => SampleFormat.Int16,
                3 => SampleFormat.Int24,
                _ => SampleFormat.Int32,
            };
        }
        else if (type.SequenceEqual("fl32"u8) || type.SequenceEqual("FL32"u8))
        {
            format = SampleFormat.Float32;
        }
        else if (type.SequenceEqual("fl64"u8) || type.SequenceEqual("FL64"u8))
        {
            format = SampleFormat.Float64;
        }

        return new FormatHeader(rate, ChannelLayout.Default(channels),
            format ?? throw new InvalidDataException("Unsupported compression or bit depth."), frames, bigEndian);
    }
}
