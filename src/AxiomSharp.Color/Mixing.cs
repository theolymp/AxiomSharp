namespace AxiomSharp.Colors;

/// <summary>Coordinates in which colours are interpolated.</summary>
public enum MixSpace
{
    /// <summary>Encoded sRGB.</summary>
    Srgb,

    /// <summary>Linear light.</summary>
    LinearRgb,

    /// <summary>XYZ (D65).</summary>
    Xyz,

    /// <summary>Hue, saturation, lightness.</summary>
    Hsl,

    /// <summary>Hue, whiteness, blackness.</summary>
    Hwb,

    /// <summary>CIE Lab (D65).</summary>
    Lab,

    /// <summary>CIE LCh (D65).</summary>
    Lch,

    /// <summary>Oklab.</summary>
    Oklab,

    /// <summary>OkLCh.</summary>
    Oklch,
}

/// <summary>Which way round the hue circle an interpolation goes.</summary>
public enum HuePath
{
    /// <summary>The arc of at most 180 degrees (exactly 180: increasing).</summary>
    Shorter,

    /// <summary>The arc of at least 180 degrees.</summary>
    Longer,

    /// <summary>Always with increasing angle.</summary>
    Increasing,

    /// <summary>Always with decreasing angle.</summary>
    Decreasing,
}

/// <summary>An encoded sRGB colour with straight (not premultiplied) alpha.</summary>
public readonly record struct Rgba<T>(T R, T G, T B, T A)
    where T : struct, INumber<T>
{
    /// <summary>The colour without its alpha.</summary>
    public Srgb<T> Color => new(R, G, B);
}

/// <summary>
/// Interpolation $(1 - t)\,c_0 + t\,c_1$ in a chosen space. Hues go along <see cref="HuePath"/>; a grey end takes the hue of
/// the other. The end points $t = 0$ and $t = 1$ are returned unchanged. The result can be outside the sRGB gamut.
/// </summary>
public static class ColorMix
{
    /// <summary>Mixes two opaque colours.</summary>
    public static Srgb<T> Mix<T>(Srgb<T> first, Srgb<T> second, T t, MixSpace space = MixSpace.Oklab, HuePath hue = HuePath.Shorter,
        int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
        => Mix(new Rgba<T>(first.R, first.G, first.B, T.One), new Rgba<T>(second.R, second.G, second.B, T.One), t, space, hue, digits).Color;

    /// <summary>Mixes two translucent colours; components other than the hue are interpolated premultiplied by alpha.</summary>
    public static Rgba<T> Mix<T>(Rgba<T> first, Rgba<T> second, T t, MixSpace space = MixSpace.Oklab, HuePath hue = HuePath.Shorter,
        int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        ColorMath<T>.RequireUnit(t, nameof(t));
        ColorMath<T>.RequireUnit(first.A, "alpha");
        ColorMath<T>.RequireUnit(second.A, "alpha");
        ColorDigits.Check(digits);
        if (t == T.Zero)
        {
            return first;
        }

        if (t == T.One)
        {
            return second;
        }

        var p = Split(first.Color, space, digits);
        var q = Split(second.Color, space, digits);
        var alpha = ((T.One - t) * first.A) + (t * second.A);
        T Blend(T x, T y) => alpha == T.Zero ? T.Zero : (((T.One - t) * first.A * x) + (t * second.A * y)) / alpha;

        var c = (p.C0, p.C1, p.C2);
        var h = HueIndex(space);
        c.C0 = h == 0 ? Angle(p.Hue, q.Hue, t, hue) : Blend(p.C0, q.C0);
        c.C1 = Blend(p.C1, q.C1);
        c.C2 = h == 2 ? Angle(p.Hue, q.Hue, t, hue) : Blend(p.C2, q.C2);
        var hueless = p.Hue is null && q.Hue is null;
        var mixed = Join(c.C0, c.C1, c.C2, hueless, space, digits);
        return new(mixed.R, mixed.G, mixed.B, alpha);
    }

    private static int HueIndex(MixSpace space) => space switch
    {
        MixSpace.Hsl or MixSpace.Hwb => 0,
        MixSpace.Lch or MixSpace.Oklch => 2,
        _ => -1,
    };

    private static T Angle<T>(T? first, T? second, T t, HuePath path)
        where T : struct, INumber<T>
    {
        if (first is null && second is null)
        {
            return T.Zero;
        }

        var a = first ?? second!.Value;
        var b = second ?? first!.Value;
        var full = ColorMath<T>.From(360);
        var half = ColorMath<T>.From(180);
        var up = ColorMath<T>.Mod(b - a, full);
        var d = path switch
        {
            HuePath.Shorter => up > half ? up - full : up,
            HuePath.Longer => up == T.Zero ? T.Zero : up > half ? up : up - full,
            HuePath.Increasing => up,
            HuePath.Decreasing => up == T.Zero ? T.Zero : up - full,
            _ => throw new ArgumentOutOfRangeException(nameof(path)),
        };
        return ColorMath<T>.Mod(a + (t * d), full);
    }

    private static (T C0, T C1, T C2, T? Hue) Split<T>(Srgb<T> c, MixSpace space, int digits)
        where T : struct, INumber<T>
    {
        switch (space)
        {
            case MixSpace.Srgb:
                ColorMath<T>.Require(c.R, c.G, c.B);
                return (c.R, c.G, c.B, null);
            case MixSpace.LinearRgb:
                var l = c.ToLinear(digits);
                return (l.R, l.G, l.B, null);
            case MixSpace.Xyz:
                var x = c.ToXyz(digits);
                return (x.X, x.Y, x.Z, null);
            case MixSpace.Hsl:
                var hsl = c.ToHsl();
                return (T.Zero, hsl.S, hsl.L, hsl.Hue);
            case MixSpace.Hwb:
                var hwb = c.ToHwb();
                return (T.Zero, hwb.White, hwb.Black, hwb.Hue);
            case MixSpace.Lab:
                var lab = c.ToLab(digits);
                return (lab.L, lab.A, lab.B, null);
            case MixSpace.Lch:
                var lch = c.ToLab(digits).ToLch(digits);
                return (lch.L, lch.C, T.Zero, lch.Hue);
            case MixSpace.Oklab:
                var ok = c.ToOklab(digits);
                return (ok.L, ok.A, ok.B, null);
            case MixSpace.Oklch:
                var polar = c.ToOklch(digits);
                return (polar.L, polar.C, T.Zero, polar.Hue);
            default:
                throw new ArgumentOutOfRangeException(nameof(space));
        }
    }

    private static Srgb<T> Join<T>(T c0, T c1, T c2, bool hueless, MixSpace space, int digits)
        where T : struct, INumber<T>
        => space switch
        {
            MixSpace.Srgb => new(c0, c1, c2),
            MixSpace.LinearRgb => new LinearRgb<T>(c0, c1, c2).ToSrgb(digits),
            MixSpace.Xyz => new Xyz<T>(c0, c1, c2).ToLinearRgb().ToSrgb(digits),
            MixSpace.Hsl => new Hsl<T>(hueless ? null : c0, c1, c2).ToSrgb(),
            MixSpace.Hwb => new Hwb<T>(hueless ? null : c0, c1, c2).ToSrgb(),
            MixSpace.Lab => new Lab<T>(c0, c1, c2).ToSrgb(digits),
            MixSpace.Lch => new Lch<T>(c0, c1, hueless ? null : c2).ToSrgb(digits),
            MixSpace.Oklab => new Oklab<T>(c0, c1, c2).ToSrgb(digits),
            _ => new Oklch<T>(c0, c1, hueless ? null : c2).ToSrgb(digits),
        };
}

/// <summary>A gradient: colour stops at increasing positions, interpolated in one space.</summary>
public sealed class Gradient<T>
    where T : struct, INumber<T>
{
    private readonly (T Position, Srgb<T> Color)[] stops;

    /// <summary>Creates a gradient from at least two stops with non-decreasing positions (equal positions make a hard edge).</summary>
    public Gradient(IEnumerable<(T Position, Srgb<T> Color)> stops, MixSpace space = MixSpace.Oklab, HuePath hue = HuePath.Shorter)
    {
        ArgumentNullException.ThrowIfNull(stops);
        this.stops = [.. stops];
        if (this.stops.Length < 2)
        {
            throw new ArgumentException("A gradient needs at least two stops.", nameof(stops));
        }

        for (var i = 0; i < this.stops.Length; i++)
        {
            ColorMath<T>.Require(this.stops[i].Position);
            if (i > 0 && this.stops[i].Position < this.stops[i - 1].Position)
            {
                throw new ArgumentException("Stop positions must not decrease.", nameof(stops));
            }
        }

        (Space, Hue) = (space, hue);
    }

    /// <summary>Two stops at 0 and 1.</summary>
    public Gradient(Srgb<T> from, Srgb<T> to, MixSpace space = MixSpace.Oklab, HuePath hue = HuePath.Shorter)
        : this([(T.Zero, from), (T.One, to)], space, hue)
    {
    }

    /// <summary>The interpolation space.</summary>
    public MixSpace Space { get; }

    /// <summary>The hue path.</summary>
    public HuePath Hue { get; }

    /// <summary>The colour at a position; before the first and after the last stop the end colours continue.</summary>
    public Srgb<T> At(T position, int digits = RationalMath.DefaultDigits)
    {
        ColorMath<T>.Require(position);
        if (position <= stops[0].Position)
        {
            return stops[0].Color;
        }

        for (var i = 1; i < stops.Length; i++)
        {
            var (p0, c0) = stops[i - 1];
            var (p1, c1) = stops[i];
            if (position < p1)
            {
                return ColorMix.Mix(c0, c1, (position - p0) / (p1 - p0), Space, Hue, digits);
            }
        }

        return stops[^1].Color;
    }

    /// <summary><paramref name="count"/> colours (at least 2) evenly spaced from the first to the last stop.</summary>
    public Srgb<T>[] Samples(int count, int digits = RationalMath.DefaultDigits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 2);
        var (first, last) = (stops[0].Position, stops[^1].Position);
        var result = new Srgb<T>[count];
        for (var i = 0; i < count; i++)
        {
            var position = i == count - 1 ? last : first + ((last - first) * ColorMath<T>.From(new Rational(i, count - 1)));
            result[i] = At(position, digits);
        }

        return result;
    }
}
