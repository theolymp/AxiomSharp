using System.Collections.Immutable;

namespace AxiomSharp.Colors;

/// <summary>Rendering intent of the ICC, with the numbers of the profile header.</summary>
public enum IccIntent : uint
{
    /// <summary>Perceptual; on a matrix profile the same as relative colorimetric.</summary>
    Perceptual,

    /// <summary>Media-relative colorimetric: the white of the source medium becomes the white of the destination.</summary>
    RelativeColorimetric,

    /// <summary>Saturation; on a matrix profile the same as relative colorimetric.</summary>
    Saturation,

    /// <summary>ICC-absolute colorimetric: the media whites are kept as measured.</summary>
    AbsoluteColorimetric,
}

/// <summary>Three CIE XYZ coordinates as stored in a profile (s15Fixed16, multiples of 1/65536).</summary>
public readonly record struct IccXyz(Rational X, Rational Y, Rational Z);

/// <summary>The type <c>XYZ </c>: one or more XYZ values.</summary>
public sealed partial record IccXyzData(params ImmutableArray<IccXyz> Values) : IccTagData
{
    /// <inheritdoc/>
    public override string TypeSignature => "XYZ ";

    /// <inheritdoc/>
    public bool Equals(IccXyzData? other) => other is not null && Values.AsSpan().SequenceEqual(other.Values.AsSpan());

    /// <inheritdoc/>
    public override int GetHashCode() => Values.Length;
}

/// <summary>The type <c>sf32</c>, an array of s15Fixed16 numbers, used for the chromatic adaptation matrix <c>chad</c>.</summary>
public sealed partial record IccFixedArrayData(params ImmutableArray<Rational> Values) : IccTagData
{
    /// <inheritdoc/>
    public override string TypeSignature => "sf32";

    /// <inheritdoc/>
    public bool Equals(IccFixedArrayData? other) => other is not null && Values.AsSpan().SequenceEqual(other.Values.AsSpan());

    /// <inheritdoc/>
    public override int GetHashCode() => Values.Length;
}

/// <summary>The type <c>text</c>: 8-bit text.</summary>
public sealed record IccTextData(string Text) : IccTagData
{
    /// <inheritdoc/>
    public override string TypeSignature => "text";
}

/// <summary>The version 2 type <c>desc</c>: an ASCII description and an optional Unicode one (the ScriptCode part is dropped).</summary>
public sealed record IccDescriptionData(string Text, uint LanguageCode = 0, string Unicode = "") : IccTagData
{
    /// <inheritdoc/>
    public override string TypeSignature => "desc";
}

/// <summary>One text of an <c>mluc</c> tag.</summary>
public sealed record IccLocalizedText(string Language, string Country, string Text);

/// <summary>The version 4 type <c>mluc</c>: texts in several languages.</summary>
public sealed partial record IccMultiLocalizedData(params ImmutableArray<IccLocalizedText> Records) : IccTagData
{
    /// <inheritdoc/>
    public override string TypeSignature => "mluc";

    /// <inheritdoc/>
    public bool Equals(IccMultiLocalizedData? other) => other is not null && Records.AsSpan().SequenceEqual(other.Records.AsSpan());

    /// <inheritdoc/>
    public override int GetHashCode() => Records.Length;
}

/// <summary>A tag of a type that is not interpreted: the whole block, type signature included.</summary>
public sealed partial record IccRawData : IccTagData
{
    /// <summary>Creates raw data from at least eight bytes (type signature and four reserved bytes).</summary>
    public IccRawData(params ImmutableArray<byte> bytes)
    {
        if (bytes.IsDefault || bytes.Length < 8)
        {
            throw new ArgumentException("Tag data has at least 8 bytes.", nameof(bytes));
        }

        Bytes = bytes;
    }

    /// <summary>The bytes of the block.</summary>
    public ImmutableArray<byte> Bytes { get; }

    /// <inheritdoc/>
    public override string TypeSignature => string.Create(4, Bytes, static (s, b) =>
    {
        for (var i = 0; i < 4; i++)
        {
            s[i] = (char)b[i];
        }
    });

    /// <inheritdoc/>
    public bool Equals(IccRawData? other) => other is not null && Bytes.AsSpan().SequenceEqual(other.Bytes.AsSpan());

    /// <inheritdoc/>
    public override int GetHashCode() => Bytes.Length;
}

/// <summary>A tag: its signature (four characters) and its data.</summary>
public sealed record IccTag(string Signature, IccTagData Data);

/// <summary>The fields of the 128-byte profile header; signatures are strings of four characters.</summary>
public sealed record IccHeader
{
    private const string Empty = "\0\0\0\0";

    /// <summary>Profile version, e.g. 4.4 or 2.4.</summary>
    public Version Version { get; init; } = new(4, 4, 0);

    /// <summary>Profile or device class: <c>scnr</c>, <c>mntr</c>, <c>prtr</c>, <c>spac</c>, <c>link</c>, <c>abst</c>, <c>nmcl</c>.</summary>
    public string DeviceClass { get; init; } = "mntr";

    /// <summary>Colour space of the device values, e.g. <c>RGB </c>, <c>GRAY</c>, <c>CMYK</c>.</summary>
    public string ColorSpace { get; init; } = "RGB ";

    /// <summary>Profile connection space, <c>XYZ </c> or <c>Lab </c>.</summary>
    public string ConnectionSpace { get; init; } = "XYZ ";

    /// <summary>Creation date and time, or <c>null</c> if the header holds no valid date.</summary>
    public DateTime? Created { get; init; }

    /// <summary>The rendering intent named by the profile.</summary>
    public IccIntent Intent { get; init; } = IccIntent.Perceptual;

    /// <summary>Illuminant of the connection space, normally <see cref="IccProfile.ConnectionWhite"/>.</summary>
    public IccXyz Illuminant { get; init; } = IccProfile.ConnectionWhite;

    /// <summary>Preferred colour management module.</summary>
    public string Cmm { get; init; } = Empty;

    /// <summary>Primary platform.</summary>
    public string Platform { get; init; } = Empty;

    /// <summary>Profile flags.</summary>
    public uint Flags { get; init; }

    /// <summary>Device manufacturer.</summary>
    public string Manufacturer { get; init; } = Empty;

    /// <summary>Device model.</summary>
    public string Model { get; init; } = Empty;

    /// <summary>Device attributes.</summary>
    public ulong Attributes { get; init; }

    /// <summary>Creator of the profile.</summary>
    public string Creator { get; init; } = Empty;
}

/// <summary>A profile whose bytes are not well formed.</summary>
public sealed class IccFormatException : FormatException
{
    /// <summary>Creates the exception for a byte position and, if it is inside a tag, its signature.</summary>
    public IccFormatException(string message, long offset, string? tag = null)
        : base(tag is null ? $"{message} (byte {offset})" : $"{message} (tag '{tag}', byte {offset})")
    {
        Offset = offset;
        Tag = tag;
    }

    /// <summary>Position in the profile.</summary>
    public long Offset { get; }

    /// <summary>Signature of the tag, or <c>null</c> for the header and the tag table.</summary>
    public string? Tag { get; }
}

/// <summary>
/// An ICC colour profile: header and tags. Numbers in s15Fixed16 and u8Fixed8 are exact rationals. Matrix profiles and gray
/// profiles convert colours through <see cref="IccDevice"/>; table based profiles can be read and listed only.
/// </summary>
public sealed partial record IccProfile
{
    /// <summary>The white of the profile connection space, D50 as the ICC encodes it: (0xF6D6, 0x10000, 0xD32D)/65536.</summary>
    public static IccXyz ConnectionWhite { get; } = new(new Rational(0xF6D6, 65536), 1, new Rational(0xD32D, 65536));

    /// <summary>The header.</summary>
    public required IccHeader Header { get; init; }

    /// <summary>The tags in the order of the tag table.</summary>
    public required ImmutableArray<IccTag> Tags { get; init; }

    /// <summary>The profile ID of a profile that was read, 32 hex digits, or empty. It does not take part in equality.</summary>
    public string ProfileId { get; init; } = "";

    /// <summary>The data of a tag, or <c>null</c>.</summary>
    public IccTagData? Find(string signature)
    {
        foreach (var tag in Tags)
        {
            if (tag.Signature == signature)
            {
                return tag.Data;
            }
        }

        return null;
    }

    /// <summary>The description, from <c>desc</c> (an English text of an <c>mluc</c> first), or <c>null</c>.</summary>
    public string? Description => Find("desc") switch
    {
        IccDescriptionData d => d.Text,
        IccTextData t => t.Text,
        IccMultiLocalizedData m => (m.Records.FirstOrDefault(r => r.Language == "en") ?? m.Records.FirstOrDefault())?.Text,
        _ => null,
    };

    /// <inheritdoc/>
    public bool Equals(IccProfile? other)
        => other is not null && Header == other.Header && Tags.AsSpan().SequenceEqual(other.Tags.AsSpan());

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Header, Tags.Length);
}
