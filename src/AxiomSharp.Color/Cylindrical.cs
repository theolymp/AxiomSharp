namespace AxiomSharp.Colors;

/// <summary>Hue in degrees (<c>null</c> for grey), saturation and lightness in $[0, 1]$.</summary>
public readonly record struct Hsl<T>(T? Hue, T S, T L)
    where T : struct, INumber<T>
{
    /// <summary>Back to sRGB; exact for rational values.</summary>
    public Srgb<T> ToSrgb()
    {
        ColorMath<T>.RequireUnit(S, nameof(S));
        ColorMath<T>.RequireUnit(L, nameof(L));
        var two = T.One + T.One;
        var chroma = (T.One - T.Abs(two * L - T.One)) * S;
        return HueRgb.Build(Hue, chroma, L - chroma / two);
    }
}

/// <summary>Hue in degrees (<c>null</c> for grey), saturation and value in $[0, 1]$.</summary>
public readonly record struct Hsv<T>(T? Hue, T S, T V)
    where T : struct, INumber<T>
{
    /// <summary>Back to sRGB; exact for rational values.</summary>
    public Srgb<T> ToSrgb()
    {
        ColorMath<T>.RequireUnit(S, nameof(S));
        ColorMath<T>.RequireUnit(V, nameof(V));
        var chroma = V * S;
        return HueRgb.Build(Hue, chroma, V - chroma);
    }
}

/// <summary>
/// Hue, whiteness and blackness. If $W + B \ge 1$ the colour is the grey $W/(W+B)$, whatever the hue says.
/// </summary>
public readonly record struct Hwb<T>(T? Hue, T White, T Black)
    where T : struct, INumber<T>
{
    /// <summary>Back to sRGB; exact for rational values.</summary>
    public Srgb<T> ToSrgb()
    {
        ColorMath<T>.RequireUnit(White, nameof(White));
        ColorMath<T>.RequireUnit(Black, nameof(Black));
        var sum = White + Black;
        if (sum >= T.One)
        {
            var grey = White / sum;
            return new(grey, grey, grey);
        }

        return HueRgb.Build(Hue, T.One - sum, White);
    }
}

/// <summary>Textbook cyan, magenta, yellow and black, each in $[0, 1]$.</summary>
public readonly record struct Cmyk<T>(T C, T M, T Y, T K)
    where T : struct, INumber<T>
{
    /// <summary>The sum of the four inks as a fraction: 3 means 300 %.</summary>
    public T TotalInk()
    {
        ColorMath<T>.RequireUnit(C, nameof(C));
        ColorMath<T>.RequireUnit(M, nameof(M));
        ColorMath<T>.RequireUnit(Y, nameof(Y));
        ColorMath<T>.RequireUnit(K, nameof(K));
        return C + M + Y + K;
    }

    /// <summary>True if <see cref="TotalInk"/> does not exceed the limit of a press, a fraction up to 4: 3.3 means 330 %.</summary>
    public bool IsWithinInkLimit(T limit)
    {
        ColorMath<T>.Require(limit);
        if (limit <= T.Zero || limit > T.CreateChecked(4))
        {
            throw new ArgumentOutOfRangeException(nameof(limit), limit, "The ink limit is a fraction in (0, 4]; 330 % is 3.3.");
        }

        return TotalInk() <= limit;
    }

    /// <summary>$R = (1 - C)(1 - K)$ and so on.</summary>
    public Srgb<T> ToSrgb()
    {
        ColorMath<T>.RequireUnit(C, nameof(C));
        ColorMath<T>.RequireUnit(M, nameof(M));
        ColorMath<T>.RequireUnit(Y, nameof(Y));
        ColorMath<T>.RequireUnit(K, nameof(K));
        var white = T.One - K;
        return new((T.One - C) * white, (T.One - M) * white, (T.One - Y) * white);
    }
}

/// <summary>Luma $Y' \in [0, 1]$ and colour differences $C_b, C_r \in [-1/2, 1/2]$ with the weights they belong to.</summary>
public readonly record struct YCbCr<T>(T Y, T Cb, T Cr, YCbCrStandard Standard = YCbCrStandard.Bt601)
    where T : struct, INumber<T>
{
    /// <summary>Back to sRGB; exact for rational values. The result can be out of gamut.</summary>
    public Srgb<T> ToSrgb()
    {
        ColorMath<T>.Require(Y, Cb, Cr);
        var (kr, kb) = ColorSpaces.Weights(Standard);
        var r = Y + ColorMath<T>.From(2 * (1 - kr)) * Cr;
        var b = Y + ColorMath<T>.From(2 * (1 - kb)) * Cb;
        var g = (Y - ColorMath<T>.From(kr) * r - ColorMath<T>.From(kb) * b) / ColorMath<T>.From(1 - kr - kb);
        Steps.AddFormula("Solve luma and differences for RGB", $"(R, G, B) = ({r}, {g}, {b})");
        return new(r, g, b);
    }
}

internal static class HueRgb
{
    // the point of the hue hexagon with the given chroma, raised by offset
    internal static Srgb<T> Build<T>(T? hue, T chroma, T offset)
        where T : struct, INumber<T>
    {
        if (hue is not { } degrees)
        {
            if (chroma != T.Zero)
            {
                throw new ArgumentException("A colour with chroma needs a hue.", nameof(hue));
            }

            return new(offset, offset, offset);
        }

        ColorMath<T>.Require(degrees);
        var sextant = ColorMath<T>.Mod(degrees, ColorMath<T>.From(360)) / ColorMath<T>.From(60);
        var x = chroma * (T.One - T.Abs((sextant % ColorMath<T>.From(2)) - T.One));
        var o = T.Zero;
        var (r, g, b) = sextant < T.One ? (chroma, x, o)
            : sextant < ColorMath<T>.From(2) ? (x, chroma, o)
            : sextant < ColorMath<T>.From(3) ? (o, chroma, x)
            : sextant < ColorMath<T>.From(4) ? (o, x, chroma)
            : sextant < ColorMath<T>.From(5) ? (x, o, chroma)
            : (chroma, o, x);
        var result = new Srgb<T>(r + offset, g + offset, b + offset);
        Steps.AddFormula("Point on the hue hexagon", $"(R, G, B) = ({result.R}, {result.G}, {result.B})");
        return result;
    }
}
