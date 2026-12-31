namespace AxiomSharp.Colors;

/// <summary>Which codes of a sample carry the nominal range.</summary>
public enum ColorRange
{
    /// <summary>0 to $2^n - 1$.</summary>
    Full,

    /// <summary>Video levels: 16 to 235 (luma, RGB) and 16 to 240 (colour difference), times $2^{n-8}$.</summary>
    Limited,
}

/// <summary>What a sample carries, which decides its nominal range.</summary>
public enum SampleKind
{
    /// <summary>Red, green, blue or luma in $[0, 1]$.</summary>
    Luma,

    /// <summary>A colour difference in $[-1/2, 1/2]$, stored around $2^{n-1}$.</summary>
    Chroma,
}

/// <summary>A quantised sample: the code, the value it stands for and the error <c>Value - input</c>.</summary>
public readonly record struct Quantized<T>(int Code, T Value, T Error)
    where T : struct, INumber<T>;

/// <summary>
/// Samples of 1 to 16 bits. Full range: $c = \lfloor v (2^n - 1) + \tfrac12 \rfloor$ (plus $2^{n-1}$ for colour differences).
/// Limited range (at least 8 bits): $c = \lfloor (219 v + 16)\,2^{n-8} + \tfrac12 \rfloor$, colour differences
/// $\lfloor (224 v + 128)\,2^{n-8} + \tfrac12 \rfloor$. Halves round up; the code is computed from the exact value of the input.
/// </summary>
public static class Quantization
{
    /// <summary>Quantises a value of the nominal range.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside the nominal range; clip it first.</exception>
    public static Quantized<T> Quantize<T>(T value, int bits, ColorRange range = ColorRange.Full, SampleKind kind = SampleKind.Luma)
        where T : struct, INumber<T>
    {
        var x = ColorMath<T>.Exact(value);
        var (scale, offset) = Levels(bits, range, kind);
        var (low, high) = kind == SampleKind.Luma ? ((Rational)0, (Rational)1) : (new Rational(-1, 2), new Rational(1, 2));
        if (x < low || x > high)
        {
            throw new ArgumentOutOfRangeException(nameof(value), $"{value} lies outside the nominal range [{low}, {high}].");
        }

        // full-range chroma +1/2 would round to 2^n
        var code = Math.Min((int)Rational.Floor((x * scale) + offset + new Rational(1, 2)).Numerator, (1 << bits) - 1);
        var back = (code - offset) / scale;
        return new(code, ColorMath<T>.From(back), ColorMath<T>.From(back - x));
    }

    /// <summary>The value a code stands for; codes in the foot and head room give values outside the nominal range.</summary>
    public static T Dequantize<T>(int code, int bits, ColorRange range = ColorRange.Full, SampleKind kind = SampleKind.Luma)
        where T : struct, INumber<T>
    {
        var (scale, offset) = Levels(bits, range, kind);
        ArgumentOutOfRangeException.ThrowIfNegative(code);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(code, (1 << bits) - 1);
        return ColorMath<T>.From((code - offset) / scale);
    }

    private static (Rational Scale, Rational Offset) Levels(int bits, ColorRange range, SampleKind kind)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(bits, range == ColorRange.Limited ? 8 : 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(bits, 16);
        var chroma = kind == SampleKind.Chroma;
        if (range == ColorRange.Full)
        {
            return ((1 << bits) - 1, chroma ? 1 << (bits - 1) : 0);
        }

        var unit = 1 << (bits - 8);
        return ((chroma ? 224 : 219) * unit, (chroma ? 128 : 16) * unit);
    }
}

/// <summary>Order of the channels in a packed 32-bit pixel, from the most significant byte down.</summary>
public enum PixelOrder
{
    /// <summary>0xRRGGBBAA.</summary>
    Rgba,

    /// <summary>0xBBGGRRAA.</summary>
    Bgra,

    /// <summary>0xAARRGGBB.</summary>
    Argb,

    /// <summary>0xAABBGGRR.</summary>
    Abgr,
}

/// <summary>Four 8-bit channels.</summary>
public readonly record struct Rgba32(byte R, byte G, byte B, byte A = 255);

/// <summary>
/// Packed pixels. The first channel of a name is in the most significant bits of the <b>number</b>; the order of the bytes in
/// memory then depends on the machine (on little-endian machines <c>0xAARRGGBB</c> is stored as B, G, R, A).
/// </summary>
public static class PixelPacking
{
    /// <summary>Packs four bytes.</summary>
    public static uint Pack(Rgba32 p, PixelOrder order)
    {
        var (a, b, c, d) = order switch
        {
            PixelOrder.Rgba => (p.R, p.G, p.B, p.A),
            PixelOrder.Bgra => (p.B, p.G, p.R, p.A),
            PixelOrder.Argb => (p.A, p.R, p.G, p.B),
            PixelOrder.Abgr => (p.A, p.B, p.G, p.R),
            _ => throw new ArgumentOutOfRangeException(nameof(order)),
        };
        return ((uint)a << 24) | ((uint)b << 16) | ((uint)c << 8) | d;
    }

    /// <summary>Unpacks four bytes.</summary>
    public static Rgba32 Unpack(uint pixel, PixelOrder order)
    {
        var (a, b, c, d) = ((byte)(pixel >> 24), (byte)(pixel >> 16), (byte)(pixel >> 8), (byte)pixel);
        return order switch
        {
            PixelOrder.Rgba => new(a, b, c, d),
            PixelOrder.Bgra => new(c, b, a, d),
            PixelOrder.Argb => new(b, c, d, a),
            PixelOrder.Abgr => new(d, c, b, a),
            _ => throw new ArgumentOutOfRangeException(nameof(order)),
        };
    }

    /// <summary>The nearest code of $c/255$ with the largest code <c>max</c>.</summary>
    private static int Reduce(int value, int max) => ((value * max) + 127) / 255;

    private static byte Widen(int code, int max) => (byte)(((code * 255) + (max / 2)) / max);

    /// <summary>5 bits red, 6 green, 5 blue, red on top; each channel rounded to the nearest level.</summary>
    public static ushort PackRgb565(byte red, byte green, byte blue) => (ushort)((Reduce(red, 31) << 11) | (Reduce(green, 63) << 5) | Reduce(blue, 31));

    /// <summary>The nearest 8-bit values of a 565 pixel.</summary>
    public static Rgba32 UnpackRgb565(ushort pixel) => new(Widen(pixel >> 11, 31), Widen((pixel >> 5) & 63, 63), Widen(pixel & 31, 31));

    /// <summary>5 bits per channel, red on top; the highest bit is 0.</summary>
    public static ushort PackRgb555(byte red, byte green, byte blue) => (ushort)((Reduce(red, 31) << 10) | (Reduce(green, 31) << 5) | Reduce(blue, 31));

    /// <summary>The nearest 8-bit values of a 555 pixel.</summary>
    public static Rgba32 UnpackRgb555(ushort pixel) => new(Widen((pixel >> 10) & 31, 31), Widen((pixel >> 5) & 31, 31), Widen(pixel & 31, 31));

    /// <summary>10 bits red, green, blue and 2 bits alpha, red on top.</summary>
    public static uint PackRgb10A2(int red, int green, int blue, int alpha = 3)
    {
        Check(red, 1023, nameof(red));
        Check(green, 1023, nameof(green));
        Check(blue, 1023, nameof(blue));
        Check(alpha, 3, nameof(alpha));
        return ((uint)red << 22) | ((uint)green << 12) | ((uint)blue << 2) | (uint)alpha;
    }

    /// <summary>The four codes of a 10-10-10-2 pixel.</summary>
    public static (int R, int G, int B, int A) UnpackRgb10A2(uint pixel)
        => ((int)(pixel >> 22), (int)((pixel >> 12) & 1023), (int)((pixel >> 2) & 1023), (int)(pixel & 3));

    private static void Check(int value, int max, string name)
    {
        if (value < 0 || value > max)
        {
            throw new ArgumentOutOfRangeException(name, value, $"The code lies in 0 to {max}.");
        }
    }
}

/// <summary>
/// Premultiplied alpha in 8 bits: $c' = \lfloor c\,a/255 + \tfrac12 \rfloor$. Only $a + 1$ different values of $c'$ exist for the
/// alpha $a$, so most colours cannot be recovered from a translucent pixel.
/// </summary>
public static class PremultipliedAlpha
{
    /// <summary>One channel times alpha.</summary>
    public static byte Premultiply(byte channel, byte alpha) => (byte)(((channel * alpha) + 127) / 255);

    /// <summary>A pixel with all colour channels premultiplied.</summary>
    public static Rgba32 Premultiply(Rgba32 p) => new(Premultiply(p.R, p.A), Premultiply(p.G, p.A), Premultiply(p.B, p.A), p.A);

    /// <summary>The nearest straight channel; false for alpha 0, where the colour is lost.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The channel exceeds alpha, so it is not premultiplied.</exception>
    public static bool TryUnpremultiply(byte premultiplied, byte alpha, out byte channel)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(premultiplied, alpha);
        channel = alpha == 0 ? (byte)0 : (byte)(((premultiplied * 255) + (alpha / 2)) / alpha);
        return alpha != 0;
    }

    /// <summary>The number of channel values that survive premultiplying and unpremultiplying with this alpha.</summary>
    public static int RecoverableLevels(byte alpha) => alpha == 0 ? 0 : alpha + 1;
}
