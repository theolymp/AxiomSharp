using System.Collections.Immutable;

namespace AxiomSharp.Colors;

/// <summary>
/// A device described by curves and a matrix, ready to convert: device values $v$ become linear light $l_i = f_i(v_i)$ and then
/// the colour $XYZ = M\,l$ in the profile connection space (white <see cref="IccProfile.ConnectionWhite"/>). A gray device has
/// one channel, $XYZ = Y\,XYZ_w$, where $Y = f(v)$, or $Y$ is the luminance of $L^* = 100 f(v)$ in a profile with a Lab
/// connection space. Built from a profile or from an <see cref="RgbSpace"/> of this module.
/// </summary>
public sealed class IccDevice
{
    private static readonly string[] TableTags =
        ["A2B0", "A2B1", "A2B2", "B2A0", "B2A1", "B2A2", "D2B0", "D2B1", "D2B2", "D2B3", "B2D0", "B2D1", "B2D2", "B2D3"];

    private readonly IccCurve[] curves;

    private IccDevice(ColorMatrix matrix, IccCurve[] curves, int channels, bool lightness, IccXyz mediaWhite)
    {
        Matrix = matrix;
        this.curves = curves;
        Channels = channels;
        Lightness = lightness;
        MediaWhite = mediaWhite;
    }

    /// <summary>sRGB with the exact curve.</summary>
    public static IccDevice Srgb { get; } = From(RgbSpace.Srgb, IccCurve.Srgb);

    /// <summary>Display P3: its primaries with the sRGB curve.</summary>
    public static IccDevice DisplayP3 { get; } = From(RgbSpace.DisplayP3, IccCurve.Srgb);

    /// <summary>Adobe RGB (1998).</summary>
    public static IccDevice AdobeRgb { get; } = From(RgbSpace.AdobeRgb, IccCurve.AdobeRgb);

    /// <summary>1 (gray) or 3 (red, green, blue).</summary>
    public int Channels { get; }

    /// <summary>Linear light to XYZ of the connection space; for gray the columns beyond the first are zero.</summary>
    public ColorMatrix Matrix { get; }

    /// <summary>White of the medium, used by the absolute colorimetric intent.</summary>
    public IccXyz MediaWhite { get; }

    /// <summary>The curves, one per channel.</summary>
    public ImmutableArray<IccCurve> Curves => [.. curves];

    // gray with a Lab connection space: the curve gives L*/100
    internal bool Lightness { get; }

    /// <summary>The device of an RGB space and a curve: exact, the primaries adapted to the connection white.</summary>
    public static IccDevice From(RgbSpace space, IccCurve curve)
    {
        ArgumentNullException.ThrowIfNull(space);
        ArgumentNullException.ThrowIfNull(curve);
        curve.Validate(inverse: false);
        var w = IccProfile.ConnectionWhite;
        var matrix = ColorSpaces.Adaptation(RgbSpace.Xyz(space.White), (w.X, w.Y, w.Z)) * space.ToXyzMatrix();
        return new(matrix, [curve, curve, curve], 3, false, w);
    }

    /// <summary>A gray device with a curve.</summary>
    public static IccDevice Gray(IccCurve curve)
    {
        ArgumentNullException.ThrowIfNull(curve);
        curve.Validate(inverse: false);
        var w = IccProfile.ConnectionWhite;
        return new(GrayMatrix(w), [curve], 1, false, w);
    }

    /// <summary>Why a profile cannot convert colours, or <c>null</c> if it can.</summary>
    public static string? Refusal(IccProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var h = profile.Header;
        if (h.DeviceClass is "link" or "abst" or "nmcl")
        {
            return $"Profiles of the class '{h.DeviceClass}' are not supported.";
        }

        var tables = profile.Tags.Where(t => TableTags.Contains(t.Signature)).Select(t => t.Signature).ToArray();
        if (tables.Length > 0)
        {
            return $"The profile converts by tables ({string.Join(", ", tables)}), which is not supported yet.";
        }

        var gray = h.ColorSpace == "GRAY";
        if (!gray && h.ColorSpace != "RGB ")
        {
            return $"Only RGB and gray matrix profiles convert; the colour space is '{h.ColorSpace}'.";
        }

        if (h.ConnectionSpace != "XYZ " && !(gray && h.ConnectionSpace == "Lab "))
        {
            return $"The connection space '{h.ConnectionSpace}' is not supported for this profile.";
        }

        string[] needed = gray ? ["kTRC"] : ["rXYZ", "gXYZ", "bXYZ", "rTRC", "gTRC", "bTRC"];
        foreach (var name in needed)
        {
            var data = profile.Find(name);
            if (name.EndsWith("TRC", StringComparison.Ordinal) ? data is not IccCurve : data is not IccXyzData { Values.Length: > 0 })
            {
                return data is null ? $"The tag '{name}' is missing." : $"The tag '{name}' has the wrong type '{data.TypeSignature}'.";
            }
        }

        return null;
    }

    /// <summary>
    /// The device of a matrix or gray profile. The media white is <c>wtpt</c>; version 2 display profiles, whose tag is used in
    /// two ways, and profiles without it have the connection white.
    /// </summary>
    /// <exception cref="NotSupportedException">The profile cannot convert, see <see cref="Refusal"/>.</exception>
    public static IccDevice From(IccProfile profile)
    {
        if (Refusal(profile) is { } reason)
        {
            throw new NotSupportedException(reason);
        }

        var h = profile.Header;
        var white = profile.Find("wtpt") is IccXyzData { Values.Length: > 0 } wtpt && !(h.Version.Major < 4 && h.DeviceClass == "mntr")
            ? wtpt.Values[0]
            : IccProfile.ConnectionWhite;
        var gray = h.ColorSpace == "GRAY";
        IccCurve[] curves = gray
            ? [(IccCurve)profile.Find("kTRC")!]
            : [(IccCurve)profile.Find("rTRC")!, (IccCurve)profile.Find("gTRC")!, (IccCurve)profile.Find("bTRC")!];
        foreach (var curve in curves)
        {
            curve.Validate(inverse: false);
        }

        if (gray)
        {
            return new(GrayMatrix(IccProfile.ConnectionWhite), curves, 1, h.ConnectionSpace == "Lab ", white);
        }

        var (r, g, b) = (Column("rXYZ"), Column("gXYZ"), Column("bXYZ"));
        return new(ColorMatrix.FromRows(r.X, g.X, b.X, r.Y, g.Y, b.Y, r.Z, g.Z, b.Z), curves, 3, false, white);

        IccXyz Column(string name) => ((IccXyzData)profile.Find(name)!).Values[0];
    }

    /// <summary>XYZ of the connection space (D50) of device values; a gray device takes <paramref name="r"/> only.</summary>
    public (T X, T Y, T Z) ToConnection<T>(T r, T g, T b, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        ColorMath<T>.Require(r, g, b);
        ColorDigits.Check(digits);
        if (ColorMath<T>.IsIeee)
        {
            var (x, y, z) = Matrix.Apply(
                Linear(0, double.CreateChecked(r)),
                Channels == 1 ? 0 : Linear(1, double.CreateChecked(g)),
                Channels == 1 ? 0 : Linear(2, double.CreateChecked(b)));
            return (T.CreateChecked(x), T.CreateChecked(y), T.CreateChecked(z));
        }

        var work = IccTransform.Guard(digits);
        var (lr, lg, lb) = Linear(ColorMath<T>.Exact(r), ColorMath<T>.Exact(g), ColorMath<T>.Exact(b), work);
        var v = Matrix.Apply(lr, lg, lb);
        return (Trim(v.X), Trim(v.Y), Trim(v.Z));

        T Trim(Rational value) => ColorMath<T>.From(ColorDigits.Trim(value, digits));
    }

    /// <summary>
    /// XYZ relative to <paramref name="white"/> of this module: the connection value, adapted with the Bradford matrix so that
    /// the connection white becomes exactly that white.
    /// </summary>
    public Xyz<T> ToXyz<T>(T r, T g, T b, int digits = RationalMath.DefaultDigits, WhitePoint white = WhitePoint.D65)
        where T : struct, INumber<T>
    {
        var (x, y, z) = ToConnection(r, g, b, digits);
        var w = IccProfile.ConnectionWhite;
        var (a, c, d) = ColorSpaces.Adaptation((w.X, w.Y, w.Z), ColorSpaces.White(white)).Apply(x, y, z);
        Steps.AddFormula("Profile to XYZ", $"(X, Y, Z) = ({a}, {c}, {d})");
        return new(a, c, d, white);
    }

    /// <summary>The unclipped sRGB value of device values.</summary>
    public Srgb<T> ToSrgb<T>(T r, T g, T b, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
        => ToXyz(r, g, b, digits).ToLinearRgb().ToSrgb(digits);

    /// <summary>
    /// The chromaticities of the primaries and of the white relative to <paramref name="white"/>: the RGB space of the device.
    /// </summary>
    /// <exception cref="NotSupportedException">The device is gray.</exception>
    public RgbSpace ToRgbSpace(WhitePoint white = WhitePoint.D65)
    {
        if (Channels != 3)
        {
            throw new NotSupportedException("A gray device has no primaries.");
        }

        var w = IccProfile.ConnectionWhite;
        var m = ColorSpaces.Adaptation((w.X, w.Y, w.Z), ColorSpaces.White(white)) * Matrix;
        return new(Chromaticity(0), Chromaticity(1), Chromaticity(2), ColorSpaces.Chromaticity(white));

        (Rational X, Rational Y) Chromaticity(int column)
        {
            var sum = m[0, column] + m[1, column] + m[2, column];
            return sum == 0
                ? throw new InvalidOperationException("A primary of the device is black.")
                : (m[0, column] / sum, m[1, column] / sum);
        }
    }

    /// <summary>The conversion from this device to another; see <see cref="IccTransform"/>.</summary>
    public IccTransform To(IccDevice destination, IccIntent intent = IccIntent.RelativeColorimetric, bool blackPointCompensation = false)
        => new(this, destination, intent, blackPointCompensation);

    private static ColorMatrix GrayMatrix(IccXyz w) => ColorMatrix.FromRows(w.X, 0, 0, w.Y, 0, 0, w.Z, 0, 0);

    internal double Linear(int channel, double value)
    {
        var y = curves[channel].Forward(value);
        if (!Lightness)
        {
            return y;
        }

        var l = 100 * y;
        return l > 8 ? Math.Pow((l + 16) / 116, 3) : l * 27 / 24389;
    }

    internal double Encoded(int channel, double linear)
    {
        if (Lightness)
        {
            linear = linear > 216.0 / 24389 ? ((116 * Math.Cbrt(linear)) - 16) / 100 : linear * 24389 / 2700;
        }

        return curves[channel].Backward(linear);
    }

    internal (Rational, Rational, Rational) Linear(Rational r, Rational g, Rational b, int digits)
        => Channels == 1 ? (Linear(0, r, digits), 0, 0) : (Linear(0, r, digits), Linear(1, g, digits), Linear(2, b, digits));

    private Rational Linear(int channel, Rational value, int digits)
    {
        var y = curves[channel].Forward(value, digits);
        if (!Lightness)
        {
            return y;
        }

        var l = 100 * y;
        return l > 8 ? Rational.Pow((l + 16) / 116, 3) : l * new Rational(27, 24389);
    }

    internal Rational Encoded(int channel, Rational linear, int digits)
    {
        if (Lightness)
        {
            linear = linear > new Rational(216, 24389)
                ? ((116 * RationalMath.Root(RationalMath.Round(linear, digits), 3, digits)) - 16) / 100
                : linear * new Rational(24389, 2700);
        }

        return curves[channel].Backward(linear, digits);
    }

    internal void RequireInverse()
    {
        foreach (var curve in curves)
        {
            curve.Validate(inverse: true);
        }
    }
}

public sealed partial record IccProfile
{
    /// <summary>The device that converts colours of this profile.</summary>
    /// <exception cref="NotSupportedException">The profile cannot convert, see <see cref="IccDevice.Refusal"/>.</exception>
    public IccDevice ToDevice() => IccDevice.From(this);

    /// <summary>The conversion from this profile to a device such as <see cref="IccDevice.Srgb"/>.</summary>
    public IccTransform To(IccDevice destination, IccIntent intent = IccIntent.RelativeColorimetric, bool blackPointCompensation = false)
        => ToDevice().To(destination, intent, blackPointCompensation);

    /// <summary>The conversion from this profile to another profile.</summary>
    public IccTransform To(IccProfile destination, IccIntent intent = IccIntent.RelativeColorimetric, bool blackPointCompensation = false)
    {
        ArgumentNullException.ThrowIfNull(destination);
        return ToDevice().To(destination.ToDevice(), intent, blackPointCompensation);
    }
}
