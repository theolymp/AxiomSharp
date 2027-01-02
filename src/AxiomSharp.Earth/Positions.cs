namespace AxiomSharp.Earth;

/// <summary>What a conversion between coordinate systems came to.</summary>
public enum ConversionStatus
{
    /// <summary>The position was converted.</summary>
    Converted = 1,

    /// <summary>The position was converted, but a datum shift was used outside its area of use: its accuracy is not known.</summary>
    OutsideAreaOfUse,

    /// <summary>The given shifts do not lead from the one datum to the other.</summary>
    NoPath,

    /// <summary>The point is outside the grid of a shift.</summary>
    OutsideGrid,

    /// <summary>The target map cannot show the point, or the source place is outside its map.</summary>
    OutsideMap,

    /// <summary>The iteration of a grid shift did not converge.</summary>
    NotConverged,
}

/// <summary>The result of a conversion: a status and, if there is one, the position.</summary>
/// <typeparam name="TPosition">The kind of position asked for.</typeparam>
public sealed record Conversion<TPosition>
    where TPosition : Position
{
    private readonly TPosition? _position;

    internal Conversion(ConversionStatus status, TPosition? position, string message)
    {
        Status = status;
        _position = position;
        Message = message;
    }

    /// <summary>What happened.</summary>
    public ConversionStatus Status { get; }

    /// <summary>The reason in words.</summary>
    public string Message { get; }

    /// <summary>The position in the target system.</summary>
    /// <exception cref="InvalidOperationException">There is none: see <see cref="Status"/>.</exception>
    public TPosition Position => _position ?? throw new InvalidOperationException($"{Status}: {Message}");

    /// <summary>The position, if there is one.</summary>
    /// <param name="position">The position, or null.</param>
    public bool TryGet([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out TPosition? position) => (position = _position) is not null;
}

// latitude, longitude from Greenwich and height on the ellipsoid of a datum
internal record struct Geo(Rational Phi, Rational Lambda, Rational Height);

/// <summary>
/// A position that knows its coordinate system. It is converted with <c>To</c>; positions of different systems cannot be
/// combined. Converted coordinates are roundings: they have at most the asked decimals and, after a datum shift of accuracy
/// $\sigma$, no digit below the largest power of ten that does not exceed $\sigma$. The next conversion starts from the
/// unrounded values.
/// </summary>
public abstract partial record Position
{
    private protected Position(CoordinateReferenceSystem system) => System = system;

    /// <summary>The coordinate system.</summary>
    public CoordinateReferenceSystem System { get; }

    /// <summary>
    /// The sum of the stated accuracies of the datum shifts that led to this position; null if none was used (the position
    /// is as good as what was given) or if one was used outside its area of use.
    /// </summary>
    public SiResult<Length>? Accuracy => Shifted.IsZero || IsOutsideAreaOfUse ? null : new(EarthMath.Constant(Shifted));

    /// <summary>The datum shifts used, in order.</summary>
    public IReadOnlyList<DatumShift> Shifts { get; internal init; } = [];

    /// <summary>True when a shift was used outside its area of use.</summary>
    public bool IsOutsideAreaOfUse { get; internal init; }

    internal Rational Shifted { get; init; }

    // the decimals of metres the values carry; int.MaxValue for values as given
    internal int Precision { get; init; } = int.MaxValue;

    internal abstract Geo ToGeo(int work);

    /// <summary>The position in geographic coordinates.</summary>
    /// <param name="system">The target system.</param>
    /// <param name="shifts">The datum shifts that may be used.</param>
    public Conversion<GeographicPosition> To(GeographicSystem system, params ReadOnlySpan<DatumShift> shifts) =>
        To(system, RationalMath.DefaultDigits, shifts);

    /// <summary>The position in geographic coordinates, to <paramref name="digits"/> decimals of metres.</summary>
    /// <param name="system">The target system.</param>
    /// <param name="digits">The decimals, 1 to 100; angles get seven more.</param>
    /// <param name="shifts">The datum shifts that may be used.</param>
    public Conversion<GeographicPosition> To(GeographicSystem system, int digits, params ReadOnlySpan<DatumShift> shifts) =>
        Convert(system, digits, shifts, (geo, work, places) => GeographicPosition.From(system, geo, work, places));

    /// <summary>The position in earth-centred coordinates.</summary>
    /// <param name="system">The target system.</param>
    /// <param name="shifts">The datum shifts that may be used.</param>
    public Conversion<GeocentricPosition> To(GeocentricSystem system, params ReadOnlySpan<DatumShift> shifts) =>
        To(system, RationalMath.DefaultDigits, shifts);

    /// <summary>The position in earth-centred coordinates, to <paramref name="digits"/> decimals of metres.</summary>
    /// <param name="system">The target system.</param>
    /// <param name="digits">The decimals, 1 to 100.</param>
    /// <param name="shifts">The datum shifts that may be used.</param>
    public Conversion<GeocentricPosition> To(GeocentricSystem system, int digits, params ReadOnlySpan<DatumShift> shifts) =>
        Convert(system, digits, shifts, (geo, work, places) => GeocentricPosition.From(system, geo, work, places));

    /// <summary>The position on a map grid.</summary>
    /// <param name="system">The target system.</param>
    /// <param name="shifts">The datum shifts that may be used.</param>
    public Conversion<ProjectedPosition> To(ProjectedSystem system, params ReadOnlySpan<DatumShift> shifts) =>
        To(system, RationalMath.DefaultDigits, shifts);

    /// <summary>The position on a map grid, to <paramref name="digits"/> decimals of metres.</summary>
    /// <param name="system">The target system.</param>
    /// <param name="digits">The decimals, 1 to 100.</param>
    /// <param name="shifts">The datum shifts that may be used.</param>
    public Conversion<ProjectedPosition> To(ProjectedSystem system, int digits, params ReadOnlySpan<DatumShift> shifts) =>
        Convert(system, digits, shifts, (geo, work, places) => ProjectedPosition.From(system, geo, work, places));

    private Conversion<TPosition> Convert<TPosition>(CoordinateReferenceSystem target, int digits, ReadOnlySpan<DatumShift> shifts,
        Func<Geo, int, Places, TPosition> build)
        where TPosition : Position
    {
        ArgumentNullException.ThrowIfNull(target);
        foreach (var shift in shifts)
        {
            ArgumentNullException.ThrowIfNull(shift, nameof(shifts));
        }

        EarthMath.Work(digits);
        var work = digits + 35;
        var path = DatumShift.Path(System.Datum, target.Datum, shifts);
        if (path is null)
        {
            return new(ConversionStatus.NoPath, null, $"No given datum shift leads from {System.Datum.Name} to {target.Datum.Name}.");
        }

        try
        {
            var geo = ToGeo(work);
            var total = Shifted;
            var outside = IsOutsideAreaOfUse;
            var used = new List<DatumShift>(Shifts);
            foreach (var (shift, inverse) in path)
            {
                outside |= shift.Area is { } area && !area.Contains(inverse ? shift.Target : shift.Source, geo, work);
                var status = shift.Apply(ref geo, inverse, work, out var accuracy);
                if (status != ConversionStatus.Converted)
                {
                    return new(status, null, $"The datum shift {shift} cannot be applied to this point.");
                }

                total += accuracy;
                used.Add(shift);
                Steps.Add($"datum shift {shift}{(inverse ? ", inverted" : "")}, accuracy {RationalMath.DecimalText(accuracy, 4)} m", null, "datum shift");
            }

            var places = new Places(Math.Min(digits, Precision), total);
            var result = build(geo, work, places) with
            {
                Shifts = used,
                Shifted = total,
                IsOutsideAreaOfUse = outside,
                Precision = Math.Min(digits, Precision),
            };
            Steps.Add($"position in {target}", null, "coordinate conversion");
            return outside
                ? new(ConversionStatus.OutsideAreaOfUse, result, "A datum shift was used outside its area of use: the accuracy is not known.")
                : new(ConversionStatus.Converted, result, "Converted.");
        }
        catch (ArgumentOutOfRangeException e) when (e.ParamName is "point" or "x" or "y")
        {
            return new(ConversionStatus.OutsideMap, null, e.Message);
        }
    }

    private protected Exception Mixed(Position other) =>
        new InvalidOperationException($"{System} and {other.System} are different systems: convert one position first.");
}

// how many decimals a shown value may have
internal readonly record struct Places(int Digits, Rational Shifted)
{
    public int Length => Math.Min(Digits, Finest(Shifted));

    public int Angle => Math.Min(Digits + 7, Finest(Shifted / 6_378_137));

    // the decimals of the largest power of ten that does not exceed the accuracy
    private static int Finest(Rational accuracy)
    {
        if (accuracy.IsZero)
        {
            return int.MaxValue;
        }

        int places = 0;
        var step = Rational.One;
        while (step > accuracy)
        {
            step /= 10;
            places++;
        }

        while (step * 10 <= accuracy)
        {
            step *= 10;
            places--;
        }

        return places;
    }

    public static Expression Show(Rational value, int places)
    {
        var step = places >= 0 ? EarthMath.Tiny(places) : new Rational(BigInteger.Pow(10, -places));
        var rounded = new Rational(EarthMath.Floor((value / step) + new Rational(1, 2))) * step;
        return ConstantExpression.Approximately(rounded, Math.Max(places, 0));
    }

    // a value carried on with all its decimals
    public static Expression Carry(Rational value, int work) => ConstantExpression.Approximately(RationalMath.Round(value, work), work);
}

/// <summary>A position in geographic coordinates.</summary>
public sealed partial record GeographicPosition : Position
{
    private readonly GeodeticPoint _full;

    internal GeographicPosition(GeographicSystem system, GeodeticPoint point, GeodeticPoint? full = null)
        : base(system)
    {
        ArgumentNullException.ThrowIfNull(point);
        System = system;
        Point = point;
        _full = full ?? point;
    }

    /// <summary>The system.</summary>
    public new GeographicSystem System { get; }

    /// <summary>The coordinates.</summary>
    public GeodeticPoint Point { get; }

    /// <summary>The latitude.</summary>
    public SiResult<Angle> Latitude => Point.Latitude;

    /// <summary>The longitude from the prime meridian of the datum.</summary>
    public SiResult<Angle> Longitude => Point.Longitude;

    /// <summary>The height above the ellipsoid.</summary>
    public SiResult<Length> Height => Point.Height;

    /// <summary>The geodesic distance to a position of the same system, to <paramref name="digits"/> decimals; heights are ignored.</summary>
    /// <param name="other">The other position.</param>
    /// <param name="digits">The decimals, 1 to 100.</param>
    /// <exception cref="InvalidOperationException">The systems differ, or the geodesic did not converge.</exception>
    public SiResult<Length> DistanceTo(GeographicPosition other, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (System != other.System)
        {
            throw Mixed(other);
        }

        var path = System.Datum.Ellipsoid.Geodesic(_full, other._full, digits);
        return path.Distance ?? throw new InvalidOperationException("The geodesic did not converge.");
    }

    internal override Geo ToGeo(int work) => new(
        EarthMath.Number(_full.Latitude.Value, work, "latitude"),
        EarthMath.Wrap(EarthMath.Number(_full.Longitude.Value, work, "longitude")
            + EarthMath.Number(System.Datum.PrimeMeridian.FromGreenwich.Value, work, "prime meridian"), work),
        EarthMath.Number(_full.Height.Value, work, "height"));

    internal static GeographicPosition From(GeographicSystem system, Geo geo, int work, Places places)
    {
        var lambda = EarthMath.Wrap(geo.Lambda - EarthMath.Number(system.Datum.PrimeMeridian.FromGreenwich.Value, work, "prime meridian"), work);
        var full = new GeodeticPoint(EarthMath.Latitude(geo.Phi, work - 5, work), Places.Carry(lambda, work), Places.Carry(geo.Height, work));
        var half = RationalMath.Pi(work) / 2;
        var latitude = Places.Show(geo.Phi, places.Angle);
        if (EarthMath.Negligible(Rational.Abs(geo.Phi) - half, work) || Rational.Abs(latitude.Evaluate(work)) > half)
        {
            latitude = geo.Phi.Sign < 0 ? -Expression.Pi / 2 : Expression.Pi / 2;
        }

        return new(system, new GeodeticPoint(latitude,
            EarthMath.Longitude(lambda, places.Angle, work, Places.Show(lambda, places.Angle)), Places.Show(geo.Height, places.Length)), full);
    }

    /// <summary>The system and the coordinates.</summary>
    public override string ToString() => $"{System}: latitude {Latitude}, longitude {Longitude}, height {Height}";
}

/// <summary>A position in earth-centred coordinates.</summary>
public sealed record GeocentricPosition : Position
{
    private readonly CartesianPoint _full;

    internal GeocentricPosition(GeocentricSystem system, CartesianPoint point, CartesianPoint? full = null)
        : base(system)
    {
        System = system;
        Point = point;
        _full = full ?? point;
    }

    /// <summary>The system.</summary>
    public new GeocentricSystem System { get; }

    /// <summary>The coordinates.</summary>
    public CartesianPoint Point { get; }

    /// <summary>The coordinate towards the Greenwich meridian.</summary>
    public SiResult<Length> X => Point.X;

    /// <summary>The coordinate towards 90° east.</summary>
    public SiResult<Length> Y => Point.Y;

    /// <summary>The coordinate along the axis.</summary>
    public SiResult<Length> Z => Point.Z;

    /// <summary>The length of the straight line to a position of the same system.</summary>
    /// <param name="other">The other position.</param>
    /// <exception cref="InvalidOperationException">The systems differ.</exception>
    public SiResult<Length> DistanceTo(GeocentricPosition other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (System != other.System)
        {
            throw Mixed(other);
        }

        var (dx, dy, dz) = (X.Value - other.X.Value, Y.Value - other.Y.Value, Z.Value - other.Z.Value);
        return new(Expression.Sqrt((dx * dx) + (dy * dy) + (dz * dz)).Simplify());
    }

    internal (Rational X, Rational Y, Rational Z) Numbers(int work) => (
        EarthMath.Number(_full.X.Value, work, "x coordinate"),
        EarthMath.Number(_full.Y.Value, work, "y coordinate"),
        EarthMath.Number(_full.Z.Value, work, "z coordinate"));

    internal override Geo ToGeo(int work)
    {
        var (x, y, z) = Numbers(work);
        var (_, phi, lambda, h) = System.Datum.Ellipsoid.Foot(x, y, z, work);
        return new(phi, lambda, h);
    }

    internal static GeocentricPosition From(GeocentricSystem system, Geo geo, int work, Places places)
    {
        var (x, y, z) = system.Datum.Ellipsoid.Cartesian(geo, work);
        CartesianPoint Make(Func<Rational, Expression> show) => new(new(show(x)), new(show(y)), new(show(z)));
        return new(system, Make(v => Places.Show(v, places.Length)), Make(v => Places.Carry(v, work)));
    }

    /// <summary>The system and the coordinates.</summary>
    public override string ToString() => $"{System}: x {X}, y {Y}, z {Z}";
}

/// <summary>A position on a map grid.</summary>
public sealed record ProjectedPosition : Position
{
    private readonly (Expression Easting, Expression Northing, Expression Height) _full;

    internal ProjectedPosition(ProjectedSystem system, Expression easting, Expression northing, Expression height,
        (Expression, Expression, Expression)? full = null)
        : base(system)
    {
        System = system;
        Easting = new(easting);
        Northing = new(northing);
        Height = new(height);
        _full = full ?? (easting, northing, height);
    }

    /// <summary>The system.</summary>
    public new ProjectedSystem System { get; }

    /// <summary>The coordinate to the east.</summary>
    public SiResult<Length> Easting { get; }

    /// <summary>The coordinate to the north.</summary>
    public SiResult<Length> Northing { get; }

    /// <summary>The height above the ellipsoid.</summary>
    public SiResult<Length> Height { get; }

    /// <summary>The first coordinate in the axis order of the system.</summary>
    public SiResult<Length> First => System.AxisOrder == AxisOrder.EastingNorthing ? Easting : Northing;

    /// <summary>The second coordinate in the axis order of the system.</summary>
    public SiResult<Length> Second => System.AxisOrder == AxisOrder.EastingNorthing ? Northing : Easting;

    /// <summary>The distance in the plane of the grid to a position of the same system; not the distance on the ground.</summary>
    /// <param name="other">The other position.</param>
    /// <exception cref="InvalidOperationException">The systems differ.</exception>
    public SiResult<Length> GridDistanceTo(ProjectedPosition other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (System != other.System)
        {
            throw Mixed(other);
        }

        var (de, dn) = (Easting.Value - other.Easting.Value, Northing.Value - other.Northing.Value);
        return new(Expression.Sqrt((de * de) + (dn * dn)).Simplify());
    }

    internal override Geo ToGeo(int work)
    {
        var x = (EarthMath.Number(_full.Easting, work, "easting") - EarthMath.Number(System.FalseEasting.Value, work, "false easting")) / System.Scale;
        var y = (EarthMath.Number(_full.Northing, work, "northing") - EarthMath.Number(System.FalseNorthing.Value, work, "false northing")) / System.Scale;
        var projection = System.Projection;
        var (phi, lambda) = projection.Unproject(EarthMath.R(x, work), EarthMath.R(y, work), work);
        var greenwich = lambda + projection.Meridian(work)
            + EarthMath.Number(System.Datum.PrimeMeridian.FromGreenwich.Value, work, "prime meridian");
        return new(phi, EarthMath.Wrap(greenwich, work), EarthMath.Number(_full.Height, work, "height"));
    }

    internal static ProjectedPosition From(ProjectedSystem system, Geo geo, int work, Places places)
    {
        var lambda = EarthMath.Wrap(geo.Lambda - EarthMath.Number(system.Datum.PrimeMeridian.FromGreenwich.Value, work, "prime meridian"), work);
        var point = new GeodeticPoint(EarthMath.Latitude(geo.Phi, work - 5, work), Places.Carry(lambda, work));
        var place = system.Projection.Project(point, work, work);
        var x = EarthMath.Number(system.FalseEasting.Value, work, "false easting")
            + (system.Scale * EarthMath.Number(place.X.Value, work, "x"));
        var y = EarthMath.Number(system.FalseNorthing.Value, work, "false northing")
            + (system.Scale * EarthMath.Number(place.Y.Value, work, "y"));
        return new(system, Places.Show(x, places.Length), Places.Show(y, places.Length), Places.Show(geo.Height, places.Length),
            (Places.Carry(x, work), Places.Carry(y, work), Places.Carry(geo.Height, work)));
    }

    /// <summary>The system and the named coordinates in its axis order.</summary>
    public override string ToString() => System.AxisOrder == AxisOrder.EastingNorthing
        ? $"{System}: easting {Easting}, northing {Northing}, height {Height}"
        : $"{System}: northing {Northing}, easting {Easting}, height {Height}";
}
