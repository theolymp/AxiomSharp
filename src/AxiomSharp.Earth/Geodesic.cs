namespace AxiomSharp.Earth;

/// <summary>What the inverse geodesic problem found.</summary>
public enum GeodesicStatus
{
    /// <summary>The iteration did not reach the requested decimals: no numbers are given.</summary>
    NotConverged = 0,

    /// <summary>One shortest path.</summary>
    Unique,

    /// <summary>Several shortest paths of the same length (antipodal points); the azimuths are those of one of them.</summary>
    Several,

    /// <summary>The two points are the same: distance zero, no direction.</summary>
    Coincident,
}

/// <summary>The shortest path between two points on the ellipsoid; distance and azimuths are rounded to <paramref name="Digits"/> decimals.</summary>
/// <param name="Status">What was found.</param>
/// <param name="Distance">The length, or null if not converged.</param>
/// <param name="InitialAzimuth">The direction at the first point, clockwise from north, or null.</param>
/// <param name="FinalAzimuth">The direction of travel on arrival at the second point, or null.</param>
/// <param name="Digits">The number of correct decimals in metres and radians.</param>
public sealed record EllipsoidGeodesic(GeodesicStatus Status, SiResult<Length>? Distance, SiResult<Angle>? InitialAzimuth,
    SiResult<Angle>? FinalAzimuth, int Digits);

/// <summary>The end of a geodesic of given start, direction and length.</summary>
/// <param name="Point">The point reached, at height zero.</param>
/// <param name="FinalAzimuth">The direction of travel on arrival.</param>
/// <param name="Digits">The number of decimals of the values.</param>
public sealed record GeodesicArrival(GeodeticPoint Point, SiResult<Angle> FinalAzimuth, int Digits);

public sealed partial record Ellipsoid
{
    private static readonly Rational LargestGeodesicFlattening = new(1, 10);

    private void CheckGeodesic()
    {
        if (Flattening.Sign < 0 || Flattening > LargestGeodesicFlattening)
        {
            throw new NotSupportedException($"Geodesics need a sphere or an oblate ellipsoid with flattening up to 1/10, not {Flattening}.");
        }
    }

    // the longitude integrand (2 - f) / (1 + (1 - f) sqrt(1 + k2 sin^2))
    private PeriodicIntegral LongitudeIntegral(Rational k2, int work) => new(
        s => EarthMath.R((2 - Flattening) / (1 + (1 - Flattening) * EarthMath.Sqrt(1 + k2 * s, work)), work),
        PeriodicIntegral.Ratio(k2.ToDouble()), work);

    /// <summary>
    /// The shortest path between two points on the surface (heights are ignored): its length and azimuths to
    /// <paramref name="digits"/> decimals. On the auxiliary sphere of reduced latitudes the longitude difference grows
    /// monotonically with the starting azimuth, so a bracketing iteration finds it also for nearly antipodal points.
    /// </summary>
    /// <param name="from">The start.</param>
    /// <param name="to">The end.</param>
    /// <param name="digits">Correct decimals of metres and radians, 1 to 100.</param>
    /// <exception cref="NotSupportedException">The ellipsoid is prolate or flatter than 1/10, or a value has letters.</exception>
    public EllipsoidGeodesic Geodesic(GeodeticPoint from, GeodeticPoint to, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        CheckGeodesic();
        int work = EarthMath.Work(digits);
        var a = EarthMath.Number(A, work, "semi-major axis");
        var b = EarthMath.R(a * (1 - Flattening), work);
        var pi = RationalMath.Pi(work);
        var half = EarthMath.R(pi / 2, work);
        var phi1 = EarthMath.Number(from.Latitude.Value, work, "latitude");
        var phi2 = EarthMath.Number(to.Latitude.Value, work, "latitude");
        var lambda = EarthMath.Wrap(
            EarthMath.Number(to.Longitude.Value, work, "longitude") - EarthMath.Number(from.Longitude.Value, work, "longitude"), work);

        // canonical form: longitude difference in [0, pi], the first latitude the larger one in size and not positive
        int lonSign = lambda.Sign < 0 ? -1 : 1;
        lambda = Rational.Abs(lambda);
        int swap = 1;
        if (Rational.Abs(phi1) < Rational.Abs(phi2) && !EarthMath.Negligible(Rational.Abs(phi1) - Rational.Abs(phi2), work))
        {
            (phi1, phi2, swap) = (phi2, phi1, -1);
            lonSign = -lonSign;
        }

        int latSign = phi1.Sign < 0 ? 1 : -1;
        phi1 *= latSign;
        phi2 *= latSign;
        bool pole = EarthMath.Negligible(phi1 + half, work);
        bool sameSize = EarthMath.Negligible(Rational.Abs(phi1) - Rational.Abs(phi2), work);
        bool meridian = EarthMath.Negligible(lambda, work), opposite = EarthMath.Negligible(lambda - pi, work);
        bool equator = EarthMath.Negligible(phi1, work);
        var beta1 = pole ? -half : ReducedLatitude(phi1, work);
        var beta2 = sameSize ? (EarthMath.Negligible(phi2 - phi1, work) ? beta1 : -beta1) : ReducedLatitude(phi2, work);
        var k2Meridian = SecondEccentricitySquared;

        Rational s, alpha1, alpha2;
        var status = GeodesicStatus.Unique;
        if (pole && EarthMath.Negligible(phi2 - phi1, work) || sameSize && meridian && EarthMath.Negligible(phi2 - phi1, work))
        {
            Steps.Add("The two points coincide", EarthMath.Constant(Rational.Zero), "geodesic");
            return new(GeodesicStatus.Coincident, new(EarthMath.Constant(Rational.Zero)), null, null, digits);
        }

        if (pole)
        {
            // every path from a pole is a meridian; the azimuth at the pole counts from the meridian of its longitude
            var series = Distance(k2Meridian, work);
            (s, alpha1, alpha2) = (b * (series.At(beta2) - series.At(beta1)), lambda, Rational.Zero);
            if (EarthMath.Negligible(phi2 - half, work))
            {
                status = GeodesicStatus.Several;
            }
        }
        else if (meridian || opposite)
        {
            var series = Distance(k2Meridian, work);
            var start = meridian ? beta1 : -pi - beta1;
            (s, alpha1, alpha2) = (b * (series.At(beta2) - series.At(start)), meridian ? Rational.Zero : pi, Rational.Zero);
            if (opposite && sameSize && (equator || !EarthMath.Negligible(phi2 - phi1, work)))
            {
                status = GeodesicStatus.Several;
            }
        }
        else if (equator && lambda <= (1 - Flattening) * pi + EarthMath.Tiny(work - 8))
        {
            (s, alpha1, alpha2) = (a * lambda, half, half);
            if (IsSphere && EarthMath.Negligible(lambda - pi, work))
            {
                status = GeodesicStatus.Several;
            }
        }
        else
        {
            var lower = equator ? (Azimuth: half, Value: (1 - Flattening) * pi - lambda) : (Azimuth: Rational.Zero, Value: -lambda);
            if (equator)
            {
                beta1 = beta2 = Rational.Zero;
                status = GeodesicStatus.Several;
            }

            var found = Solve(beta1, beta2, lambda, lower, (Azimuth: pi, Value: pi - lambda), digits, work);
            if (found is not { } solution)
            {
                return new(GeodesicStatus.NotConverged, null, null, null, digits);
            }

            (alpha1, alpha2) = (solution.Azimuth, solution.Line.Azimuth2);
            var series = Distance(solution.Line.K2, work);
            s = b * (series.At(solution.Line.Sigma2) - series.At(solution.Line.Sigma1));
            if (!equator && sameSize && !EarthMath.Negligible(phi2 - phi1, work)
                && Rational.Abs(alpha1 - alpha2) > EarthMath.Tiny(digits))
            {
                status = GeodesicStatus.Several;
            }
        }

        // undo the canonical form
        var (s1, c1) = EarthMath.SinCos(alpha1, work);
        var (s2, c2) = EarthMath.SinCos(alpha2, work);
        if (swap < 0)
        {
            (s1, c1, s2, c2) = (s2, c2, s1, c1);
        }

        var azimuth1 = EarthMath.Wrap(EarthMath.Atan2(EarthMath.R(s1, digits + 10) * swap * lonSign, EarthMath.R(c1, digits + 10) * swap * latSign, work), work);
        var azimuth2 = EarthMath.Wrap(EarthMath.Atan2(EarthMath.R(s2, digits + 10) * swap * lonSign, EarthMath.R(c2, digits + 10) * swap * latSign, work), work);
        var distance = new SiResult<Length>(EarthMath.Rounded(s, digits));
        Steps.Add("Shortest path on the ellipsoid", distance.Value, "geodesic inverse problem");
        return new(status, distance, new(EarthMath.Rounded(azimuth1, digits)), new(EarthMath.Rounded(azimuth2, digits)), digits);
    }

    private readonly record struct Line(Rational Longitude, Rational Sigma1, Rational Sigma2, Rational K2, Rational Azimuth2);

    // the longitude reached at the reduced latitude beta2 by the geodesic from beta1 <= 0 with azimuth alpha1 in (0, pi)
    private Line Trace(Rational beta1, Rational beta2, Rational alpha1, int work)
    {
        var (sa, ca) = EarthMath.SinCos(alpha1, work);
        var (sb1, cb1) = EarthMath.SinCos(beta1, work);
        var (sb2, cb2) = EarthMath.SinCos(beta2, work);
        var sa0 = EarthMath.R(sa * cb1, work);
        var ca0 = EarthMath.Hypot(ca, sa * sb1, work);
        var x1 = EarthMath.R(ca * cb1, work);
        // Clairaut: cos(alpha2) cos(beta2), northwards at the far end
        var x2 = beta2 == beta1 || beta2 == -beta1 ? Rational.Abs(x1) : EarthMath.Sqrt(x1 * x1 + (cb2 - cb1) * (cb2 + cb1), work);
        Rational sigma1, omega1;
        if (beta1.IsZero)
        {
            // on the equator heading south: the arc starts half a turn before the northward crossing
            sigma1 = omega1 = -RationalMath.Pi(work);
        }
        else
        {
            sigma1 = EarthMath.Atan2(sb1, x1, work);
            omega1 = EarthMath.Atan2(EarthMath.R(sa0 * sb1, work), x1, work);
        }

        var sigma2 = EarthMath.Atan2(sb2, x2, work);
        var omega2 = EarthMath.Atan2(EarthMath.R(sa0 * sb2, work), x2, work);
        var k2 = EarthMath.R(SecondEccentricitySquared * ca0 * ca0, work);
        var longitude = omega2 - omega1;
        if (!IsSphere)
        {
            var i3 = LongitudeIntegral(k2, work);
            longitude -= Flattening * sa0 * (i3.At(sigma2) - i3.At(sigma1));
        }

        return new(EarthMath.R(longitude, work), sigma1, sigma2, k2, EarthMath.Atan2(sa0, x2, work));
    }

    // regula falsi with the Illinois correction, halving when it stalls; the bracket always holds the root
    private (Rational Azimuth, Line Line)? Solve(Rational beta1, Rational beta2, Rational lambda,
        (Rational Azimuth, Rational Value) low, (Rational Azimuth, Rational Value) high, int digits, int work)
    {
        var tolerance = EarthMath.Tiny(digits + 8);
        int side = 0, slow = 0;
        for (int i = 0; i < 40 * (digits + 30); i++)
        {
            var width = high.Azimuth - low.Azimuth;
            var x = slow >= 3
                ? (low.Azimuth + high.Azimuth) / 2
                : high.Azimuth - high.Value * width / (high.Value - low.Value);
            x = EarthMath.R(x, work);
            if (x <= low.Azimuth || x >= high.Azimuth)
            {
                x = EarthMath.R((low.Azimuth + high.Azimuth) / 2, work);
            }

            var line = Trace(beta1, beta2, x, work);
            var value = line.Longitude - lambda;
            if (Rational.Abs(value) < tolerance)
            {
                return (x, line);
            }

            if (value.Sign < 0)
            {
                low = (x, value);
                if (side < 0)
                {
                    high.Value = EarthMath.R(high.Value / 2, work);
                }

                side = -1;
            }
            else
            {
                high = (x, value);
                if (side > 0)
                {
                    low.Value = EarthMath.R(low.Value / 2, work);
                }

                side = 1;
            }

            slow = high.Azimuth - low.Azimuth > width / 2 ? slow + 1 : 0;
        }

        return null;
    }

    /// <summary>
    /// The point reached from <paramref name="from"/> after <paramref name="distance"/> along the geodesic that starts at
    /// <paramref name="azimuth"/> (clockwise from north). A negative distance goes backwards. At a pole the azimuth counts
    /// from the meridian of the given longitude, as the limit along that meridian.
    /// </summary>
    /// <exception cref="NotSupportedException">The ellipsoid is prolate or flatter than 1/10, or a value has letters.</exception>
    public GeodesicArrival Destination(GeodeticPoint from, Si<Angle> azimuth, Si<Length> distance, int digits = RationalMath.DefaultDigits)
    {
        ArgumentNullException.ThrowIfNull(from);
        CheckGeodesic();
        int work = EarthMath.Work(digits);
        var a = EarthMath.Number(A, work, "semi-major axis");
        var b = EarthMath.R(a * (1 - Flattening), work);
        var s = EarthMath.Number(distance.Value, work, "distance");
        var phi = EarthMath.Number(from.Latitude.Value, work, "latitude");
        var lambda = EarthMath.Number(from.Longitude.Value, work, "longitude");
        var (sa, ca) = EarthMath.SinCos(EarthMath.Number(azimuth.Value, work, "azimuth"), work);
        var (sb1, cb1) = EarthMath.SinCos(ReducedLatitude(phi, work), work);
        cb1 = EarthMath.Negligible(cb1, work) ? Rational.Zero : cb1;
        var sa0 = EarthMath.R(sa * cb1, work);
        var ca0 = EarthMath.Hypot(ca, sa * sb1, work);
        var x1 = EarthMath.R(ca * cb1, work);
        var pi = RationalMath.Pi(work);
        Rational sigma1, omega1;
        if (cb1.IsZero)
        {
            // the start is a pole: leave it on the meridian that the azimuth points to
            sigma1 = EarthMath.R(sb1.Sign < 0 ? -pi / 2 : pi / 2, work);
            sa0 = Rational.Zero;
            ca0 = Rational.One;
            lambda += sb1.Sign < 0
                ? EarthMath.Atan2(sa, ca, work)
                : EarthMath.Atan2(sa, -ca, work);
            omega1 = Rational.Zero;
        }
        else if (EarthMath.Negligible(sb1, work) && EarthMath.Negligible(x1, work))
        {
            sigma1 = omega1 = Rational.Zero;
        }
        else
        {
            sigma1 = EarthMath.Atan2(sb1, x1, work);
            omega1 = EarthMath.Atan2(EarthMath.R(sa0 * sb1, work), x1, work);
        }

        var k2 = EarthMath.R(SecondEccentricitySquared * ca0 * ca0, work);
        var series = Distance(k2, work);
        var target = series.At(sigma1) + s / b;
        var sigma2 = EarthMath.R(sigma1 + s / b / series.Mean, work);
        for (int i = 0; ; i++)
        {
            if (i > 200)
            {
                throw new NotSupportedException($"The arc length did not converge to {digits} decimals.");
            }

            var sn = EarthMath.SinCos(sigma2, work).Sin;
            var step = EarthMath.R((series.At(sigma2) - target) / EarthMath.Sqrt(1 + k2 * sn * sn, work), work);
            sigma2 = EarthMath.R(sigma2 - step, work);
            if (Rational.Abs(step) < EarthMath.Tiny(work - 8))
            {
                break;
            }
        }

        var (ss2, cs2) = EarthMath.SinCos(sigma2, work);
        var sb2 = EarthMath.R(ca0 * ss2, work);
        var cb2 = EarthMath.Hypot(sa0, ca0 * cs2, work);
        var latitude = EarthMath.Atan2(sb2, EarthMath.R((1 - Flattening) * cb2, work), work);
        Rational final;
        Rational longitude;
        if (cb1.IsZero)
        {
            // along the meridian from the pole; past the other pole the longitude jumps by half a turn
            bool beyond = EarthMath.SinCos(sigma2, work).Cos.Sign == (sb1.Sign < 0 ? -1 : 1);
            longitude = beyond ? lambda + pi : lambda;
            final = (sb1.Sign < 0) != beyond ? Rational.Zero : pi;
        }
        else
        {
            if (cb2 < EarthMath.Tiny(digits))
            {
                // arriving at a pole: longitude and azimuth are those of the meridian the path came along
                var before = EarthMath.SinCos(sigma2 - new Rational(s.Sign, 1000), work).Cos;
                (ss2, cs2, sa0) = (Rational.Zero, new Rational(before.Sign), Rational.Zero);
            }

            var omega2 = EarthMath.Atan2(EarthMath.R(sa0 * ss2, work), cs2, work);
            var difference = omega2 - omega1;
            if (!IsSphere)
            {
                var i3 = LongitudeIntegral(k2, work);
                difference -= Flattening * sa0 * (i3.At(sigma2) - i3.At(sigma1));
            }

            longitude = lambda + difference;
            final = EarthMath.Atan2(sa0, EarthMath.R(ca0 * cs2, work), work);
        }

        var wrapped = EarthMath.Wrap(longitude, work);
        var point = new GeodeticPoint(EarthMath.Latitude(latitude, digits, work),
            EarthMath.Longitude(wrapped, digits, work, EarthMath.Rounded(wrapped, digits)));
        Steps.Add("point reached after the distance along the geodesic with this start azimuth", distance.Value, "geodesic direct problem");
        return new(point, new(EarthMath.Rounded(final, digits)), digits);
    }
}
