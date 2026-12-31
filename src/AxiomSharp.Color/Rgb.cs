namespace AxiomSharp.Colors;

/// <summary>
/// The sRGB transfer curve, $C_{lin} = C/12.92$ for $C \le 0.04045$ and $((C + 0.055)/1.055)^{12/5}$ above, continued as an odd
/// function for negative values. The inverse is $12.92\,L$ for $L \le 0.0031308$ and $1.055\,L^{5/12} - 0.055$ above.
/// </summary>
public static class SrgbTransfer
{
    private static readonly Rational Offset = 0.055m;
    private static readonly Rational Scale = 1.055m;
    private static readonly Rational Slope = 12.92m;
    private static readonly Rational Knee = 0.04045m;
    private static readonly Rational LinearKnee = 0.0031308m;
    private static readonly Rational Gamma = new(12, 5);
    private static readonly Rational InverseGamma = new(5, 12);

    private static class Values<T>
        where T : struct, INumber<T>
    {
        internal static readonly T Offset = ColorMath<T>.From(SrgbTransfer.Offset);
        internal static readonly T Scale = ColorMath<T>.From(SrgbTransfer.Scale);
        internal static readonly T Slope = ColorMath<T>.From(SrgbTransfer.Slope);
        internal static readonly T Knee = ColorMath<T>.From(SrgbTransfer.Knee);
        internal static readonly T LinearKnee = ColorMath<T>.From(SrgbTransfer.LinearKnee);
    }

    /// <summary>Encoded sRGB value to linear light; exact where the fifth root is rational, otherwise to <paramref name="digits"/>.</summary>
    public static T ToLinear<T>(T encoded, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        ColorMath<T>.Require(encoded);
        ColorDigits.Check(digits);
        var c = T.Abs(encoded);
        var l = c <= Values<T>.Knee
            ? c / Values<T>.Slope
            : ColorMath<T>.Pow((c + Values<T>.Offset) / Values<T>.Scale, Gamma, digits);
        return encoded < T.Zero ? -l : l;
    }

    /// <summary>Linear light to the encoded sRGB value.</summary>
    public static T FromLinear<T>(T linear, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        ColorMath<T>.Require(linear);
        ColorDigits.Check(digits);
        var l = T.Abs(linear);
        var c = l <= Values<T>.LinearKnee
            ? Values<T>.Slope * l
            : Values<T>.Scale * ColorMath<T>.Pow(l, InverseGamma, digits) - Values<T>.Offset;
        return linear < T.Zero ? -c : c;
    }

    /// <summary>The linear value as an exact expression, e.g. $(0.5549\ldots)^{12/5}$.</summary>
    public static Expression LinearExpression(Rational encoded)
    {
        var c = Rational.Abs(encoded);
        var l = c <= Knee
            ? Expression.Constant(c / Slope)
            : Expression.Pow(Expression.Constant((c + Offset) / Scale), Expression.Constant(Gamma));
        return encoded < 0 ? -l : l;
    }

    /// <summary>The linear value if it is rational: on the linear segment or where $(C+0.055)/1.055$ is a fifth power.</summary>
    public static bool TryToLinear(Rational encoded, out Rational linear)
    {
        var c = Rational.Abs(encoded);
        if (c <= Knee)
        {
            linear = encoded / Slope;
            return true;
        }

        var x = (c + Offset) / Scale;
        var root = RationalMath.Root(x, 5, 1);
        if (Rational.Pow(root, 5) != x)
        {
            linear = 0;
            return false;
        }

        linear = encoded < 0 ? -Rational.Pow(root, 12) : Rational.Pow(root, 12);
        return true;
    }
}

/// <summary>A colour in encoded (non-linear) sRGB, components nominally in $[0, 1]$; values outside are out of gamut.</summary>
/// <param name="R">Red.</param>
/// <param name="G">Green.</param>
/// <param name="B">Blue.</param>
public readonly record struct Srgb<T>(T R, T G, T B)
    where T : struct, INumber<T>
{
    /// <summary>True if all components lie in $[0, 1]$.</summary>
    public bool IsInGamut() => R >= T.Zero && R <= T.One && G >= T.Zero && G <= T.One && B >= T.Zero && B <= T.One;

    /// <summary>Every component clamped to $[0, 1]$; this changes hue and lightness, unlike <c>Gamut.ReduceChroma</c>.</summary>
    public Srgb<T> Clip() => new(T.Clamp(R, T.Zero, T.One), T.Clamp(G, T.Zero, T.One), T.Clamp(B, T.Zero, T.One));

    /// <summary>Removes the transfer curve.</summary>
    public LinearRgb<T> ToLinear(int digits = RationalMath.DefaultDigits)
    {
        var result = new LinearRgb<T>(SrgbTransfer.ToLinear(R, digits), SrgbTransfer.ToLinear(G, digits), SrgbTransfer.ToLinear(B, digits));
        Steps.AddFormula("Remove the sRGB transfer curve", $"(R, G, B)_{{lin}} = ({result.R}, {result.G}, {result.B})");
        return result;
    }

    /// <summary>XYZ with white D65.</summary>
    public Xyz<T> ToXyz(int digits = RationalMath.DefaultDigits) => ToLinear(digits).ToXyz();

    /// <summary>CIE Lab relative to <paramref name="white"/>.</summary>
    public Lab<T> ToLab(int digits = RationalMath.DefaultDigits, WhitePoint white = WhitePoint.D65) => ToXyz(digits).AdaptTo(white).ToLab(digits);

    /// <summary>Oklab.</summary>
    public Oklab<T> ToOklab(int digits = RationalMath.DefaultDigits) => ToLinear(digits).ToOklab(digits);

    /// <summary>Oklab in polar form.</summary>
    public Oklch<T> ToOklch(int digits = RationalMath.DefaultDigits) => ToOklab(digits).ToOklch(digits);

    /// <summary>
    /// Hue, saturation and lightness: $L = (M + m)/2$, $S = (M - m)/(1 - |2L - 1|)$ with the largest and smallest component.
    /// Grey has no hue (<c>null</c>).
    /// </summary>
    public Hsl<T> ToHsl()
    {
        var (hue, max, min) = HueAndRange();
        var two = T.One + T.One;
        var l = (max + min) / two;
        var s = max == min ? T.Zero : (max - min) / (T.One - T.Abs(two * l - T.One));
        Steps.AddFormula("Hue, saturation, lightness", $"H = {hue}, S = {s}, L = {l}");
        return new(hue, s, l);
    }

    /// <summary>Hue, saturation and value: $V = M$, $S = (M - m)/M$.</summary>
    public Hsv<T> ToHsv()
    {
        var (hue, max, min) = HueAndRange();
        var s = max == T.Zero ? T.Zero : (max - min) / max;
        Steps.AddFormula("Hue, saturation, value", $"H = {hue}, S = {s}, V = {max}");
        return new(hue, s, max);
    }

    /// <summary>Hue, whiteness $m$ and blackness $1 - M$.</summary>
    public Hwb<T> ToHwb()
    {
        var (hue, max, min) = HueAndRange();
        Steps.AddFormula("Hue, whiteness, blackness", $"H = {hue}, W = {min}, B = {T.One - max}");
        return new(hue, min, T.One - max);
    }

    /// <summary>The device-independent textbook CMYK: $K = 1 - M$, $C = (1 - R - K)/(1 - K)$; no ink profile is involved.</summary>
    public Cmyk<T> ToCmyk()
    {
        RequireGamut();
        var max = T.Max(R, T.Max(G, B));
        if (max == T.Zero)
        {
            return new(T.Zero, T.Zero, T.Zero, T.One);
        }

        var result = new Cmyk<T>((max - R) / max, (max - G) / max, (max - B) / max, T.One - max);
        Steps.AddFormula("Black, then the remaining inks", $"C = {result.C}, M = {result.M}, Y = {result.Y}, K = {result.K}");
        return result;
    }

    /// <summary>
    /// Luma and colour differences: $Y' = K_R R + K_G G + K_B B$, $C_b = (B - Y')/(2(1 - K_B))$, $C_r = (R - Y')/(2(1 - K_R))$.
    /// Exact for rational components.
    /// </summary>
    public YCbCr<T> ToYCbCr(YCbCrStandard standard = YCbCrStandard.Bt601)
    {
        ColorMath<T>.Require(R, G, B);
        var (kr, kb) = ColorSpaces.Weights(standard);
        var (r, b) = (ColorMath<T>.From(kr), ColorMath<T>.From(kb));
        var y = r * R + ColorMath<T>.From(1 - kr - kb) * G + b * B;
        var two = T.One + T.One;
        var result = new YCbCr<T>(y, (B - y) / (two * (T.One - b)), (R - y) / (two * (T.One - r)), standard);
        Steps.AddFormula("Luma and colour differences", $"Y' = {result.Y}, C_b = {result.Cb}, C_r = {result.Cr}");
        return result;
    }

    private void RequireGamut()
    {
        ColorMath<T>.RequireUnit(R, nameof(R));
        ColorMath<T>.RequireUnit(G, nameof(G));
        ColorMath<T>.RequireUnit(B, nameof(B));
    }

    private (T? Hue, T Max, T Min) HueAndRange()
    {
        RequireGamut();
        var max = T.Max(R, T.Max(G, B));
        var min = T.Min(R, T.Min(G, B));
        if (max == min)
        {
            return (null, max, min);
        }

        var d = max - min;
        var sextant = max == R ? (G - B) / d : max == G ? (B - R) / d + ColorMath<T>.From(2) : (R - G) / d + ColorMath<T>.From(4);
        return (ColorMath<T>.Mod(sextant * ColorMath<T>.From(60), ColorMath<T>.From(360)), max, min);
    }
}

/// <summary>A colour in linear-light sRGB.</summary>
public readonly record struct LinearRgb<T>(T R, T G, T B)
    where T : struct, INumber<T>
{
    /// <summary>True if all components lie in $[0, 1]$.</summary>
    public bool IsInGamut() => R >= T.Zero && R <= T.One && G >= T.Zero && G <= T.One && B >= T.Zero && B <= T.One;

    /// <summary>Applies the sRGB transfer curve.</summary>
    public Srgb<T> ToSrgb(int digits = RationalMath.DefaultDigits)
    {
        var result = new Srgb<T>(SrgbTransfer.FromLinear(R, digits), SrgbTransfer.FromLinear(G, digits), SrgbTransfer.FromLinear(B, digits));
        Steps.AddFormula("Apply the sRGB transfer curve", $"(R, G, B) = ({result.R}, {result.G}, {result.B})");
        return result;
    }

    /// <summary>XYZ with white D65 by the exact matrix <see cref="ColorSpaces.SrgbToXyz"/>.</summary>
    public Xyz<T> ToXyz()
    {
        var (x, y, z) = ColorSpaces.SrgbToXyz.Apply(R, G, B);
        Steps.AddFormula("Linear RGB to XYZ", $"(X, Y, Z) = ({x}, {y}, {z})");
        return new(x, y, z);
    }

    /// <summary>Oklab: cube roots of the cone responses, then a linear map.</summary>
    public Oklab<T> ToOklab(int digits = RationalMath.DefaultDigits)
    {
        ColorDigits.Check(digits);
        var (l, m, s) = ColorSpaces.OklabCone.Apply(R, G, B);
        var (lr, mr, sr) = (ColorMath<T>.Cbrt(l, digits), ColorMath<T>.Cbrt(m, digits), ColorMath<T>.Cbrt(s, digits));
        var (lightness, a, b) = ColorSpaces.OklabRoot.Apply(lr, mr, sr);
        Steps.AddFormula("Cube roots of the cone responses", $"(l', m', s') = ({lr}, {mr}, {sr})");
        Steps.AddFormula("Oklab", $"(L, a, b) = ({lightness}, {a}, {b})");
        return new(lightness, a, b);
    }
}
