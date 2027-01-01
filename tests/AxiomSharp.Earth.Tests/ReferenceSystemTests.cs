namespace AxiomSharp.Earth.Tests;

public class ReferenceSystemTests
{
    private const double Radius = 6_378_137;

    private static double D(Expression value) => value.Evaluate(40).ToDouble();

    // uniform on the sphere, with fixed points at the poles, the date line and zone borders
    internal static (double Lat, double Lon)[] Points(int count, int seed, double south = -90, double north = 90,
        double west = -180, double east = 180)
    {
        var random = new Random(seed);
        var points = new List<(double, double)>();
        foreach (var lat in new[] { south, north, 0.5 * (south + north) })
        {
            foreach (var lon in new[] { west, east, 0.5 * (west + east), west + ((east - west) / 2) })
            {
                points.Add((lat, lon));
            }
        }

        var (low, high) = (Math.Sin(south * Math.PI / 180), Math.Sin(north * Math.PI / 180));
        while (points.Count < count)
        {
            points.Add((Math.Asin(low + (random.NextDouble() * (high - low))) * 180 / Math.PI, west + (random.NextDouble() * (east - west))));
        }

        return [.. points];
    }

    // geographic -> system -> geographic; the largest miss in metres on the ground
    internal static double RoundTrip((double Lat, double Lon)[] points, GeographicSystem geographic, Func<GeographicPosition, Position> there, params DatumShift[] shifts)
    {
        var worst = 0.0;
        var gate = new Lock();
        Parallel.ForEach(points, point =>
        {
            var start = geographic.At(Rational.FromDouble(point.Lat).Degrees(), Rational.FromDouble(point.Lon).Degrees(), 100);
            var back = there(start).To(geographic, 10, shifts).Position;
            var dLat = D(back.Latitude.Value) - D(start.Latitude.Value);
            var dLon = Math.IEEERemainder(D(back.Longitude.Value) - D(start.Longitude.Value), 2 * Math.PI) * Math.Cos(D(start.Latitude.Value));
            var miss = Math.Max(Radius * Math.Sqrt((dLat * dLat) + (dLon * dLon)), Math.Abs(D(back.Height.Value) - 100));
            lock (gate)
            {
                worst = Math.Max(worst, miss);
            }
        });
        return worst;
    }

    // there and back: the start is the truth, the way through the system must return it
    [Fact]
    public void GeocentricRoundTripsAtTenThousandPoints() =>
        Assert.InRange(RoundTrip(Points(10_000, 1), GeographicSystem.Wgs84, p => p.To(GeocentricSystem.Wgs84, 8).Position), 0, 1e-6);

    [Fact]
    public void SameDatumNeedsNoShiftAndDifferentDatumsHaveNoSilentPath()
    {
        var start = GeographicSystem.Wgs84.At(48.Degrees(), 11.Degrees());
        var same = start.To(GeocentricSystem.Wgs84, 6);
        Assert.Equal(ConversionStatus.Converted, same.Status);
        Assert.Null(same.Position.Accuracy);

        // independent route: the exact formulas of the ellipsoid
        var exact = Ellipsoid.Wgs84.ToCartesian(start.Point);
        Assert.Equal(D(exact.X.Value), D(same.Position.X.Value), 1e-5);
        Assert.Equal(D(exact.Z.Value), D(same.Position.Z.Value), 1e-5);

        var other = start.To(GeographicSystem.Etrs89);
        Assert.Equal(ConversionStatus.NoPath, other.Status);
        Assert.False(other.TryGet(out _));
        Assert.Contains("ETRS89", Assert.Throws<InvalidOperationException>(() => other.Position).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PositionsOfDifferentSystemsAreNotMixed()
    {
        var a = GeographicSystem.Wgs84.At(48.Degrees(), 11.Degrees());
        var b = GeographicSystem.Etrs89.At(48.Degrees(), 12.Degrees());
        Assert.Contains("different systems", Assert.Throws<InvalidOperationException>(() => a.DistanceTo(b)).Message, StringComparison.Ordinal);
        Assert.Equal(D(Ellipsoid.Wgs84.Geodesic(a.Point, GeographicSystem.Wgs84.At(48.Degrees(), 12.Degrees()).Point, 8).Distance!),
            D(a.DistanceTo(GeographicSystem.Wgs84.At(48.Degrees(), 12.Degrees()), 8)), 1e-6);
    }

    // a prime meridian 10 degrees east: the same place has a longitude 10 degrees smaller; both datums are the caller's
    [Fact]
    public void ProjectedSystemsApplyScaleOriginAndAxisOrder()
    {
        var projection = new TransverseMercatorProjection(Ellipsoid.Wgs84, 9.Degrees());
        var plain = new ProjectedSystem(Datum.Wgs84, projection);
        var shifted = new ProjectedSystem(Datum.Wgs84, projection, new Rational(1, 2), 1000, 2000, AxisOrder.NorthingEasting);
        var start = GeographicSystem.Wgs84.At(48.Degrees(), 11.Degrees());
        var a = start.To(plain, 6).Position;
        var b = start.To(shifted, 6).Position;
        Assert.Equal(1000 + (D(a.Easting.Value) / 2), D(b.Easting.Value), 1e-5);
        Assert.Equal(2000 + (D(a.Northing.Value) / 2), D(b.Northing.Value), 1e-5);
        Assert.Equal(b.Northing, b.First);
        Assert.Equal(D(b.Easting.Value), D(shifted.FromAxes(b.First, b.Second).Easting.Value), 1e-9);
        Assert.Throws<ArgumentException>(() => new ProjectedSystem(Datum.Dhdn, projection));
    }

    [Fact]
    public void AMapThatCannotShowThePointSaysSo()
    {
        var mercator = new ProjectedSystem(Datum.Wgs84, new MercatorProjection(Ellipsoid.Wgs84));
        Assert.Equal(ConversionStatus.OutsideMap, GeographicSystem.Wgs84.At(90.Degrees(), 0.Degrees()).To(mercator).Status);
    }
}
