namespace AxiomSharp.Earth;

/// <summary>A point of a map: $x$ to the east, $y$ to the north.</summary>
/// <param name="X">The coordinate to the east.</param>
/// <param name="Y">The coordinate to the north.</param>
/// <param name="IsExact">Whether the coordinates are exact formulas; otherwise they are rounded to the requested decimals.</param>
public sealed record ProjectedPoint(SiResult<Length> X, SiResult<Length> Y, bool IsExact);

/// <summary>
/// The distortion of a map at a point, from the derivative of the projection: a small circle on the earth becomes Tissot's
/// ellipse with the semi-axes $a \ge b$ (relative to the circle).
/// </summary>
/// <param name="MeridianScale">The scale $h$ along the meridian.</param>
/// <param name="ParallelScale">The scale $k$ along the parallel.</param>
/// <param name="ArealScale">The factor $ab$ by which areas grow; negative never occurs.</param>
/// <param name="AngularDeformation">The largest change of an angle, $\omega = 2\arcsin\frac{a-b}{a+b}$.</param>
/// <param name="MajorScale">The semi-axis $a$.</param>
/// <param name="MinorScale">The semi-axis $b$.</param>
/// <param name="MajorAxisAzimuth">The direction on the earth, clockwise from north, that is stretched most; null where the ellipse is a circle.</param>
/// <param name="Digits">The decimals the values are rounded to.</param>
public sealed record MapDistortion(
    Rational MeridianScale,
    Rational ParallelScale,
    Rational ArealScale,
    SiResult<Angle> AngularDeformation,
    Rational MajorScale,
    Rational MinorScale,
    SiResult<Angle>? MajorAxisAzimuth,
    int Digits)
{
    /// <summary>The distortion with its values as decimals: they are roundings to <see cref="Digits"/> decimals.</summary>
    public override string ToString()
    {
        string Text(Rational value) => "≈ " + RationalMath.DecimalText(value, Digits);
        var azimuth = MajorAxisAzimuth is null ? "none" : MajorAxisAzimuth.ToString();
        return $"h = {Text(MeridianScale)}, k = {Text(ParallelScale)}, areal = {Text(ArealScale)}, a = {Text(MajorScale)}, "
            + $"b = {Text(MinorScale)}, deformation = {AngularDeformation}, azimuth = {azimuth}";
    }
}

/// <summary>
/// A map projection of a sphere or an ellipsoid with a central meridian $\lambda_0$. $\Delta\lambda = \lambda - \lambda_0$ is
/// taken in $(-\pi, \pi]$. Points a projection cannot show are refused.
/// </summary>
public abstract record MapProjection
{
    private protected MapProjection(Ellipsoid ellipsoid, Si<Angle> centralMeridian)
    {
        ArgumentNullException.ThrowIfNull(ellipsoid);
        if (ellipsoid.Flattening.Sign < 0)
        {
            throw new NotSupportedException("Map projections need a sphere or an oblate ellipsoid.");
        }

        Ellipsoid = ellipsoid;
        CentralMeridian = new(EarthMath.Normalize(centralMeridian.ValueOrNull ?? EarthMath.Constant(Rational.Zero)));
    }

    /// <summary>The figure of the earth.</summary>
    public Ellipsoid Ellipsoid { get; }

    /// <summary>The longitude of the central meridian.</summary>
    public SiResult<Angle> CentralMeridian { get; }

    /// <summary>Whether angles are kept everywhere: Tissot's ellipses are circles.</summary>
    public virtual bool IsConformal => false;

    /// <summary>Whether areas are kept everywhere.</summary>
    public virtual bool IsEqualArea => false;

    /// <summary>The place of a point on the map.</summary>
    /// <param name="point">The point; its height is ignored.</param>
    /// <param name="digits">The decimals of metres where the result is not exact, 1 to 100.</param>
    /// <exception cref="ArgumentOutOfRangeException">The projection cannot show the point.</exception>
    public ProjectedPoint Forward(GeodeticPoint point, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(point);
        int work = EarthMath.Work(digits);
        var place = Project(point, digits, work);
        Steps.Add("place of the point on the map", place.X.Value, "map projection");
        return place;
    }

    /// <summary>The point of the earth shown at a place of the map, rounded to the requested decimals of radians.</summary>
    /// <param name="x">The coordinate to the east.</param>
    /// <param name="y">The coordinate to the north.</param>
    /// <param name="digits">The decimals, 1 to 100.</param>
    /// <exception cref="ArgumentOutOfRangeException">No point of the earth is shown there.</exception>
    public GeodeticPoint Inverse(Si<Length> x, Si<Length> y, int digits = RationalMath.DefaultDigits)
    {
        int work = EarthMath.Work(digits) + 10;
        var (phi, lambda) = Unproject(EarthMath.Number(x.Value, work, "coordinate x"), EarthMath.Number(y.Value, work, "coordinate y"), work);
        var longitude = EarthMath.Wrap(lambda + Meridian(work), work);
        return new(EarthMath.Latitude(phi, digits, work), EarthMath.Longitude(longitude, digits, work, EarthMath.Rounded(longitude, digits)));
    }

    /// <summary>The point shown at a place of the map.</summary>
    /// <param name="place">The place.</param>
    /// <param name="digits">The decimals, 1 to 100.</param>
    public GeodeticPoint Inverse(ProjectedPoint place, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(place);
        return Inverse(place.X, place.Y, digits);
    }

    /// <summary>The distortion of the map at a point.</summary>
    /// <param name="point">The point.</param>
    /// <param name="digits">The decimals, 1 to 100.</param>
    /// <exception cref="ArgumentOutOfRangeException">The projection cannot show the point, or it is a pole where the distortion is not defined.</exception>
    public MapDistortion Distortion(GeodeticPoint point, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(point);
        int work = EarthMath.Work(digits) + 10;
        var phi = EarthMath.Number(point.Latitude.Value, work, "latitude");
        var lambda = Difference(point, work);
        var (nn, ee, ne, area) = Metric(phi, lambda, work);
        var trace = nn + ee;
        var spread = IsConformal ? Rational.Zero : EarthMath.Hypot(nn - ee, 2 * ne, work);
        if (EarthMath.Negligible(spread, work))
        {
            spread = Rational.Zero;
        }

        var major = EarthMath.Sqrt((trace + spread) / 2, work);
        var minor = spread.IsZero ? major : EarthMath.R(area / major, work);
        var sine = spread.IsZero ? Rational.Zero : EarthMath.R(spread / ((major + minor) * (major + minor)), work);
        var omega = 2 * EarthMath.Atan2(sine, EarthMath.Sqrt(1 - sine * sine, work), work);
        SiResult<Angle>? azimuth = spread.IsZero ? null : new(EarthMath.Rounded(EarthMath.Atan2(2 * ne, nn - ee, work) / 2, digits));
        Rational Round(Rational value) => RationalMath.Round(value, digits);
        return new(Round(EarthMath.Sqrt(nn, work)), Round(EarthMath.Sqrt(ee, work)), Round(area),
            new(EarthMath.Rounded(omega, digits)), Round(major), Round(minor), azimuth, digits);
    }

    internal abstract ProjectedPoint Project(GeodeticPoint point, int digits, int work);

    // latitude and longitude difference of a place
    internal abstract (Rational Phi, Rational Lambda) Unproject(Rational x, Rational y, int work);

    // squared scales to the north and to the east, their scalar product and the areal scale
    internal virtual (Rational NorthNorth, Rational EastEast, Rational NorthEast, Rational Area) Metric(Rational phi, Rational lambda, int work)
    {
        var (s, c) = EarthMath.SinCos(phi, work);
        if (EarthMath.Negligible(c, work))
        {
            throw new ArgumentOutOfRangeException(nameof(phi), $"The distortion of {GetType().Name} is not defined at a pole.");
        }

        var (xPhi, yPhi, xLambda, yLambda) = Derivative(phi, lambda, work);
        var a = Radius(work);
        var w2 = 1 - Ellipsoid.EccentricitySquared * s * s;
        var w = EarthMath.Sqrt(w2, work);
        var m = EarthMath.R(a * (1 - Ellipsoid.EccentricitySquared) / (w2 * w), work);
        var p = EarthMath.R(a * c / w, work);
        var (nx, ny, ex, ey) = (EarthMath.R(xPhi / m, work), EarthMath.R(yPhi / m, work), EarthMath.R(xLambda / p, work), EarthMath.R(yLambda / p, work));
        return (EarthMath.R((nx * nx) + (ny * ny), work), EarthMath.R((ex * ex) + (ey * ey), work),
            EarthMath.R((nx * ex) + (ny * ey), work), EarthMath.R(Rational.Abs((ex * ny) - (ey * nx)), work));
    }

    // the derivatives of x and y by latitude and longitude
    internal virtual (Rational XPhi, Rational YPhi, Rational XLambda, Rational YLambda) Derivative(Rational phi, Rational lambda, int work) =>
        throw new InvalidOperationException();

    internal Rational Radius(int work) => EarthMath.Number(Ellipsoid.A, work, "semi-major axis");

    internal Rational Meridian(int work) => EarthMath.Number(CentralMeridian.Value, work, "central meridian");

    internal Rational Difference(GeodeticPoint point, int work) =>
        EarthMath.Wrap(EarthMath.Number(point.Longitude.Value, work, "longitude") - Meridian(work), work);

    internal Expression DifferenceExpression(GeodeticPoint point)
    {
        var difference = point.Longitude.Value - CentralMeridian.Value;
        return EarthMath.Normalize(difference);
    }

    internal static ProjectedPoint Exact(Expression x, Expression y) => new(new(x.Simplify()), new(y.Simplify()), true);

    internal static ProjectedPoint Rounded(Rational x, Rational y, int digits) =>
        new(new(EarthMath.Rounded(x, digits)), new(EarthMath.Rounded(y, digits)), false);

    internal static bool IsPole(Rational latitude, int work) =>
        EarthMath.Negligible(Rational.Abs(latitude) - (RationalMath.Pi(work) / 2), work);

    internal static ArgumentOutOfRangeException Outside(string message) => new("point", message);

    // d(psi)/d(phi) of the isometric latitude
    internal Rational IsometricRate(Rational phi, int work)
    {
        var (s, c) = EarthMath.SinCos(phi, work);
        var e2 = Ellipsoid.EccentricitySquared;
        return EarthMath.R((1 - e2) / ((1 - (e2 * s * s)) * c), work);
    }

    // the latitude of an isometric latitude, by the fixed point phi = atan(sinh(psi + e atanh(e sin phi)))
    internal Rational FromIsometric(Rational psi, int work)
    {
        var e = EarthMath.Sqrt(Ellipsoid.EccentricitySquared, work);
        var phi = Rational.Zero;
        for (int i = 0; i < 20 * work; i++)
        {
            var shifted = Ellipsoid.IsSphere ? psi : psi + (e * EarthMath.Atanh(EarthMath.R(e * EarthMath.SinCos(phi, work).Sin, work), work));
            var exp = RationalMath.Exp(EarthMath.R(shifted, work), work);
            var next = EarthMath.R(RationalMath.Atan(EarthMath.R((exp - (1 / exp)) / 2, work), work), work);
            if (EarthMath.Negligible(next - phi, work))
            {
                return next;
            }

            phi = next;
        }

        throw new InvalidOperationException("The latitude did not converge.");
    }
}
