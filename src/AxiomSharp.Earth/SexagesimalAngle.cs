using System.Globalization;
using System.Text.RegularExpressions;

namespace AxiomSharp.Earth;

/// <summary>How an angle is written.</summary>
public enum AngleNotation
{
    /// <summary>Degrees with decimals, such as 48.1375°.</summary>
    DecimalDegrees = 1,

    /// <summary>Degrees and minutes, such as 48°08.250'.</summary>
    DegreesMinutes,

    /// <summary>Degrees, minutes and seconds, such as 48°08'15.0".</summary>
    DegreesMinutesSeconds,
}

/// <summary>What an angle stands for, which gives its hemisphere letters.</summary>
public enum AngleAxis
{
    /// <summary>N or S, up to 90°.</summary>
    Latitude = 1,

    /// <summary>E or W, up to 180°.</summary>
    Longitude,
}

/// <summary>
/// An angle as sign, whole degrees, whole minutes and seconds with $0 \le m, s &lt; 60$:
/// $\alpha = \pm(d + m/60 + s/3600)$ degrees. Rounding carries: 59.9999" becomes the next minute, not 60".
/// </summary>
public sealed partial record SexagesimalAngle
{
    private SexagesimalAngle(bool negative, int degrees, int minutes, Rational seconds)
    {
        (Negative, Degrees, Minutes, Seconds) = (negative, degrees, minutes, seconds);
    }

    /// <summary>True for south, west and negative angles.</summary>
    public bool Negative { get; }

    /// <summary>The whole degrees.</summary>
    public int Degrees { get; }

    /// <summary>The whole minutes, 0 to 59.</summary>
    public int Minutes { get; }

    /// <summary>The seconds, below 60.</summary>
    public Rational Seconds { get; }

    /// <summary>The angle.</summary>
    public SiResult<Angle> Value
    {
        get
        {
            var degrees = Degrees + new Rational(Minutes, 60) + (Seconds / 3600);
            return new((EarthMath.Constant(Negative ? -degrees : degrees) * Expression.Pi / 180).Simplify());
        }
    }

    /// <summary>The parts of an angle, the seconds rounded to <paramref name="secondDecimals"/> decimals; a plain number is in radians.</summary>
    /// <param name="angle">The angle.</param>
    /// <param name="secondDecimals">The decimals of the seconds, 0 to 30.</param>
    public static SexagesimalAngle From(Si<Angle> angle, int secondDecimals = 3)
    {
        var (negative, parts) = Units(angle, 3600, secondDecimals);
        return new(negative, (int)EarthMath.Floor(parts / 3600), (int)(EarthMath.Floor(parts / 60) % 60), parts - (EarthMath.Floor(parts / 60) * 60));
    }

    /// <summary>The angle in a notation, rounded to <paramref name="decimals"/> decimals of its last part, with a hemisphere letter.</summary>
    /// <param name="angle">The angle; a plain number is in radians.</param>
    /// <param name="notation">Which parts to write.</param>
    /// <param name="axis">Latitude or longitude.</param>
    /// <param name="decimals">The decimals of the last part, 0 to 30.</param>
    public static string Format(Si<Angle> angle, AngleNotation notation, AngleAxis axis, int decimals)
    {
        if (!Enum.IsDefined(notation))
        {
            throw new ArgumentOutOfRangeException(nameof(notation), "Choose a notation.");
        }

        if (!Enum.IsDefined(axis))
        {
            throw new ArgumentOutOfRangeException(nameof(axis), "Choose latitude or longitude.");
        }

        var perDegree = notation switch { AngleNotation.DecimalDegrees => 1, AngleNotation.DegreesMinutes => 60, _ => 3600 };
        var (negative, parts) = Units(angle, perDegree, decimals);
        string Last(Rational value, int width) => decimals == 0
            ? EarthMath.Floor(value).ToString(CultureInfo.InvariantCulture).PadLeft(width, '0')
            : Fixed(value, width, decimals);
        var text = notation switch
        {
            AngleNotation.DecimalDegrees => Last(parts, 1) + "°",
            AngleNotation.DegreesMinutes => string.Create(CultureInfo.InvariantCulture,
                $"{EarthMath.Floor(parts / 60)}°{Last(parts - (EarthMath.Floor(parts / 60) * 60), 2)}'"),
            _ => string.Create(CultureInfo.InvariantCulture,
                $"{EarthMath.Floor(parts / 3600)}°{(int)EarthMath.Floor(parts / 60) % 60:00}'{Last(parts - (EarthMath.Floor(parts / 60) * 60), 2)}\""),
        };
        var letter = axis == AngleAxis.Latitude ? (negative ? 'S' : 'N') : negative ? 'W' : 'E';
        return $"{text} {letter}";
    }

    /// <summary>The angle written with degrees, minutes and seconds, without a hemisphere letter.</summary>
    public override string ToString() =>
        $"{(Negative ? "-" : "")}{Degrees}°{Minutes:00}'{RationalMath.DecimalText(Seconds, 30)}\"";

    /// <summary>
    /// Reads degrees (<c>48.1375°</c>), degrees and minutes (<c>48°08.25'</c>) or degrees, minutes and seconds
    /// (<c>48°08'15" N</c>), with a sign or a hemisphere letter before or after. Only the last part may have decimals.
    /// </summary>
    /// <param name="text">The notation.</param>
    /// <param name="axis">What the angle has to be: limits its size and letters.</param>
    /// <exception cref="FormatException">The text is no such angle.</exception>
    public static SiResult<Angle> Parse(string text, AngleAxis axis) => TryParse(text, axis, out var angle)
        ? angle
        : throw new FormatException($"'{text}' is no {axis.ToString().ToLowerInvariant()} in degrees, minutes and seconds.");

    /// <summary>Like <see cref="Parse"/>, without an exception.</summary>
    /// <param name="text">The notation.</param>
    /// <param name="axis">What the angle has to be.</param>
    /// <param name="angle">The angle.</param>
    public static bool TryParse(string? text, AngleAxis axis, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out SiResult<Angle>? angle)
    {
        angle = null;
        if (!Enum.IsDefined(axis) || text is null || text.Length > 100 || Written().Match(text) is not { Success: true } match)
        {
            return false;
        }

        var (before, after, sign) = (match.Groups["h1"].Value, match.Groups["h2"].Value, match.Groups["sign"].Value);
        var letter = (before + after).ToUpperInvariant();
        var letters = axis == AngleAxis.Latitude ? "NS" : "EW";
        if (letter.Length > 1 || (letter.Length == 1 && (sign.Length > 0 || !letters.Contains(letter, StringComparison.Ordinal))))
        {
            return false;
        }

        var (d, m, s) = (match.Groups["d"].Value, match.Groups["m"].Value, match.Groups["s"].Value);
        if ((m.Length > 0 && d.Contains('.', StringComparison.Ordinal)) || (s.Length > 0 && m.Contains('.', StringComparison.Ordinal)))
        {
            return false;
        }

        static Rational Read(string digits) => digits.Length == 0 ? Rational.Zero
            : Rational.FromDecimal(decimal.Parse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture));
        if (d.Length > 20 || m.Length > 25 || s.Length > 25)
        {
            return false;
        }

        var (minutes, seconds) = (Read(m), Read(s));
        var degrees = Read(d) + (minutes / 60) + (seconds / 3600);
        if (minutes >= new Rational(60) || seconds >= new Rational(60) || degrees > new Rational(axis == AngleAxis.Latitude ? 90 : 180))
        {
            return false;
        }

        if (sign == "-" || letter is "S" or "W")
        {
            degrees = -degrees;
        }

        angle = new((EarthMath.Constant(degrees) * Expression.Pi / 180).Simplify());
        return true;
    }

    // the magnitude in units of 1/perDegree degrees, rounded to the decimals
    private static (bool Negative, Rational Parts) Units(Si<Angle> angle, int perDegree, int decimals)
    {
        if (decimals is < 0 or > 30)
        {
            throw new ArgumentOutOfRangeException(nameof(decimals), "0 to 30 decimals.");
        }

        var radians = EarthMath.Number(angle.Value, 60, "angle");
        var step = new Rational(BigInteger.Pow(10, decimals));
        var scaled = Rational.Abs(radians) * 180 * perDegree / RationalMath.Pi(60) * step;
        var parts = new Rational(EarthMath.Floor(scaled + new Rational(1, 2))) / step;
        return (radians.Sign < 0 && !parts.IsZero, parts);
    }

    private static string Fixed(Rational value, int width, int decimals)
    {
        var whole = EarthMath.Floor(value);
        var fraction = (value - new Rational(whole)) * new Rational(BigInteger.Pow(10, decimals));
        return whole.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0') + "."
            + EarthMath.Floor(fraction).ToString(CultureInfo.InvariantCulture).PadLeft(decimals, '0');
    }

    [GeneratedRegex("""^\s*(?<h1>[NSEWnsew])?\s*(?<sign>[+-])?(?<d>\d+(\.\d+)?)\s*(°\s*((?<m>\d+(\.\d+)?)\s*['′]\s*((?<s>\d+(\.\d+)?)\s*(["″]|''))?)?)?\s*(?<h2>[NSEWnsew])?\s*$""",
        RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Written();
}
