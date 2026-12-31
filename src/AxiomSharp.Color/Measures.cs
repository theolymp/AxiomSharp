namespace AxiomSharp.Colors;

/// <summary>Relative luminance and contrast ratio as defined by WCAG 2.</summary>
public static class Contrast
{
    /// <summary>
    /// $Y = 0.2126 R + 0.7152 G + 0.0722 B$ of the linear values (with the sRGB knee 0.04045; WCAG prints 0.03928, which
    /// gives the same result for every 8-bit colour).
    /// </summary>
    public static T RelativeLuminance<T>(Srgb<T> colour, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        ColorMath<T>.RequireUnit(colour.R, "R");
        ColorMath<T>.RequireUnit(colour.G, "G");
        ColorMath<T>.RequireUnit(colour.B, "B");
        var l = colour.ToLinear(digits);
        var y = (ColorMath<T>.From(0.2126m) * l.R) + (ColorMath<T>.From(0.7152m) * l.G) + (ColorMath<T>.From(0.0722m) * l.B);
        Steps.AddFormula("Relative luminance", $"Y = {y}");
        return y;
    }

    /// <summary>$(Y_1 + 0.05)/(Y_2 + 0.05)$ with the lighter colour on top: 1 to 21.</summary>
    public static T Ratio<T>(Srgb<T> first, Srgb<T> second, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        var a = RelativeLuminance(first, digits);
        var b = RelativeLuminance(second, digits);
        var flare = ColorMath<T>.From(0.05m);
        var ratio = (T.Max(a, b) + flare) / (T.Min(a, b) + flare);
        Steps.AddFormula("Contrast ratio", $"(Y_1 + 0.05)/(Y_2 + 0.05) = {ratio}");
        return ratio;
    }
}

/// <summary>Colour differences in CIE Lab. Both colours need the same white.</summary>
public static class ColorDifference
{
    /// <summary>CIE76: the Euclidean distance.</summary>
    public static T Cie76<T>(Lab<T> first, Lab<T> second, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        Check(first, second, digits);
        var (l, a, b) = (first.L - second.L, first.A - second.A, first.B - second.B);
        return ColorMath<T>.Sqrt((l * l) + (a * a) + (b * b), digits);
    }

    /// <summary>
    /// CIE94 with the reference colour first (it is not symmetric): $S_C = 1 + K_1 C_1$, $S_H = 1 + K_2 C_1$; graphic arts
    /// $k_L = 1$, $K_1 = 0.045$, $K_2 = 0.015$, textiles $k_L = 2$, $0.048$, $0.014$.
    /// </summary>
    public static T Cie94<T>(Lab<T> reference, Lab<T> sample, int digits = RationalMath.DefaultDigits, bool textiles = false)
        where T : struct, INumber<T>
    {
        Check(reference, sample, digits);
        var c1 = Chroma(reference.A, reference.B, digits);
        var c2 = Chroma(sample.A, sample.B, digits);
        var (a, b) = (reference.A - sample.A, reference.B - sample.B);
        var dc = c1 - c2;
        var dh2 = T.Max(T.Zero, (a * a) + (b * b) - (dc * dc));
        var l = (reference.L - sample.L) / ColorMath<T>.From(textiles ? 2 : 1);
        var sc = T.One + (ColorMath<T>.From(textiles ? 0.048m : 0.045m) * c1);
        var sh = T.One + (ColorMath<T>.From(textiles ? 0.014m : 0.015m) * c1);
        return ColorMath<T>.Sqrt((l * l) + (dc / sc * (dc / sc)) + (dh2 / (sh * sh)), digits);
    }

    /// <summary>CIEDE2000 with $k_L = k_C = k_H = 1$. For rational input the result is rounded to <paramref name="digits"/> places.</summary>
    public static T Ciede2000<T>(Lab<T> first, Lab<T> second, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        Check(first, second, digits);
        if (ColorMath<T>.IsIeee)
        {
            return Delta2000(first, second, digits);
        }

        // evaluate with guard digits in exact arithmetic
        var exact = Delta2000(
            new Lab<Rational>(ColorMath<T>.Exact(first.L), ColorMath<T>.Exact(first.A), ColorMath<T>.Exact(first.B), first.White),
            new Lab<Rational>(ColorMath<T>.Exact(second.L), ColorMath<T>.Exact(second.A), ColorMath<T>.Exact(second.B), second.White),
            Math.Min(digits + 8, ColorDigits.Max));
        return ColorMath<T>.From(ColorDigits.Trim(exact, digits));
    }

    private static T Delta2000<T>(Lab<T> first, Lab<T> second, int digits)
        where T : struct, INumber<T>
    {
        T N(Rational r) => ColorMath<T>.From(r);
        var (two, k180, k360) = (N(2), N(180), N(360));
        var mean = (Chroma(first.A, first.B, digits) + Chroma(second.A, second.B, digits)) / two;
        var g = (T.One - Saturation(mean, digits)) / two;
        var (a1, a2) = ((T.One + g) * first.A, (T.One + g) * second.A);
        var (c1, c2) = (Chroma(a1, first.B, digits), Chroma(a2, second.B, digits));
        var h1 = ColorMath<T>.AngleDegrees(first.B, a1, digits);
        var h2 = ColorMath<T>.AngleDegrees(second.B, a2, digits);
        var grey = c1 == T.Zero || c2 == T.Zero;

        var dl = second.L - first.L;
        var dc = c2 - c1;
        var dh = grey ? T.Zero : h2 - h1;
        dh = dh > k180 ? dh - k360 : dh < -k180 ? dh + k360 : dh;
        var bigH = two * ColorMath<T>.Sqrt(c1 * c2, digits) * ColorMath<T>.SinDegrees(dh / two, digits);

        var l = (first.L + second.L) / two;
        var c = (c1 + c2) / two;
        var sum = h1 + h2;
        var h = grey ? sum : T.Abs(h1 - h2) <= k180 ? sum / two : sum < k360 ? (sum + k360) / two : (sum - k360) / two;
        var t = T.One
            - (N(0.17m) * ColorMath<T>.CosDegrees(h - N(30), digits))
            + (N(0.24m) * ColorMath<T>.CosDegrees(two * h, digits))
            + (N(0.32m) * ColorMath<T>.CosDegrees((N(3) * h) + N(6), digits))
            - (N(0.20m) * ColorMath<T>.CosDegrees((N(4) * h) - N(63), digits));
        var u = (h - N(275)) / N(25);
        var theta = N(30) * ColorMath<T>.Exp(-(u * u), digits);
        var rotation = -ColorMath<T>.SinDegrees(two * theta, digits) * two * Saturation(c, digits);
        var m = (l - N(50)) * (l - N(50));
        var sl = T.One + (N(0.015m) * m / ColorMath<T>.Sqrt(N(20) + m, digits));
        var sc = T.One + (N(0.045m) * c);
        var sh = T.One + (N(0.015m) * c * t);
        var (x, y, z) = (dl / sl, dc / sc, bigH / sh);
        return ColorMath<T>.Sqrt((x * x) + (y * y) + (z * z) + (rotation * y * z), digits);
    }

    // sqrt(c^7 / (c^7 + 25^7))
    private static T Saturation<T>(T chroma, int digits)
        where T : struct, INumber<T>
    {
        var square = chroma * chroma;
        var seventh = square * square * square * chroma;
        var reference = ColorMath<T>.From(6103515625);
        return ColorMath<T>.Sqrt(seventh / (seventh + reference), digits);
    }

    private static T Chroma<T>(T a, T b, int digits)
        where T : struct, INumber<T>
        => ColorMath<T>.Sqrt((a * a) + (b * b), digits);

    private static void Check<T>(Lab<T> first, Lab<T> second, int digits)
        where T : struct, INumber<T>
    {
        ColorMath<T>.Require(first.L, first.A, first.B);
        ColorMath<T>.Require(second.L, second.A, second.B);
        ColorDigits.Check(digits);
        if (first.White != second.White)
        {
            throw new ArgumentException("The two colours have different whites; adapt one first.", nameof(second));
        }
    }
}

/// <summary>Bringing colours into the sRGB gamut.</summary>
public static class Gamut
{
    private const int Halvings = 40;

    /// <summary>
    /// Lowers the chroma of an OkLCh colour until it fits into sRGB, keeping lightness and hue (bisection with 40 halvings).
    /// A colour that already fits is returned unchanged. The result lies on a boundary of the gamut within $C\cdot 2^{-40}$; where
    /// the boundary is not monotonic along the chroma it need not be the outermost one.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The lightness is outside $[0, 1]$.</exception>
    public static Oklch<T> ReduceChroma<T>(Oklch<T> colour, int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        ColorMath<T>.RequireUnit(colour.L, "lightness");
        bool Fits(T chroma) => new Oklch<T>(colour.L, chroma, colour.Hue).ToOklab(digits).ToLinearRgb().IsInGamut();
        if (Fits(colour.C))
        {
            return colour;
        }

        var (low, high) = (T.Zero, colour.C);
        var two = T.One + T.One;
        for (var i = 0; i < Halvings; i++)
        {
            var middle = (low + high) / two;
            if (Fits(middle))
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        Steps.AddFormula("Reduce the chroma to the gamut boundary", $"C = {low}");
        return colour with { C = low };
    }
}
