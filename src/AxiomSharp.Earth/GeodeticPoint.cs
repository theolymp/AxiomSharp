namespace AxiomSharp.Earth;

/// <summary>
/// A point given by its geodetic latitude $\varphi \in [-\pi/2, \pi/2]$ (the angle of the normal of the ellipsoid to the
/// equator, positive to the north), its longitude $\lambda \in (-\pi, \pi]$ (positive to the east) and its height $h$
/// along the normal. Latitude and longitude may contain letters; numbers are checked and the longitude is reduced by whole turns.
/// </summary>
public sealed record GeodeticPoint
{
    /// <summary>The point; a plain number is an angle in radians and a height in metres.</summary>
    /// <param name="latitude">The latitude, such as <c>48.Degrees()</c>.</param>
    /// <param name="longitude">The longitude, such as <c>11.Degrees()</c>.</param>
    /// <param name="height">The height above the ellipsoid; zero if not given.</param>
    /// <exception cref="ArgumentOutOfRangeException">The latitude is beyond a pole.</exception>
    public GeodeticPoint(Si<Angle> latitude, Si<Angle> longitude, Si<Length> height = default)
    {
        var phi = latitude.Value.Simplify();
        if (EarthMath.IsNumber(phi))
        {
            var excess = Rational.Abs(phi.Evaluate(60)) - RationalMath.Pi(60) / 2;
            if (excess > EarthMath.Tiny(30))
            {
                throw new ArgumentOutOfRangeException(nameof(latitude), $"The latitude {phi} rad is beyond a pole: it lies in [-π/2, π/2] (plain numbers are radians).");
            }
        }

        Latitude = new(phi);
        Longitude = new(EarthMath.Normalize(longitude.Value));
        Height = new((height.ValueOrNull ?? EarthMath.Constant(Rational.Zero)).Simplify());
    }

    /// <summary>The geodetic latitude, positive to the north.</summary>
    public SiResult<Angle> Latitude { get; }

    /// <summary>The longitude in $(-\pi, \pi]$, positive to the east.</summary>
    public SiResult<Angle> Longitude { get; }

    /// <summary>The height above the ellipsoid.</summary>
    public SiResult<Length> Height { get; }
}

/// <summary>A point in the earth-centred frame: $x$ towards latitude 0 and longitude 0, $y$ towards longitude 90° east, $z$ towards the north pole.</summary>
/// <param name="X">The coordinate towards the zero meridian.</param>
/// <param name="Y">The coordinate towards 90° east.</param>
/// <param name="Z">The coordinate along the axis.</param>
public sealed record CartesianPoint(SiResult<Length> X, SiResult<Length> Y, SiResult<Length> Z);

/// <summary>Whether the way back from earth-centred coordinates to latitude and longitude is unique.</summary>
public enum CartesianStatus
{
    /// <summary>Not determined.</summary>
    Undecided = 0,

    /// <summary>Exactly one nearest point of the ellipsoid.</summary>
    Unique,

    /// <summary>A point on the axis: the longitude is arbitrary and given as zero.</summary>
    PolarAxis,

    /// <summary>A point of the equatorial plane inside the evolute, or the centre: several nearest points, the northern one is given.</summary>
    SeveralNearest,
}

/// <summary>The geodetic coordinates of an earth-centred point, correct to <paramref name="Digits"/> decimals in radians and metres.</summary>
/// <param name="Status">Whether the coordinates are unique.</param>
/// <param name="Point">The geodetic point, rounded to the decimals.</param>
/// <param name="Digits">The number of correct decimals.</param>
public sealed record GeodeticInversion(CartesianStatus Status, GeodeticPoint Point, int Digits);
