namespace AxiomSharp.Earth;

public sealed partial record GeographicPosition
{
    /// <summary>
    /// The geodesic distances from this position to many points of the same system in double precision, by Vincenty's
    /// iteration on the auxiliary sphere; heights are ignored. The error against <see cref="DistanceTo"/> is below
    /// 1 mm. Nearly antipodal points, for which the iteration does not converge, take the exact path.
    /// </summary>
    /// <param name="latitudes">The latitudes in radians, from $-\pi/2$ to $\pi/2$.</param>
    /// <param name="longitudes">The longitudes in radians, from the prime meridian of the datum.</param>
    /// <param name="metres">Receives one distance in metres per point.</param>
    /// <exception cref="ArgumentException">The lengths differ, or a coordinate is not finite or out of range.</exception>
    /// <exception cref="InvalidOperationException">The exact geodesic did not converge either.</exception>
    public void DistancesTo(ReadOnlySpan<double> latitudes, ReadOnlySpan<double> longitudes, Span<double> metres)
    {
        if (latitudes.Length != longitudes.Length || latitudes.Length != metres.Length)
        {
            throw new ArgumentException($"{latitudes.Length} latitudes need as many longitudes and distances, not {longitudes.Length} and {metres.Length}.");
        }

        // a hair above pi/2, which the nearest double of pi/2 in degrees may reach
        const double Quarter = Math.PI / 2 + 1e-12;
        for (int i = 0; i < latitudes.Length; i++)
        {
            if (!(Math.Abs(latitudes[i]) <= Quarter) || !double.IsFinite(longitudes[i]))
            {
                throw new ArgumentException($"Point {i} is not a position: latitude {latitudes[i]}, longitude {longitudes[i]} (radians).");
            }
        }

        var ellipsoid = System.Datum.Ellipsoid;
        double a = EarthMath.Number(ellipsoid.SemiMajorAxis.Value, 20, "semi-major axis").ToDouble();
        double f = ellipsoid.Flattening.ToDouble();
        double latitude = EarthMath.Number(_full.Latitude.Value, 25, "latitude").ToDouble();
        double longitude = EarthMath.Number(_full.Longitude.Value, 25, "longitude").ToDouble();
        double reduced = Math.Atan((1 - f) * Math.Tan(latitude));
        var (sin1, cos1) = Math.SinCos(reduced);
        for (int i = 0; i < metres.Length; i++)
        {
            double distance = Vincenty(a, f, sin1, cos1, latitudes[i], Math.IEEERemainder(longitudes[i] - longitude, Math.Tau));
            if (double.IsNaN(distance))
            {
                var other = new GeodeticPoint(Rational.FromDouble(latitudes[i], 0),
                    Rational.FromDouble(longitudes[i], 0));
                var path = ellipsoid.Geodesic(_full, other, 6);
                distance = path.Distance?.Value.Evaluate(20).ToDouble()
                    ?? throw new InvalidOperationException($"The geodesic to point {i} did not converge.");
            }

            metres[i] = distance;
        }
    }

    /// <summary><see cref="DistancesTo(ReadOnlySpan{double}, ReadOnlySpan{double}, Span{double})"/> with angles as quantities.</summary>
    public void DistancesTo(ReadOnlySpan<Angle<double>> latitudes, ReadOnlySpan<Angle<double>> longitudes, Span<double> metres)
    {
        var phi = new double[latitudes.Length];
        var lambda = new double[longitudes.Length];
        for (int i = 0; i < phi.Length; i++)
        {
            phi[i] = latitudes[i].Radians;
        }

        for (int i = 0; i < lambda.Length; i++)
        {
            lambda[i] = longitudes[i].Radians;
        }

        DistancesTo(phi, lambda, metres);
    }

    // T. Vincenty, inverse problem; NaN if the iteration does not converge
    private static double Vincenty(double a, double f, double sin1, double cos1, double latitude, double difference)
    {
        var (sin2, cos2) = Math.SinCos(Math.Atan((1 - f) * Math.Tan(latitude)));
        double lambda = difference;
        for (int step = 0; step < 100; step++)
        {
            var (sin, cos) = Math.SinCos(lambda);
            double u = cos2 * sin, v = cos1 * sin2 - sin1 * cos2 * cos;
            double sinSigma = Math.Sqrt(u * u + v * v);
            double cosSigma = sin1 * sin2 + cos1 * cos2 * cos;
            if (sinSigma == 0)
            {
                // the same point, or the antipode
                return cosSigma > 0 ? 0 : double.NaN;
            }

            double sigma = Math.Atan2(sinSigma, cosSigma);
            double sinAlpha = cos1 * cos2 * sin / sinSigma;
            double cosSquare = 1 - sinAlpha * sinAlpha;
            double middle = cosSquare > 1e-30 ? cosSigma - 2 * sin1 * sin2 / cosSquare : 0;
            double c = f / 16 * cosSquare * (4 + f * (4 - 3 * cosSquare));
            double next = difference + (1 - c) * f * sinAlpha
                * (sigma + c * sinSigma * (middle + c * cosSigma * (2 * middle * middle - 1)));
            if (Math.Abs(next) > Math.PI)
            {
                return double.NaN;
            }

            if (Math.Abs(next - lambda) < 1e-13)
            {
                double b = a * (1 - f);
                double square = cosSquare * (a - b) * (a + b) / (b * b);
                double scale = 1 + square / 16384 * (4096 + square * (-768 + square * (320 - 175 * square)));
                double factor = square / 1024 * (256 + square * (-128 + square * (74 - 47 * square)));
                double delta = factor * sinSigma * (middle + factor / 4 * (cosSigma * (2 * middle * middle - 1)
                    - factor / 6 * middle * (4 * sinSigma * sinSigma - 3) * (4 * middle * middle - 3)));
                return b * scale * (sigma - delta);
            }

            lambda = next;
        }

        return double.NaN;
    }
}
