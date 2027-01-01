namespace AxiomSharp.Earth;

/// <summary>The meridian from which a datum counts its longitudes.</summary>
public sealed record PrimeMeridian
{
    /// <summary>The meridian at a longitude east of Greenwich; a plain number is in radians.</summary>
    /// <param name="fromGreenwich">The longitude of the meridian, positive to the east.</param>
    public PrimeMeridian(Si<Angle> fromGreenwich)
    {
        var value = fromGreenwich.Value.Simplify();
        if (!EarthMath.IsNumber(value))
        {
            throw new ArgumentException($"A prime meridian needs a number, not {value}.", nameof(fromGreenwich));
        }

        FromGreenwich = new(EarthMath.Normalize(value));
    }

    /// <summary>The meridian of Greenwich, as used by the international terrestrial frames.</summary>
    public static PrimeMeridian Greenwich { get; } = new(0);

    /// <summary>The longitude of the meridian east of Greenwich.</summary>
    public SiResult<Angle> FromGreenwich { get; }
}

/// <summary>
/// A geodetic datum: an ellipsoid placed in the earth, with its prime meridian. Two datums are the same only if they are the
/// same object, because two realisations on equal ellipsoids still differ by metres. Between different datums a
/// <see cref="DatumShift"/> is needed.
/// </summary>
public sealed class Datum
{
    /// <summary>A datum of the caller.</summary>
    /// <param name="name">A label for messages.</param>
    /// <param name="ellipsoid">The ellipsoid; a sphere or oblate, with numbers.</param>
    /// <param name="primeMeridian">The zero meridian; Greenwich if not given.</param>
    public Datum(string name, Ellipsoid ellipsoid, PrimeMeridian? primeMeridian = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(ellipsoid);
        if (ellipsoid.Flattening.Sign < 0 || !EarthMath.IsNumber(ellipsoid.A))
        {
            throw new NotSupportedException($"The datum {name} needs a sphere or an oblate ellipsoid with a number as semi-major axis.");
        }

        Name = name;
        Ellipsoid = ellipsoid;
        PrimeMeridian = primeMeridian ?? PrimeMeridian.Greenwich;
    }

    /// <summary>The World Geodetic System 1984.</summary>
    public static Datum Wgs84 { get; } = new("WGS 84", Ellipsoid.Wgs84);

    /// <summary>
    /// The European Terrestrial Reference System 1989 on the GRS 80 ellipsoid. It is not the same datum as WGS 84: they have
    /// drifted apart by the motion of the European plate, so a shift has to say what is to be assumed.
    /// </summary>
    public static Datum Etrs89 { get; } = new("ETRS89", Ellipsoid.Grs80);

    /// <summary>The German main triangulation network (DHDN, Potsdam datum) on the Bessel 1841 ellipsoid.</summary>
    public static Datum Dhdn { get; } = new("DHDN", Ellipsoid.Bessel1841);

    /// <summary>The label.</summary>
    public string Name { get; }

    /// <summary>The ellipsoid.</summary>
    public Ellipsoid Ellipsoid { get; }

    /// <summary>The zero meridian.</summary>
    public PrimeMeridian PrimeMeridian { get; }

    /// <summary>The name.</summary>
    public override string ToString() => Name;
}

/// <summary>The order in which a projected system lists its two coordinates.</summary>
public enum AxisOrder
{
    /// <summary>First the easting, then the northing.</summary>
    EastingNorthing = 1,

    /// <summary>First the northing, then the easting.</summary>
    NorthingEasting,
}

/// <summary>The scales of a grid at a point.</summary>
/// <param name="Meridian">Along the meridian.</param>
/// <param name="Parallel">Along the parallel.</param>
public sealed record GridScale(Rational Meridian, Rational Parallel);

/// <summary>A coordinate reference system: a datum and the kind of coordinates on it.</summary>
public abstract partial record CoordinateReferenceSystem
{
    private protected CoordinateReferenceSystem(Datum datum, int? epsg)
    {
        ArgumentNullException.ThrowIfNull(datum);
        Datum = datum;
        Epsg = epsg;
    }

    /// <summary>The datum.</summary>
    public Datum Datum { get; }

    /// <summary>The number of the system in the EPSG register, where it has one; a label, not part of the computation.</summary>
    public int? Epsg { get; }

    /// <summary>The ready-made system with an EPSG number: the geographic, geocentric and projected systems of this module.</summary>
    /// <param name="code">The number.</param>
    /// <exception cref="ArgumentOutOfRangeException">No ready-made system has this number.</exception>
    public static CoordinateReferenceSystem FromEpsg(int code) => code switch
    {
        4326 => GeographicSystem.Wgs84,
        4978 => GeocentricSystem.Wgs84,
        4258 => GeographicSystem.Etrs89,
        4314 => GeographicSystem.Dhdn,
        3857 => ProjectedSystem.WebMercator,
        32661 => ProjectedSystem.Ups(Datum.Wgs84, Hemisphere.North),
        32761 => ProjectedSystem.Ups(Datum.Wgs84, Hemisphere.South),
        >= 32601 and <= 32660 => ProjectedSystem.Utm(Datum.Wgs84, new(code - 32600, Hemisphere.North)),
        >= 32701 and <= 32760 => ProjectedSystem.Utm(Datum.Wgs84, new(code - 32700, Hemisphere.South)),
        >= 25828 and <= 25838 => ProjectedSystem.Utm(Datum.Etrs89, new(code - 25800, Hemisphere.North)),
        >= 31466 and <= 31469 => ProjectedSystem.GaussKrueger(code - 31464),
        _ => throw new ArgumentOutOfRangeException(nameof(code), $"There is no ready-made system with the EPSG number {code}."),
    };
}

/// <summary>Latitude, longitude and ellipsoidal height on a datum.</summary>
public sealed record GeographicSystem : CoordinateReferenceSystem
{
    /// <summary>The system of a datum.</summary>
    /// <param name="datum">The datum.</param>
    /// <param name="epsg">The EPSG number, if any.</param>
    public GeographicSystem(Datum datum, int? epsg = null)
        : base(datum, epsg)
    {
    }

    /// <summary>Geographic coordinates on WGS 84.</summary>
    public static GeographicSystem Wgs84 { get; } = new(Datum.Wgs84, 4326);

    /// <summary>Geographic coordinates in ETRS89.</summary>
    public static GeographicSystem Etrs89 { get; } = new(Datum.Etrs89, 4258);

    /// <summary>Geographic coordinates in DHDN.</summary>
    public static GeographicSystem Dhdn { get; } = new(Datum.Dhdn, 4314);

    /// <summary>A position; plain numbers are radians and metres.</summary>
    /// <param name="latitude">The latitude.</param>
    /// <param name="longitude">The longitude from the prime meridian of the datum.</param>
    /// <param name="height">The height above the ellipsoid; zero if not given.</param>
    public GeographicPosition At(Si<Angle> latitude, Si<Angle> longitude, Si<Length> height = default) =>
        new(this, new GeodeticPoint(latitude, longitude, height));

    /// <summary>A geodetic point read as a position of this system.</summary>
    /// <param name="point">The point.</param>
    public GeographicPosition At(GeodeticPoint point) => new(this, point);

    /// <summary>The name.</summary>
    public override string ToString() => $"{Datum.Name} geographic";
}

/// <summary>Earth-centred Cartesian coordinates of a datum.</summary>
public sealed record GeocentricSystem : CoordinateReferenceSystem
{
    /// <summary>The system of a datum.</summary>
    /// <param name="datum">The datum.</param>
    /// <param name="epsg">The EPSG number, if any.</param>
    public GeocentricSystem(Datum datum, int? epsg = null)
        : base(datum, epsg)
    {
    }

    /// <summary>Earth-centred coordinates on WGS 84.</summary>
    public static GeocentricSystem Wgs84 { get; } = new(Datum.Wgs84, 4978);

    /// <summary>Earth-centred coordinates in ETRS89.</summary>
    public static GeocentricSystem Etrs89 { get; } = new(Datum.Etrs89);

    /// <summary>A position; plain numbers are metres.</summary>
    /// <param name="x">Towards latitude 0 and the Greenwich meridian.</param>
    /// <param name="y">Towards 90° east.</param>
    /// <param name="z">Towards the north pole.</param>
    public GeocentricPosition At(Si<Length> x, Si<Length> y, Si<Length> z) =>
        new(this, new CartesianPoint(new(x.Value.Simplify()), new(y.Value.Simplify()), new(z.Value.Simplify())));

    /// <summary>The name.</summary>
    public override string ToString() => $"{Datum.Name} geocentric";
}

/// <summary>
/// A map grid: a datum, a <see cref="MapProjection"/> of its ellipsoid and, on top of the projection,
/// $x = x_0 + m\,x_{\text{proj}}$, $y = y_0 + m\,y_{\text{proj}}$. The central meridian of the projection counts from the prime
/// meridian of the datum.
/// </summary>
public sealed partial record ProjectedSystem : CoordinateReferenceSystem
{
    /// <summary>A grid of the caller.</summary>
    /// <param name="datum">The datum.</param>
    /// <param name="projection">A projection of the ellipsoid of the datum.</param>
    /// <param name="scale">The factor $m$; one if not given.</param>
    /// <param name="falseEasting">$x_0$, added to the projection; zero if not given.</param>
    /// <param name="falseNorthing">$y_0$; zero if not given.</param>
    /// <param name="axisOrder">The order of the two coordinates.</param>
    /// <param name="epsg">The EPSG number, if any.</param>
    /// <exception cref="ArgumentException">The projection is for another ellipsoid.</exception>
    public ProjectedSystem(Datum datum, MapProjection projection, Rational? scale = null, Si<Length> falseEasting = default,
        Si<Length> falseNorthing = default, AxisOrder axisOrder = AxisOrder.EastingNorthing, int? epsg = null)
        : this(datum, projection, scale, falseEasting, falseNorthing, axisOrder, epsg, false)
    {
    }

    private ProjectedSystem(Datum datum, MapProjection projection, Rational? scale, Si<Length> falseEasting,
        Si<Length> falseNorthing, AxisOrder axisOrder, int? epsg, bool sphericalFormulas)
        : base(datum, epsg)
    {
        ArgumentNullException.ThrowIfNull(projection);
        if (!sphericalFormulas && projection.Ellipsoid != datum.Ellipsoid)
        {
            throw new ArgumentException($"The projection is for another ellipsoid than the datum {datum.Name}.", nameof(projection));
        }

        if (!Enum.IsDefined(axisOrder))
        {
            throw new ArgumentOutOfRangeException(nameof(axisOrder), "Choose an axis order.");
        }

        Projection = projection;
        Scale = scale ?? Rational.One;
        if (Scale.Sign <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(scale), "The scale of a grid is positive.");
        }

        FalseEasting = new((falseEasting.ValueOrNull ?? EarthMath.Constant(Rational.Zero)).Simplify());
        FalseNorthing = new((falseNorthing.ValueOrNull ?? EarthMath.Constant(Rational.Zero)).Simplify());
        AxisOrder = axisOrder;
        UsesSphericalFormulas = sphericalFormulas;
    }

    /// <summary>The projection.</summary>
    public MapProjection Projection { get; }

    /// <summary>The factor on the coordinates of the projection.</summary>
    public Rational Scale { get; }

    /// <summary>The value added to the easting.</summary>
    public SiResult<Length> FalseEasting { get; }

    /// <summary>The value added to the northing.</summary>
    public SiResult<Length> FalseNorthing { get; }

    /// <summary>The order of the coordinates.</summary>
    public AxisOrder AxisOrder { get; }

    /// <summary>True where spherical formulas are applied to latitudes and longitudes of the ellipsoid (Web Mercator).</summary>
    public bool UsesSphericalFormulas { get; }

    private static readonly ProjectedSystem Web = new(Datum.Wgs84,
        new MercatorProjection(Ellipsoid.Sphere(new Rational(6_378_137))), null, default, default, AxisOrder.EastingNorthing, 3857, true);

    /// <summary>
    /// Web Mercator (EPSG:3857): the spherical Mercator formulas with $R = 6378137$ m applied to latitudes and longitudes of
    /// WGS 84. It is not conformal and its scale is not $1/\cos\varphi$ on the ellipsoid; see <see cref="ScaleAt"/>.
    /// </summary>
    public static ProjectedSystem WebMercator => Web;

    /// <summary>UTM on a datum: central scale 0.9996, false easting 500 km, false northing 10 000 km in the south.</summary>
    /// <param name="datum">The datum.</param>
    /// <param name="zone">The zone.</param>
    public static ProjectedSystem Utm(Datum datum, UtmZone zone)
    {
        ArgumentNullException.ThrowIfNull(datum);
        ArgumentNullException.ThrowIfNull(zone);
        var north = zone.Hemisphere == Hemisphere.North;
        int? epsg = datum == Datum.Wgs84 ? (north ? 32600 : 32700) + zone.Number
            : datum == Datum.Etrs89 && north && zone.Number is >= 28 and <= 38 ? 25800 + zone.Number : null;
        return new(datum, zone.Projection(datum.Ellipsoid), epsg: epsg);
    }

    /// <summary>
    /// A Gauss-Krueger zone of three degrees: transverse Mercator about the meridian $3n$° with scale one and false easting
    /// $n \cdot 10^6 + 500000$ m, on DHDN (Bessel) unless another datum is given. EPSG lists the northing first.
    /// </summary>
    /// <param name="zone">The zone number $n$, 0 to 119.</param>
    /// <param name="datum">The datum.</param>
    public static ProjectedSystem GaussKrueger(int zone, Datum? datum = null)
    {
        if (zone is < 0 or > 119)
        {
            throw new ArgumentOutOfRangeException(nameof(zone), $"There is no Gauss-Krueger zone {zone}: 0 to 119.");
        }

        var on = datum ?? Datum.Dhdn;
        var projection = new TransverseMercatorProjection(on.Ellipsoid, new Rational(3 * zone).Degrees(), Rational.One,
            new Rational((zone * 1_000_000) + 500_000));
        int? epsg = on == Datum.Dhdn && zone is >= 2 and <= 5 ? 31464 + zone : null;
        return new(on, projection, axisOrder: AxisOrder.NorthingEasting, epsg: epsg);
    }

    /// <summary>
    /// Universal Polar Stereographic: the polar stereographic projection of the ellipsoid with scale 0.994 at the pole and
    /// false easting and northing of 2000 km. It is used north of 84° and south of 80°.
    /// </summary>
    /// <param name="datum">The datum.</param>
    /// <param name="hemisphere">The pole.</param>
    public static ProjectedSystem Ups(Datum datum, Hemisphere hemisphere)
    {
        ArgumentNullException.ThrowIfNull(datum);
        if (!Enum.IsDefined(hemisphere))
        {
            throw new ArgumentOutOfRangeException(nameof(hemisphere), "Choose a hemisphere.");
        }

        var north = hemisphere == Hemisphere.North;
        var pole = new GeodeticPoint(new Rational(north ? 90 : -90).Degrees(), 0.Degrees());
        var projection = new AzimuthalProjection(datum.Ellipsoid, AzimuthalKind.Stereographic, pole);
        int? epsg = datum == Datum.Wgs84 ? north ? 32661 : 32761 : null;
        return new(datum, projection, new Rational(994, 1000), 2_000_000, 2_000_000, AxisOrder.NorthingEasting, epsg);
    }

    /// <summary>
    /// The scales of the grid at a point: lengths on the map over lengths on the ellipsoid of the datum, along the meridian
    /// and along the parallel, to <paramref name="digits"/> decimals.
    /// </summary>
    /// <param name="point">The point.</param>
    /// <param name="digits">The decimals, 1 to 100.</param>
    public GridScale ScaleAt(GeodeticPoint point, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(point);
        int work = EarthMath.Work(digits) + 10;
        var phi = EarthMath.Number(point.Latitude.Value, work, "latitude");
        var (north, east, _, _) = Projection.Metric(phi, Projection.Difference(point, work), work);
        var (meridian, parallel) = (EarthMath.Sqrt(north, work) * Scale, EarthMath.Sqrt(east, work) * Scale);
        if (UsesSphericalFormulas)
        {
            // the metric is that of the sphere of radius a: rescale to the radii of curvature M and N of the ellipsoid
            var s = EarthMath.SinCos(phi, work).Sin;
            var w2 = 1 - (Datum.Ellipsoid.EccentricitySquared * s * s);
            var w = EarthMath.Sqrt(w2, work);
            meridian = meridian * w2 * w / (1 - Datum.Ellipsoid.EccentricitySquared);
            parallel *= w;
        }

        return new(RationalMath.Round(meridian, digits), RationalMath.Round(parallel, digits));
    }

    /// <summary>A position by easting and northing; plain numbers are metres.</summary>
    /// <param name="easting">The coordinate to the east.</param>
    /// <param name="northing">The coordinate to the north.</param>
    /// <param name="height">The height above the ellipsoid; zero if not given.</param>
    public ProjectedPosition At(Si<Length> easting, Si<Length> northing, Si<Length> height = default) =>
        new(this, easting.Value.Simplify(), northing.Value.Simplify(), (height.ValueOrNull ?? EarthMath.Constant(Rational.Zero)).Simplify());

    /// <summary>A position by the two coordinates in the axis order of the system.</summary>
    /// <param name="first">The first coordinate.</param>
    /// <param name="second">The second coordinate.</param>
    public ProjectedPosition FromAxes(Si<Length> first, Si<Length> second) =>
        AxisOrder == AxisOrder.EastingNorthing ? At(first, second) : At(second, first);

    /// <summary>The name.</summary>
    public override string ToString() => $"{Datum.Name} {Projection.GetType().Name}{(Epsg is { } code ? $" (EPSG:{code})" : "")}";
}
