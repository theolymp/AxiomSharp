namespace AxiomSharp.Earth;

/// <summary>
/// A geohash cell: longitude and latitude halved in turn, five halvings to a character of the alphabet
/// <c>0123456789bcdefghjkmnpqrstuvwxyz</c>; a point on a border belongs to the cell to the north or east. The bounds are exact.
/// </summary>
public sealed record GeohashCell
{
    private const string Alphabet = "0123456789bcdefghjkmnpqrstuvwxyz";
    private const int Longest = 22;

    private GeohashCell(string text, Rational south, Rational north, Rational west, Rational east)
    {
        Text = text;
        (South, North, West, East) = (Radians(south), Radians(north), Radians(west), Radians(east));
    }

    /// <summary>The hash.</summary>
    public string Text { get; }

    /// <summary>The southern latitude.</summary>
    public SiResult<Angle> South { get; }

    /// <summary>The northern latitude.</summary>
    public SiResult<Angle> North { get; }

    /// <summary>The western longitude.</summary>
    public SiResult<Angle> West { get; }

    /// <summary>The eastern longitude.</summary>
    public SiResult<Angle> East { get; }

    /// <summary>The centre.</summary>
    public GeodeticPoint Centre => new(((South.Value + North.Value) / 2).Simplify(), ((West.Value + East.Value) / 2).Simplify());

    /// <summary>The cell of a point (conventionally on WGS 84).</summary>
    /// <param name="point">The point.</param>
    /// <param name="length">The number of characters, 1 to 22.</param>
    public static GeohashCell At(GeodeticPoint point, int length)
    {
        ArgumentNullException.ThrowIfNull(point);
        if (length is < 1 or > Longest)
        {
            throw new ArgumentOutOfRangeException(nameof(length), $"A geohash has 1 to {Longest} characters.");
        }

        var pi = RationalMath.Pi(60);
        var latitude = RationalMath.Round(EarthMath.Number(point.Latitude.Value, 60, "latitude") * 180 / pi, 40);
        var longitude = RationalMath.Round(EarthMath.Number(point.Longitude.Value, 60, "longitude") * 180 / pi, 40);
        var characters = new char[length];
        var (south, north, west, east) = Bisect(length, (bit, isLongitude, middle) =>
        {
            var set = (isLongitude ? longitude : latitude) >= middle;
            var (character, place) = Math.DivRem(bit, 5);
            if (place == 0)
            {
                characters[character] = '\0';
            }

            if (set)
            {
                characters[character] = (char)(characters[character] | (16 >> place));
            }

            return set;
        });
        for (int i = 0; i < length; i++)
        {
            characters[i] = Alphabet[characters[i]];
        }

        return new(new string(characters), south, north, west, east);
    }

    /// <summary>The cell of a hash, upper or lower case.</summary>
    /// <param name="text">The hash.</param>
    /// <exception cref="FormatException">It is no geohash.</exception>
    public static GeohashCell Parse(string text) =>
        TryParse(text, out var cell) ? cell : throw new FormatException($"'{text}' is no geohash of 1 to {Longest} characters.");

    /// <summary>Like <see cref="Parse"/>, without an exception.</summary>
    /// <param name="text">The hash.</param>
    /// <param name="cell">The cell.</param>
    public static bool TryParse(string? text, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out GeohashCell? cell)
    {
        cell = null;
        if (text is null || text.Length is < 1 or > Longest)
        {
            return false;
        }

        var lower = text.ToLowerInvariant();
        var values = lower.Select(c => Alphabet.IndexOf(c, StringComparison.Ordinal)).ToArray();
        if (values.Any(v => v < 0))
        {
            return false;
        }

        var (south, north, west, east) = Bisect(lower.Length, (bit, _, _) => (values[bit / 5] & (16 >> (bit % 5))) != 0);
        cell = new(lower, south, north, west, east);
        return true;
    }

    /// <summary>The hash.</summary>
    public override string ToString() => Text;

    private static (Rational South, Rational North, Rational West, Rational East) Bisect(int length, Func<int, bool, Rational, bool> upper)
    {
        var (south, north, west, east) = (new Rational(-90), new Rational(90), new Rational(-180), new Rational(180));
        for (int bit = 0; bit < 5 * length; bit++)
        {
            bool longitude = bit % 2 == 0;
            var middle = longitude ? (west + east) / 2 : (south + north) / 2;
            var set = upper(bit, longitude, middle);
            if (longitude)
            {
                (west, east) = set ? (middle, east) : (west, middle);
            }
            else
            {
                (south, north) = set ? (middle, north) : (south, middle);
            }
        }

        return (south, north, west, east);
    }

    private static SiResult<Angle> Radians(Rational degrees) => new((EarthMath.Constant(degrees) * Expression.Pi / 180).Simplify());
}
