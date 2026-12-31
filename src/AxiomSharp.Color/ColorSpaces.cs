namespace AxiomSharp.Colors;

/// <summary>Reference white of XYZ and CIE Lab values.</summary>
public enum WhitePoint
{
    /// <summary>Daylight of about 6504 K, chromaticity (0.3127, 0.3290); the white of sRGB.</summary>
    D65,

    /// <summary>Daylight of about 5000 K, chromaticity (0.3457, 0.3585); the white of <c>lab()</c> and <c>lch()</c> in CSS.</summary>
    D50,
}

/// <summary>Luma weights $K_R$, $K_B$ of the YCbCr transform.</summary>
public enum YCbCrStandard
{
    /// <summary>ITU-R BT.601: $K_R = 0.299$, $K_B = 0.114$.</summary>
    Bt601,

    /// <summary>ITU-R BT.709: $K_R = 0.2126$, $K_B = 0.0722$.</summary>
    Bt709,

    /// <summary>ITU-R BT.2020: $K_R = 0.2627$, $K_B = 0.0593$.</summary>
    Bt2020,
}

/// <summary>An RGB space given by the chromaticities of its primaries and of its white.</summary>
/// <param name="Red">Chromaticity $(x, y)$ of the red primary.</param>
/// <param name="Green">Chromaticity of the green primary.</param>
/// <param name="Blue">Chromaticity of the blue primary.</param>
/// <param name="White">Chromaticity of the white.</param>
public sealed record RgbSpace((Rational X, Rational Y) Red, (Rational X, Rational Y) Green, (Rational X, Rational Y) Blue, (Rational X, Rational Y) White)
{
    /// <summary>sRGB and ITU-R BT.709 primaries with D65.</summary>
    public static RgbSpace Srgb { get; } = new((R(64), R(33)), (R(30), R(60)), (R(15), R(6)), Whites.Chromaticity(WhitePoint.D65));

    /// <summary>Display P3 primaries with D65.</summary>
    public static RgbSpace DisplayP3 { get; } = new((R(68), R(32)), (new Rational(265, 1000), R(69)), (R(15), R(6)), Whites.Chromaticity(WhitePoint.D65));

    /// <summary>ITU-R BT.2020 primaries with D65.</summary>
    public static RgbSpace Bt2020 { get; } = new(
        (new Rational(708, 1000), new Rational(292, 1000)), (new Rational(170, 1000), new Rational(797, 1000)),
        (new Rational(131, 1000), new Rational(46, 1000)), Whites.Chromaticity(WhitePoint.D65));

    /// <summary>Adobe RGB (1998) primaries with D65.</summary>
    public static RgbSpace AdobeRgb { get; } = new((R(64), R(33)), (R(21), R(71)), (R(15), R(6)), Whites.Chromaticity(WhitePoint.D65));

    private static Rational R(int hundredths) => new(hundredths, 100);

    /// <summary>
    /// The matrix from linear RGB to XYZ (with $Y = 1$ for white): the columns are the XYZ coordinates of the primaries, scaled
    /// so that $(1, 1, 1)$ is the white. Exact.
    /// </summary>
    public ColorMatrix ToXyzMatrix()
    {
        var (r, g, b) = (Xyz(Red), Xyz(Green), Xyz(Blue));
        var p = ColorMatrix.FromRows(r.X, g.X, b.X, 1, 1, 1, r.Z, g.Z, b.Z);
        var w = Xyz(White);
        var s = p.Inverse().Apply(w.X, w.Y, w.Z);
        return p * ColorMatrix.FromRows(s.X, 0, 0, 0, s.Y, 0, 0, 0, s.Z);
    }

    // XYZ of a chromaticity at Y = 1
    internal static (Rational X, Rational Y, Rational Z) Xyz((Rational X, Rational Y) c)
    {
        if (c.Y <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(c), "A chromaticity needs a positive y.");
        }

        return (c.X / c.Y, 1, (1 - c.X - c.Y) / c.Y);
    }
}

// Apart from ColorSpaces, whose matrices need RgbSpace: a runtime that initialises a type at its first call (WebAssembly)
// would otherwise see RgbSpace.Srgb before it exists.
internal static class Whites
{
    internal static (Rational X, Rational Y) Chromaticity(WhitePoint white) => white switch
    {
        WhitePoint.D65 => (new Rational(3127, 10000), new Rational(3290, 10000)),
        WhitePoint.D50 => (new Rational(3457, 10000), new Rational(3585, 10000)),
        _ => throw new ArgumentOutOfRangeException(nameof(white)),
    };
}

/// <summary>The fixed matrices and whites of the colour conversions, all exact.</summary>
public static class ColorSpaces
{
    /// <summary>The chromaticity $(x, y)$ of a reference white.</summary>
    public static (Rational X, Rational Y) Chromaticity(WhitePoint white) => Whites.Chromaticity(white);

    /// <summary>XYZ of a reference white with $Y = 1$.</summary>
    public static (Rational X, Rational Y, Rational Z) White(WhitePoint white) => RgbSpace.Xyz(Chromaticity(white));

    /// <summary>Linear sRGB to XYZ (D65).</summary>
    public static ColorMatrix SrgbToXyz { get; } = RgbSpace.Srgb.ToXyzMatrix();

    /// <summary>XYZ (D65) to linear sRGB, the exact inverse of <see cref="SrgbToXyz"/>.</summary>
    public static ColorMatrix XyzToSrgb { get; } = SrgbToXyz.Inverse();

    /// <summary>The cone response matrix of the Bradford chromatic adaptation.</summary>
    public static ColorMatrix Bradford { get; } = ColorMatrix.FromRows(
        0.8951m, 0.2664m, -0.1614m,
        -0.7502m, 1.7135m, 0.0367m,
        0.0389m, -0.0685m, 1.0296m);

    /// <summary>
    /// Bradford chromatic adaptation: $M^{-1}\,\mathrm{diag}(\rho_2/\rho_1)\,M$ with the cone responses $\rho = M\,XYZ_w$ of the
    /// two whites. It maps the first white exactly onto the second.
    /// </summary>
    public static ColorMatrix Adaptation(WhitePoint from, WhitePoint to) => Adaptation(White(from), White(to));

    /// <summary>Bradford chromatic adaptation between two whites given as XYZ.</summary>
    public static ColorMatrix Adaptation((Rational X, Rational Y, Rational Z) from, (Rational X, Rational Y, Rational Z) to)
    {
        var s = Bradford.Apply(from.X, from.Y, from.Z);
        var d = Bradford.Apply(to.X, to.Y, to.Z);
        return Bradford.Inverse() * ColorMatrix.FromRows(d.X / s.X, 0, 0, 0, d.Y / s.Y, 0, 0, 0, d.Z / s.Z) * Bradford;
    }

    // Ottosson's Oklab. Linear sRGB to cone responses as published, each row divided by its sum (one row sums to 0.9999999999);
    // the second matrix is the exact inverse of the published Lab-to-cone-root matrix, whose first column is 1. So white has
    // L = 1 and a = b = 0 exactly.
    internal static ColorMatrix OklabCone { get; } = UnitRows(
        0.4122214708m, 0.5363325363m, 0.0514459929m,
        0.2119034982m, 0.6806995451m, 0.1073969566m,
        0.0883024619m, 0.2817188376m, 0.6299787005m);

    private static ColorMatrix UnitRows(Rational a, Rational b, Rational c, Rational d, Rational e, Rational f, Rational g, Rational h, Rational i)
    {
        var (s, t, u) = (a + b + c, d + e + f, g + h + i);
        return ColorMatrix.FromRows(a / s, b / s, c / s, d / t, e / t, f / t, g / u, h / u, i / u);
    }

    internal static ColorMatrix OklabConeInverse { get; } = OklabCone.Inverse();

    internal static ColorMatrix OklabRootInverse { get; } = ColorMatrix.FromRows(
        1, 0.3963377774m, 0.2158037573m,
        1, -0.1055613458m, -0.0638541728m,
        1, -0.0894841775m, -1.2914855480m);

    internal static ColorMatrix OklabRoot { get; } = OklabRootInverse.Inverse();

    internal static (Rational Kr, Rational Kb) Weights(YCbCrStandard standard) => standard switch
    {
        YCbCrStandard.Bt601 => (0.299m, 0.114m),
        YCbCrStandard.Bt709 => (0.2126m, 0.0722m),
        YCbCrStandard.Bt2020 => (0.2627m, 0.0593m),
        _ => throw new ArgumentOutOfRangeException(nameof(standard)),
    };
}

/// <summary>The daylight locus of the CIE: chromaticity of daylight as a function of the correlated colour temperature.</summary>
public static class DaylightLocus
{
    /// <summary>
    /// $x_D(T)$ as the CIE cubic in $1/T$ (one for 4000 K to 7000 K, one up to 25000 K) and $y_D = -3x_D^2 + 2.87x_D - 0.275$.
    /// Exact for a rational temperature. The D-illuminants use temperatures rescaled by 1.4388/1.438, so D65 is
    /// <c>Chromaticity(6504)</c> approximately.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The temperature lies outside 4000 K to 25000 K.</exception>
    public static (Rational X, Rational Y) Chromaticity(Rational kelvin)
    {
        if (kelvin < 4000 || kelvin > 25000)
        {
            throw new ArgumentOutOfRangeException(nameof(kelvin), "The daylight locus is defined from 4000 K to 25000 K.");
        }

        var u = 1000 / kelvin;
        var x = kelvin <= 7000
            ? (Rational)(-4.6070m) * u * u * u + (Rational)2.9678m * u * u + (Rational)0.09911m * u + (Rational)0.244063m
            : (Rational)(-2.0064m) * u * u * u + (Rational)1.9018m * u * u + (Rational)0.24748m * u + (Rational)0.237040m;
        return (x, -3 * x * x + (Rational)2.870m * x - (Rational)0.275m);
    }
}
