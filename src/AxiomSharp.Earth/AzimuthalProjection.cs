namespace AxiomSharp.Earth;

/// <summary>The property of an azimuthal projection.</summary>
public enum AzimuthalKind
{
    /// <summary>Areas are kept: $\rho = 2R\sin(c/2)$.</summary>
    EqualArea = 1,

    /// <summary>Distances from the centre are true: $\rho = Rc$.</summary>
    Equidistant,

    /// <summary>Angles are kept: $\rho = 2R\tan(c/2)$.</summary>
    Stereographic,
}

/// <summary>
/// An azimuthal projection of a sphere about a centre: every point keeps its direction from the centre, and its distance
/// $c$ (as an angle) becomes $\rho(c)$. The antipode of the centre is not on the map.
/// </summary>
public sealed record AzimuthalProjection : MapProjection
{
    /// <summary>The projection.</summary>
    /// <param name="sphere">The sphere.</param>
    /// <param name="kind">What is kept.</param>
    /// <param name="centre">The centre of the map.</param>
    /// <exception cref="NotSupportedException">The figure is not a sphere.</exception>
    public AzimuthalProjection(Ellipsoid sphere, AzimuthalKind kind, GeodeticPoint centre)
        : base(sphere, LongitudeOf(centre))
    {
        if (!sphere.IsSphere)
        {
            throw new NotSupportedException("The azimuthal projections are implemented for spheres only.");
        }

        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), "Choose a kind of azimuthal projection.");
        }

        Kind = kind;
        Centre = centre;
    }

    private static Si<Angle> LongitudeOf(GeodeticPoint centre)
    {
        ArgumentNullException.ThrowIfNull(centre);
        return centre.Longitude;
    }

    /// <summary>What the projection keeps.</summary>
    public AzimuthalKind Kind { get; }

    /// <summary>The centre.</summary>
    public GeodeticPoint Centre { get; }

    /// <inheritdoc/>
    public override bool IsConformal => Kind == AzimuthalKind.Stereographic;

    /// <inheritdoc/>
    public override bool IsEqualArea => Kind == AzimuthalKind.EqualArea;

    // the point in the frame of the centre: east, north and towards the centre
    private (Rational East, Rational North, Rational Towards) Local(Rational phi, Rational lambda, int work)
    {
        var (s0, c0) = EarthMath.SinCos(EarthMath.Number(Centre.Latitude.Value, work, "latitude of the centre"), work);
        var (s, c) = EarthMath.SinCos(phi, work);
        var (sl, cl) = EarthMath.SinCos(lambda, work);
        return (EarthMath.R(c * sl, work), EarthMath.R((c0 * s) - (s0 * c * cl), work), EarthMath.R((s0 * s) + (c0 * c * cl), work));
    }

    private static bool Antipodal(Rational towards, int work) => EarthMath.Negligible(towards + 1, work);

    internal override ProjectedPoint Project(GeodeticPoint point, int digits, int work)
    {
        var phi = point.Latitude.Value;
        var lambda = DifferenceExpression(point);
        var phi0 = Centre.Latitude.Value;
        var east = Fn.Cos(phi) * Fn.Sin(lambda);
        var north = (Fn.Cos(phi0) * Fn.Sin(phi)) - (Fn.Sin(phi0) * Fn.Cos(phi) * Fn.Cos(lambda));
        var towards = (Fn.Sin(phi0) * Fn.Sin(phi)) + (Fn.Cos(phi0) * Fn.Cos(phi) * Fn.Cos(lambda));
        if (EarthMath.IsNumber(towards))
        {
            var u = towards.Evaluate(work);
            if (Antipodal(u, work))
            {
                throw Outside("An azimuthal projection cannot show the antipode of its centre.");
            }

            if (EarthMath.Negligible(u - 1, work))
            {
                return Exact(EarthMath.Constant(Rational.Zero), EarthMath.Constant(Rational.Zero));
            }
        }

        var one = EarthMath.Constant(Rational.One);
        var scale = Kind switch
        {
            AzimuthalKind.EqualArea => Fn.Sqrt((one + one) / (one + towards)),
            AzimuthalKind.Stereographic => (one + one) / (one + towards),
            _ => Fn.Atan2(Fn.Sqrt((east * east) + (north * north)), towards) / Fn.Sqrt((east * east) + (north * north)),
        };
        return Exact(Ellipsoid.A * scale * east, Ellipsoid.A * scale * north);
    }

    internal override (Rational Phi, Rational Lambda) Unproject(Rational x, Rational y, int work)
    {
        var r = Radius(work);
        var u = EarthMath.R(x / r, work);
        var v = EarthMath.R(y / r, work);
        var rho = EarthMath.Hypot(u, v, work);
        var phi0 = EarthMath.Number(Centre.Latitude.Value, work, "latitude of the centre");
        if (EarthMath.Negligible(rho, work))
        {
            return (phi0, Rational.Zero);
        }

        var pi = RationalMath.Pi(work);
        var limit = Kind == AzimuthalKind.EqualArea ? new Rational(2) : pi;
        if (Kind != AzimuthalKind.Stereographic && rho >= limit - EarthMath.Tiny(work - 12))
        {
            throw Outside("The place is on or beyond the edge of the map (the antipode of the centre).");
        }

        var c = Kind switch
        {
            AzimuthalKind.EqualArea => 2 * EarthMath.Atan2(rho / 2, EarthMath.Sqrt(1 - (rho * rho / 4), work), work),
            AzimuthalKind.Stereographic => 2 * EarthMath.Atan2(rho / 2, Rational.One, work),
            _ => rho,
        };
        var (sc, cc) = EarthMath.SinCos(c, work);
        var (s0, c0) = EarthMath.SinCos(phi0, work);
        var (east, north) = (EarthMath.R(sc * u / rho, work), EarthMath.R(sc * v / rho, work));
        var outward = EarthMath.R((cc * c0) - (north * s0), work);
        var up = EarthMath.R((cc * s0) + (north * c0), work);
        var across = EarthMath.Hypot(outward, east, work);
        return (EarthMath.Atan2(up, across, work), EarthMath.Negligible(across, work) ? Rational.Zero : EarthMath.Atan2(east, outward, work));
    }

    // the radial and the transverse scale are the principal ones
    internal override (Rational NorthNorth, Rational EastEast, Rational NorthEast, Rational Area) Metric(Rational phi, Rational lambda, int work)
    {
        var (east, north, towards) = Local(phi, lambda, work);
        if (Antipodal(towards, work))
        {
            throw Outside("An azimuthal projection cannot show the antipode of its centre.");
        }

        var sine = EarthMath.Hypot(east, north, work);
        if (EarthMath.Negligible(sine, work))
        {
            return (Rational.One, Rational.One, Rational.Zero, Rational.One);
        }

        var c = EarthMath.Atan2(sine, towards, work);
        var half = EarthMath.Sqrt((1 + towards) / 2, work);
        var (radial, transverse) = Kind switch
        {
            AzimuthalKind.EqualArea => (half, EarthMath.R(1 / half, work)),
            AzimuthalKind.Stereographic => (EarthMath.R(2 / (1 + towards), work), EarthMath.R(2 / (1 + towards), work)),
            _ => (Rational.One, EarthMath.R(c / sine, work)),
        };

        // the azimuth at the point of the great circle to the centre
        var (s0, c0) = EarthMath.SinCos(EarthMath.Number(Centre.Latitude.Value, work, "latitude of the centre"), work);
        var (s, cos) = EarthMath.SinCos(phi, work);
        var (sl, cl) = EarthMath.SinCos(lambda, work);
        var ex = EarthMath.R(-c0 * sl, work);
        var nx = EarthMath.R((cos * s0) - (s * c0 * cl), work);
        var length = EarthMath.Hypot(ex, nx, work);
        var (sa, ca) = (EarthMath.R(ex / length, work), EarthMath.R(nx / length, work));
        var (r2, t2) = (radial * radial, transverse * transverse);
        return (EarthMath.R((r2 * ca * ca) + (t2 * sa * sa), work), EarthMath.R((r2 * sa * sa) + (t2 * ca * ca), work),
            EarthMath.R((r2 - t2) * sa * ca, work), EarthMath.R(radial * transverse, work));
    }
}
