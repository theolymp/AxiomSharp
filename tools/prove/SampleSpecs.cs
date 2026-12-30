using System.Diagnostics.Contracts;

// Sample conversion and container arithmetic of AxiomSharp.Streaming and AxiomSharp.Audio.
static partial class SampleKernel
{
    [Prove]
    static bool Int24RoundTrips(int v)
    {
        Prove.Assume(v >= -8388608 && v <= 8388607);
        return Join24(Byte24(v, 2), Byte24(v, 1), Byte24(v, 0)) == v;
    }

    [Prove]
    static bool Int24SignExtends(byte high, byte middle, byte low)
    {
        long unsigned = high * 65536L + middle * 256L + low;
        long expected = unsigned < 8388608 ? unsigned : unsigned - 16777216;
        return Join24(high, middle, low) == expected;
    }

    [Prove]
    static bool ByteOffsetRoundTrips(byte stored)
    {
        int v = FromOffset(stored);
        return v >= -128 && v <= 127 && ToOffset(v) == stored;
    }
}

static partial class ChunkKernel
{
    [Prove]
    static bool ChunkPaddingDoesNotOverflow(long size)
    {
        Prove.Assume(size >= 0);
        long padded = Padded(size);
        return padded >= size && padded - size <= 1 && (padded == long.MaxValue || padded % 2 == 0);
    }
}

static partial class WaveSizeKernel
{
    [Prove]
    static bool RiffSizeDoesNotOverflow(int headerLength, long data)
    {
        Prove.Assume(headerLength >= 44 && headerLength <= 128 && headerLength % 2 == 0);
        Prove.Assume(data >= 0 && data <= long.MaxValue - 128);
        long riff = RiffSize(headerLength, data);
        return riff >= data + 36 && riff % 2 == 0 && riff - data <= headerLength - 7;
    }
}
