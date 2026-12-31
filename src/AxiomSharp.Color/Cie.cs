namespace AxiomSharp.Colors;

/// <summary>CIE XYZ with $Y = 1$ for the reference white.</summary>
public readonly record struct Xyz<T>(T X, T Y, T Z, WhitePoint White = WhitePoint.D65)
    where T : struct, INumber<T>
{
    /// <summary>Bradford adaptation to another white; exact.</summary>
    public Xyz<T> AdaptTo(WhitePoint white)
    {
        if (white == White)
        {
            return this;
        }

        var (x, y, z) = ColorSpaces.Adaptation(White, white).Apply(X, Y, Z);
        Steps.AddFormula("Bradford chromatic adaptation", $"(X, Y, Z) = ({x}, {y}, {z})");
        return new(x, y, z, white);
    }

    /// <summary>Linear sRGB; a D50 value is adapted to D65 first. Exact.</summary>
    public LinearRgb<T> ToLinearRgb()
    {
        var d65 = AdaptTo(WhitePoint.D65);
        var (r, g, b) = ColorSpaces.XyzToSrgb.Apply(d65.X, d65.Y, d65.Z);
        Steps.AddFormula("XYZ to linear RGB", $"(R, G, B) = ({r}, {g}, {b})");
        return new(r, g, b);
    }

    /// <summary>
    /// CIE Lab: $L = 116 f(Y/Y_n) - 16$, $a = 500(f(X/X_n) - f(Y/Y_n))$, $b = 200(f(Y/Y_n) - f(Z/Z_n))$ with
    /// $f(t) = \sqrt[3]{t}$ above $216/24389$ and $(24389 t/27 + 16)/116$ below.
    /// </summary>
    public Lab<T> ToLab(int digits = RationalMath.DefaultDigits)
    {
        ColorMath<T>.Require(X, Y, Z);
        ColorDigits.Check(digits);
        var w = ColorSpaces.White(White);
        var fx = F(X / ColorMath<T>.From(w.X), digits);
        var fy = F(Y, digits);
        var fz = F(Z / ColorMath<T>.From(w.Z), digits);
        var result = new Lab<T>(
            ColorMath<T>.From(116) * fy - ColorMath<T>.From(16), ColorMath<T>.From(500) * (fx - fy), ColorMath<T>.From(200) * (fy - fz), White);
        Steps.AddFormula("CIE Lab", $"(L, a, b) = ({result.L}, {result.A}, {result.B})");
        return result;
    }

    private static T F(T t, int digits)
        => t > ColorMath<T>.From(new Rational(216, 24389))
            ? ColorMath<T>.Cbrt(t, digits)
            : (ColorMath<T>.From(new Rational(24389, 27)) * t + ColorMath<T>.From(16)) / ColorMath<T>.From(116);
}

/// <summary>CIE Lab (lightness 0 to 100) relative to a white.</summary>
public readonly record struct Lab<T>(T L, T A, T B, WhitePoint White = WhitePoint.D65)
    where T : struct, INumber<T>
{
    /// <summary>Back to XYZ; only cubes are needed, so this is exact.</summary>
    public Xyz<T> ToXyz()
    {
        ColorMath<T>.Require(L, A, B);
        var fy = (L + ColorMath<T>.From(16)) / ColorMath<T>.From(116);
        var fx = fy + A / ColorMath<T>.From(500);
        var fz = fy - B / ColorMath<T>.From(200);
        var w = ColorSpaces.White(White);
        var result = new Xyz<T>(ColorMath<T>.From(w.X) * Inverse(fx), Inverse(fy), ColorMath<T>.From(w.Z) * Inverse(fz), White);
        Steps.AddFormula("CIE Lab to XYZ", $"(X, Y, Z) = ({result.X}, {result.Y}, {result.Z})");
        return result;
    }

    /// <summary>sRGB, possibly out of gamut.</summary>
    public Srgb<T> ToSrgb(int digits = RationalMath.DefaultDigits) => ToXyz().ToLinearRgb().ToSrgb(digits);

    /// <summary>Polar form: chroma $\sqrt{a^2 + b^2}$ and hue $\operatorname{atan2}(b, a)$ in degrees; grey has no hue.</summary>
    public Lch<T> ToLch(int digits = RationalMath.DefaultDigits)
    {
        var (c, h) = Polar.From(A, B, digits);
        return new(L, c, h, White);
    }

    private static T Inverse(T f)
    {
        var cube = f * f * f;
        return cube > ColorMath<T>.From(new Rational(216, 24389))
            ? cube
            : (ColorMath<T>.From(116) * f - ColorMath<T>.From(16)) / ColorMath<T>.From(new Rational(24389, 27));
    }
}

/// <summary>CIE Lab in polar form: lightness, chroma and hue in degrees (<c>null</c> for grey).</summary>
public readonly record struct Lch<T>(T L, T C, T? Hue, WhitePoint White = WhitePoint.D65)
    where T : struct, INumber<T>
{
    /// <summary>Rectangular form; exact where cosine and sine are rational.</summary>
    public Lab<T> ToLab(int digits = RationalMath.DefaultDigits)
    {
        var (a, b) = Polar.ToRectangular(C, Hue, digits);
        return new(L, a, b, White);
    }

    /// <summary>sRGB, possibly out of gamut.</summary>
    public Srgb<T> ToSrgb(int digits = RationalMath.DefaultDigits) => ToLab(digits).ToSrgb(digits);
}

/// <summary>Oklab: perceptual lightness (0 to 1) and two opponent axes.</summary>
public readonly record struct Oklab<T>(T L, T A, T B)
    where T : struct, INumber<T>
{
    /// <summary>Back to linear sRGB; only cubes are needed, so this is exact.</summary>
    public LinearRgb<T> ToLinearRgb()
    {
        var (l, m, s) = ColorSpaces.OklabRootInverse.Apply(L, A, B);
        var (r, g, b) = ColorSpaces.OklabConeInverse.Apply(l * l * l, m * m * m, s * s * s);
        Steps.AddFormula("Oklab to linear RGB", $"(R, G, B) = ({r}, {g}, {b})");
        return new(r, g, b);
    }

    /// <summary>sRGB, possibly out of gamut.</summary>
    public Srgb<T> ToSrgb(int digits = RationalMath.DefaultDigits) => ToLinearRgb().ToSrgb(digits);

    /// <summary>Polar form; grey has no hue.</summary>
    public Oklch<T> ToOklch(int digits = RationalMath.DefaultDigits)
    {
        var (c, h) = Polar.From(A, B, digits);
        return new(L, c, h);
    }
}

/// <summary>Oklab in polar form: lightness, chroma and hue in degrees (<c>null</c> for grey).</summary>
public readonly record struct Oklch<T>(T L, T C, T? Hue)
    where T : struct, INumber<T>
{
    /// <summary>Rectangular form; exact where cosine and sine are rational.</summary>
    public Oklab<T> ToOklab(int digits = RationalMath.DefaultDigits)
    {
        var (a, b) = Polar.ToRectangular(C, Hue, digits);
        return new(L, a, b);
    }

    /// <summary>sRGB, possibly out of gamut.</summary>
    public Srgb<T> ToSrgb(int digits = RationalMath.DefaultDigits) => ToOklab(digits).ToSrgb(digits);
}

internal static class Polar
{
    internal static (T C, T? Hue) From<T>(T a, T b, int digits)
        where T : struct, INumber<T>
    {
        ColorMath<T>.Require(a);
        ColorMath<T>.Require(b);
        ColorDigits.Check(digits);
        if (ColorMath<T>.IsGrey(a, b))
        {
            return (T.Zero, null);
        }

        var c = ColorMath<T>.Sqrt(a * a + b * b, digits);
        var h = ColorMath<T>.AngleDegrees(b, a, digits);
        Steps.AddFormula("Polar coordinates", $"C = {c}, h = {h}^\\circ");
        return (c, h);
    }

    internal static (T A, T B) ToRectangular<T>(T c, T? hue, int digits)
        where T : struct, INumber<T>
    {
        ColorMath<T>.Require(c);
        ColorDigits.Check(digits);
        if (c < T.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(c), "Chroma is not negative.");
        }

        if (hue is not { } h)
        {
            return c == T.Zero ? (T.Zero, T.Zero) : throw new ArgumentException("A colour with chroma needs a hue.", nameof(hue));
        }

        return (c * ColorMath<T>.CosDegrees(h, digits), c * ColorMath<T>.SinDegrees(h, digits));
    }
}
