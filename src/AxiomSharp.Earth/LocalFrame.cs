namespace AxiomSharp.Earth;

/// <summary>Coordinates in a local frame: to the east, to the north and up along the normal of the ellipsoid.</summary>
/// <param name="Frame">The frame they belong to.</param>
/// <param name="East">To the east.</param>
/// <param name="North">To the north.</param>
/// <param name="Up">Upwards.</param>
public sealed record EastNorthUp(LocalFrame Frame, SiResult<Length> East, SiResult<Length> North, SiResult<Length> Up)
{
    /// <summary>The same vector as north, east and down.</summary>
    public NorthEastDown ToNorthEastDown() => new(Frame, North, East, new((-Up.Value).Simplify()));
}

/// <summary>Coordinates in a local frame: to the north, to the east and down.</summary>
/// <param name="Frame">The frame they belong to.</param>
/// <param name="North">To the north.</param>
/// <param name="East">To the east.</param>
/// <param name="Down">Downwards.</param>
public sealed record NorthEastDown(LocalFrame Frame, SiResult<Length> North, SiResult<Length> East, SiResult<Length> Down)
{
    /// <summary>The same vector as east, north and up.</summary>
    public EastNorthUp ToEastNorthUp() => new(Frame, East, North, new((-Down.Value).Simplify()));
}

/// <summary>Where a target is seen from the origin of a frame.</summary>
/// <param name="Azimuth">Clockwise from north, in $[0, 2\pi)$; zero straight above or below.</param>
/// <param name="Elevation">Above the horizontal plane; no refraction.</param>
/// <param name="Range">The straight line to the target.</param>
public sealed record LookAngles(SiResult<Angle> Azimuth, SiResult<Angle> Elevation, SiResult<Length> Range);

/// <summary>
/// The local Cartesian frame at a point: the difference $d$ of earth-centred coordinates, turned so that
/// $e = -d_x \sin\lambda + d_y \cos\lambda$, $n = -\sin\varphi\,(d_x\cos\lambda + d_y\sin\lambda) + d_z\cos\varphi$,
/// $u = \cos\varphi\,(d_x\cos\lambda + d_y\sin\lambda) + d_z\sin\varphi$. Targets are positions of any system on the datum of
/// the origin; for another datum convert them first, with a datum shift.
/// </summary>
public sealed record LocalFrame
{
    /// <summary>The frame at a point.</summary>
    /// <param name="origin">The origin, with its height.</param>
    public LocalFrame(GeographicPosition origin)
    {
        ArgumentNullException.ThrowIfNull(origin);
        Origin = origin;
    }

    /// <summary>The origin.</summary>
    public GeographicPosition Origin { get; }

    /// <summary>A target in east, north and up.</summary>
    /// <param name="target">The target.</param>
    /// <param name="digits">The decimals of metres, 1 to 100.</param>
    public EastNorthUp ToEastNorthUp(Position target, int digits = RationalMath.DefaultDigits)
    {
        var (e, n, u, places, _) = Components(target, digits);
        return new(this, new(Places.Show(e, places.Length)), new(Places.Show(n, places.Length)), new(Places.Show(u, places.Length)));
    }

    /// <summary>A target in north, east and down.</summary>
    /// <param name="target">The target.</param>
    /// <param name="digits">The decimals of metres, 1 to 100.</param>
    public NorthEastDown ToNorthEastDown(Position target, int digits = RationalMath.DefaultDigits) =>
        ToEastNorthUp(target, digits).ToNorthEastDown();

    /// <summary>Azimuth, elevation and range to a target.</summary>
    /// <param name="target">The target.</param>
    /// <param name="digits">The decimals of metres, 1 to 100; angles get seven more.</param>
    /// <exception cref="ArgumentException">The target is the origin.</exception>
    public LookAngles LookAt(Position target, int digits = RationalMath.DefaultDigits)
    {
        var (e, n, u, places, work) = Components(target, digits);
        var flat = EarthMath.Hypot(e, n, work);
        var range = EarthMath.Hypot(flat, u, work);
        var tiny = EarthMath.Tiny(digits);
        if (range <= tiny)
        {
            throw new ArgumentException("The target is the origin of the frame: there is no direction to it.", nameof(target));
        }

        var azimuth = flat <= tiny ? Rational.Zero : EarthMath.Atan2(e, n, work);
        if (azimuth.Sign < 0)
        {
            azimuth += 2 * RationalMath.Pi(work);
        }

        // an angle is not known better than the accuracy of the ends divided by the distance
        var angle = new Places(places.Digits, places.Shifted * 6_378_137 / range).Angle;
        return new(new(Places.Show(azimuth, angle)), new(Places.Show(EarthMath.Atan2(u, flat, work), angle)),
            new(Places.Show(range, places.Length)));
    }

    /// <summary>The position of local coordinates, in earth-centred coordinates of the datum of the origin.</summary>
    /// <param name="local">Coordinates of this frame.</param>
    /// <param name="digits">The decimals of metres, 1 to 100.</param>
    /// <exception cref="ArgumentException">The coordinates belong to another frame.</exception>
    public GeocentricPosition ToGeocentric(EastNorthUp local, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(local);
        if (local.Frame != this)
        {
            throw new ArgumentException($"The coordinates belong to the frame at {local.Frame.Origin}, not to the one at {Origin}.", nameof(local));
        }

        EarthMath.Work(digits);
        var work = digits + 35;
        var geo = Origin.ToGeo(work);
        var (x, y, z) = Origin.System.Datum.Ellipsoid.Cartesian(geo, work);
        var (e, n, u) = (EarthMath.Number(local.East.Value, work, "east"), EarthMath.Number(local.North.Value, work, "north"),
            EarthMath.Number(local.Up.Value, work, "up"));
        var (s, c) = EarthMath.SinCos(geo.Phi, work);
        var (sl, cl) = EarthMath.SinCos(geo.Lambda, work);
        var outward = (c * u) - (s * n);
        var values = (X: x + (outward * cl) - (sl * e), Y: y + (outward * sl) + (cl * e), Z: z + (c * n) + (s * u));
        var places = new Places(Math.Min(digits, Origin.Precision), Origin.Shifted);
        var system = new GeocentricSystem(Origin.System.Datum);
        CartesianPoint Make(Func<Rational, Expression> show) => new(new(show(values.X)), new(show(values.Y)), new(show(values.Z)));
        return new GeocentricPosition(system, Make(v => Places.Show(v, places.Length)), Make(v => Places.Carry(EarthMath.R(v, work), work)))
        {
            Shifted = Origin.Shifted,
            Shifts = Origin.Shifts,
            IsOutsideAreaOfUse = Origin.IsOutsideAreaOfUse,
            Precision = Math.Min(digits, Origin.Precision),
        };
    }

    private (Rational East, Rational North, Rational Up, Places Places, int Work) Components(Position target, int digits)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.System.Datum != Origin.System.Datum)
        {
            throw new InvalidOperationException(
                $"The target is on {target.System.Datum.Name}, the frame on {Origin.System.Datum.Name}: convert it first.");
        }

        EarthMath.Work(digits);
        var work = digits + 35;
        var ellipsoid = Origin.System.Datum.Ellipsoid;
        var geo = Origin.ToGeo(work);
        var (x0, y0, z0) = ellipsoid.Cartesian(geo, work);
        var (x, y, z) = target is GeocentricPosition centred ? centred.Numbers(work) : ellipsoid.Cartesian(target.ToGeo(work), work);
        var (dx, dy, dz) = (x - x0, y - y0, z - z0);
        var (s, c) = EarthMath.SinCos(geo.Phi, work);
        var (sl, cl) = EarthMath.SinCos(geo.Lambda, work);
        var outward = (dx * cl) + (dy * sl);
        var places = new Places(Math.Min(digits, Math.Min(Origin.Precision, target.Precision)),
            Origin.Shifted > target.Shifted ? Origin.Shifted : target.Shifted);
        return (EarthMath.R((dy * cl) - (dx * sl), work), EarthMath.R((dz * c) - (outward * s), work),
            EarthMath.R((outward * c) + (dz * s), work), places, work);
    }
}
