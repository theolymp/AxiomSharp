namespace AxiomSharp.Audio;

/// <summary>
/// The meaning of the channels of an audio signal: their number, the loudspeaker mask of the WAVE format (bit 0 front left,
/// bit 1 front right, bit 2 centre, ...; 0 if unspecified) and whether a pair holds mid and side instead of left and right.
/// </summary>
public readonly record struct ChannelLayout
{
    /// <summary>The largest number of channels.</summary>
    public const int MaxChannels = 1024;

    private ChannelLayout(int count, uint speakerMask, bool isMidSide) => (Count, SpeakerMask, IsMidSide) = (count, speakerMask, isMidSide);

    /// <summary>The number of channels.</summary>
    public int Count { get; }

    /// <summary>The loudspeaker positions as a bit mask, 0 if unspecified.</summary>
    public uint SpeakerMask { get; }

    /// <summary>True for a mid/side pair.</summary>
    public bool IsMidSide { get; }

    /// <summary>One channel (centre).</summary>
    public static ChannelLayout Mono { get; } = new(1, 0x4, false);

    /// <summary>Left and right.</summary>
    public static ChannelLayout Stereo { get; } = new(2, 0x3, false);

    /// <summary>Mid and side.</summary>
    public static ChannelLayout MidSide { get; } = new(2, 0, true);

    /// <summary>Front left, right, centre, low frequency, back left, right.</summary>
    public static ChannelLayout Surround51 { get; } = new(6, 0x3F, false);

    /// <summary>A layout with <paramref name="count"/> channels and an optional speaker mask.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The count is outside 1 to 1024.</exception>
    public static ChannelLayout Of(int count, uint speakerMask = 0)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, MaxChannels);
        return new(count, speakerMask, false);
    }

    internal static ChannelLayout Default(int count) => count == 1 ? Mono : count == 2 ? Stereo : Of(count);
}
