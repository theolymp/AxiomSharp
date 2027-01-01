using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Text;

namespace AxiomSharp.Colors;

public sealed partial record IccProfile
{
    /// <summary>
    /// A display profile made of a matrix and three equal curves. The primaries of <paramref name="space"/> are adapted to the
    /// connection white with the Bradford matrix, which is stored in <c>chad</c>, and rounded to s15Fixed16 so that white
    /// stays exact. The parameters of the curve are rounded to the precision of their type; a version 2 profile cannot hold a
    /// parametric curve, which becomes a table of 1024 entries there.
    /// </summary>
    /// <param name="space">Primaries and white of the device.</param>
    /// <param name="curve">Device value to linear light.</param>
    /// <param name="created">Creation date written into the header; the bytes depend on nothing else than the arguments.</param>
    /// <param name="description">Text of the <c>desc</c> tag.</param>
    /// <param name="version">2 or 4.</param>
    /// <param name="copyright">Text of the <c>cprt</c> tag.</param>
    public static IccProfile Create(
        RgbSpace space, IccCurve curve, DateTime created, string description, int version = 4, string copyright = "Public domain")
    {
        ArgumentNullException.ThrowIfNull(space);
        var white = ConnectionWhite;
        var chad = ColorSpaces.Adaptation(White(space), (white.X, white.Y, white.Z));
        var m = chad * space.ToXyzMatrix();

        // each row must add up to the connection white after rounding: correct the largest entry
        var rows = new Rational[3, 3];
        ReadOnlySpan<Rational> sums = [white.X, white.Y, white.Z];
        for (var i = 0; i < 3; i++)
        {
            var largest = 0;
            for (var j = 0; j < 3; j++)
            {
                rows[i, j] = ToFixed(m[i, j]);
                largest = Rational.Abs(rows[i, j]) > Rational.Abs(rows[i, largest]) ? j : largest;
            }

            rows[i, largest] += sums[i] - rows[i, 0] - rows[i, 1] - rows[i, 2];
        }

        var stored = Store(curve, version);
        var adaptation = ImmutableArray.CreateBuilder<Rational>(9);
        for (var i = 0; i < 9; i++)
        {
            adaptation.Add(ToFixed(chad[i / 3, i % 3]));
        }

        return Build("RGB ", created, description, version, copyright,
        [
            new("chad", new IccFixedArrayData(adaptation.MoveToImmutable())),
            new("rXYZ", new IccXyzData(new IccXyz(rows[0, 0], rows[1, 0], rows[2, 0]))),
            new("gXYZ", new IccXyzData(new IccXyz(rows[0, 1], rows[1, 1], rows[2, 1]))),
            new("bXYZ", new IccXyzData(new IccXyz(rows[0, 2], rows[1, 2], rows[2, 2]))),
            new("rTRC", stored),
            new("gTRC", stored),
            new("bTRC", stored),
        ]);
    }

    /// <summary>A gray display profile with the curve <paramref name="curve"/>; see <see cref="Create"/> for the arguments.</summary>
    public static IccProfile CreateGray(
        IccCurve curve, DateTime created, string description, int version = 4, string copyright = "Public domain")
        => Build("GRAY", created, description, version, copyright, [new("kTRC", Store(curve, version))]);

    /// <summary>
    /// The bytes of the profile. Tags with equal data share one block, blocks start at multiples of 4, and version 4 profiles
    /// get their profile ID (MD5). Equal profiles give equal bytes, and reading them gives an equal profile.
    /// </summary>
    /// <exception cref="ArgumentException">A value cannot be represented in its field, e.g. a number that is no s15Fixed16.</exception>
    public byte[] Write()
    {
        var blocks = new List<byte[]>();
        var block = new int[Tags.Length];
        for (var i = 0; i < Tags.Length; i++)
        {
            var bytes = Encode(Tags[i].Data);
            var same = blocks.FindIndex(b => b.AsSpan().SequenceEqual(bytes));
            if (same < 0)
            {
                same = blocks.Count;
                blocks.Add(bytes);
            }

            block[i] = same;
        }

        var offsets = new int[blocks.Count];
        long size = 128 + 4 + (12L * Tags.Length);
        for (var i = 0; i < blocks.Count; i++)
        {
            offsets[i] = checked((int)size);
            size += (blocks[i].Length + 3L) & ~3L;
        }

        if (size > MaxSize || Tags.Length > MaxTags)
        {
            throw new ArgumentException("The profile is too large.");
        }

        var result = new byte[size];
        var span = result.AsSpan();
        BinaryPrimitives.WriteUInt32BigEndian(span, (uint)size);
        WriteHeader(span);
        BinaryPrimitives.WriteUInt32BigEndian(span[128..], (uint)Tags.Length);
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < Tags.Length; i++)
        {
            var entry = span[(132 + (12 * i))..];
            if (!names.Add(Tags[i].Signature))
            {
                throw new ArgumentException($"The tag '{Tags[i].Signature}' appears twice.");
            }

            WriteSignature(entry, Tags[i].Signature);
            BinaryPrimitives.WriteUInt32BigEndian(entry[4..], (uint)offsets[block[i]]);
            BinaryPrimitives.WriteUInt32BigEndian(entry[8..], (uint)blocks[block[i]].Length);
        }

        for (var i = 0; i < blocks.Count; i++)
        {
            blocks[i].CopyTo(span[offsets[i]..]);
        }

        if (Header.Version.Major >= 4)
        {
            // MD5 of the profile with flags, intent and ID set to zero
            var copy = (byte[])result.Clone();
            copy.AsSpan(44, 4).Clear();
            copy.AsSpan(64, 4).Clear();
            ProfileChecksum.Compute(copy).CopyTo(span[84..]);
        }

        return result;
    }

    private static (Rational X, Rational Y, Rational Z) White(RgbSpace space) => RgbSpace.Xyz(space.White);

    private static IccProfile Build(
        string colorSpace, DateTime created, string description, int version, string copyright, ReadOnlySpan<IccTag> tags)
    {
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(copyright);
        if (version is not (2 or 4))
        {
            throw new ArgumentOutOfRangeException(nameof(version), "The version is 2 or 4.");
        }

        IccTagData Text(string s) => version == 4 ? new IccMultiLocalizedData(new IccLocalizedText("en", "US", s)) : new IccTextData(s);
        return new IccProfile
        {
            Header = new IccHeader
            {
                Version = new Version(version, 4, 0),
                ColorSpace = colorSpace,
                Created = new DateTime(created.Year, created.Month, created.Day, created.Hour, created.Minute, created.Second, DateTimeKind.Utc),
            },
            Tags =
            [
                new("desc", version == 4 ? Text(description) : new IccDescriptionData(description)),
                new("cprt", Text(copyright)),
                new("wtpt", new IccXyzData(ConnectionWhite)),
                .. tags,
            ],
        };
    }

    private static Rational ToFixed(Rational value) => new(Rational.Floor((value * 65536) + new Rational(1, 2)).Numerator, 65536);

    // the curve as the version can hold it
    private static IccCurve Store(IccCurve curve, int version)
    {
        ArgumentNullException.ThrowIfNull(curve);
        curve.Validate(inverse: true);
        switch (curve)
        {
            case IccGammaCurve g:
                return new IccGammaCurve(new Rational(Rational.Floor((g.Gamma * 256) + new Rational(1, 2)).Numerator, 256));
            case IccParametricCurve p when version == 4:
                return IccParametricCurve.Create(p.Function, [.. p.Parameters.Select(ToFixed)]);
            case IccParametricCurve p:
                var entries = new ushort[1024];
                for (var i = 0; i < entries.Length; i++)
                {
                    entries[i] = (ushort)Math.Round(p.Forward(i / 1023.0) * 65535, MidpointRounding.AwayFromZero);
                }

                return new IccTableCurve([.. entries]);
            default:
                return curve;
        }
    }

    private void WriteHeader(Span<byte> h)
    {
        var v = Header.Version;
        WriteSignature(h[4..], Header.Cmm);
        h[8] = checked((byte)v.Major);
        h[9] = checked((byte)((v.Minor << 4) | Math.Max(v.Build, 0)));
        WriteSignature(h[12..], Header.DeviceClass);
        WriteSignature(h[16..], Header.ColorSpace);
        WriteSignature(h[20..], Header.ConnectionSpace);
        if (Header.Created is { } d)
        {
            ReadOnlySpan<int> parts = [d.Year, d.Month, d.Day, d.Hour, d.Minute, d.Second];
            for (var i = 0; i < parts.Length; i++)
            {
                BinaryPrimitives.WriteUInt16BigEndian(h[(24 + (2 * i))..], (ushort)parts[i]);
            }
        }

        "acsp"u8.CopyTo(h[36..]);
        WriteSignature(h[40..], Header.Platform);
        BinaryPrimitives.WriteUInt32BigEndian(h[44..], Header.Flags);
        WriteSignature(h[48..], Header.Manufacturer);
        WriteSignature(h[52..], Header.Model);
        BinaryPrimitives.WriteUInt64BigEndian(h[56..], Header.Attributes);
        BinaryPrimitives.WriteUInt32BigEndian(h[64..], (uint)Header.Intent);
        WriteXyz(h[68..], Header.Illuminant);
        WriteSignature(h[80..], Header.Creator);
    }

    private static void WriteSignature(Span<byte> target, string signature)
    {
        if (signature is not { Length: 4 } || signature.Any(c => c > 255))
        {
            throw new ArgumentException($"A signature has four 8-bit characters, not '{signature}'.");
        }

        Encoding.Latin1.GetBytes(signature, target);
    }

    internal static void WriteFixed(Span<byte> target, Rational value)
    {
        var scaled = value * 65536;
        if (!scaled.IsInteger || scaled < int.MinValue || scaled > int.MaxValue)
        {
            throw new ArgumentException($"{value} is not an s15Fixed16 number.");
        }

        BinaryPrimitives.WriteInt32BigEndian(target, (int)scaled.Numerator);
    }

    private static void WriteXyz(Span<byte> target, IccXyz value)
    {
        WriteFixed(target, value.X);
        WriteFixed(target[4..], value.Y);
        WriteFixed(target[8..], value.Z);
    }

    private static byte[] Block(string type, long length)
    {
        if (length > MaxSize)
        {
            throw new ArgumentException("The profile is too large.");
        }

        var block = new byte[length];
        WriteSignature(block, type);
        return block;
    }

    private static void WriteWide(Span<byte> target, string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            BinaryPrimitives.WriteUInt16BigEndian(target[(2 * i)..], text[i]);
        }
    }

    private static void WriteLatin(Span<byte> target, string text)
    {
        if (text.Any(c => c is '\0' or > (char)255))
        {
            throw new ArgumentException($"'{text}' is not 8-bit text without NUL.");
        }

        Encoding.Latin1.GetBytes(text, target);
    }

    internal static byte[] Encode(IccTagData data)
    {
        switch (data)
        {
            case IccRawData raw:
                return [.. raw.Bytes];

            case IccLutData lut:
                return [.. lut.Block];

            case IccXyzData xyz:
                var x = Block("XYZ ", 8 + (12L * xyz.Values.Length));
                for (var i = 0; i < xyz.Values.Length; i++)
                {
                    WriteXyz(x.AsSpan(8 + (12 * i)), xyz.Values[i]);
                }

                return x;

            case IccFixedArrayData array:
                var s = Block("sf32", 8 + (4L * array.Values.Length));
                for (var i = 0; i < array.Values.Length; i++)
                {
                    WriteFixed(s.AsSpan(8 + (4 * i)), array.Values[i]);
                }

                return s;

            case IccIdentityCurve:
                return Block("curv", 12);

            case IccGammaCurve gamma:
                var u = gamma.Gamma * 256;
                if (!u.IsInteger || u < 0 || u > ushort.MaxValue)
                {
                    throw new ArgumentException($"{gamma.Gamma} is not a u8Fixed8 number.");
                }

                var g = Block("curv", 14);
                BinaryPrimitives.WriteUInt32BigEndian(g.AsSpan(8), 1);
                BinaryPrimitives.WriteUInt16BigEndian(g.AsSpan(12), (ushort)u.Numerator);
                return g;

            case IccTableCurve table:
                var t = Block("curv", 12 + (2L * table.Entries.Length));
                BinaryPrimitives.WriteUInt32BigEndian(t.AsSpan(8), (uint)table.Entries.Length);
                for (var i = 0; i < table.Entries.Length; i++)
                {
                    BinaryPrimitives.WriteUInt16BigEndian(t.AsSpan(12 + (2 * i)), table.Entries[i]);
                }

                return t;

            case IccParametricCurve curve:
                var p = Block("para", 12 + (4L * curve.Parameters.Length));
                BinaryPrimitives.WriteUInt16BigEndian(p.AsSpan(8), (ushort)curve.Function);
                for (var i = 0; i < curve.Parameters.Length; i++)
                {
                    WriteFixed(p.AsSpan(12 + (4 * i)), curve.Parameters[i]);
                }

                return p;

            case IccTextData text:
                var b = Block("text", 9L + text.Text.Length);
                WriteLatin(b.AsSpan(8), text.Text);
                return b;

            case IccDescriptionData d:
                // ASCII with NUL, Unicode code and count, then an empty ScriptCode part of 2 + 1 + 67 bytes
                var units = d.Unicode.Length == 0 ? 0 : d.Unicode.Length + 1;
                var r = Block("desc", 12L + d.Text.Length + 1 + 8 + (2L * units) + 70);
                BinaryPrimitives.WriteUInt32BigEndian(r.AsSpan(8), (uint)d.Text.Length + 1);
                WriteLatin(r.AsSpan(12), d.Text);
                var at = 12 + d.Text.Length + 1;
                BinaryPrimitives.WriteUInt32BigEndian(r.AsSpan(at), d.LanguageCode);
                BinaryPrimitives.WriteUInt32BigEndian(r.AsSpan(at + 4), (uint)units);
                WriteWide(r.AsSpan(at + 8), d.Unicode);
                return r;

            case IccMultiLocalizedData m:
                var start = 16 + (12 * m.Records.Length);
                var bytes = Block("mluc", start + m.Records.Sum(e => 2L * e.Text.Length));
                BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(8), (uint)m.Records.Length);
                BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(12), 12);
                for (var i = 0; i < m.Records.Length; i++)
                {
                    var record = bytes.AsSpan(16 + (12 * i));
                    if (m.Records[i].Language.Length != 2 || m.Records[i].Country.Length != 2)
                    {
                        throw new ArgumentException("Language and country codes have two characters.");
                    }

                    WriteLatin(record, m.Records[i].Language);
                    WriteLatin(record[2..], m.Records[i].Country);
                    BinaryPrimitives.WriteUInt32BigEndian(record[4..], (uint)(2 * m.Records[i].Text.Length));
                    BinaryPrimitives.WriteUInt32BigEndian(record[8..], (uint)start);
                    WriteWide(bytes.AsSpan(start), m.Records[i].Text);
                    start += 2 * m.Records[i].Text.Length;
                }

                return bytes;

            default:
                throw new ArgumentException($"Unknown tag data {data.GetType().Name}.");
        }
    }
}
