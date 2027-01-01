namespace AxiomSharp.Earth;

/// <summary>The hemisphere of a UTM zone, which fixes the false northing.</summary>
public enum Hemisphere
{
    /// <summary>North of the equator.</summary>
    North = 1,

    /// <summary>South of the equator.</summary>
    South,
}

/// <summary>The latitude bands of the Universal Transverse Mercator system, 8° high from 80° S, the last one 12°.</summary>
public enum UtmBand
{
#pragma warning disable CS1591 // the letters are their own description
    C = 1,
    D,
    E,
    F,
    G,
    H,
    J,
    K,
    L,
    M,
    N,
    P,
    Q,
    R,
    S,
    T,
    U,
    V,
    W,
    X,
#pragma warning restore CS1591
}

/// <summary>
/// A zone of the Universal Transverse Mercator system: 60 zones of 6°, the transverse Mercator projection with
/// $k_0 = 0.9996$, a false easting of 500 km and in the south a false northing of 10 000 km. Zones are defined from 80° S to
/// 84° N, with the exceptions off Norway and around Svalbard.
/// </summary>
public sealed record UtmZone
{
    /// <summary>The zone.</summary>
    /// <param name="number">The number, 1 to 60.</param>
    /// <param name="hemisphere">The hemisphere.</param>
    public UtmZone(int number, Hemisphere hemisphere)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, 60);
        if (!Enum.IsDefined(hemisphere))
        {
            throw new ArgumentOutOfRangeException(nameof(hemisphere), "Choose a hemisphere.");
        }

        Number = number;
        Hemisphere = hemisphere;
    }

    /// <summary>The number of the zone.</summary>
    public int Number { get; }

    /// <summary>The hemisphere.</summary>
    public Hemisphere Hemisphere { get; }

    /// <summary>The central meridian, $(6\cdot\text{number} - 183)°$.</summary>
    public SiResult<Angle> CentralMeridian => new(EarthMath.Constant(new Rational((6 * Number) - 183, 180)) * Expression.Pi);

    /// <summary>The projection of the zone.</summary>
    /// <param name="ellipsoid">The ellipsoid, usually <see cref="Ellipsoid.Wgs84"/>.</param>
    public TransverseMercatorProjection Projection(Ellipsoid ellipsoid) => new(ellipsoid, CentralMeridian, new Rational(9996, 10000),
        500_000, Hemisphere == Hemisphere.South ? 10_000_000 : 0);

    /// <summary>The zone a point belongs to.</summary>
    /// <param name="point">A point between 80° S and 84° N.</param>
    /// <exception cref="ArgumentOutOfRangeException">The point is in a polar region.</exception>
    public static UtmZone Containing(GeodeticPoint point)
    {
        var (latitude, longitude) = Degrees(point);
        var band = Band(point);
        var number = (int)EarthMath.Floor((longitude + 180) / 6) + 1;
        number = number > 60 ? 1 : number;
        if (band == UtmBand.V && longitude >= 3 && longitude < 12)
        {
            number = 32;
        }
        else if (band == UtmBand.X && longitude >= 0 && longitude < 42)
        {
            number = longitude < 9 ? 31 : longitude < 21 ? 33 : longitude < 33 ? 35 : 37;
        }

        return new(number, latitude.Sign < 0 ? Hemisphere.South : Hemisphere.North);
    }

    /// <summary>The latitude band of a point.</summary>
    /// <param name="point">A point between 80° S and 84° N.</param>
    /// <exception cref="ArgumentOutOfRangeException">The point is in a polar region.</exception>
    public static UtmBand Band(GeodeticPoint point)
    {
        var latitude = Degrees(point).Latitude;
        if (latitude < -80 || latitude > 84)
        {
            throw new ArgumentOutOfRangeException(nameof(point), "UTM zones end at 80° S and 84° N; the polar regions are not covered.");
        }

        var index = (int)EarthMath.Floor((latitude + 80) / 8) + 1;
        return (UtmBand)Math.Min(index, (int)UtmBand.X);
    }

    // degrees rounded to 12 decimals, so that a boundary given in degrees is met exactly
    private static (Rational Latitude, Rational Longitude) Degrees(GeodeticPoint point)
    {
        ArgumentNullException.ThrowIfNull(point);
        var factor = 180 / RationalMath.Pi(50);
        return (RationalMath.Round(EarthMath.Number(point.Latitude.Value, 50, "latitude") * factor, 12),
            RationalMath.Round(EarthMath.Number(point.Longitude.Value, 50, "longitude") * factor, 12));
    }
}
