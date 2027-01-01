namespace AxiomSharp.Earth;

/// <summary>
/// The great circle arc between two points of a sphere, exact and with letters:
/// central angle $\sigma = \operatorname{atan2}\bigl(\sqrt{(\cos\varphi_2\sin\Delta\lambda)^2 + (\cos\varphi_1\sin\varphi_2 - \sin\varphi_1\cos\varphi_2\cos\Delta\lambda)^2},\;
/// \sin\varphi_1\sin\varphi_2 + \cos\varphi_1\cos\varphi_2\cos\Delta\lambda\bigr)$. Antipodal points have no unique arc and
/// coincident points no direction; asking for them throws.
/// </summary>
public sealed record GreatCircle
{
    private readonly Expression _radius;
    private readonly Cache _solved = new();

    private sealed record SolvedArc(bool Coincident, Rational Sigma, Rational SinSigma,
        (Rational X, Rational Y, Rational Z) Start, (Rational X, Rational Y, Rational Z) End);

    // the numbers of the arc, kept for the next waypoint; not part of the value of the record
    private sealed class Cache
    {
        private (int Work, SolvedArc Arc)? _last;
        private readonly object _gate = new();

        public SolvedArc Of(int work, Func<int, SolvedArc> solve)
        {
            lock (_gate)
            {
                if (_last is not { } kept || kept.Work != work)
                {
                    _last = kept = (work, solve(work));
                }

                return kept.Arc;
            }
        }
    }

    internal GreatCircle(Expression radius, GeodeticPoint from, GeodeticPoint to)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        (_radius, From, To) = (radius, from, to);
    }

    /// <inheritdoc/>
    public bool Equals(GreatCircle? other) => other is not null && _radius.Equals(other._radius) && From.Equals(other.From) && To.Equals(other.To);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(_radius, From, To);

    /// <summary>The start.</summary>
    public GeodeticPoint From { get; }

    /// <summary>The end.</summary>
    public GeodeticPoint To { get; }

    private static Expression Phi(GeodeticPoint p) => p.Latitude.Value;

    private static Expression Lambda(GeodeticPoint p) => p.Longitude.Value;

    private static Expression East(GeodeticPoint a, GeodeticPoint b) => Fn.Sin(Lambda(b) - Lambda(a)) * Fn.Cos(Phi(b));

    private static Expression North(GeodeticPoint a, GeodeticPoint b) =>
        Fn.Cos(Phi(a)) * Fn.Sin(Phi(b)) - Fn.Sin(Phi(a)) * Fn.Cos(Phi(b)) * Fn.Cos(Lambda(b) - Lambda(a));

    private Expression Sigma => Fn.Atan2(
        Expression.Sqrt(Expression.Pow(East(From, To), 2) + Expression.Pow(North(From, To), 2)),
        Fn.Sin(Phi(From)) * Fn.Sin(Phi(To)) + Fn.Cos(Phi(From)) * Fn.Cos(Phi(To)) * Fn.Cos(Lambda(To) - Lambda(From))).Simplify();

    /// <summary>The angle of the arc at the centre, in $[0, \pi]$.</summary>
    public SiResult<Angle> CentralAngle => new(Sigma);

    /// <summary>The length $R\sigma$.</summary>
    public SiResult<Length> Distance
    {
        get
        {
            var d = (_radius * Sigma).Simplify();
            Steps.Add("Length of the arc: radius times central angle", d, "great circle");
            return new(d);
        }
    }

    /// <summary>The direction at the start, clockwise from north, in $(-\pi, \pi]$.</summary>
    /// <exception cref="InvalidOperationException">The points coincide or are antipodal.</exception>
    public SiResult<Angle> InitialBearing
    {
        get
        {
            RequireDirection();
            return new(Fn.Atan2(East(From, To), North(From, To)).Simplify());
        }
    }

    /// <summary>The direction of travel on arrival, clockwise from north.</summary>
    /// <exception cref="InvalidOperationException">The points coincide or are antipodal.</exception>
    public SiResult<Angle> FinalBearing
    {
        get
        {
            RequireDirection();
            return new(Fn.Atan2(-East(To, From), -North(To, From)).Simplify());
        }
    }

    /// <summary>The point halfway.</summary>
    /// <exception cref="InvalidOperationException">The points are antipodal.</exception>
    public GeodeticPoint Midpoint => Waypoint(new Rational(1, 2));

    /// <summary>The point after the fraction <paramref name="fraction"/> of the arc (0 the start, 1 the end).</summary>
    /// <exception cref="InvalidOperationException">The points are antipodal.</exception>
    /// <remarks>Exact and with letters; for a route of many points in decimals use <see cref="Waypoint(Rational, int)"/>.</remarks>
    public GeodeticPoint Waypoint(Rational fraction)
    {
        var sigma = Sigma;
        if (EarthMath.IsNumber(sigma))
        {
            var value = sigma.Evaluate(60);
            if (EarthMath.Negligible(value, 40))
            {
                return From;
            }

            if (EarthMath.Negligible(value - RationalMath.Pi(60), 40))
            {
                throw new InvalidOperationException("The points are antipodal: every great circle through one passes the other, so no waypoint is determined.");
            }
        }

        var t = EarthMath.Constant(fraction);
        var a = Fn.Sin((1 - t) * sigma) / Fn.Sin(sigma);
        var b = Fn.Sin(t * sigma) / Fn.Sin(sigma);
        var x = a * Fn.Cos(Phi(From)) * Fn.Cos(Lambda(From)) + b * Fn.Cos(Phi(To)) * Fn.Cos(Lambda(To));
        var y = a * Fn.Cos(Phi(From)) * Fn.Sin(Lambda(From)) + b * Fn.Cos(Phi(To)) * Fn.Sin(Lambda(To));
        var z = a * Fn.Sin(Phi(From)) + b * Fn.Sin(Phi(To));
        return new(Fn.Atan2(z, Expression.Sqrt(Expression.Pow(x, 2) + Expression.Pow(y, 2))).Simplify(), Fn.Atan2(y, x).Simplify());
    }

    /// <summary>
    /// The point after the fraction $t$ of the arc in decimals: $\frac{\sin((1-t)\sigma)\,p_1 + \sin(t\sigma)\,p_2}{\sin\sigma}$ with
    /// the unit vectors $p_1$, $p_2$ of the end points. The vectors and the angle $\sigma$ are computed once for this arc and
    /// reused, so a route of many points costs little more than one.
    /// </summary>
    /// <param name="fraction">0 the start, 1 the end.</param>
    /// <param name="digits">The number of decimals of latitude and longitude in radians.</param>
    /// <exception cref="InvalidOperationException">The points are antipodal, or a coordinate contains a letter.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="digits"/> is out of range.</exception>
    public GeodeticPoint Waypoint(Rational fraction, int digits)
    {
        int work = EarthMath.Work(digits);
        var arc = _solved.Of(work, Solve);
        if (arc.Coincident)
        {
            return From;
        }

        var a = RationalMath.Sin(EarthMath.R((1 - fraction) * arc.Sigma, work), work);
        var b = RationalMath.Sin(EarthMath.R(fraction * arc.Sigma, work), work);
        var x = EarthMath.R((a * arc.Start.X + b * arc.End.X) / arc.SinSigma, work);
        var y = EarthMath.R((a * arc.Start.Y + b * arc.End.Y) / arc.SinSigma, work);
        var z = EarthMath.R((a * arc.Start.Z + b * arc.End.Z) / arc.SinSigma, work);
        var latitude = EarthMath.Atan2(z, EarthMath.Hypot(x, y, work), work);
        var longitude = EarthMath.Negligible(x, work) && EarthMath.Negligible(y, work) ? Rational.Zero : EarthMath.Atan2(y, x, work);
        return new(EarthMath.Latitude(latitude, digits, work), EarthMath.Rounded(longitude, digits));
    }

    private SolvedArc Solve(int work)
    {
        var (start, end) = (UnitVector(From, work), UnitVector(To, work));
        var cross = (X: start.Y * end.Z - start.Z * end.Y, Y: start.Z * end.X - start.X * end.Z, Z: start.X * end.Y - start.Y * end.X);
        var sine = EarthMath.Sqrt(cross.X * cross.X + cross.Y * cross.Y + cross.Z * cross.Z, work);
        var cosine = EarthMath.R(start.X * end.X + start.Y * end.Y + start.Z * end.Z, work);
        if (EarthMath.Negligible(sine, work))
        {
            if (cosine.Sign < 0)
            {
                throw new InvalidOperationException("The points are antipodal: every great circle through one passes the other, so no waypoint is determined.");
            }

            return new(true, Rational.Zero, Rational.One, start, end);
        }

        return new(false, EarthMath.Atan2(sine, cosine, work), sine, start, end);
    }

    private static (Rational X, Rational Y, Rational Z) UnitVector(GeodeticPoint p, int work)
    {
        var (sinPhi, cosPhi) = EarthMath.SinCos(EarthMath.Number(Phi(p), work, "latitude"), work);
        var (sinLambda, cosLambda) = EarthMath.SinCos(EarthMath.Number(Lambda(p), work, "longitude"), work);
        return (EarthMath.R(cosPhi * cosLambda, work), EarthMath.R(cosPhi * sinLambda, work), sinPhi);
    }

    private void RequireDirection()
    {
        var sigma = Sigma;
        if (!EarthMath.IsNumber(sigma))
        {
            return;
        }

        var value = sigma.Evaluate(60);
        if (EarthMath.Negligible(value, 40))
        {
            throw new InvalidOperationException("The points coincide: there is no direction from one to the other.");
        }

        if (EarthMath.Negligible(value - RationalMath.Pi(60), 40))
        {
            throw new InvalidOperationException("The points are antipodal: every direction leads there, so no bearing is determined.");
        }
    }
}

/// <summary>A line of constant bearing (rhumb line), rounded to <paramref name="Digits"/> decimals.</summary>
/// <param name="Distance">Its length.</param>
/// <param name="Bearing">The constant direction, clockwise from north; null if the points coincide.</param>
/// <param name="IsUnique">False for a longitude difference of half a turn: east (given) and west are equally long.</param>
/// <param name="Digits">The number of decimals.</param>
public sealed record RhumbPath(SiResult<Length> Distance, SiResult<Angle>? Bearing, bool IsUnique, int Digits);

public sealed partial record Ellipsoid
{
    /// <summary>The great circle between two points of a sphere.</summary>
    /// <exception cref="NotSupportedException">The ellipsoid is not a sphere: use <see cref="Geodesic"/>.</exception>
    public GreatCircle GreatCircle(GeodeticPoint from, GeodeticPoint to) => IsSphere
        ? new(A, from, to)
        : throw new NotSupportedException("Great circles are on a sphere: use Geodesic on an ellipsoid.");

    // the isometric latitude: artanh(sin phi) - e artanh(e sin phi), for |phi| < pi/2
    internal Rational Isometric(Rational latitude, int work)
    {
        var s = EarthMath.SinCos(latitude, work).Sin;
        var psi = EarthMath.Atanh(s, work);
        if (!IsSphere)
        {
            var e = EarthMath.Sqrt(EccentricitySquared, work);
            psi -= e * EarthMath.Atanh(EarthMath.R(e * s, work), work);
        }

        return EarthMath.R(psi, work);
    }

    /// <summary>
    /// The rhumb line between two points: it keeps the bearing $\tan\alpha = \Delta\lambda/\Delta\psi$ with the isometric latitude
    /// $\psi = \operatorname{artanh}\sin\varphi - e\,\operatorname{artanh}(e\sin\varphi)$, and is $\Delta M/\cos\alpha$ long with the meridian arc $M$.
    /// </summary>
    /// <exception cref="NotSupportedException">The ellipsoid is prolate, or a value has letters.</exception>
    public RhumbPath Rhumb(GeodeticPoint from, GeodeticPoint to, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        if (Flattening.Sign < 0)
        {
            throw new NotSupportedException("Rhumb lines need a sphere or an oblate ellipsoid.");
        }

        // near the poles psi is large and its differences lose digits
        int work = EarthMath.Work(digits) + 20;
        var a = EarthMath.Number(A, work, "semi-major axis");
        var phi1 = EarthMath.Number(from.Latitude.Value, work, "latitude");
        var phi2 = EarthMath.Number(to.Latitude.Value, work, "latitude");
        var lambda = EarthMath.Wrap(
            EarthMath.Number(to.Longitude.Value, work, "longitude") - EarthMath.Number(from.Longitude.Value, work, "longitude"), work);
        var pi = RationalMath.Pi(work);
        bool unique = !EarthMath.Negligible(lambda - pi, work);
        bool pole1 = EarthMath.Negligible(Rational.Abs(phi1) - pi / 2, work), pole2 = EarthMath.Negligible(Rational.Abs(phi2) - pi / 2, work);
        var series = Meridian(work);
        var b = a * (1 - Flattening);
        Rational Arc(Rational phi) => b * series.At(ReducedLatitude(phi, work));
        Rational distance, bearing;
        if (EarthMath.Negligible(phi1 - phi2, work))
        {
            if (pole1 || EarthMath.Negligible(lambda, work))
            {
                return new(new(EarthMath.Constant(Rational.Zero)), null, true, digits);
            }

            // along a parallel
            var (s, c) = EarthMath.SinCos(phi1, work);
            distance = a * c / EarthMath.Sqrt(1 - EccentricitySquared * s * s, work) * Rational.Abs(lambda);
            bearing = lambda.Sign > 0 ? pi / 2 : -pi / 2;
        }
        else if (pole1 || pole2)
        {
            // towards a pole the spiral closes in: its length is that of the meridian
            (distance, bearing, unique) = (Rational.Abs(Arc(phi2) - Arc(phi1)), phi2 > phi1 ? Rational.Zero : pi, true);
        }
        else
        {
            var delta = Isometric(phi2, work) - Isometric(phi1, work);
            bearing = EarthMath.Atan2(lambda, delta, work);
            distance = EarthMath.Hypot(lambda, delta, work) * Rational.Abs(Arc(phi2) - Arc(phi1)) / Rational.Abs(delta);
        }

        return new(new(EarthMath.Rounded(distance, digits)), new(EarthMath.Rounded(bearing, digits)), unique, digits);
    }
}
