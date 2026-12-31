using System.Globalization;
using System.Text;

namespace AxiomSharp.Colors;

/// <summary>The notation a <see cref="CssColor"/> is written in, which also says what its three components mean.</summary>
public enum CssForm
{
    /// <summary><c>#rrggbb</c>; components are sRGB in $[0, 1]$.</summary>
    Hex,

    /// <summary>A colour name; components are sRGB in $[0, 1]$.</summary>
    Named,

    /// <summary><c>rgb()</c>; components are sRGB in $[0, 1]$.</summary>
    Rgb,

    /// <summary><c>hsl()</c>: hue in degrees, saturation and lightness as fractions.</summary>
    Hsl,

    /// <summary><c>hwb()</c>: hue in degrees, whiteness and blackness as fractions.</summary>
    Hwb,

    /// <summary><c>lab()</c>: $L$ 0 to 100, $a$, $b$, white D50.</summary>
    Lab,

    /// <summary><c>lch()</c>: $L$ 0 to 100, chroma, hue in degrees, white D50.</summary>
    Lch,

    /// <summary><c>oklab()</c>: $L$ 0 to 1, $a$, $b$.</summary>
    Oklab,

    /// <summary><c>oklch()</c>: $L$ 0 to 1, chroma, hue in degrees.</summary>
    Oklch,
}

/// <summary>A colour text that could not be read, with the position of the first wrong character.</summary>
public sealed class ColorFormatException : FormatException
{
    /// <summary>Creates the exception without a position.</summary>
    public ColorFormatException()
    {
    }

    /// <summary>Creates the exception without a position.</summary>
    public ColorFormatException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception without a position.</summary>
    public ColorFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Creates the exception for a zero-based character position.</summary>
    public ColorFormatException(string message, int position)
        : base($"{message} (position {position})")
        => Position = position;

    /// <summary>Zero-based index of the character where reading failed.</summary>
    public int Position { get; }
}

/// <summary>
/// A colour as written: a CSS-like notation, three exact components and alpha. Numbers are read as exact rationals.
/// </summary>
/// <param name="Form">The notation and meaning of the components.</param>
/// <param name="C1">First component, see <see cref="CssForm"/>.</param>
/// <param name="C2">Second component.</param>
/// <param name="C3">Third component.</param>
/// <param name="Alpha">Opacity in $[0, 1]$.</param>
public readonly record struct CssColor(CssForm Form, Rational C1, Rational C2, Rational C3, Rational Alpha)
    : ISpanParsable<CssColor>, ISpanFormattable
{
    private const int DefaultDecimals = 6;
    private const int MaxNumberLength = 100;

    /// <summary>An opaque or translucent sRGB colour in <c>rgb()</c> form.</summary>
    public static CssColor From(Srgb<Rational> colour, Rational? alpha = null)
        => new(CssForm.Rgb, colour.R, colour.G, colour.B, Opacity(alpha));

    /// <summary>A CIE Lab colour in <c>lab()</c> form, adapted to D50 if necessary.</summary>
    public static CssColor From(Lab<Rational> colour, Rational? alpha = null, int digits = RationalMath.DefaultDigits)
    {
        var lab = colour.White == WhitePoint.D50 ? colour : colour.ToXyz().AdaptTo(WhitePoint.D50).ToLab(digits);
        return new(CssForm.Lab, lab.L, lab.A, lab.B, Opacity(alpha));
    }

    /// <summary>An OkLCh colour in <c>oklch()</c> form; a missing hue is written as 0.</summary>
    public static CssColor From(Oklch<Rational> colour, Rational? alpha = null)
        => new(CssForm.Oklch, colour.L, colour.C, colour.Hue ?? 0, Opacity(alpha));

    /// <summary>The colour in sRGB; from <c>lab()</c>, <c>oklch()</c> and the like it can be out of gamut.</summary>
    public Srgb<Rational> ToSrgb(int digits = RationalMath.DefaultDigits) => Form switch
    {
        CssForm.Hex or CssForm.Named or CssForm.Rgb => new(C1, C2, C3),
        CssForm.Hsl => new Hsl<Rational>(C1, C2, C3).ToSrgb(),
        CssForm.Hwb => new Hwb<Rational>(C1, C2, C3).ToSrgb(),
        CssForm.Lab => new Lab<Rational>(C1, C2, C3, WhitePoint.D50).ToSrgb(digits),
        CssForm.Lch => new Lch<Rational>(C1, C2, C3, WhitePoint.D50).ToSrgb(digits),
        CssForm.Oklab => new Oklab<Rational>(C1, C2, C3).ToSrgb(digits),
        CssForm.Oklch => new Oklch<Rational>(C1, C2, C3).ToSrgb(digits),
        _ => throw new InvalidOperationException($"Unknown notation {Form}."),
    };

    /// <summary>The same colour in another notation.</summary>
    /// <exception cref="InvalidOperationException">The target is an sRGB notation and the colour is out of gamut.</exception>
    public CssColor To(CssForm form, int digits = RationalMath.DefaultDigits)
    {
        if (form == Form)
        {
            return this;
        }

        switch (form)
        {
            case CssForm.Lab or CssForm.Lch:
                var lab = Form is CssForm.Lab ? new Lab<Rational>(C1, C2, C3, WhitePoint.D50)
                    : Form is CssForm.Lch ? new Lch<Rational>(C1, C2, C3, WhitePoint.D50).ToLab(digits)
                    : ToSrgb(digits).ToLab(digits, WhitePoint.D50);
                if (form == CssForm.Lab)
                {
                    return new(form, lab.L, lab.A, lab.B, Alpha);
                }

                var lch = lab.ToLch(digits);
                return new(form, lch.L, lch.C, lch.Hue ?? 0, Alpha);
            case CssForm.Oklab or CssForm.Oklch:
                var ok = Form is CssForm.Oklab ? new Oklab<Rational>(C1, C2, C3)
                    : Form is CssForm.Oklch ? new Oklch<Rational>(C1, C2, C3).ToOklab(digits)
                    : ToSrgb(digits).ToOklab(digits);
                if (form == CssForm.Oklab)
                {
                    return new(form, ok.L, ok.A, ok.B, Alpha);
                }

                var polar = ok.ToOklch(digits);
                return new(form, polar.L, polar.C, polar.Hue ?? 0, Alpha);
        }

        var rgb = InGamut(digits);
        switch (form)
        {
            case CssForm.Hsl:
                var hsl = rgb.ToHsl();
                return new(form, hsl.Hue ?? 0, hsl.S, hsl.L, Alpha);
            case CssForm.Hwb:
                var hwb = rgb.ToHwb();
                return new(form, hwb.Hue ?? 0, hwb.White, hwb.Black, Alpha);
            default:
                return new(form, rgb.R, rgb.G, rgb.B, Alpha);
        }
    }

    // sRGB clamped only for the rounding noise of a conversion that started inside the gamut
    private Srgb<Rational> InGamut(int digits)
    {
        var rgb = ToSrgb(digits);
        var noise = Rational.Pow(10, -Math.Max(1, digits - 4));
        foreach (var c in new[] { rgb.R, rgb.G, rgb.B })
        {
            if (c < -noise || c > 1 + noise)
            {
                throw new InvalidOperationException("The colour is outside the sRGB gamut; reduce the chroma (Gamut) or clip first.");
            }
        }

        return rgb.Clip();
    }

    /// <summary>Reads a colour: a name, <c>#</c> hex, or one of the functions of <see cref="CssForm"/>.</summary>
    /// <exception cref="ColorFormatException">The text is not a colour; the position names the place.</exception>
    public static CssColor Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Parse(text.AsSpan());
    }

    /// <inheritdoc cref="Parse(string)"/>
    public static CssColor Parse(ReadOnlySpan<char> text)
    {
        var reader = new Reader(text);
        return reader.Read(out var colour) ? colour : throw new ColorFormatException(reader.Error!, reader.ErrorPosition);
    }

    /// <summary>Reads a colour without throwing.</summary>
    public static bool TryParse(string? text, out CssColor result) => TryParse(text.AsSpan(), out result);

    /// <inheritdoc cref="TryParse(string, out CssColor)"/>
    public static bool TryParse(ReadOnlySpan<char> text, out CssColor result) => new Reader(text).Read(out result);

    static CssColor IParsable<CssColor>.Parse(string s, IFormatProvider? provider) => Parse(s);

    static bool IParsable<CssColor>.TryParse(string? s, IFormatProvider? provider, out CssColor result) => TryParse(s, out result);

    static CssColor ISpanParsable<CssColor>.Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => Parse(s);

    static bool ISpanParsable<CssColor>.TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out CssColor result) => TryParse(s, out result);

    /// <summary>The colour in its own notation, numbers rounded to six decimals.</summary>
    public override string ToString() => ToString(null, null);

    /// <summary>
    /// Writes the colour. The format is empty (own notation) or <c>hex</c>, <c>rgb</c>, <c>hsl</c>, <c>hwb</c>, <c>lab</c>,
    /// <c>lch</c>, <c>oklab</c>, <c>oklch</c>, each optionally followed by <c>:n</c> for $n$ decimals (default 6, at most 28).
    /// <c>hex</c> rounds to 8 bits per channel. The output never depends on the culture.
    /// </summary>
    public string ToString(string? format, IFormatProvider? formatProvider = null)
    {
        var decimals = DefaultDecimals;
        var name = format ?? string.Empty;
        var colon = name.IndexOf(':', StringComparison.Ordinal);
        if (colon >= 0)
        {
            if (!int.TryParse(name.AsSpan(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out decimals) || decimals > 28)
            {
                throw new FormatException($"Unknown colour format '{format}'.");
            }

            name = name[..colon];
        }

        var target = name.ToUpperInvariant() switch
        {
            "" or "G" => Form,
            "HEX" => CssForm.Hex,
            "RGB" => CssForm.Rgb,
            "HSL" => CssForm.Hsl,
            "HWB" => CssForm.Hwb,
            "LAB" => CssForm.Lab,
            "LCH" => CssForm.Lch,
            "OKLAB" => CssForm.Oklab,
            "OKLCH" => CssForm.Oklch,
            _ => throw new FormatException($"Unknown colour format '{format}'."),
        };
        return To(target).Write(decimals);
    }

    /// <inheritdoc/>
    public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
    {
        var text = ToString(format.ToString(), provider);
        if (!text.TryCopyTo(destination))
        {
            charsWritten = 0;
            return false;
        }

        charsWritten = text.Length;
        return true;
    }

    private string Write(int decimals)
    {
        if (Form is CssForm.Hex or CssForm.Named)
        {
            if (Form == CssForm.Named && Alpha == 1)
            {
                var value = (Byte(C1) << 16) | (Byte(C2) << 8) | Byte(C3);
                foreach (var (key, rgb) in NamedColors.All)
                {
                    if (rgb == value && C1 * 255 == Byte(C1) && C2 * 255 == Byte(C2) && C3 * 255 == Byte(C3))
                    {
                        return key;
                    }
                }
            }

            var hex = $"#{Byte(C1):x2}{Byte(C2):x2}{Byte(C3):x2}";
            return Alpha == 1 ? hex : $"{hex}{Byte(Alpha):x2}";
        }

        string N(Rational x) => Number(x, decimals);
        string P(Rational x) => Number(x * 100, decimals) + "%";
        var body = Form switch
        {
            CssForm.Rgb => $"rgb({N(C1 * 255)} {N(C2 * 255)} {N(C3 * 255)}",
            CssForm.Hsl => $"hsl({N(C1)} {P(C2)} {P(C3)}",
            CssForm.Hwb => $"hwb({N(C1)} {P(C2)} {P(C3)}",
            CssForm.Lab => $"lab({N(C1)} {N(C2)} {N(C3)}",
            CssForm.Lch => $"lch({N(C1)} {N(C2)} {N(C3)}",
            CssForm.Oklab => $"oklab({N(C1)} {N(C2)} {N(C3)}",
            _ => $"oklch({N(C1)} {N(C2)} {N(C3)}",
        };
        return Alpha == 1 ? body + ")" : $"{body} / {N(Alpha)})";
    }

    private static int Byte(Rational unit)
        => unit >= 0 && unit <= 1
            ? (int)Rational.Round(unit * 255, MidpointRounding.AwayFromZero).Numerator
            : throw new InvalidOperationException("Hex notation needs components in [0, 1].");

    // decimal notation rounded half away from zero, without trailing zeros
    private static string Number(Rational x, int decimals)
    {
        var scale = BigInteger.Pow(10, decimals);
        var scaled = Rational.Round(x * scale, MidpointRounding.AwayFromZero).Numerator;
        var whole = BigInteger.DivRem(BigInteger.Abs(scaled), scale, out var rest);
        var text = new StringBuilder();
        if (scaled.Sign < 0)
        {
            text.Append('-');
        }

        text.Append(whole.ToString(CultureInfo.InvariantCulture));
        if (!rest.IsZero)
        {
            text.Append('.').Append(rest.ToString(CultureInfo.InvariantCulture).PadLeft(decimals, '0').TrimEnd('0'));
        }

        return text.ToString();
    }

    private static Rational Opacity(Rational? alpha)
    {
        var a = alpha ?? 1;
        return a >= 0 && a <= 1 ? a : throw new ArgumentOutOfRangeException(nameof(alpha), "Alpha lies in [0, 1].");
    }

    private ref struct Reader(ReadOnlySpan<char> text)
    {
        private readonly ReadOnlySpan<char> s = text;
        private int i;

        public string? Error { get; private set; }

        public int ErrorPosition { get; private set; }

        public bool Read(out CssColor colour)
        {
            colour = default;
            Space();
            if (i == s.Length)
            {
                return Fail("Empty colour", i);
            }

            if (s[i] == '#')
            {
                return Hex(out colour) && End();
            }

            var start = i;
            while (i < s.Length && char.IsAsciiLetter(s[i]))
            {
                i++;
            }

            var word = s[start..i].ToString();
            if (i < s.Length && s[i] == '(')
            {
                i++;
                return Function(word, start, out colour) && End();
            }

            if (word.Equals("transparent", StringComparison.OrdinalIgnoreCase))
            {
                colour = new(CssForm.Named, 0, 0, 0, 0);
                return End();
            }

            if (!NamedColors.TryGet(word, out var rgb))
            {
                return Fail($"Unknown colour name '{word}'", start);
            }

            colour = new(CssForm.Named, new Rational(rgb >> 16, 255), new Rational((rgb >> 8) & 255, 255), new Rational(rgb & 255, 255), 1);
            return End();
        }

        private bool Hex(out CssColor colour)
        {
            colour = default;
            var start = ++i;
            while (i < s.Length && char.IsAsciiHexDigit(s[i]))
            {
                i++;
            }

            var n = i - start;
            if (n is not (3 or 4 or 6 or 8))
            {
                return Fail("A hex colour has 3, 4, 6 or 8 digits", i);
            }

            var wide = n >= 6;
            Span<int> v = [0, 0, 0, 255];
            for (var k = 0; k < (wide ? n / 2 : n); k++)
            {
                v[k] = wide ? (16 * Digit(s[start + 2 * k])) + Digit(s[start + 2 * k + 1]) : 17 * Digit(s[start + k]);
            }

            colour = new(CssForm.Hex, new Rational(v[0], 255), new Rational(v[1], 255), new Rational(v[2], 255), new Rational(v[3], 255));
            return true;
        }

        private static int Digit(char c) => c <= '9' ? c - '0' : (c | 0x20) - 'a' + 10;

        private bool Function(string word, int start, out CssColor colour)
        {
            colour = default;
            CssForm form;
            switch (word.ToUpperInvariant())
            {
                case "RGB" or "RGBA": form = CssForm.Rgb; break;
                case "HSL" or "HSLA": form = CssForm.Hsl; break;
                case "HWB": form = CssForm.Hwb; break;
                case "LAB": form = CssForm.Lab; break;
                case "LCH": form = CssForm.Lch; break;
                case "OKLAB": form = CssForm.Oklab; break;
                case "OKLCH": form = CssForm.Oklch; break;
                default: return Fail($"Unknown colour function '{word}'", start);
            }

            var legacy = form is CssForm.Rgb or CssForm.Hsl;
            var commas = false;
            Span<Rational> v = [0, 0, 0];
            Rational alpha = 1;
            for (var k = 0; k < 3; k++)
            {
                var spaced = Space();
                if (k > 0)
                {
                    var comma = i < s.Length && s[i] == ',';
                    if (k == 1)
                    {
                        commas = comma && legacy;
                    }

                    if (comma != commas)
                    {
                        return Fail(commas ? "Expected ','" : "Unexpected ','", i);
                    }

                    if (comma)
                    {
                        i++;
                        Space();
                    }
                    else if (!spaced)
                    {
                        return Fail("Expected a space", i);
                    }
                }

                if (!Component(form, k, out v[k]))
                {
                    return false;
                }
            }

            Space();
            if (i < s.Length && s[i] == (commas ? ',' : '/'))
            {
                i++;
                Space();
                var at = i;
                if (!Value(out alpha, out var percent, out _))
                {
                    return false;
                }

                if (percent)
                {
                    alpha /= 100;
                }

                if (alpha < 0 || alpha > 1)
                {
                    return Fail("Alpha lies in [0, 1]", at);
                }

                Space();
            }

            if (i >= s.Length || s[i] != ')')
            {
                return Fail("Expected ')'", i);
            }

            i++;
            colour = new(form, v[0], v[1], v[2], alpha);
            return true;
        }

        private bool Component(CssForm form, int k, out Rational value)
        {
            var at = i;
            if (!Value(out value, out var percent, out var unit))
            {
                return false;
            }

            var hue = (form is CssForm.Hsl or CssForm.Hwb && k == 0) || (form is CssForm.Lch or CssForm.Oklch && k == 2);
            if (hue)
            {
                if (percent)
                {
                    return Fail("A hue is not a percentage", at);
                }

                switch (unit)
                {
                    case "" or "DEG": break;
                    case "TURN": value *= 360; break;
                    case "GRAD": value = value * 9 / 10; break;
                    default: return Fail("Hue units are deg, grad and turn (radians are irrational in degrees)", at);
                }

                value %= 360;
                if (value < 0)
                {
                    value += 360;
                }

                return true;
            }

            switch (form)
            {
                case CssForm.Rgb:
                    value = percent ? value / 100 : value / 255;
                    break;
                case CssForm.Hsl or CssForm.Hwb:
                    value /= 100;
                    break;
                case CssForm.Lab or CssForm.Lch:
                    value = k == 0 || !percent ? value : value * (form == CssForm.Lab ? 125 : 150) / 100;
                    break;
                default:
                    value = !percent ? value : k == 0 ? value / 100 : value * 4 / 1000;
                    break;
            }

            var (low, high) = form switch
            {
                CssForm.Rgb or CssForm.Hsl or CssForm.Hwb => ((Rational?)0, (Rational?)1),
                CssForm.Lab or CssForm.Lch => k == 0 ? (0, 100) : (form == CssForm.Lch ? 0 : null, null),
                _ => k == 0 ? (0, 1) : (form == CssForm.Oklch ? 0 : null, null),
            };
            return (low is { } min && value < min) || (high is { } max && value > max) ? Fail("Value out of range", at) : true;
        }

        private bool Value(out Rational value, out bool percent, out string unit)
        {
            value = 0;
            percent = false;
            unit = string.Empty;
            var start = i;
            if (i < s.Length && s[i] is '+' or '-')
            {
                i++;
            }

            var digits = Digits();
            if (i + 1 < s.Length && s[i] == '.' && char.IsAsciiDigit(s[i + 1]))
            {
                i++;
                digits += Digits();
            }

            if (digits == 0)
            {
                return Fail("Expected a number", start);
            }

            var exponent = 0;
            var mantissaEnd = i;
            if (i + 1 < s.Length && (s[i] | 0x20) == 'e' && (char.IsAsciiDigit(s[i + 1]) || s[i + 1] is '+' or '-'))
            {
                var e = ++i;
                i++;
                Digits();
                if (!int.TryParse(s[e..i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent) || Math.Abs(exponent) > MaxNumberLength)
                {
                    return Fail("Exponent too large or missing", e);
                }
            }

            if (i - start > MaxNumberLength)
            {
                return Fail("Number too long", start);
            }

            value = Exact(s[start..mantissaEnd], exponent);

            if (i < s.Length && s[i] == '%')
            {
                percent = true;
                i++;
                return true;
            }

            var u = i;
            while (i < s.Length && char.IsAsciiLetter(s[i]))
            {
                i++;
            }

            unit = s[u..i].ToString().ToUpperInvariant();
            return true;
        }

        private static Rational Exact(ReadOnlySpan<char> mantissa, int exponent)
        {
            var whole = BigInteger.Zero;
            var after = false;
            foreach (var c in mantissa)
            {
                if (c == '.')
                {
                    after = true;
                }
                else if (char.IsAsciiDigit(c))
                {
                    whole = (whole * 10) + (c - '0');
                    exponent -= after ? 1 : 0;
                }
            }

            Rational result = mantissa[0] == '-' ? -whole : whole;
            return result * Rational.Pow(10, exponent);
        }

        private int Digits()
        {
            var start = i;
            while (i < s.Length && char.IsAsciiDigit(s[i]))
            {
                i++;
            }

            return i - start;
        }

        private bool Space()
        {
            var start = i;
            while (i < s.Length && char.IsWhiteSpace(s[i]))
            {
                i++;
            }

            return i > start;
        }

        private bool End()
        {
            Space();
            return i == s.Length || Fail("Unexpected text", i);
        }

        private bool Fail(string message, int position)
        {
            Error = message;
            ErrorPosition = position;
            return false;
        }
    }
}
