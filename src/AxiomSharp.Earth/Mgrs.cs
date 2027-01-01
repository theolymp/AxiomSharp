using System.Globalization;

namespace AxiomSharp.Earth;

/// <summary>The side of an MGRS square.</summary>
public enum MgrsPrecision
{
    /// <summary>100 km: letters only.</summary>
    HundredKilometres = 1,

    /// <summary>10 km.</summary>
    TenKilometres,

    /// <summary>1 km.</summary>
    Kilometre,

    /// <summary>100 m.</summary>
    HundredMetres,

    /// <summary>10 m.</summary>
    TenMetres,

    /// <summary>1 m.</summary>
    Metre,
}

/// <summary>
/// A square of the Military Grid Reference System: UTM zone and latitude band (or a polar letter), two letters for the 100 km
/// square and digits inside it. A position is truncated to its square, never rounded.
/// </summary>
public sealed record MgrsSquare
{
    private const string Rows = "ABCDEFGHJKLMNPQRSTUV";
    private const string Bands = "CDEFGHJKLMNPQRSTUVWX";

    private MgrsSquare(string text, MgrsPrecision precision, ProjectedSystem grid, int easting, int northing)
    {
        Text = text;
        Precision = precision;
        Grid = grid;
        SouthWest = grid.At(easting, northing);
        Side = Size(precision);
    }

    /// <summary>The reference without spaces, such as <c>32UPU1234567890</c>.</summary>
    public string Text { get; }

    /// <summary>The side of the square.</summary>
    public MgrsPrecision Precision { get; }

    /// <summary>The UTM or UPS grid the square lies on.</summary>
    public ProjectedSystem Grid { get; }

    /// <summary>The corner with the smallest easting and northing.</summary>
    public ProjectedPosition SouthWest { get; }

    /// <summary>The side in metres.</summary>
    public int Side { get; }

    /// <summary>The corners: south-west, south-east, north-east, north-west of the grid.</summary>
    public IReadOnlyList<ProjectedPosition> Corners =>
        [SouthWest, Offset(Side, 0), Offset(Side, Side), Offset(0, Side)];

    /// <summary>The centre of the square.</summary>
    public ProjectedPosition Centre => Offset(new Rational(Side, 2), new Rational(Side, 2));

    /// <summary>The square of a position on WGS 84 or a GRS 80 datum such as ETRS89.</summary>
    /// <param name="position">The position.</param>
    /// <param name="precision">The side of the square.</param>
    public static MgrsSquare At(GeographicPosition position, MgrsPrecision precision)
    {
        ArgumentNullException.ThrowIfNull(position);
        int side = Size(precision);
        var datum = position.System.Datum;
        Supported(datum);
        var latitude = position.Latitude.Value.Evaluate(40) * 180 / RationalMath.Pi(40);
        latitude = RationalMath.Round(latitude, 25);
        bool polar = latitude >= new Rational(84) || latitude < new Rational(-80);
        var zone = polar ? null : UtmZone.Containing(position.Point);
        var grid = zone is null
            ? ProjectedSystem.Ups(datum, latitude.Sign > 0 ? Hemisphere.North : Hemisphere.South)
            : ProjectedSystem.Utm(datum, zone);
        var place = position.To(grid, 12).Position;
        int easting = (int)EarthMath.Floor(place.Easting.Value.Evaluate(40) / side) * side;
        int northing = (int)EarthMath.Floor(place.Northing.Value.Evaluate(40) / side) * side;
        var (column, row) = (easting / 100_000, northing / 100_000);
        string head;
        if (zone is null)
        {
            bool north = latitude.Sign > 0;
            bool east = column >= 20;
            var prefix = north ? east ? "Z" : "Y" : east ? "B" : "A";
            var (columns, first) = PolarColumns(prefix[0]);
            head = $"{prefix}{columns[column - first]}{PolarRows(north).Letters[row - PolarRows(north).First]}";
        }
        else
        {
            var band = Bands[(int)UtmZone.Band(position.Point) - 1];
            head = string.Create(CultureInfo.InvariantCulture,
                $"{zone.Number:00}{band}{Columns(zone.Number)[column - 1]}{Rows[(row + (zone.Number % 2 == 0 ? 5 : 0)) % 20]}");
        }

        int digits = (int)precision - 1;
        var text = digits == 0 ? head : head
            + (easting % 100_000 / side).ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0')
            + (northing % 100_000 / side).ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0');
        return new(text, precision, grid, easting, northing);
    }

    /// <summary>Reads a reference; spaces are ignored.</summary>
    /// <param name="text">The reference.</param>
    /// <param name="datum">The datum it refers to; WGS 84 if not given.</param>
    /// <exception cref="FormatException">There is no such square.</exception>
    public static MgrsSquare Parse(string text, Datum? datum = null) =>
        TryParse(text, out var square, datum) ? square : throw new FormatException($"'{text}' is no MGRS square.");

    /// <summary>Like <see cref="Parse"/>, without an exception for a wrong text.</summary>
    /// <param name="text">The reference.</param>
    /// <param name="square">The square.</param>
    /// <param name="datum">The datum; WGS 84 if not given.</param>
    public static bool TryParse(string? text, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out MgrsSquare? square, Datum? datum = null)
    {
        square = null;
        var on = datum ?? Datum.Wgs84;
        Supported(on);
        if (text is null || text.Length > 40)
        {
            return false;
        }

        var s = text.Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant();
        int number = 0, at = 0;
        while (at < s.Length && at < 2 && char.IsAsciiDigit(s[at]))
        {
            number = (10 * number) + (s[at++] - '0');
        }

        if (s.Length < at + 3)
        {
            return false;
        }

        var (first, columnLetter, rowLetter) = (s[at], s[at + 1], s[at + 2]);
        var rest = s[(at + 3)..];
        if (rest.Length % 2 != 0 || rest.Length > 10 || !rest.All(char.IsAsciiDigit))
        {
            return false;
        }

        int digits = rest.Length / 2;
        var precision = (MgrsPrecision)(digits + 1);
        int side = Size(precision);
        int dx = digits == 0 ? 0 : int.Parse(rest.AsSpan(0, digits), CultureInfo.InvariantCulture) * side;
        int dy = digits == 0 ? 0 : int.Parse(rest.AsSpan(digits), CultureInfo.InvariantCulture) * side;
        var body = $"{first}{columnLetter}{rowLetter}{rest}";
        if (at == 0)
        {
            if (first is not ('A' or 'B' or 'Y' or 'Z'))
            {
                return false;
            }

            bool north = first is 'Y' or 'Z';
            var (columns, base0) = PolarColumns(first);
            var rows = PolarRows(north);
            var (c, r) = (columns.IndexOf(columnLetter, StringComparison.Ordinal), rows.Letters.IndexOf(rowLetter, StringComparison.Ordinal));
            if (c < 0 || r < 0)
            {
                return false;
            }

            int easting = ((base0 + c) * 100_000) + dx, northing = ((rows.First + r) * 100_000) + dy;
            var grid = ProjectedSystem.Ups(on, north ? Hemisphere.North : Hemisphere.South);

            // the point of the square nearest to the pole has the highest latitude
            var nearest = grid.At(Math.Clamp(2_000_000, easting, easting + side), Math.Clamp(2_000_000, northing, northing + side));
            var (latitude, _) = Degrees(nearest);
            if (north ? latitude < new Rational(84) : latitude > new Rational(-80))
            {
                return false;
            }

            square = new(body, precision, grid, easting, northing);
            return true;
        }

        var band = Bands.IndexOf(first, StringComparison.Ordinal);
        if (number is < 1 or > 60 || band < 0 || (first == 'X' && number is 32 or 34 or 36))
        {
            return false;
        }

        var column = Columns(number).IndexOf(columnLetter, StringComparison.Ordinal);
        var letter = Rows.IndexOf(rowLetter, StringComparison.Ordinal);
        if (column < 0 || letter < 0)
        {
            return false;
        }

        int east = ((column + 1) * 100_000) + dx;
        int cycle = ((letter - (number % 2 == 0 ? 5 : 0) + 20) % 20 * 100_000) + dy;
        var zone = new UtmZone(number, band >= 10 ? Hemisphere.North : Hemisphere.South);
        var utm = ProjectedSystem.Utm(on, zone);
        var (south, top) = (-80 + (8 * band), band == Bands.Length - 1 ? 84 : -72 + (8 * band));
        var (west, right) = Bounds(number, first);

        // the row letters repeat every 2000 km; the band says which repetition is meant
        for (int k = 0; k < 5; k++)
        {
            int northing = cycle + (k * 2_000_000);
            if (northing > 10_000_000 || (zone.Hemisphere == Hemisphere.North ? northing > 9_500_000 : northing < 1_000_000))
            {
                continue;
            }

            var easts = east < 500_000 && east + side > 500_000 ? (int[])[east, 500_000, east + side] : [east, east + side];
            var places = easts.SelectMany(e => new[] { Degrees(utm.At(e, northing)), Degrees(utm.At(e, northing + side)) }).ToList();
            if (places.Max(p => p.Latitude) > new Rational(south) && places.Min(p => p.Latitude) < new Rational(top)
                && places.Max(p => p.Longitude) > new Rational(west) && places.Min(p => p.Longitude) < new Rational(right))
            {
                square = new(number.ToString("00", CultureInfo.InvariantCulture) + body, precision, utm, east, northing);
                return true;
            }
        }

        return false;
    }

    /// <summary>The reference.</summary>
    public override string ToString() => Text;

    private ProjectedPosition Offset(Rational east, Rational north) => Grid.At(
        EarthMath.Constant(SouthWest.Easting.Value.Evaluate(10) + east), EarthMath.Constant(SouthWest.Northing.Value.Evaluate(10) + north));

    private static (Rational Latitude, Rational Longitude) Degrees(ProjectedPosition position)
    {
        var place = position.To(new GeographicSystem(position.System.Datum), 6).Position;
        var pi = RationalMath.Pi(30);
        return (place.Latitude.Value.Evaluate(30) * 180 / pi, place.Longitude.Value.Evaluate(30) * 180 / pi);
    }

    // the longitudes of a zone in a band, with the exceptions of Norway (V) and Svalbard (X)
    private static (int West, int East) Bounds(int number, char band) => (band, number) switch
    {
        ('V', 31) => (0, 3),
        ('V', 32) => (3, 12),
        ('X', 31) => (0, 9),
        ('X', 33) => (9, 21),
        ('X', 35) => (21, 33),
        ('X', 37) => (33, 42),
        _ => ((6 * number) - 186, (6 * number) - 180),
    };

    private static string Columns(int zone) => (zone % 3) switch { 1 => "ABCDEFGH", 2 => "JKLMNPQR", _ => "STUVWXYZ" };

    private static (string Letters, int First) PolarColumns(char prefix) => prefix switch
    {
        'A' => ("JKLPQRSTUXYZ", 8),
        'B' => ("ABCFGHJKLPQR", 20),
        'Y' => ("RSTUXYZ", 13),
        _ => ("ABCFGHJ", 20),
    };

    private static (string Letters, int First) PolarRows(bool north) =>
        north ? ("ABCDEFGHJKLMNP", 13) : ("ABCDEFGHJKLMNPQRSTUVWXYZ", 8);

    private static int Size(MgrsPrecision precision) => precision switch
    {
        MgrsPrecision.HundredKilometres => 100_000,
        MgrsPrecision.TenKilometres => 10_000,
        MgrsPrecision.Kilometre => 1000,
        MgrsPrecision.HundredMetres => 100,
        MgrsPrecision.TenMetres => 10,
        MgrsPrecision.Metre => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(precision), "Choose a precision."),
    };

    private static void Supported(Datum datum)
    {
        if (datum.Ellipsoid != Ellipsoid.Wgs84 && datum.Ellipsoid != Ellipsoid.Grs80)
        {
            throw new NotSupportedException($"MGRS squares are lettered here for WGS 84 and GRS 80 datums, not for {datum.Name}.");
        }
    }
}
