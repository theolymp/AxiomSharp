using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text;

namespace AxiomSharp.Colors;

public sealed partial record IccProfile
{
    /// <summary>The largest profile that is read, 64 MiB.</summary>
    public const int MaxSize = 64 << 20;

    private const int HeaderSize = 128;
    private const int MaxTags = 1024;
    private const int MaxTexts = 256;
    private const int MaxTextCharacters = 1 << 20;

    /// <summary>
    /// Reads a profile. Sizes, offsets and counts are checked before anything is allocated; tags may share one data block
    /// but blocks must not overlap otherwise. Bytes behind the size named in the header are ignored.
    /// </summary>
    /// <exception cref="IccFormatException">The bytes are not a well formed profile.</exception>
    public static IccProfile Read(ReadOnlySpan<byte> data)
    {
        var size = CheckHeader(data);
        if (size > data.Length)
        {
            throw new IccFormatException($"The profile names {size} bytes, {data.Length} are there", 0);
        }

        data = data[..size];
        var count = BinaryPrimitives.ReadUInt32BigEndian(data[HeaderSize..]);
        if (count > MaxTags || count > (size - HeaderSize - 4) / 12)
        {
            throw new IccFormatException($"Too many tags: {count}", HeaderSize);
        }

        var first = HeaderSize + 4 + (12 * (int)count);
        var entries = new (string Signature, int Offset, int Size)[count];
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < entries.Length; i++)
        {
            var at = HeaderSize + 4 + (12 * i);
            var signature = Signature(data[at..]);
            var offset = BinaryPrimitives.ReadUInt32BigEndian(data[(at + 4)..]);
            var length = BinaryPrimitives.ReadUInt32BigEndian(data[(at + 8)..]);
            if (offset < first || length < 8 || (ulong)offset + length > (ulong)size)
            {
                throw new IccFormatException($"Data of {length} bytes at {offset} does not fit", at + 4, signature);
            }

            if (!names.Add(signature))
            {
                throw new IccFormatException("The tag appears twice", at, signature);
            }

            entries[i] = (signature, (int)offset, (int)length);
        }

        var sorted = entries.OrderBy(e => e.Offset).ThenBy(e => e.Size).ToArray();
        for (var i = 1; i < sorted.Length; i++)
        {
            var (a, b) = (sorted[i - 1], sorted[i]);
            if ((a.Offset, a.Size) != (b.Offset, b.Size) && b.Offset < a.Offset + a.Size)
            {
                throw new IccFormatException("Tag data blocks overlap", b.Offset, b.Signature);
            }
        }

        var shared = new Dictionary<int, IccTagData>();
        var tags = ImmutableArray.CreateBuilder<IccTag>(entries.Length);
        foreach (var (signature, offset, length) in entries)
        {
            if (!shared.TryGetValue(offset, out var parsed))
            {
                shared[offset] = parsed = Parse(data.Slice(offset, length), offset, signature);
            }

            tags.Add(new IccTag(signature, parsed));
        }

        var id = data.Slice(84, 16);
        return new IccProfile
        {
            Header = ReadHeader(data),
            Tags = tags.MoveToImmutable(),
            ProfileId = id.IndexOfAnyExcept((byte)0) < 0 ? "" : Convert.ToHexStringLower(id),
        };
    }

    /// <summary>Reads a profile from the current position of a stream; only as many bytes as the header names are taken.</summary>
    /// <exception cref="IccFormatException">The bytes are not a well formed profile.</exception>
    public static IccProfile Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        Span<byte> head = stackalloc byte[HeaderSize + 4];
        var got = stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        var size = CheckHeader(head[..got]);

        // grow with what arrives, not with what the header claims
        using var buffer = new MemoryStream();
        buffer.Write(head);
        var chunk = new byte[81920];
        while (buffer.Length < size)
        {
            var n = stream.Read(chunk, 0, (int)Math.Min(chunk.Length, size - buffer.Length));
            if (n == 0)
            {
                throw new IccFormatException($"The profile names {size} bytes, the stream ends early", buffer.Length);
            }

            buffer.Write(chunk, 0, n);
        }

        return Read(buffer.GetBuffer().AsSpan(0, size));
    }

    private static int CheckHeader(ReadOnlySpan<byte> data)
    {
        if (data.Length < HeaderSize + 4)
        {
            throw new IccFormatException($"A profile has at least {HeaderSize + 4} bytes, not {data.Length}", data.Length);
        }

        var size = BinaryPrimitives.ReadUInt32BigEndian(data);
        if (size < HeaderSize + 4 || size > MaxSize)
        {
            throw new IccFormatException($"Impossible profile size {size}", 0);
        }

        if (!data.Slice(36, 4).SequenceEqual("acsp"u8))
        {
            throw new IccFormatException("The signature 'acsp' is missing", 36);
        }

        return (int)size;
    }

    private static string Signature(ReadOnlySpan<byte> data) => Encoding.Latin1.GetString(data[..4]);

    private static IccHeader ReadHeader(ReadOnlySpan<byte> h)
    {
        var (major, minor) = (h[8], h[9]);
        return new IccHeader
        {
            Cmm = Signature(h[4..]),
            Version = new Version(major, minor >> 4, minor & 15),
            DeviceClass = Signature(h[12..]),
            ColorSpace = Signature(h[16..]),
            ConnectionSpace = Signature(h[20..]),
            Created = ReadDate(h[24..]),
            Platform = Signature(h[40..]),
            Flags = BinaryPrimitives.ReadUInt32BigEndian(h[44..]),
            Manufacturer = Signature(h[48..]),
            Model = Signature(h[52..]),
            Attributes = BinaryPrimitives.ReadUInt64BigEndian(h[56..]),
            Intent = (IccIntent)BinaryPrimitives.ReadUInt32BigEndian(h[64..]),
            Illuminant = ReadXyz(h[68..]),
            Creator = Signature(h[80..]),
        };
    }

    private static DateTime? ReadDate(ReadOnlySpan<byte> d)
    {
        Span<int> v = stackalloc int[6];
        for (var i = 0; i < 6; i++)
        {
            v[i] = BinaryPrimitives.ReadUInt16BigEndian(d[(2 * i)..]);
        }

        return v[0] is >= 1 and <= 9999 && v[1] is >= 1 and <= 12 && v[2] >= 1 && v[2] <= DateTime.DaysInMonth(v[0], v[1])
            && v[3] < 24 && v[4] < 60 && v[5] < 60
            ? new DateTime(v[0], v[1], v[2], v[3], v[4], v[5], DateTimeKind.Utc)
            : null;
    }

    private static Rational Fixed(ReadOnlySpan<byte> d) => new(BinaryPrimitives.ReadInt32BigEndian(d), 65536);

    private static IccXyz ReadXyz(ReadOnlySpan<byte> d) => new(Fixed(d), Fixed(d[4..]), Fixed(d[8..]));

    private static IccTagData Parse(ReadOnlySpan<byte> d, int at, string tag)
    {
        switch (Signature(d))
        {
            case "XYZ ":
                if ((d.Length - 8) % 12 != 0)
                {
                    throw new IccFormatException($"An XYZ block cannot have {d.Length} bytes", at, tag);
                }

                var values = ImmutableArray.CreateBuilder<IccXyz>((d.Length - 8) / 12);
                for (var i = 8; i < d.Length; i += 12)
                {
                    values.Add(ReadXyz(d[i..]));
                }

                return new IccXyzData(values.MoveToImmutable());

            case "sf32":
                if ((d.Length - 8) % 4 != 0)
                {
                    throw new IccFormatException($"An sf32 block cannot have {d.Length} bytes", at, tag);
                }

                var numbers = ImmutableArray.CreateBuilder<Rational>((d.Length - 8) / 4);
                for (var i = 8; i < d.Length; i += 4)
                {
                    numbers.Add(Fixed(d[i..]));
                }

                return new IccFixedArrayData(numbers.MoveToImmutable());

            case "mft1":
                return IccLutCodec.ReadLegacy(d, at, tag, 1);

            case "mft2":
                return IccLutCodec.ReadLegacy(d, at, tag, 2);

            case "mAB ":
                return IccLutCodec.ReadStaged(d, at, tag, toConnection: true);

            case "mBA ":
                return IccLutCodec.ReadStaged(d, at, tag, toConnection: false);

            case "curv":
                return ParseCurve(d, at, tag);

            case "para":
                return ParseParametric(d, at, tag);

            case "text":
                return new IccTextData(Latin(d[8..]));

            case "desc":
                return ParseDescription(d, at, tag);

            case "mluc":
                return ParseLocalized(d, at, tag);

            default:
                return new IccRawData(ImmutableArray.Create(d));
        }
    }

    internal static IccCurve ParseCurve(ReadOnlySpan<byte> d, int at, string tag)
    {
        if (d.Length < 12)
        {
            throw new IccFormatException("A curve without a count", at + d.Length, tag);
        }

        var count = BinaryPrimitives.ReadUInt32BigEndian(d[8..]);
        if (count > (d.Length - 12) / 2)
        {
            throw new IccFormatException($"A curve of {count} entries does not fit into {d.Length} bytes", at + 8, tag);
        }

        if (count == 0)
        {
            return IccCurve.Identity;
        }

        if (count == 1)
        {
            return new IccGammaCurve(new Rational(BinaryPrimitives.ReadUInt16BigEndian(d[12..]), 256));
        }

        var entries = new ushort[count];
        for (var i = 0; i < entries.Length; i++)
        {
            entries[i] = BinaryPrimitives.ReadUInt16BigEndian(d[(12 + (2 * i))..]);
        }

        return new IccTableCurve(ImmutableCollectionsMarshal.AsImmutableArray(entries));
    }

    internal static IccParametricCurve ParseParametric(ReadOnlySpan<byte> d, int at, string tag)
    {
        if (d.Length < 12)
        {
            throw new IccFormatException("A parametric curve without a function type", at + d.Length, tag);
        }

        var function = BinaryPrimitives.ReadUInt16BigEndian(d[8..]);
        if (function > 4)
        {
            throw new IccFormatException($"Unknown parametric function {function}", at + 8, tag);
        }

        var count = IccParametricCurve.ParameterCount(function);
        if (d.Length < 12 + (4 * count))
        {
            throw new IccFormatException($"Function {function} needs {count} parameters", at + d.Length, tag);
        }

        var parameters = new Rational[count];
        for (var i = 0; i < count; i++)
        {
            parameters[i] = Fixed(d[(12 + (4 * i))..]);
        }

        return IccParametricCurve.Create(function, ImmutableCollectionsMarshal.AsImmutableArray(parameters));
    }

    private static string Latin(ReadOnlySpan<byte> d)
    {
        var end = d.IndexOf((byte)0);
        return Encoding.Latin1.GetString(end < 0 ? d : d[..end]);
    }

    // char by char, so that unpaired surrogates survive
    private static string Wide(ReadOnlySpan<byte> d)
    {
        var chars = new char[d.Length / 2];
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = (char)BinaryPrimitives.ReadUInt16BigEndian(d[(2 * i)..]);
        }

        return new string(chars);
    }

    private static IccDescriptionData ParseDescription(ReadOnlySpan<byte> d, int at, string tag)
    {
        if (d.Length < 12)
        {
            throw new IccFormatException("A description without a length", at + d.Length, tag);
        }

        var ascii = BinaryPrimitives.ReadUInt32BigEndian(d[8..]);
        if (ascii > d.Length - 12)
        {
            throw new IccFormatException($"A description of {ascii} bytes does not fit", at + 8, tag);
        }

        var text = Latin(d.Slice(12, (int)ascii));
        var rest = d[(12 + (int)ascii)..];
        if (rest.Length < 8)
        {
            return new(text);
        }

        var language = BinaryPrimitives.ReadUInt32BigEndian(rest);
        var units = BinaryPrimitives.ReadUInt32BigEndian(rest[4..]);
        if (units > (rest.Length - 8) / 2)
        {
            return new(text); // only the translated name is damaged: the colours are not affected
        }

        var unicode = Wide(rest.Slice(8, 2 * (int)units));
        var end = unicode.IndexOf('\0', StringComparison.Ordinal);
        return new(text, language, end < 0 ? unicode : unicode[..end]);
    }

    private static IccMultiLocalizedData ParseLocalized(ReadOnlySpan<byte> d, int at, string tag)
    {
        if (d.Length < 16)
        {
            throw new IccFormatException("An mluc block without records", at + d.Length, tag);
        }

        var count = BinaryPrimitives.ReadUInt32BigEndian(d[8..]);
        var width = BinaryPrimitives.ReadUInt32BigEndian(d[12..]);
        if (width != 12 || count > MaxTexts || count > (d.Length - 16) / 12)
        {
            throw new IccFormatException($"{count} records of {width} bytes are not possible", at + 8, tag);
        }

        var records = ImmutableArray.CreateBuilder<IccLocalizedText>((int)count);
        long characters = 0;
        for (var i = 0; i < count; i++)
        {
            var r = d[(16 + (12 * i))..];
            var length = BinaryPrimitives.ReadUInt32BigEndian(r[4..]);
            var offset = BinaryPrimitives.ReadUInt32BigEndian(r[8..]);
            characters += length / 2;
            if (length % 2 != 0 || (ulong)offset + length > (ulong)d.Length || characters > MaxTextCharacters)
            {
                throw new IccFormatException($"A text of {length} bytes at {offset} does not fit", at + 20 + (12 * i), tag);
            }

            records.Add(new(Encoding.Latin1.GetString(r[..2]), Encoding.Latin1.GetString(r.Slice(2, 2)), Wide(d.Slice((int)offset, (int)length))));
        }

        return new(records.MoveToImmutable());
    }
}
