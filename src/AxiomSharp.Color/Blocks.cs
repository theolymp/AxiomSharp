using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace AxiomSharp.Colors;

/// <summary>
/// Conversions of whole images into spans given by the caller, without allocations. Every element has the value of the
/// corresponding scalar method. Source and destination must have the same length; in-place use (the same span) is allowed
/// where the element types agree, partial overlap is not.
/// </summary>
public static class ColorBlocks
{
    private static readonly float[] LinearSingle = BuildSingle();
    private static readonly double[] LinearDouble = BuildDouble();

    /// <summary>Encoded 8-bit values to linear light, by table.</summary>
    public static void SrgbToLinear(ReadOnlySpan<byte> source, Span<float> destination)
    {
        Check(source.Length, destination.Length);
        var table = LinearSingle;
        for (var i = 0; i < source.Length; i++)
        {
            destination[i] = table[source[i]];
        }
    }

    /// <summary>Encoded 8-bit values to linear light, by table.</summary>
    public static void SrgbToLinear(ReadOnlySpan<byte> source, Span<double> destination)
    {
        Check(source.Length, destination.Length);
        var table = LinearDouble;
        for (var i = 0; i < source.Length; i++)
        {
            destination[i] = table[source[i]];
        }
    }

    /// <summary>Linear light to encoded 8-bit values; values outside $[0, 1]$ are clipped, NaN is an error.</summary>
    public static void LinearToSrgb(ReadOnlySpan<float> source, Span<byte> destination)
    {
        Check(source.Length, destination.Length);
        for (var i = 0; i < source.Length; i++)
        {
            var v = source[i];
            if (float.IsNaN(v))
            {
                throw new ArgumentException($"NaN at index {i}.", nameof(source));
            }

            destination[i] = (byte)((SrgbTransfer.FromLinear((double)Math.Clamp(v, 0f, 1f)) * 255) + 0.5);
        }
    }

    /// <summary>Converts packed pixels from one channel order to another.</summary>
    public static void Reorder(ReadOnlySpan<uint> source, PixelOrder from, Span<uint> destination, PixelOrder to)
    {
        Check(source.Length, destination.Length);
        _ = PixelPacking.Unpack(0, from);
        _ = PixelPacking.Pack(default, to);
        if (from == to)
        {
            source.CopyTo(destination);
        }
        else if ((from, to) is (PixelOrder.Rgba, PixelOrder.Abgr) or (PixelOrder.Abgr, PixelOrder.Rgba)
                 or (PixelOrder.Bgra, PixelOrder.Argb) or (PixelOrder.Argb, PixelOrder.Bgra))
        {
            BinaryPrimitives.ReverseEndianness(source, destination);     // vectorised: all four bytes reversed
        }
        else
        {
            for (var i = 0; i < source.Length; i++)
            {
                destination[i] = PixelPacking.Pack(PixelPacking.Unpack(source[i], from), to);
            }
        }
    }

    /// <summary>Multiplies the colour channels of RGBA bytes (R, G, B, A in memory) by their alpha.</summary>
    public static void PremultiplyRgbaBytes(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        Check(source.Length, destination.Length);
        if (source.Length % 4 != 0)
        {
            throw new ArgumentException("The length must be a multiple of 4.", nameof(source));
        }

        var pixels = MemoryMarshal.Cast<byte, Rgba32Bytes>(source);
        var result = MemoryMarshal.Cast<byte, Rgba32Bytes>(destination);
        for (var i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            result[i] = new(PremultipliedAlpha.Premultiply(p.R, p.A), PremultipliedAlpha.Premultiply(p.G, p.A),
                PremultipliedAlpha.Premultiply(p.B, p.A), p.A);
        }
    }

    /// <summary>Encoded sRGB to Oklab, colour by colour.</summary>
    public static void ToOklab(ReadOnlySpan<Srgb<float>> source, Span<Oklab<float>> destination)
    {
        Check(source.Length, destination.Length);
        for (var i = 0; i < source.Length; i++)
        {
            destination[i] = source[i].ToOklab();
        }
    }

    /// <summary>Oklab to encoded sRGB, colour by colour; nothing is clipped.</summary>
    public static void ToSrgb(ReadOnlySpan<Oklab<float>> source, Span<Srgb<float>> destination)
    {
        Check(source.Length, destination.Length);
        for (var i = 0; i < source.Length; i++)
        {
            destination[i] = source[i].ToSrgb();
        }
    }

    private readonly record struct Rgba32Bytes(byte R, byte G, byte B, byte A);

    private static void Check(int source, int destination)
    {
        if (source != destination)
        {
            throw new ArgumentException($"Source ({source}) and destination ({destination}) must have the same length.", nameof(destination));
        }
    }

    private static float[] BuildSingle()
    {
        var table = new float[256];
        for (var i = 0; i < table.Length; i++)
        {
            table[i] = (float)SrgbTransfer.ToLinear(i / 255.0);
        }

        return table;
    }

    private static double[] BuildDouble()
    {
        var table = new double[256];
        for (var i = 0; i < table.Length; i++)
        {
            table[i] = SrgbTransfer.ToLinear(i / 255.0);
        }

        return table;
    }
}
