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
/// An azimuthal projection about a centre: every point keeps its direction from the centre, and its distance
/// $c$ (as an angle) becomes $\rho(c)$. The antipode of the centre is not on the map. On an oblate ellipsoid there is the
/// polar stereographic projection (centre at a pole) with $\rho = 2a\,t / \sqrt{(1+e)^{1+e}(1-e)^{1-e}}$,
/// $t = e^{-\psi}$, $\psi$ the isometric latitude; its scale at the pole is one.
/// </summary>
public sealed record AzimuthalProjection : MapProjection
{
    /// <summary>The projection.</summary>
    /// <param name="sphere">The sphere; or, for the stereographic projection about a pole, an oblate ellipsoid.</param>
    /// <param name="kind">What is kept.</param>
    /// <param name="centre">The centre of the map.</param>
    /// <exception cref="NotSupportedException">An ellipsoid with another kind or centre.</exception>
    public AzimuthalProjection(Ellipsoid sphere, AzimuthalKind kind, GeodeticPoint centre)
        : base(sphere, LongitudeOf(centre))
    {
        if (!sphere.IsSphere && (kind != AzimuthalKind.Stereographic || sphere.Flattening.Sign < 0
            || !IsPole(EarthMath.Number(centre.Latitude.Value, 40, "latitude of the centre"), 40)))
        {
            throw new NotSupportedException(
                "On an ellipsoid only the stereographic projection about a pole is there; the others are for spheres.");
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

    private bool South => EarthMath.Number(Centre.Latitude.Value, 40, "latitude of the centre").Sign < 0;

    // rho / exp(-psi) of the polar stereographic projection
    private Rational PolarFactor(int work)
    {
        var e = EarthMath.Sqrt(Ellipsoid.EccentricitySquared, work);
        var log = (((1 + e) * RationalMath.Ln(1 + e, work)) + ((1 - e) * RationalMath.Ln(1 - e, work))) / 2;
        return EarthMath.R(2 * Radius(work) / RationalMath.Exp(EarthMath.R(log, work), work), work);
    }

    private Rational PolarRadius(Rational phi, int work)
    {
        var towards = South ? -phi : phi;
        if (IsPole(phi, work))
        {
            return towards.Sign > 0 ? Rational.Zero : throw Outside("An azimuthal projection cannot show the antipode of its centre.");
        }

        var psi = Ellipsoid.Isometric(towards, work);
        return EarthMath.R(PolarFactor(work) * RationalMath.Exp(EarthMath.R(-psi, work), work), work);
    }

    internal override ProjectedPoint Project(GeodeticPoint point, int digits, int work)
    {
        if (!Ellipsoid.IsSphere)
        {
            var rho = PolarRadius(EarthMath.Number(point.Latitude.Value, work, "latitude"), work + 10);
            var (sin, cos) = EarthMath.SinCos(Difference(point, work + 10), work + 10);
            return Rounded(rho * sin, (South ? rho : -rho) * cos, digits);
        }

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
        if (!Ellipsoid.IsSphere)
        {
            var distance = EarthMath.Hypot(x, y, work);
            var quarter = RationalMath.Pi(work) / 2;
            if (EarthMath.Negligible(distance / Radius(work), work))
            {
                return (South ? -quarter : quarter, Rational.Zero);
            }

            var psi = -RationalMath.Ln(EarthMath.R(distance / PolarFactor(work), work), work);
            var latitude = FromIsometric(EarthMath.R(psi, work), work);
            return (South ? -latitude : latitude, EarthMath.Atan2(x, South ? y : -y, work));
        }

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
        if (!Ellipsoid.IsSphere)
        {
            // conformal: both scales are the ratio of the radius on the map to the radius of the parallel
            var k = Rational.One;
            if (!IsPole(phi, work))
            {
                var (sinPhi, cosPhi) = EarthMath.SinCos(phi, work);
                var parallel = Radius(work) * cosPhi / EarthMath.Sqrt(1 - (Ellipsoid.EccentricitySquared * sinPhi * sinPhi), work);
                k = EarthMath.R(PolarRadius(phi, work) / parallel, work);
            }
            else
            {
                PolarRadius(phi, work);
            }

            var square = EarthMath.R(k * k, work);
            return (square, square, Rational.Zero, square);
        }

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
