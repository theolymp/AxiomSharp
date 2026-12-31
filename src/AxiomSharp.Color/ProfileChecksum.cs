using System.Buffers.Binary;
using System.Numerics;

namespace AxiomSharp.Colors;

/// <summary>
/// The MD5 value that the ICC format prescribes as the identifier of a profile. It protects nothing. Computed here, because
/// .NET does not offer MD5 in the browser.
/// </summary>
internal static class ProfileChecksum
{
    private static readonly int[] Turns = [7, 12, 17, 22, 5, 9, 14, 20, 4, 11, 16, 23, 6, 10, 15, 21];

    // floor(2^32 |sin(i + 1)|)
    private static readonly uint[] Sines = [.. Enumerable.Range(1, 64).Select(i => (uint)(4294967296.0 * Math.Abs(Math.Sin(i))))];

    /// <summary>The 16 bytes for <paramref name="data"/>.</summary>
    internal static byte[] Compute(ReadOnlySpan<byte> data)
    {
        Span<uint> state = [0x67452301, 0xEFCDAB89, 0x98BADCFE, 0x10325476];
        var rest = data;
        for (; rest.Length >= 64; rest = rest[64..])
        {
            Block(state, rest);
        }

        // a bit 1, zeros, and the length in bits fill the last one or two blocks
        Span<byte> tail = stackalloc byte[128];
        tail.Clear();
        rest.CopyTo(tail);
        tail[rest.Length] = 0x80;
        var size = rest.Length < 56 ? 64 : 128;
        BinaryPrimitives.WriteUInt64LittleEndian(tail[(size - 8)..], (ulong)data.Length * 8);
        for (var i = 0; i < size; i += 64)
        {
            Block(state, tail[i..]);
        }

        var result = new byte[16];
        for (var i = 0; i < 4; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4 * i), state[i]);
        }

        return result;
    }

    private static void Block(Span<uint> state, ReadOnlySpan<byte> block)
    {
        var (a, b, c, d) = (state[0], state[1], state[2], state[3]);
        for (var i = 0; i < 64; i++)
        {
            var (mix, word) = (i / 16) switch
            {
                0 => ((b & c) | (~b & d), i),
                1 => ((d & b) | (~d & c), ((5 * i) + 1) % 16),
                2 => (b ^ c ^ d, ((3 * i) + 5) % 16),
                _ => (c ^ (b | ~d), 7 * i % 16),
            };
            var sum = unchecked(a + mix + Sines[i] + BinaryPrimitives.ReadUInt32LittleEndian(block[(4 * word)..]));
            (a, d, c, b) = (d, c, b, unchecked(b + BitOperations.RotateLeft(sum, Turns[(i / 16 * 4) + (i % 4)])));
        }

        unchecked
        {
            state[0] += a;
            state[1] += b;
            state[2] += c;
            state[3] += d;
        }
    }
}
