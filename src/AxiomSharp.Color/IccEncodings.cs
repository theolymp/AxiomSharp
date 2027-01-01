namespace AxiomSharp.Colors;

/// <summary>
/// How a table of a profile writes connection space values as numbers $n_1, n_2, n_3$ in $[0, 1]$ (a stored 16-bit code $v$
/// means $n = v/65535$, an 8-bit code $n = v/255$).
/// </summary>
public enum IccPcsEncoding
{
    /// <summary>
    /// XYZ with 16 bits, u1Fixed15: the code 0x8000 is 1, so $X = n \cdot 65535/32768$ and the largest value is
    /// $1 + 32767/32768$. There is no 8-bit XYZ encoding.
    /// </summary>
    Xyz = 1,

    /// <summary>
    /// Lab of version 4 in 8 and 16 bits and Lab in 8 bits of any version: $L^* = 100 n_1$, $a^* = 255 n_2 - 128$, $b^*$ like
    /// $a^*$. The 16-bit code 0x8080 is $a^* = 0$.
    /// </summary>
    Lab,

    /// <summary>
    /// The 16-bit Lab of version 2, always used by <c>mft2</c> (lut16Type): $L^* = 100$ is the code 0xFF00 and $a^* = 0$ the
    /// code 0x8000, so $L^* = 100 n_1 \cdot 65535/65280$ and $a^* = n_2 \cdot 65535/256 - 128$.
    /// </summary>
    LabLegacy,
}

/// <summary>
/// The encodings of the profile connection space: from table numbers to XYZ relative to
/// <see cref="IccProfile.ConnectionWhite"/> and back. With Lab the cube is exact with rational numbers; the cube root of the
/// way back is rounded to <c>digits</c>.
/// </summary>
public static class IccPcs
{
    /// <summary>The XYZ value of three table numbers.</summary>
    public static (T X, T Y, T Z) ToXyz<T>(T n1, T n2, T n3, IccPcsEncoding encoding, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        Check(encoding);
        ColorMath<T>.Require(n1, n2, n3);
        ColorDigits.Check(digits);
        if (ColorMath<T>.IsIeee)
        {
            var (x, y, z) = Decode(double.CreateChecked(n1), double.CreateChecked(n2), double.CreateChecked(n3), encoding);
            return (T.CreateChecked(x), T.CreateChecked(y), T.CreateChecked(z));
        }

        var v = Decode(ColorMath<T>.Exact(n1), ColorMath<T>.Exact(n2), ColorMath<T>.Exact(n3), encoding);
        return (Trim(v.X), Trim(v.Y), Trim(v.Z));

        T Trim(Rational value) => ColorMath<T>.From(ColorDigits.Trim(value, digits));
    }

    /// <summary>The three table numbers of an XYZ value, clipped to $[0, 1]$.</summary>
    public static (T N1, T N2, T N3) FromXyz<T>(T x, T y, T z, IccPcsEncoding encoding, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        Check(encoding);
        ColorMath<T>.Require(x, y, z);
        ColorDigits.Check(digits);
        if (ColorMath<T>.IsIeee)
        {
            var (a, b, c) = Encode(double.CreateChecked(x), double.CreateChecked(y), double.CreateChecked(z), encoding);
            return (T.CreateChecked(a), T.CreateChecked(b), T.CreateChecked(c));
        }

        var v = Encode(ColorMath<T>.Exact(x), ColorMath<T>.Exact(y), ColorMath<T>.Exact(z), encoding, IccTransform.Guard(digits));
        return (Trim(v.N1), Trim(v.N2), Trim(v.N3));

        T Trim(Rational value) => ColorMath<T>.From(ColorDigits.Trim(value, digits));
    }

    internal static (Rational X, Rational Y, Rational Z) Decode(Rational n1, Rational n2, Rational n3, IccPcsEncoding encoding)
    {
        if (encoding == IccPcsEncoding.Xyz)
        {
            var s = new Rational(65535, 32768);
            return (n1 * s, n2 * s, n3 * s);
        }

        var (l, a, b) = encoding == IccPcsEncoding.Lab
            ? (100 * n1, (255 * n2) - 128, (255 * n3) - 128)
            : (n1 * new Rational(6553500, 65280), (n2 * new Rational(65535, 256)) - 128, (n3 * new Rational(65535, 256)) - 128);
        var fy = (l + 16) / 116;
        var w = IccProfile.ConnectionWhite;
        return (w.X * Cube(fy + (a / 500)), w.Y * Cube(fy), w.Z * Cube(fy - (b / 200)));

        static Rational Cube(Rational t) => t > new Rational(6, 29) ? t * t * t : new Rational(108, 841) * (t - new Rational(4, 29));
    }

    internal static (double X, double Y, double Z) Decode(double n1, double n2, double n3, IccPcsEncoding encoding)
    {
        if (encoding == IccPcsEncoding.Xyz)
        {
            const double s = 65535.0 / 32768;
            return (n1 * s, n2 * s, n3 * s);
        }

        var (l, a, b) = encoding == IccPcsEncoding.Lab
            ? (100 * n1, (255 * n2) - 128, (255 * n3) - 128)
            : (n1 * (6553500.0 / 65280), (n2 * (65535.0 / 256)) - 128, (n3 * (65535.0 / 256)) - 128);
        var fy = (l + 16) / 116;
        return (WhiteX * Cube(fy + (a / 500)), Cube(fy), WhiteZ * Cube(fy - (b / 200)));

        static double Cube(double t) => t > 6.0 / 29 ? t * t * t : 108.0 / 841 * (t - (4.0 / 29));
    }

    internal static (Rational N1, Rational N2, Rational N3) Encode(Rational x, Rational y, Rational z, IccPcsEncoding encoding, int digits)
    {
        if (encoding == IccPcsEncoding.Xyz)
        {
            var s = new Rational(32768, 65535);
            return (Unit(x * s), Unit(y * s), Unit(z * s));
        }

        var w = IccProfile.ConnectionWhite;
        var (fx, fy, fz) = (Root(x / w.X), Root(y / w.Y), Root(z / w.Z));
        var (l, a, b) = ((116 * fy) - 16, 500 * (fx - fy), 200 * (fy - fz));
        return encoding == IccPcsEncoding.Lab
            ? (Unit(l / 100), Unit((a + 128) / 255), Unit((b + 128) / 255))
            : (Unit(l * new Rational(65280, 6553500)), Unit((a + 128) * new Rational(256, 65535)), Unit((b + 128) * new Rational(256, 65535)));

        Rational Root(Rational t) => t > new Rational(216, 24389)
            ? RationalMath.Root(RationalMath.Round(t, digits), 3, digits)
            : (new Rational(841, 108) * t) + new Rational(4, 29);

        static Rational Unit(Rational v) => v < 0 ? Rational.Zero : v > 1 ? Rational.One : v;
    }

    internal static (double N1, double N2, double N3) Encode(double x, double y, double z, IccPcsEncoding encoding)
    {
        if (encoding == IccPcsEncoding.Xyz)
        {
            const double s = 32768.0 / 65535;
            return (Unit(x * s), Unit(y * s), Unit(z * s));
        }

        var (fx, fy, fz) = (Root(x / WhiteX), Root(y), Root(z / WhiteZ));
        var (l, a, b) = ((116 * fy) - 16, 500 * (fx - fy), 200 * (fy - fz));
        return encoding == IccPcsEncoding.Lab
            ? (Unit(l / 100), Unit((a + 128) / 255), Unit((b + 128) / 255))
            : (Unit(l * (65280.0 / 6553500)), Unit((a + 128) * (256.0 / 65535)), Unit((b + 128) * (256.0 / 65535)));

        static double Root(double t) => t > 216.0 / 24389 ? Math.Cbrt(t) : (841.0 / 108 * t) + (4.0 / 29);

        static double Unit(double v) => Math.Clamp(v, 0, 1);
    }

    private const double WhiteX = 0xF6D6 / 65536.0;
    private const double WhiteZ = 0xD32D / 65536.0;

    private static void Check(IccPcsEncoding encoding)
    {
        if (encoding is < IccPcsEncoding.Xyz or > IccPcsEncoding.LabLegacy)
        {
            throw new ArgumentOutOfRangeException(nameof(encoding), encoding, "Name one of the encodings.");
        }
    }
}
